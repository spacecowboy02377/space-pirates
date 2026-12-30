using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static System.MathF;
using static Solar.StageKit;

namespace Solar {
    // Loose material from the two frame joints. Craft still owns the seven
    // separating hull sections and Effects still owns the initial flash.
    internal sealed class Wreckage {
        const int Banks=3, Pieces=20, Quads=Banks*Pieces*19, Width=256, Height=32;
        const float Gain=4, Range=510;
        static float Sat(float x)=>Min(1,Max(0,x));

        // Both the frame joints and the seven large sections use this exact
        // release. Navigate zeroes v one tick later; a genuine stop on the
        // hit frame must still win over the previous moving sample.
        static int Release(World w,Ship s,V? prior,int after,out V velocity){
            int start=-1;velocity=s.v;
            for(int i=w.events.Count-1;i>=0;i--){
                var e=w.events[i];
                if(e.ship==s.id&&e.kind=="explosion"){if(e.id>after)start=e.frame;break;}
            }
            // A full ring may have evicted the explosion. On the real
            // ballistics path Step already subtracted one tick on impact.
            if(start<0&&prior.HasValue&&w.events.Count==24)start=w.frame-Math.Max(0,(int)Round((30-s.wreck)*30)-1);
            if(start<0||start>w.frame||w.frame-start>12)return -1;
            if(prior.HasValue&&start<w.frame&&V.Dot(velocity,velocity)==0)velocity=prior.Value;
            return start;
        }
        static float Advance(float age,float dt,float elapsed)=>Max(age+Max(0,dt),elapsed);

        // Per-hull, not per mesh or per short-lived plate slot.
        internal sealed class Witness {
            internal readonly int id,design;
            internal int frame=-1;
            internal World cuts;
            int live=-1,start=-1;
            V velocity;
            float age;
            internal Witness(Ship s){id=s.id;design=s.design;}
            // A cosmetic-only SailDamage input. Keep contacts, never workers
            // or tier-specific anchors. A repair removes its remembered cut.
            void Remember(World w){
                int i=0;
                foreach(var b in w.holes)if(b.ship==id&&b.zone>=Area.ForeSail){
                    var hits=(cuts??=new World()).holes;
                    if(i==hits.Count)hits.Add(new Breach());
                    var copy=hits[i++];copy.id=b.id;copy.ship=id;copy.zone=b.zone;copy.at=b.at;copy.loss=b.loss;
                }
                if(cuts!=null&&i<cuts.holes.Count)cuts.holes.RemoveRange(i,cuts.holes.Count-i);
            }
            internal Vector3 Sample(World w,Ship s,float dt){
                frame=w.frame;
                if(s.mode!=Mode.Split||s.wreck<=0){
                    start=-1;live=s.Lost()?-1:w.frame;
                    if(live>=0){velocity=s.v;Remember(w);}
                    else if(s.wreck<=0)cuts=null;
                    return default;
                }
                if(start<0){
                    bool recent=live>=0&&w.frame>=live&&w.frame-live<=12;
                    start=Release(w,s,recent?velocity:(V?)null,0,out velocity);
                    if(start<0){start=w.frame;velocity=default;}
                    age=(w.frame-start)*World.Dt;
                }else{
                    float elapsed=(w.frame-start)*World.Dt;
                    // Bridge one 10 Hz packet, not an unbounded disconnect.
                    age=Min(elapsed+.1f,Advance(age,dt,elapsed));
                }
                return P(s.p)+P(velocity)*age;
            }
        }

        // Linear lookup: steel, brass, cooling cut, then each hull’s shell paint.
        // V is opacity, so every fragment can fade on the same HDRP material.
        internal static Color32[] Palette(){
            var pixels=new Color32[Width*Height];
            var paint=new[]{new Color(.888f,.791f,.701f),new Color(.095f,.082f,.150f),
                new Color(.009f,.053f,.127f),new Color(.558f,.008f,.037f)};
            for(int x=0;x<Width;x++){
                float t=(x%32)/31f,h=(x-64)/63f;
                var c=x>=128?paint[(x-128)/32]*t+new Color(.016f,.016f,.024f):
                    x<32?new Color(.016f+.25f*t,.016f+.34f*t,.032f+.49f*t):
                    x<64?new Color(.075f+1.23f*t,.034f+.61f*t,.016f+.16f*t):
                    new Color(.035f+3.96f*Sat(h*1.5f),.016f+2.15f*h*h*h,.012f+.83f*Pow(h,7));
                for(int y=0;y<Height;y++)pixels[y*Width+x]=new Color32((byte)(255*c.r/Gain),
                    (byte)(255*c.g/Gain),(byte)(255*c.b/Gain),(byte)(255*y/(Height-1)));
            }
            return pixels;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Vertex { internal Vector3 point; internal Vector2 uv; }
        struct Sample { internal int id; internal V velocity; }
        struct Piece {
            internal Vector3 origin,velocity,axis,tangent,outward;
            internal float spin,width,length,life,burn,tear,paint;
        }
        sealed class Break {
            internal int ship,frame;
            internal float age;
            internal Vector3 bow,center;
            internal readonly Piece[] parts=new Piece[Pieces];

            internal void Release(Ship target, V inherited, int start, int now){
                ship=target.id;frame=start;age=(now-start)*World.Dt;
                center=P(target.p);bow=P(target.f);
                var side=P(target.Right());var up=P(target.Up());
                float phase=(ship%113)*.61f+(start%103)*.19f;
                // Opposite impulses in equal-mass pairs. The skin starts on
                // the z=+/-7 m joints, not at the center of the explosion.
                for(int i=0;i<Pieces;i++){
                    int k=i/2;bool plate=k<4,rib=k>=4&&k<7;
                    float sign=i%2==0?1:-1,a=phase+k*2.39996f,c=Cos(a)*sign,d=Sin(a)*sign;
                    float q=.5f+.5f*Sin(phase+5.13f*k),seam=k%2==0?1:-1;
                    var n=side*c+up*d;var t=up*c-side*d;
                    float speed=plate?4.3f+2.3f*q:rib?6+3*q:10+5*q;
                    parts[i]=new Piece{
                        origin=center+side*(c*4.5f)+up*(d*3.45f-.47f)+bow*(7*seam),
                        velocity=P(inherited)+(n+t*(.32f*Sin(2*a))+bow*(sign*(.61f*q-.33f)))*speed,
                        axis=(t*(.67f+.25f*q)+bow*Cos(i*3.4f)+n*Sin(i*2.7f)).normalized,
                        tangent=t,outward=n,spin=sign*(plate?.87f+.8f*q:rib?1.7f+1.3f*q:3.5f+2*q),
                        width=plate?.78f+.5f*q:rib?.19f+.09f*q:.23f+.18f*q,
                        length=plate?1.3f+.53f*q:rib?1.56f+.64f*q:.38f+.44f*q,
                        life=plate?3.68f+.72f*q:rib?2.82f+.7f*q:1.56f+.95f*q,
                        burn=plate?1.96f+.7f*q:rib?1.52f+.76f*q:1.15f+.62f*q,
                        tear=.42f*Sin(phase+1.92f*i),
                        paint=plate?(target.design==2?128:target.design==5?160:target.design==10?192:224):0
                    };
                }
            }
        }

        // Pure managed sampling; neither physics bodies nor per-ship emitters.
        internal sealed class Batch {
            internal readonly Vertex[] vertices=new Vertex[Quads*4];
            readonly Break[] pool=new Break[Banks];
            readonly Sample[] previous=new Sample[12]; // World.HasFreeHull cap
            int frame=-1,lastEvent,samples;
            internal int count;
            public Batch(){for(int i=0;i<Banks;i++)pool[i]=new Break();}
            internal void Clear(){
                count=samples=lastEvent=0;frame=-1;
                foreach(var b in pool)b.ship=0;
            }
            void Observe(World w,Ship viewer,bool exterior){
                int tail=w.events.Count==0?0:w.events[w.events.Count-1].id;
                if(w.frame<frame||w.frame==frame&&tail<=lastEvent)return;
                foreach(var s in w.ships){
                    if(!exterior||s.mode!=Mode.Split||s.wreck<29.5f||V.Distance(s.p,viewer.p)>Range)continue;
                    V? prior=null;
                    if(w.frame-frame<=12)for(int i=0;i<samples;i++)if(previous[i].id==s.id){
                        prior=previous[i].velocity;break;
                    }
                    int start=Release(w,s,prior,lastEvent,out var velocity);
                    if(start<0)continue;
                    Break slot=null;
                    foreach(var b in pool){
                        if(b.ship==0){slot=b;break;}
                        if(b.ship!=viewer.id&&(slot==null||b.age>slot.age))slot=b;
                    }
                    slot?.Release(s,velocity,start,w.frame);
                }
                frame=w.frame;lastEvent=Math.Max(lastEvent,tail);samples=0;
                foreach(var s in w.ships)if(!s.Lost()&&samples<previous.Length)
                    previous[samples++]=new Sample{id=s.id,velocity=s.v};
            }
            static Vector3 Rotate(Vector3 v,Vector3 axis,float c,float d)=>
                v*c+Vector3.Cross(axis,v)*d+axis*(Vector3.Dot(axis,v)*(1-c));
            Vector3 center,x,y,z;
            Vector3 At(float a,float b,float c)=>center+x*a+y*b+z*c;
            void Put(Vector3 p,float key,float alpha){
                vertices[count++]=new Vertex{point=p,uv=new Vector2((key+.5f)/Width,(alpha*(Height-1)+.5f)/Height)};
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float k,float l,float opacity,float end){
                Put(a,k,opacity);Put(b,k,opacity);Put(c,l,end);Put(d,l,end);
            }
            void DrawPiece(in Piece p,Vector3 bow,float age){
                float angle=p.spin*age,c=Cos(angle),d=Sin(angle);
                center=p.origin+p.velocity*age;
                x=Rotate(p.tangent,p.axis,c,d)*p.width;
                y=Rotate(bow,p.axis,c,d)*p.length;
                var normal=Rotate(p.outward,p.axis,c,d);z=normal*p.width;
                float light=Abs(Vector3.Dot(normal,new Vector3(-.407844f,.835583f,-.368054f)));
                float glint=light*light*light,alpha=Sat((p.life-age)*1.36f);
                float heat=Sat(1-age/p.burn),crease=p.tear;
                // Three facets and a rolled edge. The heavy strakes keep some
                // of the original shell paint and the rivets along the fold.
                var a=At(-.74f+crease,-1,0);var l=At(-.48f,-.91f,.19f);
                var b=At(.38f,-1+crease,.15f);var e=At(1,-.57f,-.08f);
                var f=At(-1,.73f+crease,-.16f);var k=At(-.55f,.39f-crease*.31f,.28f);
                var g=At(.18f+crease,.98f,.17f);var j=At(.81f,.55f-crease,.02f);
                Quad(a,l,k,f,13+17*glint,1+3*light,alpha,alpha);
                Quad(l,b,g,k,p.paint+4+23*glint,p.paint+1+5*light,alpha,alpha);
                Quad(b,e,j,g,2+13*light,1+3*glint,alpha,alpha);
                Quad(a,f,f-z*.14f,a-z*.14f,11+18*light,2,alpha,alpha);
                Quad(e,j,j-z*.18f,e-z*.18f,33+14*glint,32,alpha,alpha);
                Quad(l-x*.08f,l+x*.08f,k+x*.08f,k-x*.08f,36+16*glint,33,alpha,alpha);
                Quad(b-x*.027f,b+x*.027f,g+x*.027f,g-x*.027f,48+14*glint,35,alpha,alpha);
                if(p.paint!=0)for(int i=0;i<3;i++){
                    var u=l+(k-l)*(.15f+.27f*i);var dx=x*.057f;var dy=y*.036f;
                    Quad(u-dx-dy,u+dx-dy,u+dx+dy,u-dx+dy,1,19+11*light,alpha,alpha);
                }
                // Follow each tooth individually: a single end cap across the
                // opening would draw a bright wire through the missing metal.
                var plume=(y*.34f-p.outward*(.55f+p.width))*heat;
                Cut(f,k,heat,alpha,plume*.47f);
                Cut(k,g,heat*.83f,alpha,plume);
                Cut(g,j,heat,alpha,plume*.61f);
            }
            void Cut(Vector3 a,Vector3 b,float heat,float alpha,Vector3 plume){
                var rim=y*(.048f+.072f*heat);float hot=64+63*heat;
                Quad(a-rim,b-rim*.53f,b,a,64,hot,alpha,alpha);
                Quad(a,b,b-z*.12f,a-z*.12f,hot,64+14*heat,alpha,alpha);
                if(heat>0)Quad(a,b,b+plume,a+plume*.29f,hot,68,alpha*heat*.67f,0);
            }
            internal void Compose(World w,Ship s,Hand h,float dt){
                count=0;bool exterior=h.room!=Room.Market&&h.room!=Room.Cabin;
                foreach(var b in pool)if(b.ship!=0){
                    b.age=Advance(b.age,dt,(w.frame-b.frame)*World.Dt);
                    if(b.age>=4.4f)b.ship=0;
                }
                Observe(w,s,exterior);
                if(!exterior)return;
                foreach(var b in pool){
                    if(b.ship==0||(b.center-P(s.p)).sqrMagnitude>Range*Range)continue;
                    foreach(ref readonly var p in b.parts.AsSpan())if(b.age<p.life)DrawPiece(p,b.bow,b.age);
                }
            }
        }

        // Full range/visibility culls destroy Craft, not the witnessed loss.
        // No scene assets or World references from the session survive here.
        readonly List<Witness> witnesses=new List<Witness>(12);
        internal Witness WitnessFor(Ship s){
            foreach(var h in witnesses)if(h.id==s.id&&h.design==s.design)return h;
            var next=new Witness(s);witnesses.Add(next);return next;
        }
        void Refresh(World w){
            for(int i=witnesses.Count-1;i>=0;i--){
                var h=witnesses[i];Ship hull=null;
                foreach(var s in w.ships)if(s.id==h.id){hull=s;break;}
                if(hull==null||hull.design!=h.design||hull.Lost()&&hull.wreck<=0)witnesses.RemoveAt(i);
                else if(h.frame!=w.frame)h.Sample(w,hull,0);
            }
        }
        readonly Batch batch=new Batch();
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        const MeshUpdateFlags Flags=MeshUpdateFlags.DontValidateIndices|MeshUpdateFlags.DontRecalculateBounds;
        public Wreckage(StageKit kit){
            var map=kit.Keep(new Texture2D(Width,Height,TextureFormat.RGBA32,false,true){
                name="Wreckage / temper",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp});
            map.SetPixels32(Palette());map.Apply(false,true);
            var mat=kit.Keep(new Material(Resources.Load<Material>("SolarRendering/UnlitAlphaEmissive")));
            mat.SetTexture("_UnlitColorMap",map);mat.SetColor("_UnlitColor",Color.black);
            mat.SetTexture("_EmissiveColorMap",map);HDMaterial.SetEmissiveColor(mat,Color.white*Gain);
            mat.SetFloat("_EmissiveExposureWeight",0);mat.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(mat);
            mesh=kit.Keep(new Mesh{name="Wreckage / frame joints"});mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Quads*4,new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
            var idx=new ushort[Quads*6];
            for(ushort i=0,j=0;i<Quads*4;i+=4){
                idx[j++]=i;idx[j++]=(ushort)(i+1);idx[j++]=(ushort)(i+2);
                idx[j++]=i;idx[j++]=(ushort)(i+2);idx[j++]=(ushort)(i+3);
            }
            mesh.SetIndexBufferParams(idx.Length,IndexFormat.UInt16);mesh.SetIndexBufferData(idx,0,0,idx.Length,Flags);mesh.subMeshCount=1;
            renderer=kit.Part(mesh.name,null,mesh,mat,Vector3.zero,Vector3.one).GetComponent<MeshRenderer>();
            renderer.enabled=false;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        public void Draw(World w,Ship s,Hand h,float dt){
            Refresh(w);
            batch.Compose(w,s,h,dt);
            if(batch.count==0){if(renderer.enabled)renderer.enabled=false;return;}
            mesh.SetVertexBufferData(batch.vertices,0,0,batch.count,0,Flags);
            var bounds=new Bounds(P(s.p),Vector3.one*1800);
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,batch.count/4*6){bounds=bounds,vertexCount=batch.count},Flags);
            mesh.bounds=bounds;renderer.enabled=true;
        }
        public void Reset(){witnesses.Clear();batch.Clear();renderer.enabled=false;}
    }
}