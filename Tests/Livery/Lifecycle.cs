// Execute production Harbor.Create and Livery.Fit/Remove/ClearCache without an
// editor. Native calls are recorded by SceneRecorder, not a graphics runtime.
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Solar;
using Obj=UnityEngine.Object;

class Lifecycle {
    static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    static Mesh MeshOf(Transform child)=>child.GetComponent<MeshFilter>().sharedMesh;
    static Material Paint(Transform child)=>child.GetComponent<MeshRenderer>().sharedMaterial;
    static Transform Badge(GameObject actor)=>actor.transform.Find("Livery");
    static readonly HashSet<Mesh> meshes=new();
    static readonly HashSet<Material> finishes=new();
    static readonly HashSet<Texture2D> maps=new();

    static Transform Wear(GameObject actor,Hand h,Ship home) {
        Livery.Fit(actor,h,home);
        var t=Badge(actor);
        var selection=Livery.Select(h,home);
        Check(t && t.gameObject.activeSelf && t.gameObject.layer==actor.layer,"parent/layer");
        Check(t.localScale.Equals(new Vector3(selection.side,1,1)),"signal handedness");
        var mesh=MeshOf(t); var mat=Paint(t); var renderer=t.GetComponent<MeshRenderer>();
        Check(!renderer.receiveShadows && renderer.shadowCastingMode==ShadowCastingMode.Off,"shadows");
        if(meshes.Add(mesh)) {
            var recipe=Livery.Cut(selection);
            Check(mesh.uploaded && mesh.normals && mesh.subMeshCount==1 && mesh.indexFormat==IndexFormat.UInt16,"one static submesh");
            Check(mesh.vertices.SequenceEqual(recipe.Points) && mesh.uv.SequenceEqual(recipe.UV) &&
                  mesh.triangles.SequenceEqual(recipe.Triangles),"upload differs from managed recipe");
        }
        if(finishes.Add(mat)) {
            Check(mat.template==Finish.Blank && mat.validated && mat.emission.r==1.45f,"shared finish clone");
            foreach(bool glow in new[]{false,true}) {
                var tex=mat.GetTexture(glow?"_EmissiveColorMap":"_BaseColorMap");
                Check(maps.Add(tex) && tex.immutable && tex.filterMode==FilterMode.Point && tex.wrapMode==TextureWrapMode.Clamp,"palette ownership and sampler");
                Check(tex.pixels.SequenceEqual(Livery.Palette(selection.house,glow)),"palette upload");
            }
        }
        return t;
    }
    static void Main() {
        var w=new World(); var home=w.Launch(1,"Corsair",2,12);
        var actors=w.people.Select(h=>Harbor.Create(new[]{"Crew","Officer","Captain"}[h.rank])).ToArray();
        var bodies=actors.Select(a=>MeshOf(a.transform)).ToArray();
        Livery.Fit(null,null,null); Livery.Remove(null); Livery.ClearCache();
        for(int i=0;i<actors.Length;i++) {
            var a=actors[i]; a.layer=6; var h=w.people[i];
            var mounted=Wear(a,h,home); var first=MeshOf(mounted);
            for(int j=0;j<20;j++) {
                h.aboard=j; h.slot=j;
                Check(Wear(a,h,home)==mounted && MeshOf(mounted)==first && a.transform.children.Count==1,"duplicate on repeat");
            }
            h.aboard=0;
        }
        Check(meshes.Count==12 && finishes.Count==1 && maps.Count==2,"watch allocations");
        var hand=w.people[1]; var actor=actors[1]; var old=Badge(actor); var shared=MeshOf(old); var flag=Paint(old);
        var twin=Harbor.Create("Officer"); var copy=Wear(twin,hand,home);
        Check(copy!=old && MeshOf(copy)==shared && Paint(copy)==flag,"independent actors sharing cache");
        var prize=new Ship{id=2,leader=3}; hand.aboard=2;
        Check(Paint(Wear(actor,hand,prize))==flag,"boarding target");
        hand.aboard=0; hand.ship=2;
        Check(Paint(Wear(actor,hand,prize))!=flag && MeshOf(old)==shared,"fleet change");
        prize.leader=1; Check(Paint(Wear(actor,hand,prize))==flag,"appointed prize");
        hand.rebel=true; Check(Paint(Wear(actor,hand,prize))!=flag,"mutiny");
        hand.rebel=false; hand.ship=1; hand.Promote(2);
        Check(Wear(actor,hand,null)==old && MeshOf(old)!=shared,"promotion");
        hand.Promote(1); Check(MeshOf(Wear(actor,hand,null))==shared,"demotion");
        Livery.Remove(actor); Livery.Remove(actor);
        Check(!Badge(actor) && !old.gameObject.activeSelf && old.gameObject.destroyRequests==1,"same-frame detachment");
        Check(Wear(actor,hand,home)!=old && MeshOf(copy)==shared && shared.destroyRequests==0,"same-frame refit");
        foreach(var invalid in new[]{null,new Hand{rank=-1},new Hand{rank=3}}) {
            Livery.Fit(twin,invalid,home); Check(!Badge(twin),"invalid rank removal"); Wear(twin,hand,home);
        }
        var mountedTwin=Badge(twin);
        for(int i=0;i<3000;i++) {
            var s=new Ship{id=i+1}; var who=new Hand{id=137*i-10000,rank=i%3,ship=s.id};
            Check(Wear(twin,who,s)==mountedTwin,"refit rebuilt node");
        }
        Check(meshes.Count==96 && finishes.Count==13 && maps.Count==26,"unbounded or unreachable cache");
        Check(Finish.Blank.maps.Count==0 && !Finish.Blank.validated,"mutated shared Finish");
        for(int i=0;i<actors.Length;i++) {
            var a=actors[i]; Livery.Remove(a);
            Check(!Badge(a) && MeshOf(a.transform)==bodies[i] && a.GetComponent<MeshRenderer>().sharedMaterials.Length>0,"body mutation");
        }
        Livery.Remove(twin);
        var owned=meshes.Cast<Obj>().Concat(finishes).Concat(maps).ToList();
        Check(owned.All(asset=>asset.destroyRequests==0),"detaching one actor freed a shared asset");
        Livery.ClearCache(); Livery.ClearCache();
        Check(owned.All(asset=>asset.destroyRequests==1),"duplicate or missing deferred Destroy");
        Check(bodies.All(b=>b.destroyRequests==0) && Finish.Blank.destroyRequests==0,"borrowed assets destroyed");
        var again=Wear(actor,hand,home);
        Check(MeshOf(again)!=shared && Paint(again)!=flag,"stale entry on restart");
        Livery.Remove(actor); Livery.ClearCache();
        Console.WriteLine($"PASS: Unity API recorder: actual Harbor/Livery, role, fleet, mutiny, 3,000 refits, {owned.Count} owned assets scheduled once, restart.");
    }
}
