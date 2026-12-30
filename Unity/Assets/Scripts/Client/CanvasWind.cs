using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static System.MathF;
using Obj=UnityEngine.Object;

namespace Solar {
    // Client only: never bind a mutable mesh as SailDamage's clean template.
    internal sealed class CanvasWind : IDisposable {
        const float Limit=.18f;
        static float Sat(float x)=>Min(1,Max(0,x));
        static float Smooth(float x){x=Sat(x);return x*x*(3-2*x);}

        internal readonly struct Field {
            internal readonly Vector3 wind;
            internal readonly double t;
            internal readonly float seed,scale;
            internal Field(Ship s,int frame,float metres){
                // Keep the fast phase precise through long watches, but sample
                // solar pressure on the simulation's original float clock.
                t=frame/30d;seed=(s.id%101)*.73f;
                var w=Orbit.Wind(s.p,frame*World.Dt);
                wind=new Vector3(V.Dot(w,s.Right()),V.Dot(w,s.Up()),V.Dot(w,s.f));
                scale=Limit*Smooth((180-metres)/80)*(.85f+.15f*Sat(Abs(s.throttle)));
            }
        }

        // rig.py puts several battens between knots: pin both sides of the seam.
        static float Guard(float value,float line,int steps)=>Smooth((Abs(value-line)-1f/steps)*9);
        static float Weight(string name,float u,float v){
            float w=Smooth(Min(u,1-u)*5)*Smooth(Min(v,1-v)*4);
            if(name.StartsWith("Curtain_Wing",StringComparison.Ordinal))return w*Guard(u,.53f,15)*Guard(v,.46f,12);
            switch(name){
                case "Curtain_Moonwake":case "Curtain_Topsail":case "Curtain_Royals":
                    return w*Guard(Min(u,1-u),.19f,24);
                case "Curtain_PixelSkull":case "Curtain_StaticCrown":case "Curtain_Violet":case "Curtain_Flash":case "Curtain_Afterimage":
                    return w*Guard(Min(u,1-u),.075f,40);
            }
            bool torn=name=="Curtain_AmberKnife"||name=="Curtain_SunShred";
            int steps=torn?33:24;
            w*=Guard(u,.455f,steps)*Guard(u,.72f,steps);
            return torn?w*Guard(v,.32f,28)*Guard(v,.672f,28):w;
        }

        // One primary front skin, then a reversed copy, then optional detached
        // Shearwater streamers. Never assume that half the entire batch is a face.
        internal sealed class Panel {
            struct ModeShape {internal float weight,sa,ca,sb,cb,span,pin;}
            readonly Vector3[] rest;
            readonly ModeShape[] modes;
            readonly int count,end;
            readonly int[] indices;
            readonly Vector3 axis;
            readonly float phase;
            internal readonly Area zone;
            internal readonly Vector3[] Points,Normals;
            internal Panel(string name,Area zone,Vector3[] p,Vector3[] normal,Vector2[] uv,int[] triangles){
                this.zone=zone;rest=p;
                int n=1;while(n<p.Length&&!p[n].Equals(p[0]))n++;
                if(n*2>p.Length||normal.Length!=p.Length||uv.Length!=p.Length)return;
                for(int i=0;i<n;i++)if(!p[i].Equals(p[n+i]))return;
                count=n;Points=(Vector3[])p.Clone();Normals=(Vector3[])normal.Clone();modes=new ModeShape[n];
                var incidence=new byte[n];
                for(;end<triangles.Length&&triangles[end]<n;end++){
                    int j=end;
                    int a=triangles[j],b=triangles[j%3==2?j-2:j+1];incidence[a]++;
                    float length=(p[a]-p[b]).magnitude;
                    modes[a].span=Max(modes[a].span,length);modes[b].span=Max(modes[b].span,length);
                }
                var sum=Vector3.zero;
                for(int i=0;i<n;i++){
                    sum+=normal[i];
                    if(incidence[i]!=6)continue; // includes broken digital edges and authored holes
                    float u=uv[i].x,v=uv[i].y;
                    float a=6.3f*u+3.48f*v+.17f*p[i].z,b=11.45f*u-8.37f*v+.12f*p[i].y;
                    modes[i]=new ModeShape{weight=Weight(name,u,v),sa=Sin(a),ca=Cos(a),sb=Sin(b),cb=Cos(b),span=modes[i].span,pin=1};
                }
                indices=new int[end];Array.Copy(triangles,indices,end);
                Fix(AimFace(name));
                axis=sum.normalized;Silhouette();ProtectFaces();
                phase=.23f*p[0].z+.12f*p[0].y+.15f*p[0].x;
            }
            // The three displacements share one axis, so the quadratic cross term
            // vanishes. Bound the remaining signed area change by the worst case
            // at all three knots. Later pins can only reduce the budget.
            void ProtectFaces(){
                for(int i=0;i<end;i+=3){
                    int a=indices[i],b=indices[i+1],c=indices[i+2];
                    var ab=rest[b]-rest[a];var ac=rest[c]-rest[a];
                    var n=Vector3.Cross(ab,ac);var t=Vector3.Cross(n,axis);
                    float u=Vector3.Dot(t,ac),v=Vector3.Dot(t,ab);
                    float worst=Limit*(Abs(u-v)*modes[a].weight+Abs(u)*modes[b].weight+Abs(v)*modes[c].weight);
                    float allowed=.48f*n.sqrMagnitude;
                    if(worst<=allowed)continue;
                    float k=allowed/worst;
                    modes[a].weight*=k;modes[b].weight*=k;modes[c].weight*=k;
                }
            }
            // Convex jibs and wings have interior extrema. Limit the available
            // excursion in 13 opposing pairs of axial and diagonal directions.
            void Silhouette(){
                for(int code=0;code<13;code++){
                    var d=new Vector3(code%3-1,code/3%3-1,code/9-1);
                    float lo=float.MaxValue,hi=float.MinValue;
                    for(int i=0;i<count;i++){
                        float h=Vector3.Dot(d,rest[i]);lo=Min(lo,h);hi=Max(hi,h);
                    }
                    float travel=Max(.00001f,Limit*Abs(Vector3.Dot(d,axis)));
                    for(int i=0;i<count;i++){
                        float h=Vector3.Dot(d,rest[i]);
                        modes[i].weight=Min(modes[i].weight,Max(0,(Min(h-lo,hi-h)-.00001f)/travel));
                    }
                }
            }
            // Art/Anchors/fleet.json: sailHits is a subset of sails. Pin and
            // soften each measured front face exactly once, not twice on primaries.
            internal static int AimFace(string name)=>name switch {
                "Curtain_AmberKnife"=>555, "Curtain_SunShred"=>551,
                "Curtain_Violet"=>818, "Curtain_Flash"=>670, "Curtain_Cache"=>321,
                "Curtain_PixelSkull"=>820, "Curtain_StaticCrown"=>738, "Curtain_Afterimage"=>666,
                "Curtain_Forescythe"=>314, "Curtain_Moonwake"=>310,
                "Curtain_WingForePort" or "Curtain_WingForeStarboard" or
                "Curtain_WingAftPort" or "Curtain_WingAftStarboard"=>165,
                "Curtain_Topsail" or "Curtain_Royals"=>214,
                "Curtain_Jib"=>270, "Curtain_Razor"=>269, "Curtain_Scimitar"=>314, "Curtain_Stiletto"=>218,
                _=>-1
            };
            void Fix(int triangle){
                int j=triangle*3;if(j<0||j+2>=end)return;
                var a=rest[indices[j]];var b=rest[indices[j+1]];var c=rest[indices[j+2]];
                var center=(a+b+c)/3;
                float r=Max((a-center).magnitude,Max((b-center).magnitude,(c-center).magnitude))+.001f;
                for(int i=0;i<count;i++)modes[i].weight*=Smooth((rest[i]-center).magnitude-r);
            }
            internal void ResetPins(){for(int i=0;i<count;i++)modes[i].pin=1;}
            internal void Pin(Vector3 center,float loss){
                // Include the wider WebGL cut, its ragged red edge, travel
                // allowance and each knot's longest incident triangle edge.
                float radius=1.48f+.044f*loss;
                for(int i=0;i<count;i++)modes[i].pin=Min(modes[i].pin,Smooth((rest[i]-center).magnitude-radius-modes[i].span));
            }
            internal void Sample(in Field field,float loss){
                float offset=field.seed+phase,pressure=Max(-1,Min(1,Vector3.Dot(axis,field.wind)));
                float load=pressure*(.22f+.22f*(float)Math.Sin(1.33*field.t-offset))*(1-.8f*loss);
                float roll=(.27f+.12f*Abs(pressure))*(1-.6f*loss),flutter=.16f+.28f*loss;
                double a=3.8*field.t+offset,b=8.7*field.t-1.7*offset;
                float sa=roll*(float)Math.Sin(a),ca=roll*(float)Math.Cos(a),sb=flutter*(float)Math.Sin(b),cb=flutter*(float)Math.Cos(b);
                for(int i=0;i<count;i++){
                    var m=modes[i];
                    float d=field.scale*m.pin*m.weight*(load+sa*m.ca-ca*m.sa+sb*m.cb-cb*m.sb);
                    var p=rest[i];p.x+=axis.x*d;p.y+=axis.y*d;p.z+=axis.z*d;
                    Points[i+count]=Points[i]=p;
                }
                // Rebuild area-weighted shading on the primary front skin only.
                // The two skins must remain coincident even after asymmetric cuts.
                Array.Clear(Normals,0,count);
                for(int j=0;j<end;j+=3){
                    int x=indices[j],y=indices[j+1],z=indices[j+2];
                    var p=Points[x];var q=Points[y];var r=Points[z];
                    float ux=q.x-p.x,uy=q.y-p.y,uz=q.z-p.z,vx=r.x-p.x,vy=r.y-p.y,vz=r.z-p.z;
                    float nx=uy*vz-uz*vy,ny=uz*vx-ux*vz,nz=ux*vy-uy*vx;
                    Normals[x].x+=nx;Normals[x].y+=ny;Normals[x].z+=nz;
                    Normals[y].x+=nx;Normals[y].y+=ny;Normals[y].z+=nz;
                    Normals[z].x+=nx;Normals[z].y+=ny;Normals[z].z+=nz;
                }
                for(int i=0;i<count;i++){
                    var n=Normals[i];float k=1/Sqrt(n.x*n.x+n.y*n.y+n.z*n.z);
                    n.x*=k;n.y*=k;n.z*=k;Normals[i]=n;
                    n.x=-n.x;n.y=-n.y;n.z=-n.z;Normals[i+count]=n;
                }
            }
        }

        sealed class Sheet {
            internal MeshFilter filter;
            internal Mesh clean,source,live;
            internal Area zone;
            internal Panel panel;
            internal void Park(){
                if(live!=null&&filter!=null&&filter.sharedMesh==live)filter.sharedMesh=source;
            }
            internal void Release(){
                if(live==null)return;
                Park();Obj.Destroy(live);live=source=null;
            }
            internal bool Bind(){
                var next=filter.sharedMesh;
                if(next==live)return false;
                if(live!=null&&next!=null&&next==source){filter.sharedMesh=live;return false;}
                Release();
                if(next==null||!next.isReadable||next.vertexCount!=clean.vertexCount)return false;
                panel??=new Panel(clean.name,zone,clean.vertices,clean.normals,clean.uv,clean.triangles);
                if(panel.Points==null)return false;
                // SailDamage swaps in its own index cut on a revision. Clone
                // THAT mesh, leaving both the clean and the torn sources alone.
                source=next;live=Obj.Instantiate(source);live.MarkDynamic();
                var box=clean.bounds;box.Expand(Limit*2);live.bounds=box;
                filter.sharedMesh=live;return true;
            }
        }
        readonly List<Sheet> sheets=new List<Sheet>();
        readonly SailDamage damage;
        int frame=-1,observed=-1,bridge,revision;
        float elapsed;
        bool disposed,parked;
        public CanvasWind(Transform root,SailDamage damage){
            this.damage=damage;
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true)){
                var clean=filter.sharedMesh;
                if(clean==null||!clean.isReadable||!clean.name.StartsWith("Curtain_",StringComparison.Ordinal))continue;
                var part=filter.transform;while(part.parent!=root&&part.parent!=null)part=part.parent;
                if(part.name!="ForeSail"&&part.name!="AftSail")continue;
                sheets.Add(new Sheet{filter=filter,clean=clean,zone=part.name=="ForeSail"?Area.ForeSail:Area.AftSail});
            }
        }
        // Replaces the old tears.Apply call; the caller still owns SailDamage.
        public void Update(World w,Ship ship,float metres,float dt=0){
            if(disposed)return;
            damage.Apply(w,ship.id);
            if(!(metres<180)||ship.Lost()){
                // Restore the clean or cut mesh at 180 m. Keep the private copy
                // warm across threshold jitter, but not on LOD / wreck handoff.
                bool evict=!(metres<=220)||ship.Lost();
                if(frame>=0||parked&&evict){
                    foreach(var sheet in sheets){
                        if(evict){sheet.Release();sheet.panel=null;}
                        else sheet.Park();
                    }
                    parked=!evict;
                }
                frame=observed=-1;return;
            }
            parked=false;
            int next=0;float fore=0,aft=0;
            foreach(var b in w.holes)if(b.ship==ship.id&&b.zone>=Area.ForeSail){
                next=unchecked(next*31+b.id);
                if(b.zone==Area.ForeSail)fore+=b.loss;else aft+=b.loss;
            }
            // Fill only the missing ticks between 10 Hz peer snapshots. Hold
            // after two ticks; never loop over elapsed time on a stalled draw.
            bool fresh=observed!=w.frame;
            if(fresh){
                bridge=observed<0?0:Math.Max(0,Math.Min(2,w.frame-observed-1));
                observed=w.frame;elapsed=0;
            }else if(dt>0)elapsed=Min(bridge,elapsed+dt*30);
            int sample=observed+(int)(elapsed+.0001f);
            if(!fresh&&frame==sample&&next==revision)return;
            var field=new Field(ship,sample,metres);
            foreach(var sheet in sheets){
                bool changed=sheet.Bind();if(sheet.live==null)continue;
                if(changed||next!=revision){
                    sheet.panel.ResetPins();
                    foreach(var b in w.holes)if(b.ship==ship.id&&b.zone==sheet.zone)sheet.panel.Pin(damage.Point(b),b.loss);
                }
                sheet.panel.Sample(field,Sat((sheet.zone==Area.ForeSail?fore:aft)/55));
                var p=sheet.panel.Points;
                sheet.live.SetVertices(p,0,p.Length,MeshUpdateFlags.DontRecalculateBounds);
                sheet.live.SetNormals(sheet.panel.Normals,0,p.Length,MeshUpdateFlags.DontRecalculateBounds);
            }
            frame=sample;revision=next;
        }
        public void Dispose(){
            foreach(var sheet in sheets)sheet.Release();
            sheets.Clear();disposed=true;
        }
    }
}
