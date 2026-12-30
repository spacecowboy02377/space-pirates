using System;
using System.Globalization;
using Solar;

static partial class CircuitBalance {
    static readonly int[] Fleet = { 2, 5, 10, 24 };
    static readonly V Polar = new(1, 0, 0);
    const int Hz = 30;

    static void Need(bool condition, string message) {
        if (!condition) throw new InvalidOperationException(message);
    }
    static void Command(World w, int id, string op, int n=0, float x=0, float y=0, float z=0) =>
        Need(w.Act(id, new Order { op=op, n=n, x=x, y=y, z=z }), $"{w.frame}: {id} denied {op} {n}");
    static void Step(World w, int ticks) {
        for (int i=0; i<ticks; i++) w.Step();
    }
    static void Until(World w, Func<bool> done, int seconds, string name) {
        int deadline = w.frame + seconds*Hz;
        while (!done() && w.frame < deadline) w.Step();
        Need(done(), $"{name} timeout at {w.frame}");
    }

    // Earn a real refit at the shipwright once per hull; replay only in-memory port ledgers.
    static Ledger[] Kits(int hull) {
        var w = new World();
        var s = w.Launch(1, "Refit", hull);
        var captain = w.Player(1);
        w.Populate(false);
        void Visit(int direction) {
            Command(w, 1, "dock");
            Command(w, 1, "room", (int)Room.Market);
            for (int i=0; i<6; i++) {
                Command(w, 1, "move", x:direction, z:1);
                Step(w, 6);
            }
            Command(w, 1, "move");
        }
        Visit(1);
        Command(w, 1, "quest", 1);
        Command(w, 1, "dock");
        var iron = w.nodes[0];
        Command(w, 1, "course", iron.id);
        Until(w, () => s.nav == 0 && s.v.Length() <= 8, 40, "iron setup");
        Command(w, 1, "mine", iron.id);
        Until(w, () => s.cargo > 0, 20, "funding");
        Command(w, 1, "course", -1);
        Until(w, () => V.Distance(s.p, Orbit.Port()) <= 99, 40, "refit setup");
        Visit(-1);
        var kits = new Ledger[4];
        for (int i=0; i<kits.Length; i++) {
            if (i != 0) Command(w, 1, "buy", 2);
            kits[i] = Ledger.Capture(captain, s);
            Need(kits[i].rig == i && s.docked && s.design == hull, "missing Foil weave");
        }
        return kits;
    }

    // Digital rudder. Stop on the nearest simulation tick, not a prescribed final pose.
    static void Face(World w, int id, Ship s, V goal) {
        float angle = MathF.Atan2(V.Dot(goal, s.Right()), V.Dot(goal, s.f));
        int side = Math.Sign(angle);
        for (int i=0; i<5*Hz && Math.Abs(angle) > .017f; i++) {
            if (i%6 == 0) Command(w, id, "move", x:side);
            w.Step();
            angle = MathF.Atan2(V.Dot(goal, s.Right()), V.Dot(goal, s.f));
        }
        Command(w, id, "move");
        Need(V.Dot(s.f, goal) > .9998f, "failed to align helm");
    }

    static void Main() {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Need(World.Dt == 1f/Hz, "tick rate changed");
        Console.WriteLine($"CircuitBalance .NET {Environment.Version}, {Hz} Hz, command-driven World.Step");
        Hunts();
        Circuits();
    }
}
