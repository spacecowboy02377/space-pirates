using System;
using System.Globalization;
using Solar;

static partial class Bench {
    static readonly int[] Fleet = { 2, 5, 10, 24 };
    static readonly string[] Weapons = { "Cannon", "Missile", "Bullet", "Laser" };
    static readonly V Bow = new V(1, 0, 0);
    static readonly V Port = new V(0, 0, 1);
    static void Check(bool ok, string message) {
        if (!ok) throw new InvalidOperationException(message);
    }
    static Ship Launch(World w, int id, int design) {
        var s = w.Launch(id, "Crew", design);
        s.p = Orbit.Point(0);
        s.f = Bow;
        return s;
    }
    static void Seat(World w, int id, Room room, int slot = 0) =>
        Check(w.Act(id, new Order { op="room", n=(int)room, m=slot }), $"{id}: denied {room} {slot}");
    static V Muzzle(Ship s, int slot) {
        var m = World.Muzzle(s.design, slot);
        return s.At(m.x, m.y, m.z);
    }
    static bool Fire(World w, Ship t, int kind, float x = 0, float y = 0, Area area = Area.Hull) =>
        w.Act(1, new Order { op="fire", n=t.id, k=kind, m=(int)area, x=x, y=y });
    static void Resolve(World w) {
        for (int i=0; i<180 && w.shots.Count>0; i++) w.Step();
        Check(w.shots.Count==0, "Shot did not resolve within 6 s");
    }
    static int Main(string[] args) {
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        bool onlyArc=Array.IndexOf(args,"--arc-only")>=0;
        bool save=Array.IndexOf(args,"--write")>=0;
        bool survey=Array.IndexOf(args,"--survey")>=0;
        if (Array.Exists(args,a=>a!="--arc-only" && a!="--write" && a!="--survey") || (onlyArc && (save || survey))) {
            Console.Error.WriteLine("Usage: RigTrial [--write] [--survey] | --arc-only");
            return 2;
        }
        Line("# Rig Trial · measured shared C# rules");
        Line();
        Line("CPU only, 30 Hz World.Step. No Unity, renderer or network. [Protocol and interpretation](../../Tests/RigTrial/README.md).");
        Line();
        if (!onlyArc) {
            Sailing();
            Curves();
            Proximity();
        }
        Gates();
        int violations=TrimProbe();
        if (save) Save();
        return violations>0 && !survey ? 1 : 0;
    }
}
