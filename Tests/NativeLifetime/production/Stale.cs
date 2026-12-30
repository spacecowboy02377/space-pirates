using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Solar;
using UnityEngine;
using Obj = UnityEngine.Object;

static partial class Contract {
    static readonly List<string> witnesses=new();
    // Retire a single generated handle outside Destroy, as if Unity had already
    // unloaded it. The wrapper survives. Never model the unload of borrowed assets.
    static void Expire(Obj item) {
        Require(item && !item.borrowed && !item.pending,"Bad expiry witness");
        Ledger.Retire(item);
        Require(item==null && !ReferenceEquals(item,null),"Missing Unity fake-null wrapper");
    }

    static void Stale() {
        void Reload(string name,Func<GameObject> create,Func<GameObject,Obj> select) {
            var a=create(); var prior=Assets(); var victim=select(a);
            var geometry=a.transform.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).ToArray();
            Obj.Destroy(a); Ledger.Flush(); Expire(victim);
            try {
                if (name=="SCF late mesh") {
                    var live=Ledger.Live.Where(o=>!o.borrowed).ToHashSet();
                    Resources.fault="fleet";
                    try { create(); throw new InvalidOperationException("Did not attempt stale reload"); }
                    catch (InvalidDataException e) when(e.Message.StartsWith("Unexpected trailing fleet data")) { }
                    finally { Resources.fault=""; }
                    Ledger.Flush();
                    Require(live.SetEquals(Ledger.Live.Where(o=>!o.borrowed)),"Failed reload changed the prior tier");
                }
                var b=create(); Ledger.Flush();
                Require(select(b) && select(b)!=victim,"Returned a stale slot");
                Require(geometry.All(m=>ReferenceEquals(m,victim)||m),"Invalidated unrelated shared geometry");
                Require(Assets().Count==prior.Count && Orphans().All(x=>x is GameObject or Component),"Cache ownership drift");
                var warm=Assets();var c=create();Require(warm.SetEquals(Assets()),"Successful reload did not stay warm");
                Obj.Destroy(b);Obj.Destroy(c);Ledger.Flush();
                witnesses.Add(name);
            } catch (InvalidOperationException e) {
                errors.Add(name+": "+e.Message);
                // Recover only the broken test scene to collect all failures in one ledger.
                foreach(var node in Ledger.Live.OfType<GameObject>().Where(o=>!o.transform.parent))Obj.Destroy(node);
            }
            ResetSubsystem();
            if(Assets().Count!=0 || Orphans().Length!=0)errors.Add(name+": residual handles after reset "+Orphans().Length);
        }
        GameObject Hull()=>FleetMesh.Create(2);
        Material[] Paint(GameObject g)=>g.transform.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).ToArray();
        Reload("SCF late mesh",Hull,g=>g.transform.GetComponentsInChildren<MeshFilter>(true).Last().sharedMesh);
        Reload("SCF paint",Hull,g=>Paint(g).Last(m=>m.key.Contains("FleetMesh.cs")));
        Reload("SCF bitmap",Hull,g=>Paint(g).Last(m=>m.key.Contains("FleetMesh.cs")).GetTexture("_BaseColorMap"));
        Reload("SCF finish",Hull,g=>Paint(g).Last(m=>m.key.Contains("Finish.cs")&&m!=Paint(g)[0]));
        GameObject Market()=>Harbor.Create("Market");
        GameObject Seal(){var g=new GameObject("Market");StallSigns.Attach(g);return g;}
        foreach(var (name,create) in new (string,Func<GameObject>)[]{("HBR",Market),("Signs",Seal)}) {
            Reload(name+" first finish",create,g=>Paint(g)[0]);
            Reload(name+" last finish",create,g=>Paint(g).Last(m=>m!=Paint(g)[0]));
        }
        var hand=new Hand{id=3,ship=1};
        GameObject Actor(){var g=new GameObject("Crew");Livery.Fit(g,hand,null);return g;}
        Reload("Enamel",Actor,g=>Paint(g).Single());
        Reload("Enamel row",Actor,g=>Paint(g).Single().GetTexture("_EmissiveColorMap"));
        GameObject Ore(){var g=Lodes.Create(false,1);Lodes.Create(true,1).transform.SetParent(g.transform,false);return g;}
        Reload("Shared growth bands",Ore,g=>Paint(g)[1].GetTexture("_BaseColorMap"));
    }

    static void DisposeTwice() {
        var kit=new StageKit();var world=new World();var ship=world.Launch(1,"Test",2);
        var vessel=FleetMesh.Create(2);var wake=new IonWake(kit,vessel.transform,ship);
        var berth=new Berth(kit.root.transform);
        var tears=new SailDamage(vessel.transform);world.Hit(ship,Area.ForeSail,12);tears.Apply(world,ship.id);
        Obj.Destroy(vessel);Obj.Destroy(kit.root);Ledger.Flush();
        foreach(string owner in new[]{"Berth","IonWake"}) Expire(Ledger.Live.OfType<Mesh>().First(m=>m.key.Contains(owner+".cs")));
        for(int i=0;i<3;i++) {
            wake.Dispose();berth.Dispose();tears.Dispose();
            if(i>0)Ledger.Flush();
        }
        if(Ledger.duplicateAssets!=0)errors.Add("Repeated asset release requests: "+Ledger.duplicateAssets);
        // A clean template may already have disappeared while the scene root
        // is still pending deferred destruction. It must not block tear release.
        var other=FleetMesh.Create(ship.design);
        var damage=new SailDamage(other.transform);
        damage.Apply(world,ship.id);
        var torn=Ledger.Live.OfType<Mesh>().Single(m=>m.key.Contains("SailDamage.cs"));
        Expire(Ledger.Live.Single(o=>o.id==torn.origin));
        Obj.Destroy(other);damage.Dispose();Ledger.Flush();
        Require(!torn,"Orphaned tear when template was already gone");
        witnesses.Add("Repeated disposal before and after flush; dead filters and clean template");
        var actor=new GameObject("Crew");Livery.Fit(actor,world.people.First(),ship);
        var enamel=actor.transform.GetComponentsInChildren<MeshRenderer>(true).Single().sharedMaterial;
        Obj.Destroy(actor);Ledger.Flush();Expire(enamel);
        // Registration order isn't guaranteed. Exercise the reverse order twice
        // before the first deferred flush, with the enamel material already gone.
        for(int pass=0;pass<2;pass++)foreach(var t in Owners.Reverse())
            foreach(var m in t.GetMethods(BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static))
                if(m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>()?.loadType==RuntimeInitializeLoadType.SubsystemRegistration)m.Invoke(null,null);
        Ledger.Flush();ResetSubsystem();
        if(Assets().Count!=0 || Orphans().Length!=0)errors.Add("Reverse reset left "+Orphans().Length+" unowned");
        else witnesses.Add("Reverse registration twice before flush; stale enamel clone");
    }
}
