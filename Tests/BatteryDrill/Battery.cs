using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Drill {
    static object Battery() {
        int cells = 0, wrongSide = 0, swaps = 0;
        var observed = new int[4];
        foreach (int design in Hulls) {
            var r = new Rig(design);
            var ui = r.Keys;
            ui.Press("area:"+(int)Area.Keel);
            // Missiles last: six enemy screens protect each target, leaving two
            // unshielded hits per beam. No hull or supply is reset between cells.
            foreach (int kind in new[] { 0, 2, 3, 1 }) {
                ui.Press("kind:"+kind);
                for (int slot = 0; slot < 8; slot++) {
                    string key = $"{design:00}/gun {slot}/round {kind}";
                    var target = r.Target(slot);
                    var other = r.Target(slot^1);
                    ui.Press("target:"+target.id);
                    ui.Press("gun:"+slot);
                    var view = ui.View();
                    Need(r.Captain.room == Room.Gun && r.Captain.slot == slot && view.kind == kind &&
                        view.primary == Instruments.Weapons[kind] && view.locked == target.id, key+" failed to arm");
                    Need(!r.Fire(r.Host, other, kind) && !r.Fire(r.Host, target, 4), key+" cross-deck shot or off-helm lance");
                    wrongSide++;
                    if (kind == 1 && target.flares > 0) r.ScreenTarget(slot);
                    int ammo = r.S.ammo;
                    Need(r.Fire(r.Host, target, kind, () => ui.Press("primary", 0, -1)), key+" refused primary");
                    float loaded = r.Captain.delay;
                    ui.Press("gun:"+(slot^1));
                    Need(r.Captain.slot == (slot^1) && !r.Fire(r.Host, other, (kind+1)%4), key+" round/side swap bypassed delay");
                    ui.Press("look:"+(slot%4));
                    Need(r.Captain.room == Room.Lookout && !r.Fire(r.Host, target, 2), key+" gun to lookout bypassed delay");
                    ui.Press("gun:"+slot);
                    Need(r.Captain.delay == loaded && r.Captain.slot == slot && r.S.ammo == ammo-1, key+" swap changed reload or ammo");
                    swaps++;
                    int elapsed = 0;
                    do {
                        r.Step();
                        elapsed++;
                        Need(elapsed <= Reload[kind]+1, key+" late reload or lost target");
                        if (kind == 1 && elapsed == Reload[kind] && target.flares > 0) r.ScreenTarget(slot);
                    } while (!r.Fire(r.Host, target, kind));
                    Need(elapsed >= Reload[kind] && r.S.ammo == ammo-2, key+" early charge or ammo leak");
                    Need(observed[kind] == 0 || observed[kind] == elapsed, key+" reload differs by hull or slot");
                    observed[kind] = elapsed;
                    r.Step(Reload[kind]+1);
                    Need(r.Captain.delay == 0 && r.S.ammo == ammo-2 && !target.Lost(), key+" unwanted extra fire or range closed");
                    cells++;
                }
            }
            Need(r.S.ammo == 6 && r.S.flares == 6 && r.S.special == 0, "stock after 64 battery rounds");
        }
        Need(cells == 128, "incomplete four-hull, eight-slot, four-round matrix");
        if (!observed.SequenceEqual(Reload.Take(4))) Findings["roundClock"] = "Some weapon clocks retain a fractional tick after nominal reload. No slot advantage within a round type.";
        return new { cells, wrongSide, swaps, nominalTicks = Reload.Take(4), firstAcceptedTicks = observed };
    }

    // Keyboard fire is edge-triggered. One press with held movement is NOT an
    // auto-fire mode. Compare deliberate one-per-tick and very fast valid orders.
    static int[] Burst(int weapon, int repeat, bool crew, ref int commands) {
        var r = new Rig(24);
        var shooter = crew ? r.Join() : r.Host;
        bool lance = weapon == 4, watch = weapon == 5;
        int round = watch ? 2 : weapon;
        var target = r.Target(1);
        if (!lance) r.Seat(shooter, watch ? Room.Lookout : Room.Gun, 1);
        int duration = 2*(Reload[round]+1);
        var accepted = new List<int>();
        for (int frame = 0; frame <= duration; frame++) {
            if (frame != 0) r.Step();
            if (weapon == 1 && frame%Reload[1] == 0) r.ScreenTarget(1);
            if (!lance && !crew && frame%3 == 0) shooter.Input(new Order { op = "move", x = 1, z = 1 });
            for (int tap = 0; tap < (repeat == 0 ? (frame == 0 ? 1 : 0) : repeat); tap++) {
                commands++;
                if (r.Fire(shooter, target, round)) accepted.Add(frame);
            }
        }
        Need(accepted.Count == (repeat == 0 ? 1 : 3) && accepted[0] == 0 &&
            r.S.ammo == 70-(lance ? 0 : accepted.Count), $"unexpected burst count or ammo {weapon}/{repeat}: {string.Join(',',accepted)}");
        Need(r.S.throttle == 0 && r.S.v.Length() < .001f, "seated held move displaced ship");
        return accepted.ToArray();
    }

    static object Cadence() {
        int commands = 0, runs = 0;
        var first = new int[6];
        for (int weapon = 0; weapon < first.Length; weapon++) {
            Burst(weapon, 0, false, ref commands);
            var paced = Burst(weapon, 1, false, ref commands);
            var rapid = Burst(weapon, 32, false, ref commands);
            runs += 3;
            Need(paced.SequenceEqual(rapid), "rapid commands advanced weapon "+weapon);
            if (weapon != 4) {
                var peer = Burst(weapon, 3, true, ref commands);
                runs++;
                Need(paced.SequenceEqual(peer), "different remote game cadence for weapon "+weapon);
            }
            int expected = Reload[weapon == 5 ? 2 : weapon];
            first[weapon] = paced[1];
            Need(paced[1] >= expected && paced[1] <= expected+1 && paced[2] == 2*paced[1], "irregular cadence for "+weapon);
        }
        if (first[4] != Reload[4]) Findings["lanceClock"] = "Storm lance remains unavailable for one tick past nominal reload.";
        return new { runs, commands, singlePressShots = 1, hostTapsPerTick = new[] { 1, 32 }, crewTapsPerTick = 3, firstRepeatTicks = first };
    }

    static object Axes() {
        const int frames = 90;
        int actions = 0;
        foreach (int design in Hulls) {
            var held = new Rig(design, 0);
            var fast = new Rig(design, 0);
            var move = new Order { op = "move", x = 1, y = 1, z = 1 };
            for (int t = 0; t < frames; t++) {
                if (t%3 == 0) { held.Host.Input(move); actions++; }
                for (int i = 0; i < 32; i++) { fast.Host.Input(move); actions++; }
                held.Step(); fast.Step();
                Need(V.Distance(held.S.p, fast.S.p) == 0 && V.Distance(held.S.f, fast.S.f) == 0 &&
                    V.Distance(held.S.v, fast.S.v) == 0 && held.S.throttle == fast.S.throttle, "extra helm authority per input");
            }
            Need(fast.S.throttle == 1 && fast.S.v.Length() > 1, "helm test never sailed");
            fast.Host.Input(new Order { op = "brake" });
            fast.Seat(fast.Host, Room.Gun);
            fast.Host.Input(move);
            fast.Seat(fast.Host, Room.Helm);
            var heading = fast.S.f;
            fast.Step(15);
            Need(fast.S.throttle == 0 && V.Dot(heading, fast.S.f) > .99f, "gun axes leaked back to helm");
            fast.Seat(fast.Host, Room.Cabin);
            fast.Host.Input(new Order { op = "move", z = 1 });
            fast.Step(12);
            float stop = fast.Captain.z;
            fast.Step(12);
            Need(Math.Abs(stop-2.4f) <= .001f && stop == fast.Captain.z, "unrenewed held input did not expire after 12 ticks");
        }
        return new { framesPerHull = frames, actions, renewalTicks = 3, expiryTicks = 12 };
    }
}
