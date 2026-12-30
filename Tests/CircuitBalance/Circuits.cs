using System;
using System.IO;
using Solar;
using static Solar.Orbit;
using static Solar.V;

static partial class CircuitBalance {
    enum Condition { Clean, Auto, Held, Capped }
    // RigTrial/Sailing.cs: the same three head/cross/tail triplets. Cross seeds
    // for +X put a strong breeze along the launch axis (+Z or -Z) instead.
    static readonly int[,] Weather = { {3570,4590,5670}, {10380,9360,8310}, {12990,14010,15120} };

    static void Circuits() {
        using var csv = new StreamWriter("laps.csv");
        csv.WriteLine("hull,weave,tear,route,altitude_m,triplet,start_frame,wind6,wind_lap,repair_s,ticks,seconds,band,return_m,max_drift_m,path_m,cruise_eta_s,sixth_eta_s");
        foreach (int hull in Fleet) {
            var kits = Kits(hull);
            Lap(csv, kits[0], Condition.Clean, "spawn", Radius, 0, 0);
            foreach (var kit in kits)
            foreach (var tear in Enum.GetValues<Condition>())
            for (int i=0; i<Weather.GetLength(0); i++) {
                foreach (int sign in new[] { 1, -1 }) {
                    string tack = sign > 0 ? "prograde" : "retrograde";
                    string polar = sign > 0 ? "polar-tail" : "polar-head";
                    foreach (float r in new[] { Floor, Radius, Ceiling }) {
                        Lap(csv, kit, tear, tack, r, i+1, Weather[i,1]);
                        Lap(csv, kit, tear, polar, r, i+1, Weather[i,1+sign]);
                    }
                    Lap(csv, kit, tear, "chart-"+tack, Radius, i+1, Weather[i,1]);
                }
            }
            Console.WriteLine($"{hull:00} {Name(hull)}: helm and chart circuits complete");
        }
    }

    static void Lap(StreamWriter csv, Ledger kit, Condition tear, string route, float radius, int triplet, int start) {
        var w = new World { frame = start == 0 ? 0 : start-30*Hz };
        var s = w.Launch(1, "Circuit", kit.design);
        Ledger.Load(kit, w.Player(1), s);
        w.Populate(false);
        if (radius != Radius) {
            for (int i=0; i<22*Hz; i+=6) {
                Command(w, 1, "move", y:Math.Sign(radius-Radius));
                Step(w, 6);
            }
            Command(w, 1, "move");
        }
        if (route.StartsWith("polar")) Face(w, 1, s, Polar);
        bool reverse = route.EndsWith("retrograde");
        bool chart = route.StartsWith("chart-");
        if (reverse) Face(w, 1, s, s.f * -1);
        Step(w, start-w.frame);
        Need(w.frame == start && World.Helm(w.Player(1), s) && s.v.Length() < .01f && s.throttle == 0 &&
             Math.Abs(s.p.Length()-radius)<.1f && s.rig == kit.rig, "bad launch state");
        bool held = tear == Condition.Held || tear == Condition.Capped;
        if (held) Command(w, 1, "assist");
        if (tear != Condition.Clean) {
            // RigTrial's measured F24 dose. Use the actual design's fore sight point for the watch socket.
            var d = World.Aim(s, (int)Area.ForeSail)-s.p;
            var at = new V(Dot(d, s.Right()), Dot(d, s.Up()), Dot(d, s.f));
            for (int hit=0; hit<(tear == Condition.Capped ? 2 : 1); hit++)
                Need(w.Hit(s, Area.ForeSail, 24, contact:at)?.zone == Area.ForeSail, "tear refused");
        }
        V origin = s.p, axis = Cross(s.Up(), s.f).Unit();
        double angle=0, wind=0, first=0, sixth=0, drift=0, path=0;
        int ticks=0, repair=0, leg=0;
        // The 28–0 belt segment straddles the launch meridian near launch altitude.
        var markers = reverse ? new[] { 28, 24, 16, 8, 0, 28 } : new[] { 0, 8, 16, 24, 28, 0 };
        while (angle < Math.Tau && ticks < 660*Hz) {
            if (chart) {
                // Replot ahead of each stop, like selecting the next chart mark on approach.
                if (ticks%6 == 0 && leg < markers.Length &&
                    (leg == 0 || Distance(s.p, w.nodes[markers[leg-1]].p) <= 85))
                    Command(w, 1, "course", w.nodes[markers[leg++]].id);
                Need(s.nav != 0, "pilot stopped before a full winding");
            } else {
                // Mirror Trials/Program.cs: W for the opening burst, then hands off.
                if (ticks < 39 && ticks%6 == 0) Command(w, 1, "move", z:1);
                if (ticks == 42) Command(w, 1, "move");
            }
            var p = s.p;
            var f = s.f;
            w.Step();
            ticks++;
            if (tear == Condition.Auto && repair == 0 && w.holes.Count == 0) repair=ticks;
            double dot = Dot(Wind(p, w.Time()), chart ? s.f.Plane(p.Unit()).Unit() : f);
            wind += dot;
            if (ticks <= 6*Hz) first += dot;
            double step = Distance(s.p, p);
            path += step;
            if (ticks > 5*Hz && ticks <= 6*Hz) sixth += step;
            var before = p.Unit(); var after = s.Up();
            angle += chart ? Math.Atan2((reverse ? -1 : 1)*Cross(before, after).x, before.y*after.y+before.z*after.z)
                           : Math.Atan2(Dot(axis, Cross(before, after)), Dot(before, after));
            drift = Math.Max(drift, Math.Abs(s.p.Length()-radius));
        }
        first /= 6*Hz;
        double gap = Distance(origin,s.p), seconds = (double)ticks/Hz;
        Need(angle >= Math.Tau && (chart ? leg == markers.Length && gap < 99 :
             drift < 1 && gap < 3 && Math.Abs(path-Math.Tau*radius)<3 && s.throttle == 1 && s.nav == 0),
             $"bad signed lap {kit.design} {route} {start} {angle} {gap} {drift}");
        Need(held ? w.holes.Count == (tear == Condition.Held ? 1 : 2) && s.hold : w.holes.Count == 0 && !s.hold, "watch state");
        Need(tear != Condition.Auto || repair > 0, "missing patch");
        bool head = reverse || route == "polar-head";
        Need((head ? -first : first) > .5, $"wrong weather {route} {start}: {first}");
        var band = seconds < 120 ? "short" : seconds > 300 ? "long" : "in";
        double cruise = Math.Tau*radius/(s.Cruise()*(1+.06*kit.rig));
        csv.WriteLine($"{kit.design:00},{kit.rig},{tear},{route},{radius-Earth},{triplet},{start},{first:F5},{wind/ticks:F5},{(double)repair/Hz:F3},{ticks},{seconds:F4},{band},{gap:F3},{drift:F3},{path:F2},{cruise:F3},{Math.Tau*radius/sixth:F3}");
    }
}
