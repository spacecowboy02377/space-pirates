using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Solar;

static partial class Reach {
    const int Place = 90, Fill = 450;
    static readonly int[] Designs = { 2, 5, 10, 24 };
    static JsonElement fleet;
    static void Need(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    static string Pos(V p) => $"({p.x:F3},{p.y:F3},{p.z:F3})";
    static V Centre(JsonElement item) {
        var a = item.GetProperty("center");
        return new V(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());
    }
    static JsonElement Model(int design) => fleet.GetProperty(design.ToString("00"));
    static V Wing(string name) => Centre(Model(2).GetProperty("sails").EnumerateArray()
        .Single(a => a.GetProperty("mesh").GetString() == "Curtain_Wing" + name));
    static void Step(World w, int ticks) { for (int i = 0; i < ticks; i++) w.Step(); }
    static void Until(World w, Func<bool> reached, int limit, string message) {
        while (!reached() && limit-- > 0) w.Step();
        Need(reached(), message + " at frame " + w.frame);
    }
    static void Act(World w, Hand h, string op, int n = 0, int m = 0, float x = 0, float z = 0) {
        Need(!h.bot && w.Act(h.id, new Order {op=op,n=n,m=m,x=x,z=z}), $"{op} {n}/{m} refused for {h.id} in {h.room}");
    }
    static void RoomOrder(World w, Hand h, Room room) => Act(w,h,"room",(int)room);
    static void Denied(World w, Hand h, Breach b) {
        Need(!w.Act(h.id,new Order {op="patch",n=b.id}), $"{h.room} could claim unavailable {b.zone} #{b.id}");
    }
    static void Released(World w, Breach b) {
        Need(b.worker == 0 && b.install == 0 && b.done == 0 && !w.people.Any(p => p.job == b.id || p.walk == b.id),
             $"interrupted #{b.id} still reserved");
    }
    static void InterruptWing() {
        var g = new GameSession(); g.Begin(new Passage {design=2,crew=3});
        var w = g.State; var s = g.Vessel; var h = g.Self; var ui = new Instruments(g);
        ui.Press("assist"); Need(s.hold,"standby");
        var b = w.Hit(s, Area.AftSail,17,contact:Wing("AftPort"));
        ui.Press("repair:" + b.id);
        Need(h.room == Room.Deck && h.walk == b.id && b.worker == 0,"panel must route to wing socket");
        w.Step(); Act(w,h,"move",x:1); w.Step(); Released(w,b);
        ui.Press("repair");
        Until(w,()=>h.job == b.id,100,"R did not reacquire wing");
        int first = b.install;
        Step(w,Place-1); Need(b.worker == h.id && w.frame+1 == first,"premature handoff");
        Act(w,h,"move",x:1); w.Step(); Released(w,b);
        Need(w.Nearby(h,s).type == Touch.Patch,"missing E prompt at interrupted socket");
        ui.Press("use");
        Until(w,()=>b.worker == h.id,10,"E retry");
        Need(b.install == w.frame+Place && b.install > first,"interrupted time carried forward");
        Step(w,Place-1); Need(h.job == b.id && b.done == 0,"reacquisition skipped deployment");
        w.Step(); int finish = w.frame+Fill;
        Need(h.job == 0 && b.worker == 0 && b.done == finish,"handoff");
        Denied(w,h,b); ui.Press("cabin"); ui.Press("assist");
        Step(w,Fill-1); Need(b.done == finish && w.holes.Contains(b),"station change deleted or reset robot");
        w.Step(); Need(!w.holes.Any() && w.Rigging(s) == 1,"wing never restored");
        Console.WriteLine($"PASS 02 port lower aft wing: panel walk interrupted, R interrupted at 89/90, E redeployed; completed at {finish}");
    }
    static int Main(string[] args) {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        using var stream = typeof(Reach).Assembly.GetManifestResourceStream("fleet.json");
        using var doc = JsonDocument.Parse(stream); fleet = doc.RootElement;
        Console.WriteLine($"Reach / {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} / C# 9 / {1/World.Dt:F0} Hz");
        try {
            SuitClock(args.Contains("--evidence")); HandoffClock(); BoardingClock();
            InterruptWing();
            Relief(); DockDuringWalk(); WalkUpHandoff(); CancelAndCross(); ThinAir(); Exhaustion();
            Pileup(false); Pileup(true);
            LiveFire();
            Crossings(); Deadline(); Disabled();
            Surfaces(args.Contains("--evidence"));
            if (args.Contains("--mesh")) MeshSweep();
            Console.WriteLine($"PASS max service gap {widestGap:F6} m; longest initial dispatch from station {longestWalk} ticks (excludes watch standby)");
            return 0;
        } catch (Exception e) { Console.Error.WriteLine("FAIL " + e); return 1; }
    }
}
