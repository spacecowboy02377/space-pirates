using System.Linq;
using Solar;

static partial class Succession {
    // An interrupted connection must not outrank a living loyalist during a mutiny.
    static string Rejoin(bool interrupt) {
        var m = new Match(3);
        var captain = m.Join(0, 4);
        int hull = captain.Self.ship;
        var rebel = m.Join(hull);
        var other = m.Join(hull);
        var loyal = m.Join(hull);
        m.Do(rebel, "mutiny");
        m.Do(other, "mutiny");
        m.Sync();
        Check(rebel.Self.rebel && other.Self.rebel && loyal.Self.rank == 0, "need both hostile officers and a loyal deckhand");
        if (interrupt) rebel = m.Resume(rebel);
        m.Sync();
        bool stillHostile = rebel.Self.rebel;
        m.Drop(captain);
        m.Sync();
        var winner = loyal.State.Captain(hull);
        string result = $"resumed={interrupt} officerRebel={stillHostile} captain=#{winner.id} loyal=#{loyal.Id} officer=#{rebel.Id} officerKills={rebel.Self.kills} frame={m.W.frame}";
        Check(winner.id == loyal.Id && winner.room == Room.Helm && stillHostile, result);
        m.Do(loyal, "course", -1);
        m.No(rebel, "brake");
        return result;
    }

    // Hold the selected target constant. A different enemy happens to be within reach.
    static string AimAcrossHatch() {
        var m = new Match(3);
        var rebel = m.Join(m.Home.id);
        var loyal = m.Join(m.Home.id);
        m.Do(rebel, "mutiny");
        m.Sync();
        var ui = new Instruments(rebel);
        ui.Press("tab:5");
        ui.Press("pick:" + m.Host.Id);
        var shown = ui.View();
        Check(shown.foe == m.Host.Id && shown.pick == m.Host.Id && shown.items.Any(i => i.key == "sidearm"), "skipper not selected");
        ui.Press("sidearm");
        m.Sync();
        string result = $"HUD={shown.duel} selected=#{shown.foe} captainHP={m.Host.Self.hp} loyalHP={loyal.Self.hp} cooldown={rebel.Self.delay:F2} frame={m.W.frame}";
        Check(m.Host.Self.hp == 240 && loyal.Self.hp == 160 && rebel.Self.delay == 0, result);
        return result;
    }
}
