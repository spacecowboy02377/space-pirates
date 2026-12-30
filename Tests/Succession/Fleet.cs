using System;
using System.Linq;
using Solar;

static partial class Succession {
    // From normal spawn geometry: the flagship lies between two rival ships, both in boarding range.
    sealed class Fleet {
        public readonly Match M = new Match(3);
        public readonly GameSession Mate, Guard, LeftCaptain, RightCaptain, FormerOfficer;
        public readonly Ship Left, Right;
        public Fleet(bool second = false) {
            Mate = M.Join(M.Home.id);
            Guard = M.Join(M.Home.id);
            LeftCaptain = M.Join(0);
            Left = M.W.Find(LeftCaptain.Self.ship);
            FormerOfficer = M.Join(Left.id);
            M.Join(Left.id);
            if (second) {
                RightCaptain = M.Join(0);
                Right = M.W.Find(RightCaptain.Self.ship);
                M.Join(Right.id);
                M.Join(Right.id);
            }
            Take(Left, LeftCaptain, 0);
        }
        public void TakeSecond() => Take(Right, RightCaptain, .16f);
        void Take(Ship rival, GameSession skipper, float trim) {
            M.WaitFor(() => rival.protection <= 0 && M.Home.special <= 0, 550, "lance or protection");
            var ui = new Instruments(M.Host);
            ui.Press("target:" + rival.id);
            ui.Press("area:" + (int)Area.Drive);
            ui.Press("primary", trim);
            var bolt = M.W.shots.Single();
            Check(bolt.owner == M.Home.id && bolt.target == rival.id && bolt.damage == 42, "lance launch");
            M.WaitFor(() => M.W.shots.Count == 0, 24, "lance transit");
            Check(rival.mode == Mode.Drifting && M.W.Loss(rival, Area.Drive) == 42 && rival.hull == 100,
                  $"drive shot failed at {M.W.frame}: {string.Join(",", M.W.holes.Select(h => h.zone))}");
            M.Do(M.Host, "board", rival.id);
            M.Do(skipper, "yield");
            M.Do(M.Host, "accept", rival.id);
            M.Sync();
            Check(skipper.Self.ship == M.Home.id && skipper.Self.rank == 0 && skipper.Self.hp == 120 &&
                  rival.mode == Mode.Prize && rival.grantor == M.Home.id, "captain not demoted on acceptance");
            BarHelm(M, skipper);
        }
        public GameSession[] Appoint(Ship prize, GameSession pick, int hands = 3, bool release = true, GameSession issuer = null) {
            var flag = issuer ?? M.Host;
            M.Do(flag, "appoint", prize.id, pick.Id);
            Check(prize.leader == M.Home.id && prize.order == M.Home.id && M.W.Captain(prize.id).id == pick.Id, "prize commission");
            if (release) M.Do(flag, "command", prize.id, 0);
            var mates = Enumerable.Range(1, hands - 1).Select(_ => M.Join(prize.id)).ToArray();
            M.Sync();
            Ranks(M, prize, pick, hands);
            return mates;
        }
    }

    static string TwoCaptives() {
        var f = new Fleet(true);
        f.TakeSecond();
        var m = f.M;
        var a = m.Host;
        var b = f.LeftCaptain;
        var c = f.RightCaptain;
        Ranks(m, m.Home, a, 9);
        Check(m.Home.claims == 2 && !m.W.Opposed(m.H(b), m.H(c)), "two captures");
        f.Appoint(f.Left, f.Mate);
        m.RoomAt(a, Room.Cabin);
        m.Do(b, "mutiny");
        m.Do(c, "mutiny");
        m.No(a, "appoint", f.Right.id, c.Id);
        m.No(a, "appoint", f.Right.id, b.Id);
        m.No(c, "strike", a.Id, k: 1);
        m.No(b, "strike", a.Id, k: 1);
        m.No(b, "strike", c.Id);
        for (int exchange = 0; exchange < 3; exchange++) {
            if (exchange != 0) m.Tick(26);
            m.Do(f.Guard, "strike", b.Id, k: 1);
            if (exchange < 2) m.Do(a, "strike", c.Id, k: 1);
            m.Do(b, "strike", a.Id);
            Check(a.Self.hp > 0, "first captive stole final blow");
            m.Do(c, "strike", a.Id);
        }
        m.Sync();
        Ranks(m, m.Home, c, 8);
        Near(c.Self.hp, 41.6f, "wounded second captive as captain");
        Check(m.Home.claims == 2 && c.Self.kills == 1 && !b.Self.rebel && a.Self.rank == 0, "coup paid a claim or did not clear flags");
        m.Do(c, "command", f.Left.id, m.Home.id);
        f.Appoint(f.Right, b, issuer: c);
        Near(b.Self.hp, 48, "wounded ally appointment");
        m.WaitFor(() => a.Self.hp > 0, 335, "old flagship captain");
        m.Sync();
        BarHelm(m, a);
        m.No(a, "command", f.Left.id, 0);
        m.No(a, "command", f.Right.id, m.Home.id);
        m.Do(c, "command", f.Right.id, m.Home.id);
        m.Sync();
        Check(f.Left.order == m.Home.id && f.Right.order == m.Home.id && m.W.people.All(h => !h.rebel), "lost authority over former captain's fleet");
        return $"2 captured skippers -> flag=#{c.Id} HP={c.Self.hp:F1} escort=#{b.Id} HP={b.Self.hp:F1} oldHP={a.Self.hp} claims={m.Home.claims} frame={m.W.frame}";
    }

    static void Penalty(Ship ship, string stage) {
        Check(ship.deserter && ship.leader == 0 && ship.order == 0, $"{stage} allegiance or penalty");
        Near(ship.Power(), .8f, stage + " power");
    }
    static void Desert(Match m, GameSession captain, Ship ship) {
        m.Do(captain, "break");
        Penalty(ship, "breakaway");
        m.No(m.Host, "command", ship.id, -1);
        m.No(captain, "break");
    }
    static void OrderedHelm(Match m, GameSession captain, Ship ship) {
        m.No(captain, "brake");
        m.No(captain, "course", -1);
        m.Move(captain, 1, 1);
        m.Sync();
        Check(ship.nav == m.Home.id && ship.order == ship.nav && ship.throttle == 0 && !ship.deserter &&
              m.H(captain).axes.Length() == 0, "unauthorized throttle, course or active steering input");
    }
    static string PrizeCoup(bool breakFirst) {
        var f = new Fleet();
        var m = f.M;
        var s = f.Left;
        var old = f.LeftCaptain;
        var mates = f.Appoint(s, old, release: false);
        var rebel = mates[0];
        var loyal = mates[1];
        Check(s.order == m.Home.id, "prize not under a standing order");
        OrderedHelm(m, old, s);
        if (breakFirst) Desert(m, old, s);
        m.Do(rebel, "mutiny");
        m.No(rebel, "break");
        m.No(rebel, "strike", old.Id, k: 1);
        m.RoomAt(rebel, Room.Deck);
        m.RoomAt(loyal, Room.Deck);
        m.Do(loyal, "strike", rebel.Id, k: 1);
        m.Do(old, "strike", rebel.Id, k: 1);
        int hits = 0;
        while (m.H(old).hp > 0 && hits < 12) {
            if (hits > 0) m.Tick(21);
            m.Do(rebel, "strike", old.Id, k: 1);
            hits++;
            if (hits == 1) Near(m.H(old).hp, 240 - (breakFirst ? 25.6f : 32), "officer gun power");
        }
        m.Sync();
        Ranks(m, s, rebel, 3);
        Check(hits == (breakFirst ? 10 : 8) && old.Self.hp == 0 && !rebel.Self.rebel && s.claims == 0, "prize coup outcome");
        if (!breakFirst) Check(s.order == m.Home.id && s.nav == m.Home.id, "captain's death erased the flagship order");
        Near(rebel.Self.hp, (160 - (32 + 49.6f) * (breakFirst ? .8f : 1f)) * 1.5f, "wounded prize officer promotion");
        if (breakFirst) Penalty(s, "internal kill");
        else {
            OrderedHelm(m, rebel, s);
            Desert(m, rebel, s);
        }
        m.Do(rebel, "course", -1);
        m.Do(rebel, "brake");
        m.Move(rebel, 0, 1);
        m.Sync();
        Check(s.throttle > 0, "legal steering not restored after break");
        m.Do(rebel, "brake");
        m.WaitFor(() => m.H(old).hp > 0, 335, "captured captain recovery");
        m.Sync();
        BarHelm(m, old);
        m.Do(old, "mutiny");
        m.RoomAt(old, Room.Lookout, 3);
        m.No(old, "strike", rebel.Id, k: 1);
        m.Do(old, "strike", rebel.Id);
        m.Sync();
        Penalty(rebel.Vessel, "post-coup snapshot");
        Check(old.Self.hp == 120 && s.claims == 0, "old captain advantage or artificial victory");
        return $"breakFirst={breakFirst} hits={hits} captain=#{rebel.Id} oldHP={old.Self.hp} claims={s.claims} power={s.Power():F2} frame={m.W.frame}";
    }
}
