// Compile beside a private copy of NativeLifetime's Contract and its native-call ledger.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;
using Obj = UnityEngine.Object;

static partial class Contract {
    static readonly List<object> rejections = new();
    static readonly List<string> errors = new();
    static readonly Dictionary<string,long> allocated = new();

    static void Reject<T>(string label, Action action, string fault="", string expected="") where T:Exception {
        var prior = Ledger.Live.ToHashSet();
        Resources.fault = fault;
        Exception seen = null;
        try { action(); }
        catch (T e) when (e.Message.StartsWith(expected)) { seen = e; }
        finally { Resources.fault = ""; }
        Require(seen != null, "Expected rejection: " + label);
        Ledger.Flush();
        Require(prior.All(x=>x), "Rejected load retired a borrowed or earlier allocation: " + label);
        var orphan = Orphans().Where(x=>!prior.Contains(x)).ToArray();
        rejections.Add(new { label, exception=seen.GetType().Name, seen.Message, left=Ledger.Group(orphan) });
        if (orphan.Length != 0) errors.Add(label+": "+orphan.Length+" unowned");
    }

    static void Malformed() {
        foreach (int design in Flight.Designs) foreach (bool far in new[]{false,true}) {
            string key = (far?"FleetLOD/":"Fleet/") + design.ToString("00");
            var file = Resources.Load<TextAsset>(key);
            var good = file.bytes;
            void Load() => FleetMesh.Create(design,far);
            try {
                file.bytes = good.Append((byte)0).ToArray();
                Reject<InvalidDataException>(key+" extra byte", Load, expected:"Unexpected trailing fleet data");
                file.bytes = good[..^1];
                Reject<EndOfStreamException>(key+" short last index", Load);
                file.bytes = good.ToArray();
                Array.Fill(file.bytes, (byte)255, file.bytes.Length-2, 2);
                Reject<InvalidDataException>(key+" bad last index", Load, expected:"Invalid fleet vertex index");
                file.bytes = good;
                Reject<InvalidDataException>(key+" PNG", Load, "png", "Invalid canvas PNG");
            } finally { file.bytes = good; }
            var a = FleetMesh.Create(design,far);
            var all = Assets();
            var b = FleetMesh.Create(design,far);
            Require(all.SetEquals(Assets()), "Recovery did not publish one tier: " + key);
            Obj.Destroy(a); Ledger.Flush(); Obj.Destroy(b); Ledger.Flush();
        }
        var market = Resources.Load<TextAsset>("Harbor/Market");
        var bytes = market.bytes;
        try {
            market.bytes = bytes.Append((byte)0).ToArray();
            Reject<InvalidDataException>("HBR1 tail", ()=>Harbor.Create("Market"), expected:"Trailing harbor data");
        } finally { market.bytes = bytes; }
        var valid = Harbor.Create("Market"); StallSigns.Attach(valid); Obj.Destroy(valid); Ledger.Flush();
        var vessel = FleetMesh.Create(2);
        Reject<InvalidDataException>("HCR1 tail", ()=>Heraldry.Attach(vessel,2), "crest", "Unexpected HCR1 length");
        Heraldry.Attach(vessel,2); Obj.Destroy(vessel); Ledger.Flush();
    }

    static void IsolatedOwners() {
        var kit = new StageKit();
        var world = new World(); var ship = world.Launch(1,"Test",2);
        var vessel = FleetMesh.Create(2);
        var actor = Harbor.Create("Captain");
        var hand = world.people.First(h=>h.ship==ship.id);
        void Validation(string label, string fault, Action operation) =>
            Reject<InvalidOperationException>(label, operation, fault, "forced validation exception: " + fault);
        Validation("Finish", "finish", ()=>Finish.Get("",Color.white,.54f,.72f,Color.black));
        Validation("IonWake", "wake", ()=>new IonWake(kit,vessel.transform,ship));
        Validation("Berth glow", "berth", ()=>new Berth(kit.root.transform));
        Validation("Berth enamel", "finish", ()=>new Berth(kit.root.transform));
        Validation("Livery", "livery", ()=>Livery.Fit(actor,hand,ship));
        Validation("Lodes", "lode", ()=>Lodes.Create(false,1));
        Finish.Get("",Color.white,.54f,.72f,Color.black);
        var wake = new IonWake(kit,vessel.transform,ship);
        var berth = new Berth(kit.root.transform);
        Livery.Fit(actor,hand,ship);
        var lode = Lodes.Create(false,1);
        Ledger.Flush();
        var tears = new SailDamage(vessel.transform);
        world.Hit(ship,Area.ForeSail,12); tears.Apply(world,ship.id);
        var torn = Ledger.Live.OfType<Mesh>().Single(m=>m.key.Contains("SailDamage.cs"));
        Obj.Destroy(actor); Obj.Destroy(lode); Obj.Destroy(vessel); Ledger.Flush();
        try { tears.Dispose(); tears.Dispose(); }
        catch (InvalidOperationException e) when (e.Message.StartsWith("Use after release")) { errors.Add(e.Message); }
        wake.Dispose(); berth.Dispose(); kit.Dispose(); Ledger.Flush();
        if (!torn.dead) errors.Add("Detached torn mesh was not released");
    }

    // These bytes include the managed recording boundary, not Unity or GPU memory.
    static void Cost() {
        static void Measure(string key, Action action) {
            long start = GC.GetAllocatedBytesForCurrentThread();
            action();
            allocated[key] = GC.GetAllocatedBytesForCurrentThread() - start;
        }
        void Fleet() {
            foreach (int design in Flight.Designs) foreach (bool far in new[]{false,true})
                Obj.Destroy(FleetMesh.Create(design,far));
            Ledger.Flush();
        }
        Measure("coldEightTiers",Fleet);
        Fleet();
        Measure("warmEightTiersX8",()=>{ for(int i=0;i<8;i++) Fleet(); });
        var ship = new Ship { design=2, id=1 };
        var hand = new Hand { ship=1, id=1 };
        var kit = new StageKit();
        void Fixtures() {
            var craft = FleetMesh.Create(2); var wake = new IonWake(kit,craft.transform,ship);
            var berth = new Berth(kit.root.transform);
            var ore = Lodes.Create(true,1); var actor = Harbor.Create("Crew"); Livery.Fit(actor,hand,ship);
            Obj.Destroy(ore); Obj.Destroy(actor); Obj.Destroy(craft);
            wake.Dispose(); berth.Dispose(); Livery.ClearCache(); Ledger.Flush();
        }
        Fixtures(); Fixtures();
        Measure("warmFixturesX16",()=>{ for (int i=0;i<16;i++) Fixtures(); });
        kit.Dispose(); Ledger.Flush();
    }

    static bool Extra(string scenario, out int code) {
        code = 0; bootstrap = new HashSet<Obj>();
        switch (scenario) {
            case "malformed": Malformed(); break;
            case "owners": IsolatedOwners(); break;
            case "cost":
                // Do not let collection alter CLR reflection/string-pool caches mid-sample.
                Require(GC.TryStartNoGCRegion(256L << 20), "Unable to reserve the isolated allocation window");
                try { Cost(); } finally { GC.EndNoGCRegion(); }
                break;
            default: return false;
        }
        int unowned = Orphans().Length;
        bool clean = errors.Count==0 && unowned==0 && Ledger.duplicateAssets==0;
        Console.WriteLine(JsonSerializer.Serialize(new {scenario, clean, unowned, errors, rejections=rejections.Count,
            details=rejections, allocated, cache=Ledger.Group(Assets()), calls=Ledger.Totals()}));
        code = clean ? 0 : 2;
        return true;
    }
}
