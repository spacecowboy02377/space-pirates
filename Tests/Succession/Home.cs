using System;
using System.Linq;
using Solar;

static partial class Succession {
    static void Ranks(Match m, Ship ship, GameSession captain, int size) {
        var crew = m.W.people.Where(p => p.ship == ship.id && !p.exiled).ToArray();
        Check(crew.Length == size && crew.All(p => !p.bot && p.id > 0), "expected a wholly human crew");
        var top = crew.Single(p => p.rank == 2);
        Check(top.id == captain.Id && crew.Count(p => p.rank == 1) <= 2 && top.MaxHealth() == 240, "succession/rank cap");
        foreach (var p in crew) {
            Check(p.rank >= 0 && p.rank <= 2 && p.hp >= 0 && p.hp <= p.MaxHealth(), "rank or health bounds");
            if (p.rank == 1) Near(p.MaxHealth() * 1.5f, top.MaxHealth(), "captain:officer HP");
            if (p.rank == 0) Near(p.MaxHealth() * 2, top.MaxHealth(), "captain:deckhand HP");
        }
    }
    static void BarHelm(Match m, GameSession hand) {
        m.No(hand, "room", (int)Room.Helm);
        m.No(hand, "brake");
        m.No(hand, "course", -1);
    }
    static string HomeFight(int size, bool defend) {
        var design = new[] { 2, 5, 10, 24 }[(size - 3) % 4];
        var m = new Match(size, design);
        var ship = m.Home;
        var cap = m.Host;
        var crew = Enumerable.Range(1, size - 1).Select(_ => m.Join(ship.id)).ToArray();
        var officer = crew[0];
        var loyal = crew[1];
        var hand = size == 3 ? null : crew.Last();
        m.Sync();
        Ranks(m, ship, cap, size);
        Check(crew.All(q => q.Self.hp == (q.Self.rank == 1 ? 160 : 120)) && cap.Self.hp == 240 &&
              crew.Count(q => q.Self.rank == 1) == 2, "fresh crew HP/commission");
        int route = m.W.nodes[0].id;
        m.Do(cap, "course", route);
        m.No(officer, "strike", loyal.Id, k: 1);
        new Instruments(officer).Press("mutiny");
        m.Sync();
        Check(officer.Self.rebel && !loyal.Self.rebel && ship.nav == route, "declaration or pilot lost");
        m.No(officer, "strike", cap.Id, k: 1);
        m.No(cap, "strike", officer.Id, k: 1);
        m.RoomAt(loyal, Room.Underbelly);
        m.No(loyal, "strike", officer.Id);
        m.No(officer, "strike", loyal.Id);
        m.RoomAt(loyal, Room.Cabin);
        Check(m.H(loyal).hp == 160 && m.H(officer).hp == 160 && cap.Self.hp == 240, "damage crossed a deck");
        foreach (var q in crew) {
            BarHelm(m, q);
            m.Move(q, 1, 1);
        }
        m.Sync();
        Check(ship.nav == route && ship.throttle > 0 && crew.All(q => q.Self.x > 0), "walking or hostile input cancelled pilot");
        foreach (var q in crew) m.RoomAt(q, Room.Cabin);
        m.RoomAt(cap, Room.Cabin);
        if (defend) {
            if (hand != null) {
                m.No(hand, "strike", officer.Id, k: 1);
                m.Do(hand, "strike", officer.Id);
            }
            m.Do(officer, "strike", cap.Id, k: 1);
            m.No(officer, "strike", cap.Id); // changing weapon cannot evade recovery
            m.Do(cap, "strike", officer.Id, k: 1);
            m.Do(loyal, "strike", officer.Id, k: 1);
            Near(m.H(officer).hp, 160 - 49.6f - 32 - (hand == null ? 0 : 43), "combined defence");
            m.Tick(21);
            m.Do(officer, "strike", cap.Id, k: 1);
            m.Do(cap, "strike", officer.Id, k: 1);
            if (m.H(officer).hp > 0) m.Do(loyal, "strike", officer.Id, k: 1);
            m.Sync();
            Check(officer.Self.hp == 0 && !officer.Self.rebel && cap.Self.hp == 176 && ship.nav == route, "counterfire did not put down mutiny");
            m.RoomAt(cap, Room.Helm);
            m.Do(cap, "brake");
            m.WaitFor(() => m.H(officer).hp > 0, 335, "defeated officer respawn");
            m.Sync();
            Ranks(m, ship, cap, size);
            Check(officer.Self.rank == 1 && officer.Self.hp == 160 && !officer.Self.rebel, "defeated officer remained hostile");
            m.No(officer, "strike", loyal.Id, k: 1);
            BarHelm(m, officer);
            return $"hull={design:00} humans={size} captainHP={cap.Self.hp} officerHP={officer.Self.hp} frame={m.W.frame}";
        }

        // An officer draws fire; if available a lower-ranked ally deliberately lands the last blow.
        var victor = hand ?? officer;
        if (hand != null) {
            m.Do(hand, "mutiny");
            m.No(officer, "strike", hand.Id, k: 1);
            m.No(hand, "strike", cap.Id, k: 1);
        }
        int exchanges = hand == null ? 6 : 4;
        float wounded = 0;
        for (int round = 1; round <= exchanges; round++) {
            if (round > 1) m.Tick(26);
            if (round < exchanges) {
                if (hand != null) m.Do(officer, "strike", cap.Id, k: 1);
                if (hand != null || round == 1) m.Do(cap, "strike", officer.Id, k: 1);
                if (hand != null || round <= 2) m.Do(loyal, "strike", victor.Id, k: 1);
            }
            wounded = m.H(victor).hp / m.H(victor).MaxHealth();
            m.Do(victor, "strike", cap.Id);
            if (round < exchanges) Check(cap.Self.hp > 0 && m.W.Captain(ship.id) == cap.Self, "early promotion");
        }
        m.Sync();
        Ranks(m, ship, victor, size);
        Check(victor.Self.room == Room.Helm && victor.Self.kills == 1 && cap.Self.hp == 0 && cap.Self.rank == 0 &&
              m.W.people.All(p => !p.rebel) && loyal.Self.rank == 1 && loyal.Self.hp == 160, "coalition/loyalist outcome");
        Near(victor.Self.hp, wounded * 240, "promotion healed or further injured the victor");
        BarHelm(m, cap);
        m.Do(victor, "brake");
        m.RoomAt(loyal, Room.Deck);
        m.No(loyal, "strike", victor.Id, k: 1);
        m.WaitFor(() => cap.Self.hp > 0, 335, "deposed captain respawn");
        m.Sync();
        Check(cap.Self.hp == 120 && cap.Self.rank == 0 && !cap.Self.rebel, "deposed captain did not recover as deckhand");
        BarHelm(m, cap);
        m.RoomAt(victor, Room.Cabin);
        m.Do(cap, "mutiny");
        m.No(cap, "strike", victor.Id, k: 1);
        float before = m.H(victor).hp;
        m.Do(cap, "strike", victor.Id);
        Near(m.H(victor).hp, before - 43, "countercoup blade");
        m.Do(victor, "strike", cap.Id);
        Near(cap.Self.hp, 120 - 43 * 1.55f, "promoted captain blade");
        m.Tick(26);
        m.Do(victor, "strike", cap.Id);
        m.RoomAt(victor, Room.Helm);
        m.Do(victor, "course", -1);
        m.Sync();
        Ranks(m, ship, victor, size);
        Check(cap.Self.hp == 0 && !cap.Self.rebel && ship.nav == -1 && victor.Self.kills == 2, "countercoup or authority");
        return $"hull={design:00} humans={size} victor=#{victor.Id} promotedHP={before:F1} survivedHP={victor.Self.hp:F1} loyalOfficer=#{loyal.Id} frame={m.W.frame}";
    }
}
