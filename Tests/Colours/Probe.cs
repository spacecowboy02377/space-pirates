// Compiled with Tests/Binnacle/Party.cs and the private Livery, using the Livery API recorder.
// No egress. Only the extra combat frame runs orders on a copy of the real encounter.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using Solar;
using UnityEngine;

static partial class Party {
    static readonly Dictionary<int,GameObject> actors = new();
    static readonly HashSet<Material> finishes = new();
    static readonly HashSet<Texture2D> maps = new();
    static int observed, mixed;
    static string dest;

    static object Dump(Material mat) => new[]{"_BaseColorMap","_EmissiveColorMap"}.Select(key=>
        mat.GetTexture(key).pixels.SelectMany(p=>new int[]{p.r,p.g,p.b,p.a}).ToArray()).ToArray();

    static Material Fit(GameObject actor, Hand hand, Ship ship, bool? foe) {
        Livery.Fit(actor,hand,ship,foe);
        var wear=actor.transform.Find("Livery");
        Check(wear!=null && actor.transform.children.Count==1,"duplicate livery");
        var mat=wear.GetComponent<MeshRenderer>().sharedMaterial;
        if(finishes.Add(mat))foreach(var t in mat.maps.Values)Check(t.immutable&&maps.Add(t),"palette alias");
        return mat;
    }

    static partial void Inspect(string name, GameSession client, Readout readout) {
        var w=client.State;var h=client.Self;
        var contested=Livery.Contested(w,h);
        Check(contested==new[]{"cross","helm","defend","board","deck","below","cabin"}.Contains(name.Substring(3)),name+" state");
        observed++; if(contested)mixed++;
        int n=0;
        foreach(var p in w.people){
            if(World.On(p)!=World.On(h)||World.Layer(p)!=World.Layer(h))continue;
            n++;
            var home=w.Find(p.ship);
            if(!actors.TryGetValue(p.id,out var actor))actors[p.id]=actor=Harbor.Create(new[]{"Crew","Officer","Captain"}[p.rank]);
            var plain=Fit(actor,p,home,null);
            var body=actor.GetComponent<MeshFilter>().sharedMesh;
            var mesh=actor.transform.Find("Livery").GetComponent<MeshFilter>().sharedMesh;
            bool? foe=contested&&p.id!=h.id?w.Opposed(h,p):(bool?)null;
            var battle=Fit(actor,p,home,foe);
            Check((battle!=plain)==foe.HasValue,"wrong livery gate");
            Check(actor.GetComponent<MeshFilter>().sharedMesh==body&&actor.transform.Find("Livery").GetComponent<MeshFilter>().sharedMesh==mesh,"mesh changed");
            foreach(var key in battle.maps.Keys){
                var colours=battle.GetTexture(key).pixels;
                Check(colours.Skip(1).Take(15).SequenceEqual(plain.GetTexture(key).pixels.Skip(1).Take(15)),"changed braid or trim");
                if(foe.HasValue)foreach(int i in new[]{0,16+(p.id&7),24+(p.id&7)})Check((colours[i].r>colours[i].b)==foe.Value,"wrong signal");
            }
            Check(Fit(actor,p,home,null)==plain,"failure to restore");
        }
        Check(!contested||n==24,name+" crew size");
        if(name!="24-board")return;
        var fork=Codec.Read<World>(Codec.Print(w));
        Check(fork.Act(1,new Order{op="strike",n=24}),"cutlass");
        Check(fork.Act(13,new Order{op="strike",n=2,k=1}),"sidearm");
        Check(fork.Player(2).hp<w.Player(2).hp && fork.Player(24).hp<w.Player(24).hp,"no injuries");
        client.Receive(0,Codec.Snapshot(fork));
        var ui=new Instruments(client).View();
        Check(ui.foe!=0&&client.State.events.Count(e=>e.victim!=0&&(e.kind=="cutlass"||e.kind=="bullet"))==2,"invalid strike snapshot");
        File.WriteAllText(Path.Combine(dest,"action.json"),Codec.Print(new{ui,world=client.State,id=client.Id}));
        client.Receive(0,Codec.Snapshot(w));
        Check(Codec.Print(client.State)==Codec.Print(w),"guest restore");
    }

    public static void Probe(string path){
        dest=path;
        Main(new[]{Path.Combine(dest,"tape.json")});
        Check(observed==48&&mixed==28,"wrong replay");
        var a=actors[1];var rows=new List<object>();
        for(int i=0;i<13;i++)foreach(var side in new bool?[]{null,false,true}){
            var ship=new Ship{id=i+1}; var hand=new Hand{id=1,ship=i+1,rank=2,rebel=i==12};
            rows.Add(Dump(Fit(a,hand,ship,side)));
        }
        File.WriteAllText(Path.Combine(dest,"swatches.json"),JsonSerializer.Serialize(rows));
        Check(finishes.Count==39&&maps.Count==78,"cache cardinality");
        Check(Finish.Blank.maps.Count==0,"borrowed Finish modified");
        Livery.ClearCache();Livery.ClearCache();
        Check(finishes.All(m=>m.destroyRequests==1)&&maps.All(t=>t.destroyRequests==1),"release");
        Console.WriteLine($"PASS managed: {observed} views, {mixed} contested, {finishes.Count} finishes, {maps.Count} immutable maps freed once; extra two-strike frame");
    }
}
static class Colours {static void Main(string[] args)=>Party.Probe(args[0]);}
