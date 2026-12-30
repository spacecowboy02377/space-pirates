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
        static void Clear(Piece a){if(a.torn!=null){a.filter.sharedMesh=a.clean;Obj.Destroy(a.torn);a.torn=null;}}
        // Closest point in the triangle's vertex, edge or face region. A nearest
        // knot can be metres from an impact on the lighter distant sheets.
        static Vector3 Closest(Vector3 p,Vector3 a,Vector3 b,Vector3 c){
            var ab=b-a;var ac=c-a;
            float d1=Vector3.Dot(ab,p-a),d2=Vector3.Dot(ac,p-a);
            if(d1<=0&&d2<=0)return a;
            float d3=Vector3.Dot(ab,p-b),d4=Vector3.Dot(ac,p-b);
            if(d3>=0&&d4<=d3)return b;
            float vc=d1*d4-d3*d2;
            if(vc<=0&&d1>=0&&d3<=0)return a+ab*(d1/(d1-d3));
            float d5=Vector3.Dot(ab,p-c),d6=Vector3.Dot(ac,p-c);
            if(d6>=0&&d5<=d6)return c;
            float vb=d5*d2-d1*d6;
            if(vb<=0&&d2>=0&&d6<=0)return a+ac*(d2/(d2-d6));
            float va=d3*d6-d5*d4;
            if(va<=0&&d4>=d3&&d5>=d6)return b+(c-b)*((d4-d3)/(d4-d3+d5-d6));
            float inv=1/(va+vb+vc);
            return a+ab*(vb*inv)+ac*(vc*inv);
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
                        var q=Closest(target,p[f[i]],p[f[i+1]],p[f[i+2]]);
                        float score=(q-target).sqrMagnitude;
                        if(score<min){best=a;min=score;centre=q;}
                    }
                }
                if(best==null)continue;
                anchors[b.id]=centre;
                if(best.torn==null){best.torn=Obj.Instantiate(best.clean);best.filter.sharedMesh=best.torn;}
                var m=best.torn;var vertices=m.vertices;
                for(int n=0;n<m.subMeshCount;n++){
                    var src=m.GetTriangles(n);var dst=new List<int>();
                    for(int j=0;j<src.Length;j+=3){
                        var x=vertices[src[j]];var y=vertices[src[j+1]];var z=vertices[src[j+2]];
                        var pos=(x+y+z)/3;
                        float radius=.78f+b.loss*.043f+.22f*Mathf.Sin(j*1.7f);
                        if(Vector3.SqrMagnitude(pos-centre)<radius*radius)continue;
                        // A coarse triangle can cover the puncture even with its
                        // centroid outside the ragged radius. Open both skins.
                        if((Closest(centre,x,y,z)-centre).sqrMagnitude<1e-8f)continue;
                        dst.Add(src[j]);dst.Add(src[j+1]);dst.Add(src[j+2]);
                    }
                    m.SetTriangles(dst,n,false);
                }
            }
        }
        public void Dispose(){foreach(var a in sheets)Clear(a);}
    }
}
