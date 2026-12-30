using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Solar;
using static System.MathF;
using static Solar.Orbit;
[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]
[assembly: System.Runtime.Versioning.SupportedOSPlatform("linux")]

static partial class NavigationChecks
{
    static readonly int[] Hulls = { 2, 5, 10, 24 };
    static readonly int[] Headings = { 0, 45, 90, 135, 180, 225, 270, 315 };
    static readonly V X = new(1,0,0), Y = new(0,1,0), Z = new(0,0,1);
    static readonly Dictionary<string, (int passed, int total, string example)> Results = new();
    static int ticks, snapshots, peakBytes, framesChecked;
    static float minEarth = float.MaxValue, minMoon = float.MaxValue;

    // Broken setup, invalid numbers or a corrupted snapshot must never count as a normal route miss.
    static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    static void Check(string rule, bool ok, string detail)
    {
        Results.TryGetValue(rule, out var prior);
        Results[rule] = (prior.passed + (ok ? 1 : 0), prior.total+1, prior.example ?? (ok ? null : detail));
    }

    static GameSession Start(int design)
    {
        var game = new GameSession();
        game.Begin(new Passage { design=design, crew=4, raid=false });
        return game;
    }

    static void Place(Ship s, V position, int degrees)
    {
        s.p = position;
        var up = s.Up();
        var bow = (Abs(up.z) < .9f ? Z : Y).Plane(up).Unit();
        var angle = degrees*PI/180;
        s.f = (bow*Cos(angle) + V.Cross(up,bow)*Sin(angle)).Unit();
    }

    static void Move(World w, int id, float x=0, float y=0, float z=0) =>
        Require(w.Act(id, new Order { op="move", x=x, y=y, z=z }), "crew move rejected");

    static void Tick(World w, int count=1, bool collision=false)
    {
        for (int i=0; i<count; i++)
        {
            w.Step();
            ticks++;
            var moon = Moon(w.Time());
            Require(moon.Finite() && Abs(moon.Length()-2850)<.01f, "invalid lunar radius");
            foreach (var s in w.ships)
            {
                framesChecked++;
                float r=s.p.Length();
                Require(s.p.Finite() && s.v.Finite() && s.f.Finite() && float.IsFinite(s.throttle+s.pitch+s.yaw), "nonfinite flight state");
                Require(Abs(s.f.Length()-1)<.0001f && Abs(s.Right().Length()-1)<.0001f, "collapsed ship frame");
                if (!collision)
                {
                    Require(Abs(V.Dot(s.f,s.Up()))<.001f, "heading ceased to be tangent");
                    Require(r>=Orbit.Floor-.01f && r<=Orbit.Ceiling+.01f, "outside shell in non-contact case");
                }
                minEarth=Min(minEarth,r-Earth);
                minMoon=Min(minMoon,V.Distance(moon,s.p)-227); // Moon mesh radius, OrbitalStage.cs
                Require(minMoon>0 && minEarth>0, "planet penetration");
            }
        }
    }

    static World Snapshot(World w)
    {
        var packet = Codec.Snapshot(w);
        var view = Codec.Decode(packet);
        Require(view!=null && Codec.Print(w)==Codec.Print(view), "snapshot public fields changed");
        foreach (var ship in w.ships)
        {
            var replica = view.Find(ship.id);
            Require(replica.nav==ship.nav && replica.order==ship.order && replica.aim==ship.aim, "flight fields lost");
            if (ship.nav==0) continue;
            bool valid = w.Destination(ship,ship.nav,out var point,out var stop);
            Require(valid==view.Destination(replica,replica.nav,out var displayed,out var gap) &&
                    V.Distance(point,displayed)==0 && stop==gap, "replica destination changed");
        }
        peakBytes=Math.Max(peakBytes,packet.Length);
        snapshots++;
        return view;
    }

    // Full command-only repro. No repositioning, stat changes, AI switches or altered clock.
    static void HomeRepro(int design, int leadFrames)
    {
        var game = Start(design);
        var ui = new Instruments(game);
        var s = game.Vessel;
        var w = game.State;
        for (int i=0; i<4500 && Atan2(s.p.z,s.p.y)<PI-.05f; i++)
        {
            if (i<36 && i%6==0) Move(w,game.Id,z:1);
            Tick(w);
        }
        Require(w.frame<4500, "failed to reach opposite side");
        Tick(w,leadFrames);
        int brake=w.frame;
        ui.Press("brake");
        Tick(w,90);
        ui.Press("home");
        Require(s.nav==-1, "home did not engage");
        float start=V.Distance(s.p,Port()), projected=(Port()-s.p).Plane(s.Up()).Length();
        if (design==2) Console.Write($"02 control inputs | brake frame {brake}, P frame {w.frame}, range {start:F2} m, tangent {projected:F2} m");
        Tick(w,5400);
        var copy = Snapshot(w).Find(s.id);
        float end=V.Distance(copy.p,Port());
        if (design==2) Console.WriteLine($" | +180 s nav {copy.nav}, range {end:F2} m, throttle {copy.throttle:F3}, speed {copy.v.Length():F3} m/s");
        Check(leadFrames==0 ? "P from opposite side (controls only)" : "P after sailing 3 s farther (control)",
              game.Input(new Order { op="dock" }) && s.docked, $"hull {design:D2}, projection {projected:F2}, end {end:F2} m");
    }

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int cpus=BitOperations.PopCount((ulong)Process.GetCurrentProcess().ProcessorAffinity);
        Require(cpus==1, "use run.py for single-CPU affinity");
#if DEBUG
        throw new Exception("Release build required");
#else
        Console.WriteLine($"WorldSoak | .NET {Environment.Version} Release | logical CPUs {cpus} | real World.Step + Codec.Snapshot/Decode | offline");
        foreach (int d in args.Contains("--repro") ? new[]{2} : Hulls)
        {
            HomeRepro(d,0);
            HomeRepro(d,90);
        }
        if (!args.Contains("--repro"))
        {
            Courses();
            Limits();
            Transitions();
            Tracking();
        }
        Console.WriteLine("Rule | passed/total | first miss");
        foreach (var (name,result) in Results)
            Console.WriteLine($"{(result.passed==result.total?"PASS":"FAIL")} {name} | {result.passed}/{result.total}" +
                              (result.example==null ? "" : " | "+result.example));
        if (!args.Contains("--repro"))
        {
            var far = Results.Where(p=>p.Key.Contains(" / ") && !p.Key.Contains("101%")).Select(p=>p.Value);
            var control = Results.Where(p=>p.Key.Contains(" / 101%")).Select(p=>p.Value);
            Console.WriteLine($"Far-side arrival totals | exact or 99%: {far.Sum(p=>p.passed)}/{far.Sum(p=>p.total)}; 101%: {control.Sum(p=>p.passed)}/{control.Sum(p=>p.total)}");
        }
        Console.WriteLine($"{ticks} ticks; {framesChecked} ship-frames; {snapshots} snapshot roundtrips, max {peakBytes} B; minimum surface gaps Earth {minEarth:F3} m, Moon {minMoon:F3} m");
        Console.WriteLine("END");
        return Results.Values.All(r=>r.passed==r.total) ? 0 : 1;
#endif
    }
}
