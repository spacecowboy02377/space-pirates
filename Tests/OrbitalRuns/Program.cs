using System;
using System.Globalization;
using System.IO;
using Solar;
using static Solar.V;
using static System.Math;

// Execute both active, unedited regression entry points in this same frozen assembly.
static partial class Checks { public static int Existing() { Main(); return passed; } }
static partial class Bench { public static int Existing() => Main(Array.Empty<string>()); }

static partial class Orbital {
    static readonly int[] Hulls = {2, 5, 10, 24};
    static readonly V X = new(1,0,0), Y = new(0,1,0), Z = new(0,0,1);
    const int Hz = 30;
    const double Deg = 180/PI;
    static void Need(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    static void Act(World w, string op, int n=0, int m=0, int k=0, int id=1, float x=0, float y=0, float z=0) =>
        Need(w.Act(id, new Order {op=op,n=n,m=m,k=k,x=x,y=y,z=z}), $"{w.frame}: denied {id}:{op} {n}/{m}/{k}");
    static void Hold(World w, int ticks, int x=0, int y=0, int z=0) {
        for (int i=0;i<ticks;i++) {
            if (i%6==0) Act(w,"move",x:x,y:y,z:z);
            w.Step();
        }
        Act(w,"move");
    }
    static void Reject(Action validate, string failure, string label) {
        try { validate(); }
        catch (InvalidOperationException e) when (e.Message==failure) {
            Console.WriteLine($"CONTROL {label}: rejected ({failure})");
            return;
        }
        throw new InvalidOperationException("bad control escaped: "+label);
    }
    static void Main() {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Need(World.Dt==1f/Hz,"unexpected step");
        Console.WriteLine($".NET {Environment.Version}, {Hz} Hz World.Step");
        CurtainTrials();
        WindTrials();
        Laps();
        Chart();
        var stdout=Console.Out;
        Console.SetOut(TextWriter.Null);
        int count=Checks.Existing();
        Need(Bench.Existing()==0,"RigTrial failed");
        Bench.Export();
        Console.SetOut(stdout);
        Console.WriteLine($"PASS Tests/Simulation {count} scenarios; Tests/RigTrial full (no --survey)");
    }
}
