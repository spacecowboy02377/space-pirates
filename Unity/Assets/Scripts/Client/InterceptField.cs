using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static System.MathF;
using static Solar.StageKit;

namespace Solar {
    // One transparent batch for the stage. No new material variants or ship children.
    internal sealed class InterceptField {
        const int Teal=0,Brass=1,Ice=2,Blue=3;
        const int Strokes=12*176+24*56;
        const float Gain=2.55f,Range=515;
        static float Sat(float x)=>Min(1,Max(0,x));

        // Two rows per ink: v interpolates opacity, u feathers the edges.
        internal static Color32[] Palette(){
            var colors=new Color32[]{new(1,176,133,255),new(255,105,12,255),new(231,255,214,255),new(52,98,237,255)};
            var rgba=new Color32[16*8];
            for(int j=0;j<8;j++)for(int i=0;i<16;i++){
                var c=colors[j/2];float t=1-Abs(2*i/15f-1);
                c.a=(byte)((j%2)*255*Sat(t*t*2.3f));rgba[16*j+i]=c;
            }
            return rgba;
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct Vertex {internal Vector3 point;internal Vector2 uv;}
        internal sealed class Batch {
            internal readonly Vertex[] vertices=new Vertex[Strokes*8];
            internal int count;
            internal Func<int,Transform> resolve;
            struct Contact {
                internal int id,frame;
                internal float age;
                internal Vector3 point,axis;
            }
            readonly Contact[] contacts=new Contact[24];
            int frame=-1,last,cursor;
            float subFrame;
            Vector3 origin,right,up,forward;
            internal void Clear(){count=last=cursor=0;frame=-1;subFrame=0;Array.Clear(contacts,0,contacts.Length);}
            Vector3 WorldPoint(Vector3 v)=>origin+right*v.x+up*v.y+forward*v.z;
            void Strip(Vector3 a,Vector3 b,Vector3 w,float tint,float taper){
                const float u=.5f/16;
                vertices[count++]=new Vertex{point=a-w,uv=new Vector2(u,tint)};
                vertices[count++]=new Vertex{point=a+w,uv=new Vector2(1-u,tint)};
                vertices[count++]=new Vertex{point=b+w*taper,uv=new Vector2(1-u,tint)};
                vertices[count++]=new Vertex{point=b-w*taper,uv=new Vector2(u,tint)};
            }
            // Crossed, depth-tested filaments stay legible edge on. No filled faces.
            void Line(Vector3 a,Vector3 b,float width,int ink,float alpha,float taper=1){
                a=WorldPoint(a);b=WorldPoint(b);
                var d=(b-a).normalized;
                var side=Vector3.Cross(d,Abs(d.y)<.9f?Vector3.up:Vector3.right).normalized*width;
                float tint=(2*ink+.5f+Sat(alpha))/8;
                Strip(a,b,side,tint,taper);Strip(a,b,Vector3.Cross(d,side),tint,taper);
            }
            bool Pose(Ship s){
                if(resolve==null){origin=P(s.p);right=P(s.Right());up=P(s.Up());forward=P(s.f);return true;}
                return Displayed(resolve(s.id));
            }
            // Keep native scene reads outside the managed snapshot composer.
            bool Displayed(Transform root){
                if(root==null||!root.gameObject.activeInHierarchy)return false;
                origin=root.position;right=root.right;up=root.up;forward=root.forward;return true;
            }
            // Launch grace: four quiet blue corner marks tucked beside the hull.
            void Grace(float left,float size){
                float a=.49f*Sat(left*3),y=-1.6f;
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){
                    var corner=new Vector3(9.4f*x,y,16.5f*z);
                    Line(corner,new Vector3(9.4f*x,y,11*z),.18f*size,Blue,a,.42f);
                    Line(corner,new Vector3(6*x,y,19.5f*z),.18f*size,Blue,a,.42f);
                    Line(corner,new Vector3(9.4f*x,y+1.4f,16.5f*z),.19f*size,Ice,a,.4f);
                }
            }
            static Vector3 Ring(float angle,float y,float spread)=>new Vector3((9+23*spread)*Cos(angle),y,(20+16*spread)*Sin(angle));
            void Screen(float left,float size,bool sparse,bool scoped){
                float age=Max(0,3.6f-left),wave=Sat(age/.46f),open=1-(1-wave)*(1-wave);
                float pulse=1-wave*wave,light=Sat(left*3.5f)*(scoped?.58f:1);
                float baseY=.6f,height=2.35f*(.36f+.64f*open);
                float spread=.86f+.14f*open;
                // Six broken runs of chain, with travelling brass ferrules.
                for(int k=0;k<6;k++){
                    float start=k*PI/3-.39f+age*.085f;
                    for(int j=0;j<3;j++){
                        float t=start+j*.26f,beat=.5f+.5f*Cos(8*age-2.09f*j);
                        var p=Ring(t,baseY,spread);var q=Ring(t+.26f,baseY,spread);
                        var high=Ring(t+.13f,baseY+height,spread);var low=Ring(t+.13f,baseY-height,spread);
                        float a=light*(.42f+.31f*beat);
                        if(!sparse||j==1){
                            Line(p,high,.108f*size,Teal,a);Line(high,q,.108f*size,Teal,a);
                            Line(p,low,.089f*size,Teal,a*.75f);Line(low,q,.089f*size,Teal,a*.75f);
                            Line(p,Vector3.Lerp(p,high,.34f),.185f*size,Brass,light,.55f);
                        }
                        if(pulse<=0||sparse)continue;
                        var a0=Ring(t,baseY,open);var a1=Ring(t+.25f,baseY,open);
                        Line(a0,a1,.21f,Teal,light*pulse);
                        Line(a0,Vector3.Lerp(a0,a1,.24f),.23f,Ice,light*pulse,.4f);
                        float dy=3*Sin(7*t)*open;
                        Line(Ring(t,baseY+dy,open+.025f),Ring(t,baseY+dy*1.22f,open+.108f),.106f,Brass,light*pulse,.16f);
                    }
                    if(!sparse)Line(Ring(start+.78f,baseY,spread),Ring(start+.74f,baseY-height*.31f,spread),.19f*size,Brass,light,.45f);
                }
            }
            // Ballistics reports the shooter, not the defender. The contact is
            // authoritative even if a subsequent snapshot has no active shield.
            // Use nearby screens for direction only; never attach a hit to one.
            static Vector3 Outward(World w,Signal e,Ship viewer){
                var axis=e.at-viewer.p;float best=54;
                foreach(var a in w.ships){
                    if(a.id==e.ship){if(best==54)axis=a.p-e.at;continue;}
                    if(a.shield<=0||a.Lost()||a.docked||a.protection>0)continue;
                    var d=e.at-a.p;float r=d.Length();if(r>0&&r<best){axis=d;best=r;}
                }
                return axis.Length()>.01f?P(axis.Unit()):Vector3.forward;
            }
            void ReadSignals(World w,Ship s,bool hidden,float dt){
                for(int i=0;i<contacts.Length;i++){
                    ref var c=ref contacts[i];if(c.id==0)continue;
                    c.age=Max(c.age+Max(0,dt),(w.frame-c.frame)*World.Dt);
                    if(hidden||c.age>=.5f||Vector3.Distance(c.point,P(s.p))>=Range)c.id=0;
                }
                foreach(var e in w.events){
                    if(e.id<=last||e.frame>w.frame)continue;
                    last=e.id; // Consume even while hidden. Never backfill on room changes.
                    if(hidden||e.kind!="flare"||e.text!="Shot deflected"||w.frame-e.frame>9||V.Distance(s.p,e.at)>=Range)continue;
                    contacts[cursor]=new Contact{id=e.id,frame=e.frame,age=(w.frame-e.frame)*World.Dt,point=P(e.at),axis=Outward(w,e,s)};
                    cursor=(cursor+1)%contacts.Length;
                }
            }
            void Burst(in Contact c,float distance,bool aim){
                origin=c.point;forward=c.axis;
                var sky=origin.normalized;
                if(Abs(Vector3.Dot(sky,forward))>.95f)sky=Abs(forward.y)<.9f?Vector3.up:Vector3.right;
                right=Vector3.Cross(sky,forward).normalized;
                up=Vector3.Cross(forward,right);
                float f=c.age*2,ease=f*(2-f),fade=(1-f)*(aim?.39f:1),width=Min(3,Max(1,distance/90));
                if(aim)width*=.58f;
                float radius=aim?2.3f+3.7f*ease:1.12f+5.7f*ease,z=3.8f*ease,seed=(c.id%997)*.83f;
                int sides=distance>=185?12:24;
                for(int i=0;i<sides;i++){
                    float t=seed+2*PI*i/sides,b=t+(i%3==2?3.15f:6.29f)/sides;
                    // In the sights show only two broken caps, no centre flash
                    // or full ring that could read as another target reticle.
                    if(aim&&Abs(Sin((t+b)*.5f))<.72f)continue;
                    Line(new Vector3(Cos(t)*radius,Sin(t)*radius,z),new Vector3(Cos(b)*radius,Sin(b)*radius,z),
                         .153f*width,i%3==2?Brass:Teal,fade,i%3==2?.2f:1);
                }
                // Vary the ejection cone, not the time base: every client sees
                // the same short outward shower, even after the signal rolls off.
                for(int i=0;i<(sides==12?7:20);i++){
                    float t=seed+2.39996f*i,x=Cos(t),y=Sin(t),speed=.71f+.29f*Sin(i*17.1f);
                    if(aim&&Abs(y)<.72f)continue;
                    float r=(aim?2.2f:.46f)+ease*7.5f*speed,dz=(.48f+.46f*Cos(t*3))*8*ease;
                    var a=new Vector3(x*r,y*r,dz);
                    Line(a,a+new Vector3(x*speed,y*speed,.72f)*(1.9f-1.68f*f),.14f*width,i%4==0?Ice:Brass,fade,.08f);
                }
                if(aim||f>=.36f)return;
                float hot=1-f/.36f;
                for(int i=0;i<5;i++){
                    float a=seed+i*PI*.4f;
                    Line(new Vector3(0,0,z),new Vector3(Cos(a)*2.5f,Sin(a)*2.5f,z+1.3f),.42f*width,Ice,hot,.01f);
                }
            }
            internal void Compose(World w,Ship s,Hand h,float dt){
                count=0;
                if(w.frame<frame)return;
                subFrame=w.frame==frame?Min(.10f,subFrame+Max(0,dt)):0;frame=w.frame;
                bool hidden=h.room==Room.Cabin||h.room==Room.Market||s.Lost()||s.docked;
                ReadSignals(w,s,hidden,dt);if(hidden)return;
                bool aim=h.room==Room.Gun||h.room==Room.Lookout;
                foreach(var a in w.ships){
                    if((a.shield<=0&&a.protection<=0)||a.Lost()||a.docked||(aim&&a.id==s.id))continue;
                    float distance=V.Distance(a.p,s.p);
                    if(distance>=Range||!World.Sight(s.p,a.p)||!Pose(a))continue;
                    float size=Min(3,Max(1,distance/90));
                    if(a.protection>0)Grace(a.protection,size);
                    if(a.shield>0)Screen(Max(0,a.shield-subFrame),size,distance>=185,aim);
                }
                foreach(var c in contacts)if(c.id!=0)Burst(c,Vector3.Distance(c.point,P(s.p)),aim);
            }
        }

        readonly Batch batch=new Batch();
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        const MeshUpdateFlags Flags=MeshUpdateFlags.DontValidateIndices|MeshUpdateFlags.DontRecalculateBounds;
        // Optional: resolve the interpolated craft and respect stage-specific culling.
        internal Func<int,Transform> Resolve {set=>batch.resolve=value;}
        public InterceptField(StageKit kit){
            var map=kit.Keep(new Texture2D(16,8,TextureFormat.RGBA32,false,true){name="Watch / filament",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear});
            map.SetPixels32(Palette());map.Apply(false,true);
            var mat=kit.Keep(new Material(Resources.Load<Material>("SolarRendering/UnlitAlphaEmissive")));
            mat.SetTexture("_UnlitColorMap",map);mat.SetColor("_UnlitColor",Color.black);
            mat.SetTexture("_EmissiveColorMap",map);HDMaterial.SetEmissiveColor(mat,Color.white*Gain);
            mat.SetFloat("_EmissiveExposureWeight",0);mat.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(mat);
            mesh=kit.Keep(new Mesh{name="Watch / interception"});mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Strokes*8,new VertexAttributeDescriptor(VertexAttribute.Position),new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
            var index=new ushort[Strokes*12];
            for(ushort i=0,j=0;i<Strokes*8;i+=4){index[j++]=i;index[j++]=(ushort)(i+1);index[j++]=(ushort)(i+2);index[j++]=i;index[j++]=(ushort)(i+2);index[j++]=(ushort)(i+3);}
            mesh.SetIndexBufferParams(index.Length,IndexFormat.UInt16);mesh.SetIndexBufferData(index,0,0,index.Length,Flags);mesh.subMeshCount=1;
            renderer=kit.Part(mesh.name,null,mesh,mat,Vector3.zero,Vector3.one).GetComponent<MeshRenderer>();
            renderer.enabled=false;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        public void Draw(World w,Ship s,Hand h,float dt){
            batch.Compose(w,s,h,dt);
            if(batch.count==0){renderer.enabled=false;return;}
            mesh.SetVertexBufferData(batch.vertices,0,0,batch.count,0,Flags);
            var bounds=new Bounds(P(s.p),Vector3.one*1120);
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,batch.count/4*6){bounds=bounds,vertexCount=batch.count},Flags);
            mesh.bounds=bounds;renderer.enabled=true;
        }
        public void Reset(){batch.Clear();renderer.enabled=false;}
    }
}
