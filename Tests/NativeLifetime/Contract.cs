using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.IO;
using System.Reflection;
using System.Text.Json;
using Solar;
using UnityEngine;
using Obj = UnityEngine.Object;

// Roots are the actual static fields, not renderer names or an allocation allowlist.
static class Contract {
    internal static void Require(bool ok,string why) { if(!ok)throw new InvalidOperationException(why); }
    internal static readonly Type[] Owners = { typeof(Finish), typeof(FleetMesh), typeof(Harbor),
        typeof(Heraldry), typeof(StallSigns), typeof(Lodes), typeof(Livery) };
    static HashSet<Obj> Assets() {
        var found = new HashSet<Obj>();
        void Walk(object item) {
            if(item==null || item is string)return;
            if(item is Obj asset) {
                if(asset.borrowed)return;
                Require(asset && !asset.pending,"Dead or pending cache entry: "+asset.tagged);
                if(found.Add(asset) && asset is Material mat)foreach(var tex in mat.maps.Values)Walk(tex);
                return;
            }
            if(item is System.Collections.IDictionary d) { foreach(var v in d.Values)Walk(v); return; }
            if(item is Array a) { foreach(var v in a)Walk(v); return; }
            if(item.GetType().DeclaringType is Type t && Owners.Contains(t))
                foreach(var f in item.GetType().GetFields(BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance))Walk(f.GetValue(item));
        }
        foreach(var type in Owners)foreach(var f in type.GetFields(BindingFlags.Static|BindingFlags.NonPublic))Walk(f.GetValue(null));
        return found;
    }
    static readonly List<object> checkpoints = new();
    static readonly List<object> shipyard = new();
    static HashSet<Obj> bootstrap;
    static Obj[] Orphans() {
        var cache=Assets();
        return Ledger.Live.Where(x=>!x.borrowed && !bootstrap.Contains(x) && !cache.Contains(x)).ToArray();
    }
    static void Sample(string label) {
        var cache=Assets(); var left=Orphans();
        checkpoints.Add(new { label, cache=Ledger.Group(cache), unmanagedWithoutOwner=Ledger.Group(left),
            left=left.Length, roots=left.OfType<GameObject>().Where(x=>!x.transform.parent).Select(x=>x.name).Take(10).ToArray() });
    }
    static void Call(Flight f,string method)=>typeof(Flight).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(f,null);
    static readonly List<string> failures=new();
    static readonly List<int> residues=new();
    static int stagedDebris;
    static void ResetSubsystem(){
        foreach(var t in Owners)foreach(var m in t.GetMethods(BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static))
            if(m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>()?.loadType==RuntimeInitializeLoadType.SubsystemRegistration)m.Invoke(null,null);
        Ledger.Flush();
    }
    static void Yard(int lap){
        foreach(int design in Flight.Designs)foreach(bool far in new[]{false,true}){
            var old=Assets();var a=FleetMesh.Create(design,far);var now=Assets();
            var b=far?FleetMesh.Create(design,true):FleetMesh.Create(design);
            Require(now.SetEquals(Assets()),"Matching hull created fresh cache handles");
            if(lap>0)Require(now.SetEquals(old),"Warm tier reloaded");
            var x=a.transform.GetComponentsInChildren<MeshFilter>(true);var y=b.transform.GetComponentsInChildren<MeshFilter>(true);
            Require(a.transform.children.Count==7&&b.transform.children.Count==7&&x.Length==y.Length&&x.Length>0,"Shipyard pivots/batches");
            for(int i=0;i<x.Length;i++){
                var u=x[i];var v=y[i];
                Require(u!=v&&u.transform!=v.transform&&u.sharedMesh==v.sharedMesh&&u.sharedMesh.isReadable,"Hull data not shared or roots aliased");
                Require(u.GetComponent<MeshRenderer>().sharedMaterial==v.GetComponent<MeshRenderer>().sharedMaterial,"Unshared paint");
            }
            if(lap==0){
                var added=now.Except(old).ToArray();
                Require(added.OfType<Mesh>().Count()==x.Length,"Orphaned or reused mesh in cold tier");
                shipyard.Add(new {design,far,batches=x.Length,curtains=x.Count(m=>m.name.StartsWith("Curtain_")),
                    vertices=x.Sum(m=>m.sharedMesh.vertexCount),triangles=x.Sum(m=>m.sharedMesh.triangles.Length/3),
                    painted=added.OfType<Material>().Count(m=>m.key.Contains("FleetMesh.cs")),
                    maps=added.OfType<Texture2D>().Count(),additionalFinishes=added.OfType<Material>().Count(m=>m.key.Contains("Finish.cs"))});
            }
            Obj.Destroy(a);Ledger.Flush();Require(y.All(v=>v&&v.sharedMesh),"First hull broke surviving twin");
            Obj.Destroy(b);Ledger.Flush();Require(now.SetEquals(Assets())&&Orphans().Length==0,"Hull retirement changed asset owners");
        }
    }
    static void Fault(Flight f,string scenario){
        Exception seen=null;
        if(scenario is "stage" or "finish" or "berth"){
            Resources.fault=scenario;Debug.failure=null;f.Raid=false;f.StartGame();seen=Debug.failure;Debug.failure=null;
            Require(!f.Playing&&f.Stage==null,"Expected interrupted stage startup");
        } else {
            Battle.Begin(f,0);
            var near=scenario=="far"?Battle.PrepareFar(f):null;
            if(scenario=="lode")f.Session.State.nodes[0].p=f.Session.Vessel.p+new V(33,0,0);
            Resources.fault=scenario;
            try{Battle.Draw(f);}catch(Exception e){seen=e;}
            Ledger.Flush();
            if(scenario=="far")Require(near,"Failed LOD transition discarded the working rig");
            if(scenario is "fleet" or "png" or "crest" or "wake")
                stagedDebris+=Ledger.Live.OfType<GameObject>().Count(g=>g.name=="Keelwing / 1");
        }
        Resources.fault="";
        string expected=scenario switch {
            "stage"=>"Missing Resources/Harbor/Market.bytes", "crest"=>"Unexpected HCR1 length",
            "fleet" or "far"=>"Unexpected trailing fleet data", "png"=>"Invalid canvas PNG",
            _=>"forced validation exception: "+scenario};
        Require(seen!=null&&seen.Message.StartsWith(expected),seen?.ToString()??"Fault not reached: "+scenario);
        failures.Add(seen.Message);f.EndGame();Ledger.Flush();
    }
    static void DestroyFlight(Flight f){
        try{Call(f,"OnDestroy");}
        catch(TargetInvocationException e) when(e.InnerException is InvalidOperationException bad && bad.Message.StartsWith("Use after release")){
            failures.Add(bad.ToString().Split("   at System.")[0]);
        }
        Ledger.Flush();
    }
    static void Swap(Flight f){
        Battle.Begin(f,0);var s=f.Session.Vessel;f.Session.State.Hit(s,Area.ForeSail,11);Battle.Draw(f);
        var old=Ledger.Live.OfType<GameObject>().Single(g=>g.name==s.name+" / "+s.id);
        s.design=5;s.name=Orbit.Name(5);Resources.fault="swap";
        try{Battle.Draw(f);}
        catch(FileNotFoundException e) when(e.Message.Contains("Fleet/05.bytes")){failures.Add(e.Message);}
        Require(failures.Count==1,"Replacement did not reach the intended load fault");
        Resources.fault="";Ledger.Flush();
        if(!old)failures.Add("Retired previous craft before publishing replacement");
        try{
            Battle.Draw(f);
            Require(!old&&Ledger.Live.OfType<GameObject>().Any(g=>g.name==s.name+" / "+s.id),"Replacement retry did not commit");
        }catch(InvalidOperationException e) when(e.Message.StartsWith("Use after release")){
            failures.Add(e.ToString().Split("   at System.")[0]);
        }
        Ledger.Flush();DestroyFlight(f);
    }
    static void RootFirst(Flight f){
        Battle.Begin(f,0);var w=f.Session.State;
        w.Hit(f.Session.Vessel,Area.ForeSail,10);Battle.Draw(f);
        var other=w.Launch(50,"Torn",5);w.Hit(other,Area.AftSail,11);Battle.Crew(f,Room.Deck);
        Require(Ledger.Live.OfType<Mesh>().Any(m=>m.key.Contains("CanvasWind.cs")),"Need animated remote sail");
        var root=Ledger.Live.OfType<GameObject>().Single(o=>o.name.StartsWith("Low Orbit"));
        Obj.Destroy(root);Ledger.Flush();
        DestroyFlight(f);
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(string scenario,int cycles){
        var flight = new GameObject("Boot").AddComponent<Flight>(); Call(flight,"Awake");
        bootstrap=Ledger.Live.Where(x=>!x.borrowed).ToHashSet();
        HashSet<Obj> first=null;
        for(int i=0;i<cycles;i++) {
            if(scenario=="normal"){
                Battle.Voyage(flight,i,i%4==0);
                var cache=Assets();first??=cache;
                Require(cache.SetEquals(first),"Warm cache changed identity after exit "+i);
                Require(cache.OfType<Mesh>().Count(m=>m.key.Contains("FleetMesh.cs"))==240,"Not all 8 SCF2 tiers were loaded");
                Require(cache.OfType<Material>().Where(m=>m.key.Contains("Finish.cs")).All(m=>m.validated),"Unvalidated HDRP finish");
            }else if(scenario=="reset"){
                Battle.Voyage(flight,0,false);Sample("warm "+(i+1));ResetSubsystem();
            }else if(scenario=="marathon")Battle.Voyage(flight,0,false,32);
            else if(scenario=="yard")Yard(i);
            else if(scenario=="raid")Battle.Raid(flight,i);
            else if(scenario=="rootFirst")RootFirst(flight);
            else if(scenario=="swap")Swap(flight);
            else Fault(flight,scenario);
            residues.Add(Orphans().Length);
            if(cycles<=4||i==0||i+1==cycles||(i+1)%12==0)Sample("exit "+(i+1));
        }
        if(scenario is not ("rootFirst" or "swap")){
            if(scenario is not ("normal" or "raid" or "yard" or "marathon")){
                var prev=Orphans().ToHashSet();Battle.Begin(flight,0);
                if(scenario=="lode")flight.Session.State.nodes[0].p=flight.Session.Vessel.p+new V(33,0,0);
                var near=scenario=="far"?Battle.PrepareFar(flight):null;
                Battle.Draw(flight);
                if(scenario=="far")Require(near.dead,"LOD recovery failed to retire near rig");
                flight.EndGame();Ledger.Flush();
                Require(prev.SetEquals(Orphans()),"Recovery changed previous residue");Sample("good retry");
            }
            Call(flight,"OnDestroy");
        }
        Obj.Destroy(flight.Lens.gameObject);Obj.Destroy(flight.gameObject);Ledger.Flush();
        Require(bootstrap.All(x=>x.dead),"Boot not retired");bootstrap.Clear();
    }
    static int Main(string[] args) {
        Resources.Start(args[0]); string scenario=args[1];int cycles=int.Parse(args[2]);
        Run(scenario,cycles);
        int beforeGC=Orphans().Length;GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        int afterGC=Orphans().Length;
        var gc=new {beforeGC,afterGC,stages=Battle.stages.Count,stagesAlive=Battle.stages.Count(x=>x.IsAlive),
            propertyBlocks=MaterialPropertyBlock.probes.Count,propertyBlocksAlive=MaterialPropertyBlock.probes.Count(x=>x.IsAlive)};
        Require(beforeGC==afterGC,"GC changed the explicit native ledger");
        Require(gc.stagesAlive==0&&gc.propertyBlocksAlive==0,"Managed references retained: "+JsonSerializer.Serialize(gc));
        var activity=new {Battle.draws,Battle.fights,Battle.betweenRounds,Battle.raidTicks,Battle.raidHits,Battle.salvos,Battle.split,Battle.tierChanges,Battle.culls,Battle.returns,
            Battle.replacements,Battle.repairs,Battle.parked,Battle.skinFits,Battle.warmReentries,Mesh.cuts,Mesh.animatedTorn,
            Mesh.updates,Mesh.bufferWrites,UnityEngine.Rendering.HighDefinition.HDMaterial.validations};
        var left=Orphans();
        var report=new {scenario,cycles,activity,shipyard,checkpoints,residues,failures,stagedDebris,gc,
            orphanTypes=left.GroupBy(o=>o.GetType().Name).ToDictionary(g=>g.Key,g=>g.Count()),
            cacheCount=Assets().Count,clean=left.Length==0&&residues.All(x=>x==0)&&stagedDebris==0&&Ledger.duplicateAssets==0&&
                !(scenario=="rootFirst"&&failures.Count!=0)&&!(scenario=="swap"&&failures.Count!=1),calls=Ledger.Totals()};
        Console.WriteLine(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        return report.clean ? 0 : 2;
    }
}
