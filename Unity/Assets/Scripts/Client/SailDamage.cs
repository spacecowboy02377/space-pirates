using System;
using System.Collections.Generic;
using UnityEngine;
using Obj=UnityEngine.Object;
namespace Solar {
    // Tear a local copy of a curtain, never the template shared by all ships of the same class.
    sealed class SailDamage : IDisposable {
        sealed class Piece {
            public MeshFilter filter;public Mesh clean,torn;public Area zone;
        }
        readonly List<Piece> sheets=new List<Piece>();
        readonly Dictionary<int,Vector3> anchors=new Dictionary<int,Vector3>();
        public Vector3 Point(Breach b)=>anchors.TryGetValue(b.id,out var pt)?pt:StageKit.P(b.at);
        int revision;
        public SailDamage(Transform parent){
            foreach(var mf in parent.GetComponentsInChildren<MeshFilter>(true)){
                if(!mf.name.StartsWith("Curtain",StringComparison.OrdinalIgnoreCase)||mf.sharedMesh==null||!mf.sharedMesh.isReadable)continue;
                var child=mf.transform;while(child.parent!=parent&&child.parent!=null)child=child.parent;
                sheets.Add(new Piece{filter=mf,clean=mf.sharedMesh,zone=child.name=="ForeSail"?Area.ForeSail:Area.AftSail});
            }
        }
        static void Clear(Piece a){
            if(a.torn==null)return;
            if(a.filter!=null&&a.clean!=null)a.filter.sharedMesh=a.clean;
            Obj.Destroy(a.torn);a.torn=null;
        }
        // Rank vertex, edge and face candidates relative to the impact. Rounding
        // back to ship coordinates before scoring can pick the wrong seam edge.
        static Vector3 Offset(Vector3 p,Vector3 a,Vector3 b,Vector3 c){
            var ab=b-a;var ac=c-a;var ap=p-a;
            float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);
            if(d1<=0&&d2<=0)return ap;
            var bp=p-b;
            float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp);
            if(d3>=0&&d4<=d3)return bp;
            float vc=d1*d4-d3*d2;
            if(vc<=0&&d1>=0&&d3<=0)return ap-ab*(d1/(d1-d3));
            var cp=p-c;
            float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp);
            if(d6>=0&&d5<=d6)return cp;
            float vb=d5*d2-d1*d6;
            if(vb<=0&&d2>=0&&d6<=0)return ap-ac*(d2/(d2-d6));
            float va=d3*d6-d5*d4;
            if(va<=0&&d4>=d3&&d5>=d6)return bp-(c-b)*((d4-d3)/(d4-d3+d5-d6));
            float inv=1/(va+vb+vc);
            return ap-ab*(vb*inv)-ac*(vc*inv);
        }
        static bool Punctured(Vector3 centre,float radius,float outerSq,Vector3 x,Vector3 y,Vector3 z){
            // Reverse skins keep the first knot and swap the other two. Keep
            // the sum symmetric; index noise also changes after another tear.
            var mid=(x+(y+z))/3;
            float d2=(mid-centre).sqrMagnitude;
            if(d2<radius*radius)return true;
            float reach2=Math.Max((mid-x).sqrMagnitude,Math.Max((mid-y).sqrMagnitude,(mid-z).sqrMagnitude));
            if(d2<outerSq){
                float over=MathF.Sqrt(d2)-radius;
                if(9*over*over<reach2)return true;
            }
            // A long face can cover the actual contact well beyond its centroid.
            return d2<=reach2+.001f&&Offset(centre,x,y,z).sqrMagnitude<1e-8f;
        }
        public void Apply(World w,int id){
            int hash=0;foreach(var b in w.holes)if(b.ship==id&&b.zone>=Area.ForeSail)hash=unchecked(hash*31+b.id);
            if(hash==revision)return;revision=hash;anchors.Clear();
            foreach(var a in sheets)Clear(a);
            foreach(var b in w.holes){
                if(b.ship!=id||b.zone<Area.ForeSail)continue;
                Piece best=null;float min=float.MaxValue;Vector3 centre=Vector3.zero;
                // Fleet and FleetLOD both bake vertices in ship-local metres.
                // Use the clean mesh, never last frame's pitch, split or flutter.
                Vector3 target=StageKit.P(b.at);
                foreach(var a in sheets){
                    if(a.zone!=b.zone)continue;
                    var p=a.clean.vertices;var f=a.clean.triangles;
                    for(int i=0;i<f.Length;i+=3){
                        var delta=Offset(target,p[f[i]],p[f[i+1]],p[f[i+2]]);
                        float score=delta.sqrMagnitude;
                        if(score<min){best=a;min=score;centre=target-delta;}
                    }
                }
                if(best==null)continue;
                anchors[b.id]=centre;
                if(best.torn==null){best.torn=Obj.Instantiate(best.clean);best.filter.sharedMesh=best.torn;}
                var m=best.torn;var vertices=m.vertices;
                // Flight's physical aperture. Below the coarse cloth's half-span
                // (~1.7 m), include up to a third of the face reach in the rim,
                // capped at one scorch band. Do not enlarge well-resolved holes.
                float radius=.86f+b.loss*.044f;
                float outer=Math.Min(1.7f,radius+.25f);
                for(int n=0;n<m.subMeshCount;n++){
                    var src=m.GetTriangles(n);var dst=new List<int>(src.Length);
                    for(int j=0;j<src.Length;j+=3){
                        var x=vertices[src[j]];var y=vertices[src[j+1]];var z=vertices[src[j+2]];
                        if(Punctured(centre,radius,outer*outer,x,y,z))continue;
                        dst.Add(src[j]);dst.Add(src[j+1]);dst.Add(src[j+2]);
                    }
                    m.SetTriangles(dst,n,false);
                }
            }
        }
        public void Dispose(){foreach(var a in sheets)Clear(a);}
    }
}
