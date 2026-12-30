using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

sealed partial class Watch {
    static void Flow(int humans) {
        var f = Open(humans);
        var m = f.m;
        var prize = f.Target;
        Capture(m, prize, f.Dune);
        bool fits = m.State.RequiredBerths(m.Home, prize) <= 12;
        if (fits) Accept(m, prize); else Bounty(m, prize);
        Roster(m, m.Home);
        Appoint(m, prize, f.Birch);
        Roster(m, prize);
        Roster(m, m.Home);
        var birch = m.State.Player(f.Birch.game.Id);
        Require(birch.room == Room.Helm && World.Helm(birch, prize), "prize captain is not at her helm");
        OrderedHelm(m, f.Birch, prize);

        // Guide: Release helm gives free steering without breaking the alliance.
        m.HostSeat.Lock(prize.id);
        m.HostSeat.Click(5, "release:" + prize.id);
        m.Sync();
        Require(prize.leader == f.Home.id, $"release broke the alliance (leader {prize.leader})");
        Require(prize.order == 0 && prize.nav == 0, $"release left order {prize.order} nav {prize.nav}");
        m.Do(f.Birch.game, "course", -1);
        m.Tick(45);
        Require(prize.nav == -1 && prize.throttle > 0 && prize.v.Length() > 1, $"released prize cannot sail: nav={prize.nav} throttle={prize.throttle:F2} speed={prize.v.Length():F2}");
        m.Do(f.Birch.game, "brake");
        m.Sync();
        Note($"released #{prize.id} plots nav={prize.nav} speed={prize.v.Length():F1} m/s");

        // Guide: breaking away costs 20% power until that ship defeats a rival.
        f.Birch.Click(5, "break");
        m.Sync();
        Require(prize.leader == 0 && prize.order == 0 && prize.nav == 0, "break did not clear the alliance");
        Require(prize.deserter && Math.Abs(prize.Power() - .8f) < .001f, $"break power {prize.Power():F3} deserter {prize.deserter}");
        Require(m.Home.Power() == 1 && !m.Home.deserter, "penalty leaked to the flagship");
        Require(World.Enemy(m.Home, prize), "breakaway is not hostile to the old fleet");
        var warning = f.Birch.View.warning;
        Require(warning != null && warning.Contains("Deserter"), "HUD hides the deserter penalty: " + warning);
        Require(!m.HostSeat.Panel(5).items.Any(r => r.key.StartsWith("release:") || r.key.StartsWith("command:") || r.key == "target:" + prize.id),
            "flagship still offers fleet orders for the deserter");
        m.Denied(m.HostGame, "command", prize.id, -1);
        Note($"#{prize.id} broke away: power {prize.Power():F2}, warning '{warning}'");

        // Guide: the penalty lasts until that ship defeats a rival.
        var kestrel = m.Join("Kestrel", 0, 3, 5);
        var victim = m.State.Find(kestrel.S.id);
        m.Until(() => victim.protection <= 0, 10, "new hull grace");
        float before = prize.Power();
        m.State.Hit(victim, Area.Hull, 220, prize.id);
        m.Sync();
        Require(victim.mode == Mode.Split, $"third hull survived at {victim.hull:F0}");
        Require(!prize.deserter && prize.Power() == 1f, $"victory left power {before:F2}->{prize.Power():F2} deserter={prize.deserter}");
        Require(prize.claims == 1, $"victory paid {prize.claims} claims");
        Require(m.Home.Power() == 1 && !m.Home.deserter, "victory changed another hull's penalty");
        Require(m.W.people.Where(h => !h.exiled).All(h => m.State.Find(h.ship) != null), "orphaned hand");
        Note($"#{prize.id} defeated #{victim.id}: power {before:F2}->{prize.Power():F2} claims {prize.claims}");
    }

    // Twelve human berths accept a wholly AI prize crew; no human is evicted to make room.
    static void AcceptFull() {
        var f = Open(12);
        var m = f.m;
        var rival = AiRival(m);
        // An unmanned hull has no captain to yield, so the boarding party must wait out
        // the automatic surrender: drive disabled, hull under 55, party aboard.
        m.Until(() => World.Enemy(m.Home, rival), 12, "spawn immunity");
        m.State.Hit(rival, Area.Drive, 42, f.Home.id);
        m.State.Hit(rival, Area.Hull, 60, f.Home.id);
        Require(rival.mode == Mode.Drifting, $"AI rival {rival.mode}");
        m.Until(() => m.State.CanBoard(m.Home, rival), 30, "boarding range");
        m.Do(m.HostGame, "board", rival.id);
        m.Until(() => rival.mode == Mode.Surrendered, 150, "AI surrender");
        Require(m.State.RequiredBerths(m.Home, rival) == 12, $"required berths {m.State.RequiredBerths(m.Home, rival)}");
        Accept(m, rival);
        Roster(m, m.Home);
        Require(m.W.people.Count(h => h.ship == m.Home.id && !h.bot) == 12, "a human was displaced from a full roster");
        Require(m.Count(m.Home.id) == 12, $"flagship left {m.Count(m.Home.id)} crew");
        Appoint(m, rival, f.Cedar);
        Roster(m, rival);
        Roster(m, m.Home);
        Note($"full roster accepted #{rival.id}, appointed {f.Cedar.H.name}, flagship {m.Count(m.Home.id)}, prize {m.Count(rival.id)}");
    }

    // Every human crew size, both settlements, then an appointment and a breakaway.
    static void Matrix() {
        int accepted = 0, bounties = 0;
        for (int humans = 3; humans <= 12; humans++) {
            var f = Open(humans);
            var m = f.m;
            var prize = f.Target;
            Capture(m, prize, f.Dune);
            bool fits = m.State.RequiredBerths(m.Home, prize) <= 12;
            if (fits) { Accept(m, prize); accepted++; } else { Bounty(m, prize); bounties++; }
            Require(prize.grantor == f.Home.id && prize.mode == Mode.Prize, $"humans {humans}: #{prize.id} not a prize ({prize.mode})");
            Require(m.HostSeat.Panel(5).items.Any(r => r.key.StartsWith("appoint:")) == !prize.rescueHull,
                $"humans {humans}: appointment offer disagrees with rescueHull={prize.rescueHull}");
            Roster(m, m.Home);
            Appoint(m, prize, f.Birch);
            Roster(m, prize);
            m.Denied(m.HostGame, "appoint", prize.id, f.Cedar.H.id);
            var birch = m.State.Player(f.Birch.game.Id);
            Require(m.W.Captain(prize.id) == birch && birch.rank == 2, $"humans {humans}: prize captain wrong");
            f.Birch.Click(5, "break");
            m.Sync();
            Require(prize.deserter && prize.Power() < 0.81f && prize.leader == 0, $"humans {humans}: breakaway penalty {prize.Power():F2}");
            Require(f.Home.Power() == 1 && !f.Home.deserter, $"humans {humans}: flagship penalised");
            Roster(m, m.Home);
            Roster(m, prize);
            Note($"humans {humans}: {(fits ? "accepted" : "bounty")} -> prize #{prize.id} crew {m.Count(prize.id)}, break power {prize.Power():F2}");
        }
        Note($"{accepted} accepted settlements, {accepted + bounties} flows; every one broke away cleanly");
    }

    static void Limit() {
        var f = Open(12);
        var m = f.m;
        var ai = AiRival(m);
        for (int i = 0; m.State.ships.Count < 12; i++)
            Require(m.State.Launch(300 + i, "Hulk" + i, 2, 3, true) != null, "failed to fill the belt to twelve hulls");
        Require(m.State.ships.Count == 12, $"{m.State.ships.Count} hulls at the limit");

        // A defeated human crew at the hull limit keeps the captured hull for its rescue,
        // so the captor is not offered an appointment.
        var human = f.Target;
        Capture(m, human, f.Dune);
        Bounty(m, human);
        Require(human.rescueHull, "the last hull must be reserved for the defeated crew");
        m.HostSeat.Lock(human.id);
        Require(!m.HostSeat.Panel(5).items.Any(r => r.key.StartsWith("appoint:")), "a reserved hull was offered for appointment");
        string refusal = m.Refuse("Wren", 0);
        Require(refusal.Contains("berth"), "13th hull refused without naming the berth: " + refusal);
        var dune = m.State.Player(f.Dune.game.Id);
        int wreck = human.id;
        m.Until(() => !dune.exiled && dune.ship != wreck, 20, "rescue of the defeated crew");
        Require(m.State.Find(wreck) == null && m.State.ships.Count == 12, $"rescue left {m.State.ships.Count} hulls and wreck #{wreck}");
        Require(m.State.Captain(dune.ship) == dune && m.State.Find(dune.ship).mode == Mode.Sailing, "rescue did not give the crew a sailing hull");
        Note($"#{wreck} reserved and recycled to the defeated crew as #{dune.ship}; {m.State.ships.Count} hulls");

        // A prize whose crew were all hired hands needs no new hull, so it can be kept
        // and appointed even at twelve hulls.
        m.Until(() => World.Enemy(f.Home, ai), 12, "AI spawn immunity");
        m.Do(m.HostGame, "course", ai.id);
        m.State.Hit(ai, Area.Drive, 42, f.Home.id);
        m.State.Hit(ai, Area.Hull, 60, f.Home.id);
        Require(ai.mode == Mode.Drifting, $"AI rival {ai.mode}");
        m.Until(() => m.State.CanBoard(f.Home, ai), 30, "boarding range");
        m.Do(m.HostGame, "board", ai.id);
        m.Until(() => ai.mode == Mode.Surrendered, 150, "AI surrender");
        Accept(m, ai);
        Require(!ai.rescueHull, "an all-bot prize should not be reserved for rescue");
        Appoint(m, ai, f.Cedar);
        Roster(m, ai);
        Roster(m, f.Home);
        f.Cedar.Click(5, "break");
        m.Sync();
        Require(ai.deserter && ai.Power() < 0.81f, "breakaway at the hull limit");
        Require(m.State.ships.Count == 12, "breakaway changed the hull count");
        Note($"limit flow: #{ai.id} commanded by {f.Cedar.H.name}, power {ai.Power():F2}, hulls {m.State.ships.Count}");
    }

    // Losing the flagship must not erase an appointment that already happened.
    static void Loss() {
        foreach (bool appointed in new[] { false, true }) {
            var f = Open(6);
            var m = f.m;
            var prize = f.Target;
            Capture(m, prize, f.Dune);
            Accept(m, prize);
            if (appointed) Appoint(m, prize, f.Birch);
            var kestrel = m.Join("Kestrel", 0, 3, 5);
            m.Until(() => World.Enemy(kestrel.S, m.Home) && m.Home.protection <= 0, 12, "flagship grace");
            m.State.Hit(m.Home, Area.Hull, 220, kestrel.S.id);
            m.Sync();
            Require(m.Home.mode == Mode.Split, $"flagship survived at hull {m.Home.hull:F0}");
            m.Tick(90);
            m.Sync();
            var hull = m.State.Find(prize.id);
            if (appointed) {
                Require(hull != null && hull.mode == Mode.Sailing, $"appointed prize became {hull?.mode.ToString() ?? "gone"}");
                Require(hull.leader == 0 && hull.order == 0 && hull.nav == 0, "orphaned prize kept a dead flagship's order");
                Require(hull.air > 0 && !hull.deserter && hull.Power() == 1, $"prize air {hull.air:F0} deserter {hull.deserter}");
                var birch = m.State.Player(f.Birch.game.Id);
                Require(m.W.Captain(prize.id) == birch && World.Helm(birch, hull), "prize lost her captain");
                m.Do(f.Birch.game, "course", -1);
                m.Tick(45);
                Require(hull.nav == -1 && hull.v.Length() > 1, $"independent prize cannot sail: nav={hull.nav} speed={hull.v.Length():F2}");
                Note($"appointed prize #{prize.id} survived the flagship loss, nav {hull.nav}, speed {hull.v.Length():F1}");
            } else {
                Note($"unappointed prize #{prize.id}: {(hull == null ? "removed" : hull.mode.ToString())} air {(hull?.air ?? 0):F1} after three seconds");
            }
        }
    }

    // Capture, sail home, dock, then manage the fleet: the crew panel offers these rows,
    // so the rules must accept them while the flagship is in port.
    static void Docked() {
        var f = Open(6);
        var m = f.m;
        var prize = f.Target;
        Capture(m, prize, f.Dune);
        Accept(m, prize);
        m.Do(m.HostGame, "course", -1);
        m.Until(() => V.Distance(f.Home.p, Orbit.Port()) <= 95, 60, "return to Anchorage");
        m.Until(() => f.Home.combat == 0, 40, "port lock");
        m.HostSeat.Press("dock");
        m.Sync();
        Require(f.Home.docked, "flagship did not dock");
        Note("docked at Anchorage with the prize still unappointed");

        // The panel is the contract the player sees: every row it draws must be accepted.
        m.HostSeat.Lock(prize.id);
        var panel = m.HostSeat.Panel(5);
        Note("J rows: " + string.Join(" | ", panel.items.Select(r => r.key + "='" + r.text + "'")));
        var row = panel.items.FirstOrDefault(r => r.key.StartsWith("appoint:"));
        Require(row != null, "in port J offers no appointment row");
        m.HostSeat.Press(row.key);
        m.Sync();
        var birch = m.State.Player(f.Birch.game.Id);
        Require(birch.ship == prize.id && birch.rank == 2 && m.W.Captain(prize.id) == birch,
            "in port the offered appointment was refused: " + m.HostGame.Notice);
        Require(prize.mode == Mode.Sailing && prize.leader == f.Home.id, "prize did not join the fleet in port");
        Require(prize.order == 0 && prize.nav == 0, $"a docked flagship handed #{prize.id} an unfollowable order {prize.order}/{prize.nav}");
        Note($"appointed {birch.name} in port: leader={prize.leader} order={prize.order}");

        // The captured hull is hers to sail at once, not stranded waiting on a docked flagship.
        m.Do(f.Birch.game, "course", -1);
        m.Tick(30);
        m.Sync();
        Require(prize.nav == -1 && prize.v.Length() > 1, $"prize appointed in port cannot sail: nav={prize.nav} speed={prize.v.Length():F2}");
        m.Do(f.Birch.game, "brake");

        // Fleet orders and desertion are offered in port too, and must behave the same.
        m.HostSeat.Lock(-1);
        m.HostSeat.Click(5, "command:" + prize.id);
        m.Sync();
        Require(prize.order == -1 && prize.nav == -1, $"in port the flagship could not order her prize home: order={prize.order}");
        m.HostSeat.Click(5, "release:" + prize.id);
        m.Sync();
        Require(prize.order == 0 && prize.leader == f.Home.id, "release in port broke the alliance");
        f.Birch.Click(5, "break");
        m.Sync();
        Require(prize.deserter && prize.Power() < 0.81f && prize.leader == 0, "desertion in port was refused or free");
        // Nothing combat-shaped may become legal in port: the widened guard is fleet-only.
        m.HostSeat.Lock(prize.id);
        m.Denied(m.HostGame, "board", prize.id);
        m.Denied(m.HostGame, "yield");
        m.Denied(m.HostGame, "accept", prize.id);
        m.Denied(m.HostGame, "execute", prize.id);
        m.Denied(m.HostGame, "mutiny");
        m.HostSeat.Press("dock");
        m.Sync();
        Require(!f.Home.docked, "flagship did not cast off");
        Note($"port orders: appointed, commanded, released and deserted #{prize.id} (power {prize.Power():F2})");
    }

    // A guest officer who is not the ship's captain gets no fleet authority.
    static void GuestRules() {
        var f = Open(6);
        var m = f.m;
        var prize = f.Target;
        Capture(m, prize, f.Dune);
        Accept(m, prize);
        Appoint(m, prize, f.Birch);
        f.Cedar.Lock(prize.id);
        Require(!f.Cedar.Panel(5).items.Any(r => r.key.StartsWith("appoint:")), "a passenger was offered the appointment");
        m.Denied(f.Cedar.game, "break");
        m.Denied(f.Cedar.game, "command", prize.id, -1);
        m.Denied(f.Cedar.game, "room", (int)Room.Helm);
        Require(m.State.Captain(prize.id).id == f.Birch.game.Id, "passenger changed the prize captain");
        Require(f.Birch.Panel(5).items.Any(r => r.key == "break"), "prize captain has no breakaway row");
        Note("guest officer refused appointment, breakaway, fleet command and the helm");
    }
}
