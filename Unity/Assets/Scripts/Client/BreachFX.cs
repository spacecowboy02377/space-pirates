using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static System.MathF;
using static Solar.StageKit;

namespace Solar {
    // One streamed, depth-tested sheet for the whole fleet. Local +Z points
    // away from the surface (into the room on the cabin cutaway).
    internal sealed class BreachFX {
        const int Sites=12,Quads=96*Sites,Tile=64,Side=4;
        const float Gain=2.65f;
        const int Jet=0,Mist=1,Ice=2,Foil=3,Brass=4,Danger=5;
        const int Cell=6,Seal=7,Glow=8,Weld=9,Lock=10,Ember=11,Slate=12,Fault=13,Glint=14;
        static float Sat(float x)=>Min(1,Max(0,x));
        static float Cycle(float x)=>x-Floor(x);

        // Shape and pigment in UVs: the existing retained HDRP variant needs
        // no vertex-colour support, custom passes, resources or shader edits.
        internal static Color32[] Atlas(){
            const int size=Tile*Side;
            var rgba=new Color32[size*size];
            for(int tile=0;tile<=Glint;tile++)for(int j=0;j<Tile;j++)for(int i=0;i<Tile;i++){
                float u=2f*i/(Tile-1)-1,t=(float)j/(Tile-1),v=2*t-1,x=Abs(u),y=Abs(v),r=x*x+y*y;
                float ripple=Sin(14*u+5*Sin(4*t))+Sin(27*t+6*u)+Sin(36*u-11*t);
                float a,red,green,blue;
                if(tile==Jet){
                    float heat=Exp(-10*x*x)*(1-t);
                    a=(.4f+.055f*ripple)*Pow(Sat(1-x*x),2)*Pow(1-t,1.45f)*Sat(t*18);
                    red=.12f+.61f*heat;green=.42f+.46f*heat;blue=.86f;
                }else if(tile==Mist){
                    float swirl=Sin(6*v+2*Sin(9*u))+Sin(10*u+2*Sin(9*v));
                    a=.26f*Pow(Sat(1-r+.036f*ripple+.12f*swirl),2);red=.23f;green=.55f;blue=.81f;
                }else if(tile==Glint){
                    a=Sat((1-x-y-5*x*y)*2.8f);red=.67f;green=.89f;blue=1;
                }else if(tile==Foil||tile==Brass){
                    a=Sat((1-Abs(u+.34f*v)-y*.26f)*14)*Sat((1-y-.22f*x)*16);
                    float light=u-.35f*v>.34f?.95f:u+.56f*v>-.46f?.42f:.08f;
                    red=light;green=light*(tile==Brass?.55f:.91f);blue=light*(tile==Brass?.15f:1);
                }else if(tile==Cell||tile==Seal){
                    float hex=Max(x+.5f*y,y),edge=tile==Cell?Sat(1-Abs(hex-.87f)*10):Sat(1-Abs(hex-.82f)*18);
                    a=Sat((1-hex)*23)*((tile==Cell?.26f:.93f)+.72f*edge);
                    red=.006f+.02f*edge;green=.046f+.68f*edge;blue=.058f+edge*(tile==Cell?.82f:.34f);
                    if(tile==Seal&&hex>.89f){
                        float bevel=.06f+.04f*v+.04f*u;red=bevel;green=bevel*.76f;blue=bevel*.58f;
                    }
                }else if(tile==Glow){
                    a=Pow(Sat(1-r),3);red=.09f;green=.94f;blue=.85f;
                }else if(tile==Fault){
                    a=Sat((1-Abs(v+.23f*Sin(u*6)+.075f*Sin(u*23))-.4f*x)*8)*Sat((1-x)*8);
                    red=.004f;green=.004f;blue=.007f;
                }else{
                    a=Sat((1-x)*4)*Sat((1-y)*5);
                    red=tile==Ice?.61f:tile==Lock?.012f:tile==Weld?.06f:tile==Slate?.018f:1;
                    green=tile==Danger?.055f:tile==Ember?.29f:tile==Slate?.045f:.88f;
                    blue=tile==Ice||tile==Weld?1:tile==Lock?.36f:tile==Slate?.059f:.01f;
                }
                rgba[(tile/Side*Tile+j)*size+tile%Side*Tile+i]=new Color32((byte)(255*red),(byte)(255*green),(byte)(255*blue),(byte)(255*Sat(a)));
            }
            return rgba;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Vertex { public Vector3 point; public Vector2 uv; }
        internal sealed class Batch {
            internal readonly Vertex[] vertices=new Vertex[Quads*4];
            internal int count;
            internal float time;
            Vector3 origin,u,v,n;
            readonly int[] seals=new int[Sites*2];
            int cursor;
            internal Dictionary<int,GameObject> wounds;
            internal void Clear(){time=0;cursor=count=0;Array.Clear(seals,0,seals.Length);}
            void Put(Vector3 p,float x,float y){
                vertices[count++]=new Vertex{point=origin+u*p.x+v*p.y+n*p.z,uv=new Vector2(x,y)};
            }
            void Strip(int tile,Vector3 p,Vector3 width,Vector3 travel,float taper=1){
                const float pad=.5f/Tile,d=(1-2*pad)/Side;
                float s=(tile%Side+pad)/Side,t=(tile/Side+pad)/Side;
                Put(p-width,s,t);Put(p+width,s+d,t);p+=travel;width*=taper;
                Put(p+width,s+d,t+d);Put(p-width,s,t+d);
            }
            void Flat(int tile,float x,float y,float z,float w,float h,float a=0){
                float c=Cos(a),s=Sin(a);
                Strip(tile,new Vector3(x+s*h,y-c*h,z),new Vector3(c*w,s*w,0),new Vector3(-2*s*h,2*c*h,0));
            }
            bool FromMark(int id){
                if(!wounds.TryGetValue(id,out var mark)||!mark.activeSelf)return false;
                var t=mark.transform;origin=t.position;u=t.right;v=t.up;n=t.forward;return true;
            }
            bool Frame(Ship ship,Breach b,Room room){
                bool inside=room==Room.Cabin,keel=b.zone==Area.Keel,deck=(room==Room.Deck||room==Room.Boarding)&&!keel;
                // CombatArt's world-space mark already includes craft interpolation,
                // curtain anchoring and weather-deck substitution. Closed interior
                // marks disappear, so retain those on the unfiltered cabin pose.
                if(wounds!=null&&!(inside&&!b.open))return FromMark(b.id);
                var at=deck?b.outlet:b.at;
                if(inside)at=new V(Orbit.Clamp(at.x,-4.25f,4.25f),keel?.12f:1,Orbit.Clamp(at.z,-15,15));
                // Compartment.Layout: mount the pressure repeater on the face of
                // the bottle rack, never behind it or in place of an open mark.
                if(inside&&!b.open&&!keel&&Abs(at.x)>3.6f&&(Abs(at.z-1.38f)<1.5f||Abs(Abs(at.z)-13.8f)<1.5f))at.x-=Sign(at.x)*.54f;
                origin=P(ship.At(at.x,at.y,at.z));
                var up=P(ship.Up());var right=P(ship.Right());var forward=P(ship.f);
                n=deck?up:keel?-up:b.zone==Area.Drive?-forward:at.x<0?-right:right;
                if(inside)n=-n;
                v=deck||keel?forward:up;u=Vector3.Cross(v,n);
                if(inside&&!keel&&!b.open){
                    // Hinge the pressure plate towards the overhead walk camera;
                    // wall-flush pressure bars are edge-on beside the worker.
                    origin+=n*.38f;var normal=n;
                    n=normal*.8f+v*.6f;v=v*.8f-normal*.6f;
                }
                return true;
            }
            void Vent(Breach b,float pressure,bool inside,bool deck){
                float seed=b.id%997*.723f,t=time;
                if(pressure<.25f){
                    float w=.17f+.05f*Sin(8*t+seed);
                    for(int k=-1;k<=1;k+=2)Flat(Danger,.96f*k,0,.17f,w,.055f,1.1f*k);
                }
                if(pressure<=0)return;
                float strength=Sqrt(pressure),size=.75f+.34f*Sat(b.loss/20),pulse=1+.048f*Sin(t*17+seed)+.03f*Sin(t*9-seed);
                float reach=(inside?3.55f:deck?4.2f:8.6f)*strength*size*pulse,throat=(.23f+.19f*strength)*size;
                for(int i=0;i<4;i++){
                    float a=i*PI/4+seed,w=throat*(.86f+.15f*Sin(11*t+i));
                    Strip(Jet,new Vector3(0,0,.13f),new Vector3(w*Cos(a),w*Sin(a),0),new Vector3(.21f*Sin(t*4+i),.21f*Cos(t*3+i),reach*(.86f+.12f*Sin(i+seed))),4.1f);
                }
                // Analytic particle ages: swarf flows into the breach on the
                // cabin side, and out into vacuum when seen from the exterior.
                for(int i=0;i<44;i++){
                    float a=seed+i*2.39996f,c=Cos(a),s=Sin(a);
                    float f=Cycle(t*(1.04f+.31f*Sin(a*7))+i*.618034f+seed);if(inside)f=1-f;
                    float fade=Sat(f*9)*Sat((1-f)*3.7f),spread=(.08f+f*(inside?1.23f:1.63f))*(.76f+.28f*Sin(i*13.7f));
                    float x=c*spread,y=s*spread,z=.16f+reach*f;
                    if(i<8){
                        float w=(.33f+.86f*f)*fade*size;
                        Strip(Mist,new Vector3(x*.55f,y*.55f,z-.16f*reach*f),new Vector3(c*w,s*w,0),new Vector3(0,0,.32f*reach*f+.36f*fade));
                    }else if(i<18){
                        float d=.023f*fade*(1+.5f*c),l=(.14f+.24f*strength)*fade;
                        Strip(Ice,new Vector3(x,y,z),new Vector3(-s*d,c*d,0),new Vector3(.24f*l*c,.24f*l*s,l),.16f);
                    }else if(i<29){
                        float q=7*t+i*4.17f,w=(.041f+.046f*Abs(s))*fade;
                        Strip(i%3!=0?Foil:Brass,new Vector3(x,y,z),new Vector3(c*w,s*w,0),new Vector3(-s*w*1.7f*Cos(q),c*w*1.7f*Cos(q),w*1.7f*Sin(q)),.75f);
                    }else{
                        float d=fade*(.045f+.052f*Abs(Cos(t*8+a)));
                        Flat(Glint,x*1.45f,y*1.45f,z,d,d*.7f,a+t);
                    }
                }
            }
            // CombatArt owns the applicator, scan bar and impact bursts. Trace
            // the advancing edge of a 19-cell weld instead of spawning a robot.
            void Weave(Breach b,int frame){
                float load=b.done!=0?1:Sat(1-(b.install-frame)/90f),fill=b.done!=0?Sat(1-(b.done-frame)/450f):0;
                float extent=1.39f-.29f*load;
                for(int k=0;k<6;k++){
                    float a=k*PI/3;
                    Flat(Weld,extent*Cos(a),.88f*extent*Sin(a),.24f,.055f,.044f+.18f*load,a);
                }
                float x=Cos(5*time)*extent,y=Sin(5*time)*extent*.88f;
                if(b.done!=0){
                    int index=0;
                    for(int col=-2;col<=2;col++){
                        int span=4-Math.Abs(col);
                        for(int row=-span;row<=span;row+=2){
                            float phase=19*fill-index++;
                            if(phase<0)continue;
                            x=col*.39f;y=row*.204f;
                            float scale=.13f+.87f*Sat(phase);
                            Flat(Cell,x,y,.215f,.26f*scale,.204f*scale);
                        }
                    }
                    x+=.23f*Cos(11*time);y+=.18f*Sin(11*time);
                }
                float hot=.22f+.068f*Sin(time*34);
                Flat(Glow,x,y,.32f,hot,hot);Flat(Ice,x,y,.33f,.13f,.024f,time*3);
                for(int i=0;i<(b.done!=0?11:5);i++){
                    float f=Cycle(time*(2.9f+.67f*Cos(i))+i*.618034f),a=i*2.39996f+2.2f*time;
                    float c=Cos(a),s=Sin(a),r=f*(.77f+.31f*Sin(i)),w=.026f*(1-f),l=.22f*(1-f);
                    Strip(i%4!=0?Weld:Ember,new Vector3(x+c*r,y+s*r,.29f+.24f*f),new Vector3(-s*w,c*w,0),new Vector3(c*l,s*l,l*.67f),.14f);
                }
            }
            void Membrane(float pressure){
                Flat(Seal,0,0,.18f,.97f,.78f);
                for(int i=0;i<8;i++)Flat(pressure*8>=i+.5f?Lock:Slate,(i-3.5f)*.133f,0,.2f,.055f,.18f);
                for(int k=-1;k<=1;k+=2){
                    Flat(Lock,0,k*.415f,.2f,.43f,.025f);
                    Flat(Lock,k*.68f,0,.21f,.04f,.13f);
                }
            }
            void Scar(){
                Flat(Fault,0,0,.17f,1.04f,.18f,.32f);
                for(int k=-1;k<=1;k+=2){
                    Flat(Fault,k*.41f,k*.31f,.18f,.46f,.064f,.77f);
                    for(int i=0;i<3;i++){
                        float x=k*(.32f+i*.19f);
                        Flat(Ember,x,x*.32f,.2f,.037f,.16f-i*.025f,.53f);
                    }
                }
            }
            // Match the robot deadline as well as the ship: the seal event alone
            // has no wound ID and must not illuminate all previously sealed scars.
            void Closure(World w,Breach b){
                if(!b.inside||!b.skin)return;
                int i=0;while(i<seals.Length&&seals[i]!=b.id)i+=2;
                if(b.open){
                    if(b.done==0)return;
                    if(i==seals.Length){i=cursor;cursor=(i+2)%seals.Length;}
                    seals[i]=b.id;seals[i+1]=b.done;return;
                }
                if(i==seals.Length)return;
                float f=(w.frame-seals[i+1])/22f;
                if(f<0||f>=1)return;
                foreach(var e in w.events){
                    if(e.kind!="seal"||e.ship!=b.ship||e.frame!=seals[i+1])continue;
                    for(int k=-1;k<=1;k+=2){
                        float x=k*.78f*(1-f)*(1-f);
                        Flat(Glow,x,0,.25f,.34f*(1-f),.9f);Flat(Ice,x,0,.26f,.046f*(1-f),.57f);
                    }
                    break;
                }
            }
            internal void Compose(World w,Ship s,Hand self,float dt){
                count=0;time+=Min(.1f,Max(0,dt));
                if(w.holes.Count==0||self.room==Room.Market||s.docked||s.Lost())return;
                bool inside=self.room==Room.Cabin,deck=self.room==Room.Deck||self.room==Room.Boarding;
                int used=0;
                // Priority: local hazards and active tools, then seals, then
                // nearby vessels. Avoid captured predicates on the render path.
                for(int pass=0;pass<(inside?2:3);pass++)foreach(var b in w.holes){
                    bool ours=b.ship==s.id,working=b.worker!=0||b.done!=0;
                    if((!ours?2:b.open||working?0:1)!=pass)continue;
                    if(!b.skin&&(!working||inside))continue;
                    if(ours&&(self.room==Room.Gun||self.room==Room.Lookout))continue;
                    if(ours&&((self.room==Room.Underbelly&&b.zone!=Area.Keel)||(deck&&b.zone==Area.Keel)))continue;
                    var ship=s;
                    if(!ours){
                        if(!b.open&&!working)continue;
                        ship=null;foreach(var other in w.ships)if(other.id==b.ship){ship=other;break;}
                        if(ship==null||ship.docked||ship.Lost()||V.Distance(ship.p,s.p)>220)continue;
                    }
                    if(!Frame(ship,b,ours?self.room:Room.Helm))continue;
                    float pressure=Sat(ship.pressure*.01f);
                    if(b.skin){
                        if(b.open)Vent(b,pressure,inside,ours&&deck);
                        else if(inside)Membrane(pressure);
                        else Scar();
                        Closure(w,b);
                    }
                    if(working&&(!inside||b.open))Weave(b,w.frame);
                    if(++used==Sites)return;
                }
            }
        }

        readonly StageKit kit;
        readonly Batch batch=new Batch();
        Mesh mesh;
        MeshRenderer renderer;
        const MeshUpdateFlags Flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        public BreachFX(StageKit kit){this.kit=kit;Create();renderer.enabled=false;}
        public void Bind(Dictionary<int,GameObject> wounds){batch.wounds=wounds;}
        void Create(){
            var map=kit.Keep(new Texture2D(Side*Tile,Side*Tile,TextureFormat.RGBA32,false,true){
                name="Breach / frost and foil",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp});
            map.SetPixels32(Atlas());map.Apply(false,true);
            var mat=kit.Keep(new Material(Resources.Load<Material>("SolarRendering/UnlitAlphaEmissive")));
            mat.SetTexture("_UnlitColorMap",map);mat.SetColor("_UnlitColor",Color.black);
            mat.SetTexture("_EmissiveColorMap",map);HDMaterial.SetEmissiveColor(mat,Color.white*Gain);
            mat.SetFloat("_EmissiveExposureWeight",0);mat.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(mat);
            mesh=kit.Keep(new Mesh{name="Breach / pressure and weave"});mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Quads*4,new VertexAttributeDescriptor(VertexAttribute.Position),new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
            var index=new ushort[Quads*6];
            for(ushort i=0,j=0;i<Quads*4;i+=4){index[j++]=i;index[j++]=(ushort)(i+1);index[j++]=(ushort)(i+2);index[j++]=i;index[j++]=(ushort)(i+2);index[j++]=(ushort)(i+3);}
            mesh.SetIndexBufferParams(index.Length,IndexFormat.UInt16);mesh.SetIndexBufferData(index,0,0,index.Length,Flags);mesh.subMeshCount=1;
            renderer=kit.Part(mesh.name,null,mesh,mat,Vector3.zero,Vector3.one).GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        public void Draw(World w,Ship s,Hand self,float dt){
            batch.Compose(w,s,self,dt);
            if(batch.count==0){if(renderer!=null)renderer.enabled=false;return;}
            mesh.SetVertexBufferData(batch.vertices,0,0,batch.count,0,Flags);
            var bounds=new Bounds(P(s.p),Vector3.one*560);
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,batch.count/4*6){vertexCount=batch.count,bounds=bounds},Flags);
            mesh.bounds=bounds;renderer.enabled=true;
        }
        // StageKit owns the mesh, texture and material for the stage's lifetime.
        public void Reset(){batch.Clear();if(renderer!=null)renderer.enabled=false;}
    }
}
