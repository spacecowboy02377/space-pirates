using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static System.MathF;
using static Solar.StageKit;
using static UnityEngine.Vector3;

namespace Solar {
    // One crossing, not one pair of lines per hand. Never retain a ship across snapshots.
    internal sealed class Grapnels {
        const int Segments=18;
        const int Cable=0, Brass=1, Iron=2, Fire=3;

        struct Pose {
            internal Vector3 center,up,forward,starboard,foot,eye,outward;
            Vector4 rail;
            int design;

            internal bool Set(Ship s,Func<int,Transform> resolve){
                // Shipyard rail centres: x at z=.5 and 7.5, height, alternate x at z=-5.
                design=s.design;
                switch(design){
                    case 2: rail=new Vector4(4.493f,4.163f,2.87f,4.492f);break;
                    case 5: rail=new Vector4(4.072f,3.796f,2.77f,4.201f);break;
                    case 10:rail=new Vector4(4.836f,4.35f,3.05f,4.961f);break;
                    case 24:rail=new Vector4(4.71f,4.433f,3.22f,4.757f);break;
                    default:return false;
                }
                if(resolve!=null)return FromRoot(resolve(s.id));
                center=P(s.p);starboard=P(s.Right());up=P(s.Up());forward=P(s.f).normalized;
                return starboard.sqrMagnitude>.9f;
            }
            // Isolate the engine-backed accessors from the pure snapshot path.
            bool FromRoot(Transform t){
                if(t==null||!t.gameObject.activeInHierarchy)return false;
                center=t.position;starboard=t.right;up=t.up;forward=t.forward;return true;
            }
            internal void Mount(Vector3 ray,int lane,int layout){
                // Looking along the keel, take one rail each. On a broadside, straddle boarding Z=4.
                float x=Dot(starboard,ray),z=Dot(forward,ray);
                bool axial=Abs(x)<(layout==2?3:10.5f);
                int side=axial?lane*(z<0?-1:1):(x<0?-1:1);
                bool fore=axial?z>0:side*lane<0,wide=layout>0&&!axial&&!fore;
                outward=starboard*side;
                foot=center+up*rail.z+forward*(fore?7.5f:wide?-5:.5f)+outward*(fore?rail.y:wide?rail.w:rail.x);
                eye=foot+up*.19f+outward*(axial&&!fore?1.52f:1.11f);
            }
            // The clearance shortfall divided by the parabolic weight is a lower bound on
            // the required bow. Allow for the high stern, trident, batteries and lower wings.
            internal float Clearance(Vector3 start,Vector3 span,Vector3 bend){
                var p=start-center;
                float x=Dot(outward,p),y=Dot(up,p),z=Dot(forward,p);
                float dx=Dot(outward,span),dy=Dot(up,span),dz=Dot(forward,span);
                float bx=Dot(outward,bend),by=Dot(up,bend),bz=Dot(forward,bend),need=0;
                for(int i=0;i<=Segments;i++){
                    float t=(float)i/Segments,u=4*t*(1-t),station=z+dz*t+bz*u;
                    if(station< -23||station>(design==10?35:28))continue;
                    float height=y+dy*t+by*u;
                    float width=station< -9?6.72f:rail.x+.76f-.101f*Max(0,station-4);
                    if(station>18)width=design==10?4.87f:station>22?1.35f:3.1f;
                    else if(height>4.25f)width=8.4f;
                    else if(height<-.98f&&design==2)width=11.45f;
                    else if(height<2.12f)width=Max(width,6.55f-.114f*Max(0,station));
                    need=Max(need,(width-(x+dx*t+bx*u))/Max(.001f,u));
                }
                return need;
            }
        }

        internal sealed class Frame {
            internal Func<int,Transform> resolve;
            internal readonly List<Vector3> vertices=new List<Vector3>(600);
            internal readonly List<int>[] faces={new List<int>(1024),new List<int>(512),new List<int>(192),new List<int>(160)};
            Pose a,b;
            int source,target;
            float clock;

            static Ship ById(World w,int id){foreach(var ship in w.ships)if(ship.id==id)return ship;return null;}
            bool Crossing(World w,Ship s,Hand h){
                if(s.docked||h.hp<=0||h.exiled||!(h.room==Room.Helm||h.room==Room.Deck||h.room==Room.Boarding))return false;
                foreach(var p in w.people){
                    if(p.aboard==0||p.exiled||p.hp<=0||p.ship!=s.id&&p.aboard!=s.id)continue;
                    if(h.aboard!=0&&(p.ship!=h.ship||p.aboard!=h.aboard))continue;
                    var from=ById(w,p.ship);var to=ById(w,p.aboard);
                    if(!w.CanBoard(from,to))continue;
                    if(!a.Set(from,resolve)||!b.Set(to,resolve))return false;
                    var ray=b.center-a.center;
                    if(!(ray.sqrMagnitude>20*20&&ray.sqrMagnitude<70*70&&Abs(Dot(ray,(a.up+b.up).normalized))<ray.magnitude*.45f))return false;
                    if(source!=from.id||target!=to.id)clock=0;
                    source=from.id;target=to.id;return true;
                }
                return false;
            }
            void Clear(){vertices.Clear();foreach(var f in faces)f.Clear();}
            internal void Reset(){source=target=0;clock=0;Clear();}
            internal bool Build(World w,Ship s,Hand h,float dt){
                if(!Crossing(w,s,h)){Reset();return false;}
                clock=(clock+Min(.15f,Max(0,dt)))%2.45f;
                var ray=b.center-a.center;
                // Wider sockets give an oblique approach another chance. Suppress both
                // if the hulls overlap too far for a clear pair of cables.
                for(int layout=0;layout<3;layout++){
                    Clear();
                    a.Mount(ray,-1,layout);b.Mount(-ray,1,layout);
                    if(!Line(clock/.78f))continue;
                    a.Mount(ray,1,layout);b.Mount(-ray,-1,layout);
                    if(Line((clock-.075f)/.78f))return true;
                }
                Clear();return false;
            }
            void Rod(Vector3 start,Vector3 end,Vector3 guide,float r,float s,int tint){
                var axis=end-start;var radial=Cross(guide,axis).normalized;var normal=Cross(axis,radial).normalized;
                int first=vertices.Count;var f=faces[tint];
                for(int k=0;k<4;k++){
                    var n=(k%2==0?radial:normal)*(k<2?1:-1);
                    vertices.Add(start+n*r);vertices.Add(end+n*s);
                    int i=first+2*k,j=first+2*((k+1)%4);
                    f.Add(i);f.Add(j);f.Add(j+1);f.Add(i);f.Add(j+1);f.Add(i+1);
                }
            }
            void Fitting(in Pose p,bool hook){
                var d=p.eye-p.foot;
                Rod(p.foot,p.eye,p.up,.28f,.14f,Iron);
                Rod(p.foot+d*.07f,p.foot+d*.29f,p.up,.31f,.29f,Brass);
                Rod(p.foot+d*.59f,p.foot+d*.77f,p.up,.245f,.22f,Cable);
                Rod(p.foot+d*.84f,p.eye+p.outward*.12f,p.up,.225f,.095f,Brass);
                if(!hook)return;
                for(int side=-1;side<=1;side+=2){
                    var shoulder=p.foot+p.forward*(.43f*side)+p.up*.22f;
                    Rod(p.eye,shoulder,p.up,.085f,.135f,Brass);
                    Rod(shoulder,shoulder-p.outward*.31f-p.up*.43f-p.forward*(.1f*side),p.forward,.155f,0,Brass);
                    var pin=shoulder+p.up*.13f;
                    Rod(shoulder-p.up*.12f,pin,p.forward,.196f,.183f,Iron);
                    Rod(pin,shoulder+p.up*.222f,p.forward,.183f,0,Brass);
                }
            }
            bool Line(float phase){
                var span=b.eye-a.eye;float length=span.magnitude;
                var bend=-a.up*Min(.94f,length*.031f);
                for(int pass=0;pass<2;pass++){
                    float left=a.Clearance(a.eye,span,bend),right=b.Clearance(a.eye,span,bend);
                    if(left+right<.001f)break;
                    bend+=a.outward*left+b.outward*right;
                    if(bend.sqrMagnitude>49)return false;
                }
                if(a.Clearance(a.eye,span,bend)+b.Clearance(a.eye,span,bend)>.02f)return false;
                Vector3 Point(float t)=>a.eye+span*t+bend*(4*t*(1-t));
                var start=a.eye;
                for(int i=1;i<=Segments;i++){
                    var end=Point((float)i/Segments);Rod(start,end,a.up,.102f,.102f,Cable);start=end;
                }
                Fitting(a,false);Fitting(b,true);
                if(phase<=0||phase>=1)return true;
                float unit=Min(.06f,1/length),t=2*unit+(1-4*unit)*phase;
                float r=.37f*Min(1,Min(phase*9,(1-phase)*9));
                Rod(Point(t-1.95f*unit),Point(t-.6f*unit),a.up,.09f,r*.53f,Fire);
                Rod(Point(t-.38f*unit),Point(t),a.up,.1f,r,Fire);
                Rod(Point(t),Point(t+unit),a.up,r,.085f,Fire);
                return true;
            }
        }

        readonly StageKit kit;
        readonly Frame frame=new Frame();
        GameObject item;
        Mesh mesh;
        internal Func<int,Transform> Resolve { set=>frame.resolve=value; }
        internal Grapnels(StageKit kit){this.kit=kit;}
        void Create(){
            mesh=kit.Keep(new Mesh{name="Boarding / grapnels"});mesh.MarkDynamic();
            var cable=Surface("pulse","36ECE0",1.07f);
            item=kit.Part(mesh.name,null,mesh,cable,Vector3.zero,Vector3.one);
            var renderer=item.GetComponent<MeshRenderer>();
            renderer.sharedMaterials=new[]{cable,Surface("pulse","E69746",.47f),Surface("pulse","283F58",.28f),Surface("pulse","FFAA42",1.47f)};
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        void Hide(){
            if(item==null||!item.activeSelf)return;
            item.SetActive(false);mesh.Clear();
        }
        internal void Draw(World w,Ship s,Hand h,float dt){
            if(!frame.Build(w,s,h,dt)){Hide();return;}
            if(item==null)Create();
            mesh.Clear();mesh.SetVertices(frame.vertices);mesh.subMeshCount=frame.faces.Length;
            for(int i=0;i<frame.faces.Length;i++)mesh.SetTriangles(frame.faces[i],i,false);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            if(!item.activeSelf)item.SetActive(true);
        }
        internal void Reset(){frame.Reset();Hide();}
    }
}
