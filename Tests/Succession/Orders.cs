using System;
using System.Linq;
using Solar;

static partial class Succession {
    // Put a second disabled enemy on the outward side of the escort. No pose edits or synthetic hits.
    static string Obedience(bool captainBoards) {
        var f = new Fleet(true);
        var m = f.M;
        var b = f.LeftCaptain;
        var escort = f.Left;
        var mates = f.Appoint(escort, b);
        var victim = m.Join(0);
        var target = m.W.Find(victim.Self.ship);
        m.Join(target.id);
        m.Join(target.id);
        m.WaitFor(() => target.protection == 0, 190, "spawn protection");
        m.Do(b, "special", target.id, (int)Area.Drive);
        m.WaitFor(() => m.W.shots.Count == 0, 24, "drive impact");
        Check(target.mode == Mode.Drifting && m.W.CanBoard(escort, target), "second enemy not boardable: " + string.Join(",", m.W.holes.Select(h => h.zone)));
        var destination = m.W.nodes[4];
        m.Do(m.Host, "command", escort.id, destination.id);
        m.Sync();
        m.No(b, "brake");
        m.No(b, "course", -1);
        var actor = captainBoards ? b : mates[0];
        float start = V.Distance(escort.p, destination.p);
        int before = actor.NoticeId;
        actor.Input(new Order { op = "board", n = target.id });
        bool boarded = m.H(actor).aboard == target.id;
        Check(boarded || captainBoards && actor.NoticeId != before, "missing boarding outcome");
        if (boarded) m.RoomAt(actor, Room.Cabin);
        m.Tick(35 * 30);
        m.Sync();
        float delta = start - V.Distance(escort.p, destination.p);
        string result = $"captainBoards={captainBoards} boarded={boarded} frame={m.W.frame} order={escort.order} nav={escort.nav} progress={delta:F1}m tank={actor.Self.tank:F1} power={escort.Power():F2}";
        if (boarded) {
            Check(actor.Self.hp > 0 && actor.Self.aboard == target.id && actor.Self.room == Room.Cabin, "boarding ended during observation");
            m.Do(actor, "return");
            m.Sync();
            result += $" navAfterReturn={escort.nav}";
        }
        Check(escort.leader == m.Home.id && !escort.deserter, "standing order lost allegiance: " + result);
        if (captainBoards) {
            // No other hand can hold a course, so the escort is dead in the water until she returns.
            Check(escort.order != 0, "flagship order erased while the captain boarded: " + result);
            Check(MathF.Abs(delta) < 50, "escort unexpectedly sailed without a captain: " + result);
        } else Check(delta > 50, "standing order stalled with the captain aboard: " + result);
        return result;
    }

    static string Armoury(bool inspectHud) {
        var m = new Match(4);
        var a = m.Host;
        var officer = m.Join(m.Home.id);
        m.Join(m.Home.id);
        var hand = m.Join(m.Home.id);
        m.Do(a, "dock");
        foreach (var customer in new[] { a, officer, hand }) {
            m.RoomAt(customer, Room.Market);
            m.Move(customer, 0, 1);
        }
        m.Tick(12);
        Check(new[] { a, officer, hand }.All(c => World.Vendor(m.H(c)) == 1), "not at armourer");
        m.No(hand, "buy", 6);
        m.Do(a, "buy", 6);
        m.Do(officer, "buy", 6);
        m.Do(a, "dock");
        m.RoomAt(a, Room.Cabin);
        m.Do(officer, "mutiny");
        m.Sync();
        Check(hand.Self.credits == 250 && hand.Self.gun == 0 && a.Self.gun == 1 && officer.Self.gun == 1, "weapon purchase by rank");
        if (inspectHud) {
            m.RoomAt(hand, Room.Lookout, 3);
            m.RoomAt(officer, Room.Deck);
            m.Sync();
            var ui = new Instruments(hand);
            ui.Press("tab:5");
            var view = ui.View();
            m.No(hand, "strike", officer.Id, k: 1);
            string result = $"rank={view.rankName} room={view.roomName} enemy=mutineer secondary={view.secondaryKey} offersSidearm={view.items.Any(i => i.key == "sidearm")} legal=False HP={m.H(officer).hp}";
            Check(view.secondaryKey != "sidearm" && !view.items.Any(i => i.key == "sidearm"), result);
            return result;
        }
        m.Do(officer, "strike", a.Id, k: 1);
        Near(a.Self.hp, 240 - 32 * 1.14f, "upgraded officer shot");
        m.Do(a, "strike", officer.Id, k: 1);
        Near(m.H(officer).hp, 160 - 49.6f * 1.14f, "upgraded captain shot");
        for (int i = 0; i < 6; i++) {
            m.Tick(21);
            m.Do(officer, "strike", a.Id, k: 1);
        }
        Check(a.Self.hp == 0 && m.H(officer).rank == 2, "armed coup did not resolve");
        m.WaitFor(() => a.Self.hp > 0, 335, "armed ex-captain respawn");
        m.Do(a, "mutiny");
        m.RoomAt(a, Room.Lookout, 3);
        m.Sync();
        Check(a.Self.rank == 0 && a.Self.gun == 1, "check demoted owner of upgraded weapon");
        m.No(a, "strike", officer.Id, k: 1);
        m.Do(a, "strike", officer.Id); // position and cooldown are valid for combat
        m.RoomAt(a, Room.Deck);
        m.Tick(26);
        m.No(a, "strike", officer.Id, k: 1);
        m.Do(officer, "strike", a.Id, k: 1);
        Near(a.Self.hp, 120 - 49.6f * 1.14f, "new captain sidearm with retained upgrade");
        return $"demotedGunTier={a.Self.gun} legal=False deckhandCredits={hand.Self.credits} promotedDamage={120 - a.Self.hp:F3} frame={m.W.frame}";
    }
}
