using System;
using System.Linq;
using Solar;

static partial class Checks {
    static readonly Action[] Cases = {
        Retarget, OppositeOre, OppositePort, Crew, Contested, Protected, RouteRisk,
        Repair, RaidOre, RaidPrize, DeadRock, Reopen, Suit, AirBudget, GraceWindow, Gold
    };

    static void Retarget() {
        var v = new Voyage(); var b = v.Host; v.Sign();
        var a = v.First; var other = v.Second;
        b.Press("tab:1"); b.Select(other.id); b.See("farther live iron selected");
        b.Press("course"); var underway = b.See("Enter set course");
        Check(v.S.nav == other.id && !underway.Offers("Iron #" + a.id + " "),
            "ETA and hazard line must not silently describe a different rock from the active course");
        b.Press("brake"); v.Sail(a); v.Tick(30);
        var ready = b.See("at first rock");
        Check(ready.Mentor.StartsWith("M ") && ready.Pilot.Contains("Mine now"), "aligned stopped cut");
        b.Select(other.id);
        var changed = b.See("only the lock changed");
        b.Press("tab:7"); Need(b.Ui.View().items.Any(x => x.key == "mentor"), "solo mentor toggle");
        b.Press("mentor", "tab:1"); var off = b.See("First Watch switched off");
        Check(!off.ShowsLesson, "solo guide toggle actually suppresses mentor");
        b.Press("mentor");
        int notice = b.Game.NoticeId; b.Ui.Press("mine");
        bool rejected = b.Game.NoticeId > notice && v.H.mine == 0;
        Console.WriteLine("  M: " + (rejected ? b.Game.Notice : "accepted"));
        Check(!rejected || !(changed.Offers("Mine now") || off.Offers("Mine now")), "Mine now must correspond to an executable M on the current lock");
        b.Press("course"); b.Select(a.id);
        var leaving = b.See("reselect first while sailing to second");
        b.Press("mine"); Need(v.H.mine == a.id, "cut while outbound"); v.Tick(90);
        b.See("3s after following Mine now");
        Check(!leaving.Offers("Mine now") || v.H.mine == a.id || v.H.progress > 0,
            "an active departing pilot must not silently abort the suggested cut");
    }

    // Controlled geometry: preserve the stock belt, place the ship within the opposite stop cone.
    static void Opposite(Voyage v, V destination) {
        var axis = destination.Unit() * -1;
        var tangent = new V(0, 0, 1).Plane(axis).Unit();
        v.S.p = (axis * destination.Length() + tangent * 10).Unit() * destination.Length();
        v.S.f = tangent.Plane(v.S.Up()).Unit(); v.S.v = default; v.S.pitch = v.S.throttle = 0;
    }
    static void OppositeOre() {
        var v = new Voyage(3); v.Sign(); var b = v.Host; var n = v.First;
        Opposite(v, n.p); b.Press("tab:1"); b.Select(n.id); var advice = b.See("iron opposite, 10m off axis");
        b.Press("course"); var sailing = b.See("opposite iron plotted");
        v.Until(() => v.S.nav == 0 && v.S.v.Length() <= 8, 5400);
        var arrived = b.See("automatic arrival");
        Check(advice.Mentor.StartsWith("Enter") && arrived.Mentor.StartsWith("M ") && arrived.Ore(n),
            "arc pilot really can reach the opposite iron");
        Check(sailing.Ore(n), "navigator follows the reachable opposite ore course instead of switching targets");
    }
    static void OppositePort() {
        var v = new Voyage(12); v.Sign(); var b = v.Host;
        v.Sail(v.First); v.Extract(v.First); Opposite(v, Orbit.Port());
        b.Press("tab:1"); var home = b.See("iron aboard, opposite port"); b.Press("home"); var start = b.See("P accepted");
        v.Until(() => v.S.nav == 0, 5400); b.See("no manual input"); b.Press("dock");
        Check(v.S.docked && v.H.contract == 0 && b.See("paid").Mentor.Contains("paid"), "automatic arc return and payment");
        Check(!home.Offers("manually") && !start.Offers("manually"),
            "navigator does not demand manual steering when automatic return succeeds");
    }
    static void Crew() {
        var v = new Voyage(3, shared: true); var b = v.Host;
        var mates = Enumerable.Range(1, 11).Select(_ => v.Join()).ToArray();
        v.Tick(3);
        Check(v.W.Count(v.S.id) == 12 && v.W.people.Count(p => !p.bot) == 12 && b.See("full crew").Mentor == "" &&
              mates.All(m => m.W.frame == v.W.frame && m.See().Mentor == ""), "12 real in-process seats, host and each decoded peer silent");
        var officer = mates[0]; string resume = officer.Game.Resume; int id = officer.H.id;
        v.Sign(1, officer); v.Sail(v.First); v.Tick(3);
        officer.Select(v.First.id); officer.Press("mine"); v.Tick(30);
        Check(b.See("officer cutting").Pilot.Contains("cutting") && officer.See().Pilot.Contains("cutting"), "crew and host see one cut");
        var sizes = new System.Collections.Generic.List<int>();
        foreach (var guest in mates.Skip(1)) {
            int count = v.W.people.Count(p => !p.bot);
            sizes.Add(count);
            Need(count == b.Game.Connections + 1 && b.See().Mentor == "" && officer.See().Mentor == "" &&
                 officer.See().Pilot.Contains("cutting"), "joined cut at " + count);
            v.Leave(guest); v.Tick(3);
        }
        Check(sizes.SequenceEqual(Enumerable.Range(3, 10).Reverse()), "live human seats during extraction: " + string.Join(",", sizes));
        v.Leave(officer); var immediately = b.See("miner just left");
        Check(!immediately.Pilot.Contains("cutting") || v.W.people.Any(p => p.mine == v.First.id && p.hp > 0),
            "no stale cutting progress after the only miner leaves before the next tick");
        v.Tick(); var freed = b.See("claim released");
        Check(v.First.owner == 0 && v.H.progress == 0 && !freed.ShowsLesson && freed.Pilot.Contains("Mine now"), "cut released, shared host still suppresses solo coaching");
        officer = v.Join(resume: resume); v.Tick(3);
        Check(officer.H.id == id && officer.H.contract == 1 && b.See("miner resumed").Mentor == "", "real resume seat, no shared tutorial");
        officer.Select(v.First.id); officer.Press("mine"); v.Until(() => v.H.progress > 0);
        Need(v.S.cargo == v.First.worth && v.First.cool > 0, "crew completed cut");
        v.Leave(officer); v.Tick();
        var returning = b.See("last guest left with iron secured");
        Check(!returning.ShowsLesson && returning.Offers("Anchorage /"), "shared return leg, not another ore leg");
        b.Press("home"); v.Until(() => v.S.nav == 0); b.Press("dock");
        var receipt = b.See("host alone, delivery"); b.Press("dock");
        Check(!receipt.ShowsLesson && v.H.contract == 0 && b.See().Mentor == "", "paid once, no tutorial loop");
    }
}
