using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static System.MathF;
using Obj=UnityEngine.Object;

namespace Solar {
    internal sealed class Berth : IDisposable {
        internal enum Signal { Dark, Standby, Moored, Approach, Clear, Barred }
        const float Sixth=PI/3;

        // World.Act / World.Dock, without executing an order or changing the snapshot.
        internal static Signal Read(World w,Ship s,Hand self) {
            if(self.room==Room.Cabin||self.room==Room.Market||self.aboard!=0||self.ship!=s.id||self.hp<=0||self.exiled||s.Lost())return Signal.Dark;
            if(s.docked)return Signal.Moored;
            if(s.combat>0||s.mode!=Mode.Sailing)return Signal.Barred;
            foreach(var p in w.people)if(p.aboard==s.id||p.ship==s.id&&p.aboard!=0)return Signal.Barred;
            if(!World.Helm(self,s))return Signal.Standby;
            return V.Distance(s.p,Orbit.Port())<=99?Signal.Clear:Signal.Approach;
        }
        // The port flashes for everyone. Only the captain at the helm sees a projected approach lane.
        internal static bool ShowGate(Signal signal,Hand self,float distance)=>
            self.room==Room.Helm&&self.rank==2&&distance>=1&&
            (signal==Signal.Barred||signal==Signal.Approach||signal==Signal.Clear);
        internal static Vector3 Tint(Signal signal)=>signal switch {
            Signal.Standby=>new Vector3(.95f,.46f,.13f),Signal.Moored=>new Vector3(1.5f,1.08f,.53f),
            Signal.Approach=>new Vector3(3.1f,1.17f,.12f),Signal.Clear=>new Vector3(.036f,3.7f,2.35f),
            Signal.Barred=>new Vector3(4.4f,.055f,.035f),_=>default
        };

        internal sealed class Batch {
            internal readonly List<Vector3> pos=new List<Vector3>();
            internal readonly List<int> indices=new List<int>();
            internal readonly List<Vector2> uv=new List<Vector2>();
            internal void Face(Vector3 a,Vector3 b,Vector3 c,Vector3? d=null,float phase=0,float row=.25f) {
                int k=pos.Count;pos.Add(a);pos.Add(b);pos.Add(c);
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);
                if(d.HasValue){pos.Add(d.Value);indices.Add(k);indices.Add(k+2);indices.Add(k+3);}
                for(int i=k;i<pos.Count;i++)uv.Add(new Vector2(phase,row));
            }
            internal Mesh Bake(List<Mesh> owned,bool moving=false) {
                var mesh=new Mesh();owned.Add(mesh);mesh.name="Moonside / berth";
                if(moving)mesh.MarkDynamic();
                mesh.SetVertices(pos);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();if(!moving)mesh.UploadMeshData(true);return mesh;
            }
        }

        // One foot on each chamfered rail cap from Art/Harbor/anchorage.py:slip.
        // Secondary slips scale all three dimensions about the collar, not the origin.
        internal static Batch[] Furniture() {
            var blue=new Batch();var gold=new Batch();var light=new Batch();
            for(int j=0;j<6;j++)for(int side=-1;side<=1;side+=2) {
                float a=j*Sixth,ca=Cos(a),sa=Sin(a),size=j!=0?.79f:1.08f;
                float x=side*7.5f*(j!=0?.79f:1),y=.46f-2.655f*(j!=0?.87f:1),z=43.74f+9.42f*(j!=0?.71f:1);
                Vector3 Point(int i,float h,float r,float ox,float oz) {
                    float angle=(i+.5f)*PI/4,u=x+size*(ox+r*Sin(angle)),v=z+size*(oz+r*Cos(angle));
                    return new Vector3(ca*u+sa*v,y+size*h,ca*v-sa*u);
                }
                void Band(Batch to,float low,float r,float high,float t,float ox=0,float oz=0) {
                    for(int i=0;i<8;i++) {
                        var p=Point(i,low,r,ox,oz);var q=Point(i+1,low,r,ox,oz);
                        var b=Point(i+1,high,t,ox,oz);var c=Point(i,high,t,ox,oz);
                        if(r==0)to.Face(p,b,c);else to.Face(p,q,b,t!=0?c:(Vector3?)null);
                    }
                }
                Band(blue,0,.58f,.33f,.58f);Band(gold,.33f,.58f,.53f,.36f);Band(blue,.53f,.36f,1.04f,.24f);
                Band(gold,1.04f,.24f,1.39f,.92f);Band(blue,1.39f,.92f,1.62f,.92f);Band(gold,1.62f,.92f,1.7f,.63f);
                Band(light,1.7f,.63f,2.04f,.69f);Band(blue,2.04f,.69f,2.15f,.69f);Band(light,2.15f,.69f,3.35f,.59f);
                for(int dx=-1;dx<=1;dx+=2)for(int dz=-1;dz<=1;dz+=2)Band(gold,1.62f,.078f,3.46f,.067f,dx*.49f,dz*.49f);
                Band(blue,3.35f,.59f,3.42f,1);Band(gold,3.42f,1,3.59f,1);Band(blue,3.59f,1,4.2f,.24f);
                Band(gold,4.2f,.24f,4.43f,.13f);Band(light,4.43f,.13f,4.65f,.25f);Band(light,4.65f,.25f,5.09f,0);
            }
            return new[]{blue,gold,light};
        }

        // Only the light rotates onto the inbound bearing. The open crescents sit on
        // the 99 m docking sphere; the last directional marks end OUTSIDE the gate.
        internal static Batch Gate(bool barred) {
            var batch=new Batch();
            void Beam(Vector3 p,Vector3 q,float w,float t,float phase) {
                var d=q-p;var u=new Vector3(d.y,-d.x,0).normalized;
                var v=Vector3.Cross(u,d).normalized*.19f;
                var a=p-u*w+v;var b=p+u*w+v;var c=q+u*t+v;var e=q-u*t+v;
                var f=p-u*w-v;var g=p+u*w-v;var h=q+u*t-v;var k=q-u*t-v;
                void Face(Vector3 l,Vector3 m,Vector3 n,Vector3 o)=>batch.Face(l,m,n,o,phase,barred?.25f:.75f);
                Face(a,b,c,e);Face(g,f,k,h);Face(b,g,h,c);Face(f,a,e,k);Face(f,g,b,a);Face(e,c,h,k);
            }
            for(int side=-1;side<=1;side+=2) {
                Vector3 Sphere(float x,float y)=>new Vector3(side*x,y,Sqrt(99*99-x*x-y*y));
                Vector3 Arc(float t)=>Sphere(14.3f+7*Cos(t),4.8f+16.2f*Sin(t));
                for(int i=0;i<20;i++) {
                    float t=(i-9.5f)*.145f,power=1-Abs(t)/1.45f;
                    float width=.14f+.38f*power,phase=.36f+.49f*power;
                    Beam(Arc(t-.063f),Arc(t+.063f),width,width,phase);
                    if(i%4==1||i%4==2) {
                        float x=14.3f+7*Cos(t),y=4.8f+16.2f*Sin(t);
                        Beam(Sphere(x+.94f,y),Sphere(x+1.54f,y),.105f,.105f,phase);
                    }
                }
                for(int sign=-1;sign<=1;sign+=2) {
                    var far=Sphere(28,4.8f+sign*2.55f);var near=Sphere(23.9f,4.8f-(barred?sign*2.55f:0));
                    Beam(near,far,.48f,barred?.48f:.23f,.88f);
                }
                for(int i=0;i<3;i++) {
                    float x=side*(20+i*2.7f),z=110+i*13,phase=.26f-i*.11f;
                    Vector3 Point(float y,float d=0)=>new Vector3(x,y,z+d);
                    Beam(Point(-4.25f),Point(-2.4f),.09f,.83f,phase);Beam(Point(-2.4f),Point(-.55f),.83f,.09f,phase);
                    Beam(Point(-5.75f),Point(-4.8f),.08f,.26f,phase);
                    if(!barred)for(int sign=-1;sign<=1;sign+=2)Beam(Point(-2.4f,1),Point(-2.4f+sign*1.35f,5.7f),.23f,.08f,phase-.035f);
                }
            }
            return batch;
        }
        // Pivot the light banks apart for a vessel lying abeam. Rotation keeps
        // every point on its original radius, including the 99 m threshold.
        internal static float Opening(float side,float distance)=>.31f*side*Max(0,Min(1,(220-distance)/35));
        internal static void Spread(Vector3[] rest,Vector3[] dest,float angle) {
            float c=Cos(angle),s=Sin(angle);
            for(int i=0;i<rest.Length;i++) {
                var p=rest[i];float turn=p.x>0?s:-s;
                dest[i]=new Vector3(c*p.x+turn*p.z,p.y,c*p.z-turn*p.x);
            }
        }
        sealed class Channel {
            internal readonly Mesh mesh;
            readonly Vector3[] rest,points;
            float opening;
            internal Channel(bool barred,List<Mesh> owned) {
                var shape=Gate(barred);mesh=shape.Bake(owned,true);
                rest=shape.pos.ToArray();points=new Vector3[rest.Length];
            }
            internal void Open(float angle) {
                if(Abs(opening-angle)<.001f)return;
                opening=angle;Spread(rest,points,angle);mesh.vertices=points;
            }
        }

        // One steady row for the lanterns, one travelling beam shared by the gate and buoys.
        internal static Color32[] Ramp() {
            var colors=new Color32[128];
            for(int i=0;i<128;i++) {
                byte v=(byte)Round(255*(i<64?.86f:.12f+.88f*Pow(Cos((i+.5f)*PI/64),10)));
                colors[i]=new Color32(v,v,v,255);
            }
            return colors;
        }
        internal static (Vector3 tint,float offset) Light(Signal signal,float time) {
            float speed=signal==Signal.Approach?.65f:signal==Signal.Clear?.36f:0;
            var c=Tint(signal);
            if(signal==Signal.Barred) {
                float a=time*1.3f*PI;
                c*=.44f+.56f*Pow(Max(0,Max(Cos(a),Cos(a-1.42f))),16);
            }
            return (c,-time*speed);
        }

        readonly GameObject root;
        readonly List<Mesh> meshes=new List<Mesh>(5);
        readonly Material glow;
        readonly Texture2D ramp;
        readonly MeshFilter gate;
        readonly Channel run,stop;
        float time;
        bool disposed;
        internal Berth(Transform port) {
            try {
                run=new Channel(false,meshes);stop=new Channel(true,meshes);
                root=new GameObject("Moonside / berth lights");root.transform.SetParent(port,false);
                ramp=new Texture2D(64,2,TextureFormat.RGBA32,false,true);
                ramp.name="Moonside / signal";ramp.filterMode=FilterMode.Bilinear;ramp.wrapMode=TextureWrapMode.Repeat;
                ramp.SetPixels32(Ramp());ramp.Apply(false,true);
                // RenderAssets retains the opaque emissive variant; replace its template map.
                glow=new Material(Resources.Load<Material>("SolarRendering/UnlitEmissive"));
                glow.SetTexture("_EmissiveColorMap",ramp);glow.SetColor("_UnlitColor",Color.black);glow.SetFloat("_EmissiveExposureWeight",0);
                HDMaterial.SetEmissiveColor(glow,Color.white);HDMaterial.ValidateMaterial(glow);
                var parts=Furniture();
                Part("Enamel",parts[0].Bake(meshes),Finish.Get("",new Color32(39,57,85,255),.62f,.59f,Color.black));
                Part("Brass",parts[1].Bake(meshes),Finish.Get("",new Color32(229,150,67,255),.72f,.67f,Color.black));
                Part("Lanterns",parts[2].Bake(meshes),glow);
                gate=Part("Leading lights",run.mesh,glow);Reset();
            } catch { Dispose();throw; }
        }
        MeshFilter Part(string name,Mesh mesh,Material material) {
            var obj=new GameObject(name);obj.transform.SetParent(root.transform,false);
            var part=obj.AddComponent<MeshFilter>();part.sharedMesh=mesh;
            var r=obj.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return part;
        }
        internal void Reset(){root.SetActive(false);gate.gameObject.SetActive(false);time=0;}
        internal void Draw(World w,Ship s,Hand self,float dt) {
            var signal=Read(w,s,self);bool active=signal!=Signal.Dark;
            if(root.activeSelf!=active)root.SetActive(active);
            if(!active){if(gate.gameObject.activeSelf)gate.gameObject.SetActive(false);return;}
            time=(time+dt)%100;var (c,offset)=Light(signal,time);
            glow.SetVector("_EmissiveColor",new Vector4(c.x,c.y,c.z,1));
            glow.SetTextureOffset("_EmissiveColorMap",new Vector2(offset,0));
            var axis=root.transform.InverseTransformPoint(new Vector3(s.p.x,s.p.y,s.p.z));
            float distance=axis.magnitude;bool show=ShowGate(signal,self,distance);
            bool wasVisible=gate.gameObject.activeSelf;
            if(show!=wasVisible)gate.gameObject.SetActive(show);
            if(!show)return;
            axis.Normalize();var aim=Quaternion.LookRotation(axis,Abs(axis.y)>.9999f?Vector3.forward:Vector3.up);
            var q=gate.transform.localRotation;
            gate.transform.localRotation=!wasVisible||Abs(Quaternion.Dot(q,aim))<.98f?aim:Quaternion.Slerp(q,aim,1-Exp(-dt*16));
            var model=signal==Signal.Barred?stop:run;if(gate.sharedMesh!=model.mesh)gate.sharedMesh=model.mesh;
            float side=Abs(Vector3.Dot(new Vector3(s.f.x,s.f.y,s.f.z),gate.transform.right));
            model.Open(Opening(side,distance));
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;
            foreach(var mesh in meshes)if(mesh)Obj.Destroy(mesh);
            if(glow)Obj.Destroy(glow);
            if(ramp)Obj.Destroy(ramp);
            if(root)Obj.Destroy(root);
        }
    }
}
