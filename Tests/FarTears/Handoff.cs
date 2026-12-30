// Craft, including its actual Draw/Rig/Wound, is compiled from the frozen CombatArt.
using System;
using System.Linq;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace Solar {
    public sealed partial class OrbitalStage {
        // As in web.mjs, ignore world pose. Everything measured is ship-local.
        static void Pose(Transform root, Ship ship, float dt) { }

        static Mesh[] Tier(int design,bool far)=>FleetMesh.Create(design,far).transform
            .GetComponentsInChildren<MeshFilter>(true).Select(m=>m.sharedMesh).ToArray();

        static void Check(Transform root,Mesh[] templates,Probe.Cut expected,string label){
            var model=root.children.Single();
            var meshes=model.GetComponentsInChildren<MeshFilter>(true);
            if(!root.gameObject.activeSelf||!model.gameObject.activeSelf||meshes.Length!=templates.Length)
                throw new Exception(label+": missing or wrong active tier");
            int torn=0;
            for(int i=0;i<meshes.Length;i++){
                var m=meshes[i];var clean=templates[i];var live=m.sharedMesh;
                if(m.name!=clean.name||live.dead||!m.transform.parent.gameObject.activeSelf)
                    throw new Exception(label+": inactive or misplaced mesh");
                if(expected==null||!expected.removed.TryGetValue(m.name,out var faces)){
                    if(live!=clean)throw new Exception(label+": unrelated mesh changed");
                    continue;
                }
                torn++;
                if(!live.owned||!live.vertices.SequenceEqual(clean.vertices)||!live.uv.SequenceEqual(clean.uv)
                    ||!Probe.Removed(clean.triangles,live.triangles).SequenceEqual(faces))
                    throw new Exception(label+": live cut disagrees with independent tier");
            }
            if(torn!=(expected?.removed.Count??0)||Obj.live!=torn)throw new Exception(label+": missing cut or leaked tier");
        }

        internal static int Handoff(Probe.Trial[] trials,int[] ranges,Probe.Level near,Probe.Level far){
            var first=trials.First();
            var ship=new Ship{id=first.hole.ship,design=first.design,p=first.target,f=first.bow};
            var close=Tier(ship.design,false);var distant=Tier(ship.design,true);
            using var craft=new Craft(new StageKit(),ship,false);
            var root=craft.root;int tested=0;
            foreach(var t in trials){
                var w=new World {frame=t.impact};w.holes.Add(t.hole);
                for(int i=0;i<ranges.Length;i++){
                    int metres=ranges[i];bool useFar=i==1||i==2;
                    int writes=Mesh.writes;
                    craft.Draw(w,ship,0,false,false,metres,metres);
                    string label=t.key+" / "+metres;
                    if(root!=craft.root||Mesh.writes-writes!=(i==2?0:1))
                        throw new Exception(label+": wrong root or index update count");
                    var expected=(useFar?far:near).cuts[t.key];
                    Check(root,useFar?distant:close,expected,label);
                    var a=expected.anchor;
                    if(!craft.Wound(t.hole).Equals(new Vector3(a[0],a[1],a[2])))
                        throw new Exception(label+": repair anchor moved");
                }
                w.holes.Clear();w.frame++;
                craft.Draw(w,ship,0,false,false,289,289);
                Check(root,close,null,t.key+" repair");
                if(!craft.Wound(t.hole).Equals(StageKit.P(t.hole.at)))throw new Exception("Stale anchor after repair");
                tested++;
            }
            return tested;
        }
    }
}
