using System;
using System.Linq;
using Solar;

static partial class Drill {
    // Contrast two histories with the same shot, clock and mark state. Can the
    // shooter's next normal snapshot still show their own launch signal?
    static (int marks, bool signal) MarkHistory(int taps) {
        var r = new Rig(5);
        var gunner = r.Join();
        r.Seat(gunner, Room.Gun, 1);
        r.Seat(r.Host, Room.Lookout, 0);
        r.Keys.Press("target:"+r.Target(1).id);
        Need(r.Fire(gunner, r.Target(1), 1), "crew control launch");
        int launch = r.W.events.Last().id, missile = r.W.shots.Last().id, frame = r.W.frame;
        for (int i = 0; i < taps; i++) r.Keys.Press("spot");
        Need(r.Target(1).spot == 14 && r.S.ammo == 69 && r.S.flares == 6, "marks changed ammo, flares or duration");
        r.Step(3);
        Need(gunner.State.frame == r.W.frame && gunner.State.shots.Any(b => b.id == missile), "live missile not in crew view");
        int marks = gunner.State.events.Count(e => e.frame == frame && e.id > launch && e.kind == "click");
        return (marks, gunner.State.events.Any(e => e.id == launch));
    }

    static object Marks() {
        var one = MarkHistory(1);
        var before = MarkHistory(23);
        var edge = MarkHistory(24);
        var fast = MarkHistory(32);
        Need(one.marks == 1 && one.signal, "missing single-press control signal");
        if (!fast.signal) Findings["repeatedMark"] = "Repeated marks in one tick displaced the crew's launch signal before the next snapshot; the missile itself remained live.";
        return new { singleShowsLaunch = one.signal, after23 = before.signal, after24 = edge.signal, taps = 32, rapidMarks = fast.marks, rapidShowsLaunch = fast.signal };
    }

    static object Lookouts() {
        int cells = 0, wrongArmed = 0, misleading = 0, releases = 0, outside = 0;
        float minInside = 110, maxOutside = 110;
        foreach (int design in Hulls) {
            var r = new Rig(design, 4);
            var ui = r.Keys;
            ui.Press("tab:3");
            ui.Press("area:"+(int)Area.Keel);
            Need(!r.Host.Input(new Order { op = "flare" }) && !r.Host.Input(new Order { op = "spot", n = r.Target(0).id }), "lookout powers at helm");
            for (int slot = 0; slot < 4; slot++) {
                ui.Press("look");
                var target = r.Target(slot);
                ui.Press("target:"+target.id);
                Need(r.Captain.room == Room.Lookout && r.Captain.slot == slot &&
                    V.Distance(ui.View().mount, Mount(r.Captain, design, false)) <= .001f, "lookout placement");
                for (int kind = 0; kind < 4; kind++) {
                    ui.Press("kind:"+kind);
                    var view = ui.View();
                    Need(view.primary == "Point defence" && view.secondaryKey == "spot", "incorrect lookout actions");
                    Need(r.Fire(r.Host, target, kind, () => ui.Press("primary", 0, -1)), "ready lookout refused");
                    var bolt = r.W.shots.Last();
                    if (view.items.Any(x => x.key == "kind:"+kind && x.sub == "ARMED") && bolt.kind != kind) wrongArmed++;
                    if (r.W.events.Last().text.StartsWith("Battery ", StringComparison.Ordinal)) misleading++;
                    Need(!r.Fire(r.Host, target, kind), "same lookout double-fired");
                    r.Step(34);
                    cells++;
                }
            }
            ui.Press("use");
            Need(r.Captain.room == Room.Deck && !r.Fire(r.Host, r.Target(0), 2) && !r.Host.Input(new Order { op = "flare" }), "released watch retained power");
            ui.Press("use");
            Need(r.Captain.room == Room.Lookout && r.Captain.slot == 3 && r.S.flares == 6 && r.S.ammo == 54, "walk-up remount changed supply");
            releases++;

            // Sail the next ship through the distance boundary. A second ready
            // operator tests the outside of the gate, not a personal reload.
            var runner = r.Foes[3];
            var enemy = r.W.Find(runner.Vessel.id);
            var second = r.Join();
            r.Seat(second, Room.Lookout, 1);
            float Range() => V.Distance(enemy.p, r.S.p);
            for (int i = 0; i < 120 && Range() < 109; i++) {
                if (i%3 == 0) runner.Input(new Order { op = "move", z = 1 });
                r.Step();
            }
            Need(Range() >= 109 && Range() < 110 && r.Fire(r.Host, enemy, 2), "inside 110 m gate");
            minInside = Math.Min(minInside, Range());
            for (int i = 0; i < 10 && Range() < 110; i++) r.Step();
            Need(Range() >= 110 && Range() < 111 && r.HandOf(second).delay == 0 && !r.Fire(second, enemy, 2), "outside 110 m gate");
            maxOutside = Math.Max(maxOutside, Range());
            int ammo = r.S.ammo;
            second.Input(new Order { op = "spot", n = enemy.id });
            Need(enemy.spot == 14 && r.S.ammo == ammo && r.S.flares == 6, "spot outside fire range charged supply");
            outside++;
        }
        if (wrongArmed > 0) Findings["watchRound"] = "Gunnery marks the selected battery ammunition ARMED at a lookout, but point defence always fires a repeater.";
        if (misleading > 0) Findings["watchEvent"] = "Lookout launches produce Battery N signals rather than identifying their lookout post.";
        return new { cells, wrongArmed, batteryLabels = misleading, releases, outside, minInside, maxOutside };
    }
}
