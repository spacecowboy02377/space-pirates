using Solar;

static partial class Crew {
    static float Bearing(Ship s, Ship target) {
        var d = target.p-s.p;
        return MathF.Atan2(V.Dot(d, s.Right()), V.Dot(d, s.f)) * (180/MathF.PI);
    }

    // Measure actual sight and launch gates as one real hull yaws past a fixed contact.
    // This is an eligibility sweep, not 8 trigger attempts per step or an impact prediction.
    static bool Bears(Battle m, int i) {
        var s = m.Home;
        var t = m.East;
        var local = World.Muzzle(s.design, i);
        var origin = s.At(local.x, local.y, local.z);
        var diff = World.Aim(t, (int)Area.Hull)-origin;
        var velocity = World.LaunchVelocity(s, diff, t.v, t.spot > 0, 0, Orbit.Wind(origin, m.W.Time()), true);
        return World.Sight(origin, t.p) && World.Sight(s.p, t.p) && diff.Length() is >= 1 and <= 510
            && World.InBatteryArc(s, local, diff) && World.InBatteryArc(s, local, velocity);
    }

    static object Traverse(int design) {
        var m = new Battle(design, 1);
        var cap = m.Team[0];
        int start = m.W.frame;
        var angles = Enumerable.Range(0, 8).Select(_ => new List<float>()).ToArray();
        int best = 0;
        float swept = 0, previous = Bearing(m.Home, m.East), step = 0;
        while (swept < 360 && m.W.frame - start < 4000) {
            if (m.W.frame%6 == 0) cap.Peer.Input(new Order {op="move", x=.08f});
            m.Tick(1);
            float bearing = Bearing(m.Home, m.East);
            float change = previous - bearing;
            if (change < 0) change += 360;
            step = Math.Max(step, change);
            swept += change;
            previous = bearing;
            int canFire = 0;
            for (int i = 0; i < 8; i++) {
                if (!Bears(m, i)) continue;
                Need(Math.Sign(bearing) == (i%2 == 0 ? -1 : 1), "cross-hull firing solution");
                angles[i].Add(Math.Abs(bearing));
                ++canFire;
            }
            best = Math.Max(best, canFire);
        }
        Need(step < .16f && swept >= 360 && best == 4 && angles.All(a => a.Count > 0), "incomplete turn or wrong beam limit");
        var slots = angles.Select((a, i) => new { slot=i, nearestBowDeg=a.Min(), furthestFromBowDeg=a.Max() }).ToArray();
        return new { design, metres=V.Distance(m.Home.p, m.East.p), samples=m.W.frame-start, maxStepDeg=step,
                     maxGunsOnSingleTarget=best, slots };
    }

    // Both helms accelerate on parallel tracks. Stop feeding axes after the throttle is set;
    // fire untrimmed on the first published >=120 m frame, then let every round resolve.
    static object Underway(int design, int crew) {
        var m = new Battle(design, crew);
        var guns = m.Team.Skip(1).Take(4).ToArray();
        for (int i = 0; i < guns.Length; i++) guns[i].Station(Room.Gun, i*2+1);
        int elapsed = 0;
        while (V.Distance(m.East.p, m.Home.p) < 120 && elapsed < 240) {
            if (elapsed < 36) m.Host.Input(new Order { op="move", z=1 });
            if (elapsed == 0) m.Team[0].Peer.Input(new Order { op="move", z=1 });
            m.Tick(3);
            elapsed += 3;
        }
        float range = V.Distance(m.East.p, m.Home.p), speed = m.Home.v.Length(), foeSpeed = m.East.v.Length();
        float degrees = Bearing(m.Home, m.East);
        Need(range is >=120 and <126 && speed > 8 && foeSpeed > 35 && m.East.spot == 0,
             "passing contact did not reach firing mark");
        foreach (var p in guns) {
            Need(Bears(m, p.Hand.slot), "moving target does not bear");
            p.Shoot(m.East, 0);
        }
        int flight = 0;
        while (m.W.shots.Count > 0 && flight < 120) { m.Tick(1); ++flight; }
        if (flight%3 != 0) m.Tick(3-flight%3);
        m.CompareHull();
        int hits = m.Receipts.Count(e => e.kind == "impact");
        int misses = m.Receipts.Count(e => e.kind == "miss");
        Need(m.W.shots.Count == 0 && hits+misses == guns.Length && m.East.hull >= 100-24*hits,
             "moving engagement did not account for each shot");
        return new { design, crew, speed, foeSpeed, range, degrees, guns=guns.Length, hits, misses,
                     hullLoss=100-m.East.hull, lastResolutionTick=flight };
    }
}
