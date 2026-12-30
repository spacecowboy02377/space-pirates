using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static System.MathF;

namespace Solar {
    // A presentation-only copy of the last few positions of each live Bolt. Never
    // turn laser packets into a continuous view-to-target or muzzle-to-head ray.
    internal sealed class Salvos {
        // Worst case: 49 projectile + 16 flash quads per round, plus 24
        // unmatched signals at 16 each. One spare quad per slot.
        const int Limit=96,History=7,Quads=70*Limit;
        const float Tick=World.Dt,Gain=3.8f;
        const int Pearl=0,Dart=1,Wake=2,Shard=3,Iris=4,Tile=64,Size=5*Tile;
        static readonly int[] Length={5,7,2,2,5}; // ticks, not metres
        static readonly float[] Radius={.4f,.5f,.19f,.26f,.59f},Nose={1.35f,2.4f,1.85f,4.1f,4.6f};
        static float Sat(float x)=>Min(1,Max(0,x));

        // Five ammunition columns in linear light. Each row is a distinct optical
        // element; the retained HDRP unlit shader needs only a position and UV0.
        internal static Color32[] Atlas(){
            V[] tint={new V(1,.22f,.022f),new V(1,.043f,.006f),new V(1,.52f,.13f),new V(.018f,.53f,1),new V(.54f,.052f,1)};
            var pixels=new Color32[Size*Size];
            for(int j=0;j<Size;j++)for(int i=0;i<Size;i++){
                int k=i/Tile,row=j/Tile;
                float u=2f*(i%Tile)/(Tile-1)-1,t=(float)(j%Tile)/(Tile-1),v=2*t-1,x=Abs(u),y=Abs(v),r=x*x+y*y;
                float a,hot;
                if(row==Pearl){
                    a=.36f*Pow(Sat(1-r),4)+.92f*Exp(-29*r);hot=Exp(-43*r);
                }else if(row==Dart){
                    a=.27f*Pow(Sat(1-r),3)+Exp(-36*x*x)*Pow(1-y*y,2);hot=.79f*Exp(-58*x*x-8*y*y);
                }else if(row==Wake){
                    float line=Exp(-48*x*x),edge=Pow(1-x*x,4);
                    float rib=k==1?.8f+.2f*Cos(37*t):k==3||k==4?1+.63f*Cos(13*x+4*t):1;
                    a=(.64f*line+.17f*edge*rib)*Pow(1-t,1.6f);hot=.21f*line*Pow(1-t,6);
                }else if(row==Shard){
                    a=Sat((1-x-y)*3.2f)*Sat((1-y)*3.5f);hot=.68f*t*(1-x);
                }else{
                    float band=Abs(Sqrt(r)-.79f),facets=.52f+.48f*Cos(8*Atan2(v,u));
                    a=(.46f*Exp(-580*band*band)+.17f*Sat(1-band*5))*facets;hot=.18f*facets;
                }
                var c=tint[k]*(1-hot)+new V(hot,hot,hot);
                pixels[j*Size+i]=new Color32((byte)(255*c.x),(byte)(255*c.y),(byte)(255*c.z),(byte)(255*Sat(a)));
            }
            return pixels;
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        internal struct Vertex {public V point;public Vector2 uv;}

        internal sealed class Track {
            internal readonly V[] p=new V[History+1]; // newest first, metres
            internal int id,owner,kind,age,steps;
            internal V v,accel;
            internal float life;

            internal void Read(Bolt b,int frame,Track old){
                id=b.id;owner=b.owner;kind=b.kind;v=b.v;life=b.life;p[0]=b.p;
                var round=World.RoundData(kind);
                age=Math.Max(0,(int)Round((550/round.speed-life)/Tick));
                steps=Math.Min(History,age);
                int gap=old==null?History+1:age-old.age;
                if(gap>=0&&gap<=steps){
                    steps=Math.Min(steps,old.steps+gap);
                    for(int i=Math.Max(1,gap);i<=steps;i++)p[i]=old.p[i-gap];
                    // The last integrated velocity gives the *exact* preceding
                    // position. Bridge missing network ticks through both endpoints.
                    if(gap>1){
                        V delta=(old.p[0]-b.p+v*(Tick*gap))/(gap*(gap-1));
                        for(int k=1;k<gap;k++)p[k]=b.p-v*(k*Tick)+delta*(k*(k-1));
                    }
                }else{
                    // A first sighting may be three ticks late, or the rolling
                    // event log may have evicted the muzzle. Undo World.Ballistics
                    // in reverse order. Never invent old missile steering data.
                    if(kind==1&&life<4.35f)steps=Math.Min(steps,1);
                    V velocity=v;
                    for(int i=1;i<=steps;i++){
                        p[i]=p[i-1]-velocity*Tick;
                        if(i==steps)break;
                        V push=Orbit.Wind(p[i],(frame-i+1)*Tick)*(round.bend*Tick);
                        V estimate=velocity-push.Plane(velocity.Unit());
                        velocity-=push.Plane(estimate.Unit());
                    }
                }
                accel=steps>=2?((p[0]-p[1])-(p[1]-p[2]))/(Tick*Tick):Orbit.Wind(b.p,frame*Tick).Plane(v.Unit())*round.bend;
            }
            internal V At(float back){
                if(back<=0){float t=-back*Tick;return p[0]+v*t+accel*(.5f*t*(t+Tick));}
                int i=(int)back;
                return i>=steps?p[steps]:p[i]+(p[i+1]-p[i])*(back-i);
            }
        }

        internal sealed class Batch {
            static Track[] Pool(){var pool=new Track[Limit];for(int i=0;i<Limit;i++)pool[i]=new Track();return pool;}
            internal Track[] shots=Pool();
            Track[] last=Pool();
            internal int live;
            int frame=-1;
            float elapsed;
            internal readonly Vertex[] vertices=new Vertex[Quads*4];
            internal int count;
            V x,y,n;
            int kind;
            internal void Clear(){live=count=0;frame=-1;elapsed=0;}
            void Sample(World w,float dt){
                if(w.frame<frame)Clear();
                if(frame==w.frame&&live==w.shots.Count){elapsed+=Max(0,dt);return;}
                int prior=live;live=0;elapsed=0;frame=w.frame;
                var swap=last;last=shots;shots=swap;
                foreach(var b in w.shots){
                    if(live==Limit)break;
                    if((uint)b.kind>=5||!(b.life>0)||!b.p.Finite()||!b.v.Finite()||V.Dot(b.v,b.v)<.001f)continue;
                    Track old=null;
                    for(int j=0;j<prior;j++)if(last[j].id==b.id&&last[j].owner==b.owner&&last[j].kind==b.kind){old=last[j];break;}
                    shots[live++].Read(b,frame,old);
                }
            }
            void Basis(int k,V direction){
                kind=k;n=direction.Unit();
                x=V.Cross(Abs(n.y)>.98f?new V(1,0,0):new V(0,1,0),n).Unit();y=V.Cross(n,x);
            }
            void Put(V p,float u,float v){vertices[count++]=new Vertex{point=p,uv=new Vector2(u,v)};}
            void Strip(int tile,V a,V b,V side,float wa,float wb,float t0=0,float t1=1){
                const float d=(Tile-1f)/Size;
                float u=(kind*Tile+.5f)/Size,v=(tile*Tile+.5f)/Size;
                V r=side*wa,q=side*wb;
                if(tile==Wake){
                    // Pin UV .5 to the centreline. A single tapered quad interpolates
                    // diagonally across its two triangles, kinking the bright spine.
                    float mid=u+.5f*d;
                    Put(a-r,u,v+t0*d);Put(a,mid,v+t0*d);Put(b,mid,v+t1*d);Put(b-q,u,v+t1*d);
                    Put(a,mid,v+t0*d);Put(a+r,u+d,v+t0*d);Put(b+q,u+d,v+t1*d);Put(b,mid,v+t1*d);
                }else{
                    Put(a-r,u+t0*d,v+t0*d);Put(a+r,u+t1*d,v+t0*d);Put(b+q,u+t1*d,v+t1*d);Put(b-q,u+t0*d,v+t1*d);
                }
            }
            void Card(int tile,V at,V right,V up,float w,float h,float inset=0){
                Strip(tile,at-up*h,at+up*h,right,w,w,inset,1-inset);
            }
            void Core(V at,float r,float inset=0){
                Card(Pearl,at,x,y,r,r,inset);Card(Pearl,at,x,n,r,r,inset);Card(Pearl,at,y,n,r,r,inset);
            }
            static float Visible(V eye,V at){
                float d=V.Distance(eye,at);
                return d>=550||!World.Sight(eye,at)?0:Sat((550-d)/35);
            }
            void Round(Track shot,V eye,bool scope,float fade){
                if(shot.life<=elapsed)return;
                float phase=Min(.1f,elapsed)/Tick,ticks=shot.age+phase;
                V head=shot.At(-phase);
                float visibility=Visible(eye,head)*fade;
                if(visibility<=0)return;
                Basis(shot.kind,shot.v+shot.accel*(phase*Tick));
                float speed=World.RoundData(kind).speed;
                // Don't paint across the first-person gun sight (2.4 m beyond the muzzle).
                float start=scope?8/(Tick*speed):0;
                if(scope&&ticks<=start)return;
                float span=Min(Length[kind],Min(shot.steps+phase,ticks-start));
                float distance=V.Distance(eye,head),scale=(1+distance*.0028f)*visibility;
                if(scope)scale*=.19f+.81f*Sat((ticks-start)*Tick*speed/35);
                float r=Radius[kind]*scale;
                // Magnify the distant gold centre inside the same cards. Leave the watch range,
                // muzzle, wake and raster footprint alone; the outer 8% samples transparent.
                float inset=kind==2?.08f*Sat((distance-110)/190):0;
                Core(head,r*2.9f,inset);
                if(span<=0)return;
                float dart=Min(Nose[kind],span*Tick*speed);
                V end=head-n*dart;
                Strip(Dart,head,end,x,r*1.28f,r*.72f);Strip(Dart,head,end,y,r*1.28f,r*.72f);
                float width=r*(kind==1?1.7f:1.16f),w=width,offset=0;
                V a=head;
                for(int i=1;i<=Ceiling(span);i++){
                    float back=Min(i,span),t=back/span,next=width*(1-.985f*t);
                    V b=shot.At(back-phase);
                    Strip(Wake,a,b,x,w,next,offset,t);Strip(Wake,a,b,y,w,next,offset,t);
                    a=b;w=next;offset=t;
                }
                Accents(shot,phase,span,r);
            }
            void Accents(Track shot,float phase,float span,float r){
                float clock=shot.age+phase,seed=(shot.id%97)*.233f;
                if(kind>=3){
                    // Finite, corkscrewing outriders for the lance, parallel rails
                    // for the laser. Follow the same measured bent path as the core.
                    V prev=shot.At(-phase),shift=default,edge=default;
                    int segments=kind==4?12:6;
                    for(int i=1;i<=segments;i++){
                        float t=(float)i/segments,a=seed+(kind==4?5.4f*t-.34f*clock:0);
                        V at=shot.At(t*span-phase),side=x*Cos(a)+y*Sin(a);
                        V d=side*(r*Sin(PI*t)*(kind==4?1.5f:1.07f));
                        // Share the actual edge of each curved link. Reorienting
                        // both ends of a strip at once opens bright/dark seams.
                        V next=side*(r*(.35f-.31f*t));
                        const float uv=(Tile-1f)/Size;
                        float u=(kind*Tile+.5f)/Size,v=(Wake*Tile+.5f)/Size;
                        float from=v+(i-1)*uv/segments,to=v+i*uv/segments;
                        for(int sign=-1;sign<=1;sign+=2){
                            V p=prev+shift*sign,q=at+d*sign;
                            Put(p-edge,u,from);Put(p+edge,u+uv,from);Put(q+next,u+uv,to);Put(q-next,u,to);
                        }
                        edge=next;prev=at;shift=d;
                    }
                    return;
                }
                // Hot flecks fan off the moving skin. Re-seed by bolt, not frame.
                int bits=kind==1?5:kind==2?1:3;
                for(int j=0;j<bits;j++){
                    float f=seed+.093f*clock+j*.381966f;f-=Floor(f);
                    float a=seed+j*2.39996f,back=span*(.08f+.74f*f);
                    V side=x*Cos(a)+y*Sin(a),at=shot.At(back-phase)+side*(r*(.39f+f*(kind==1?2.1f:1)));
                    float size=r*Sin(PI*f),len=Min(back*Tick*shot.v.Length(),size*(kind==2?6:3));
                    Strip(Shard,at,at+n*len-side*(.32f*size),y*Cos(a)-x*Sin(a),size*.15f,size*.064f);
                }
                if(kind==1)for(int i=1;i<=2;i++){
                    float d=Min(span,1.6f)*i*.47f,w=r*(1.06f-.18f*i);
                    V at=shot.At(d-phase);Card(Dart,at,x,n,w,w*2);Card(Dart,at,y,n,w,w*2);
                }
            }
            void Flash(int k,V at,V direction,float age,V eye){
                if(age<0||age>=.205f)return;
                float size=Visible(eye,at)*(k==4?1.44f:k==3?.77f:k==2?.51f:1);
                if(size<=0)return;
                Basis(k,direction);
                float hot=Sat(1-age/.15f),r=size*hot*(1.8f-.8f*hot);
                if(r>0){
                    Core(at,1.8f*r);
                    V tip=at+n*(r*(k==4?4.2f:3.1f));
                    Strip(Dart,at,tip,x,.91f*r,.57f*r);Strip(Dart,at,tip,y,.91f*r,.57f*r);
                    float w=size*(.48f+10*age)*Sat(hot*3);
                    Card(Iris,at+n*(.11f+age*6),x,y,w,w);
                }
                float seed=at.x*.123f+at.y*.051f-at.z*.089f;
                int bits=k==2?4:k==3?6:10;
                for(int i=0;i<bits;i++){
                    float a=seed+i*2.39996f,s=Sin(a),c=Cos(a),pulse=Sin(i*7.21f+seed);
                    float fade=Sat(1-age/(.166f+.039f*pulse));if(fade<=0)continue;
                    V side=x*c+y*s,edge=y*c-x*s;
                    V ray=n*(.72f+.33f*pulse)+side*(.48f+.32f*Cos(i*11+seed));
                    V start=at+ray*(size*(.065f+age*(14+6*pulse)));
                    float width=size*fade*(.091f+.039f*c);
                    Strip(Shard,start,start+ray*(size*fade*(1.04f+.46f*s)),edge,width,width*.24f);
                }
            }
            static int Ammo(Signal e)=>e.victim!=0?-1:e.kind switch {
                "cannon"=>0,"missile"=>1,"bullet"=>2,"laser"=>e.text=="Storm lance"?4:3,_=>-1
            };
            bool AlreadyLit(Signal e,int k){
                for(int i=0;i<live;i++){
                    var q=shots[i];
                    if(q.owner==e.ship&&q.kind==k&&q.age<=q.steps&&V.Distance(q.p[q.age],e.at)<.05f)return true;
                }
                return false;
            }
            void Muzzles(World w,Ship s,bool scope){
                for(int i=0;i<live;i++){
                    var q=shots[i];
                    if(q.age>q.steps||scope&&q.owner==s.id)continue;
                    V at=q.p[q.age],axis=q.age==0?q.v:q.p[q.age-1]-at;
                    Flash(q.kind,at,axis,q.age*Tick+elapsed,s.p);
                }
                // A hit or interception may remove a round between snapshots. Its
                // Signal.at is still the exact World.Fire muzzle, never a gun seat.
                for(int j=w.events.Count-1;j>=Math.Max(0,w.events.Count-24);j--){
                    var e=w.events[j];int k=Ammo(e);
                    if(k<0||frame-e.frame>6||scope&&e.ship==s.id||AlreadyLit(e,k))continue;
                    foreach(var owner in w.ships)if(owner.id==e.ship){
                        V right=owner.Right();
                        V axis=k==4?owner.f:V.Dot(e.at-owner.p,right)<0?right*-1:right;
                        Flash(k,e.at,axis,(frame-e.frame)*Tick+elapsed,s.p);break;
                    }
                }
            }
            internal void Compose(World w,Ship s,Hand h,float dt){
                Sample(w,dt);count=0;
                if(h.room==Room.Cabin||h.room==Room.Market||elapsed>=.22f)return;
                bool scope=h.room==Room.Gun||h.room==Room.Lookout;
                float fade=Sat((.22f-elapsed)/.12f);
                for(int i=0;i<live;i++)Round(shots[i],s.p,scope&&shots[i].owner==s.id,fade);
                Muzzles(w,s,scope);
            }
        }
        readonly Batch batch=new Batch();
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        const MeshUpdateFlags Flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        public Salvos(StageKit kit){
            var map=kit.Keep(new Texture2D(Size,Size,TextureFormat.RGBA32,false,true){
                name="Salvos / spectrum",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp});
            map.SetPixels32(Atlas());map.Apply(false,true);
            var mat=kit.Keep(new Material(Resources.Load<Material>("SolarRendering/UnlitAlphaEmissive")));
            mat.SetTexture("_UnlitColorMap",map);mat.SetColor("_UnlitColor",Color.black);
            mat.SetTexture("_EmissiveColorMap",map);HDMaterial.SetEmissiveColor(mat,Color.white*Gain);
            mat.SetFloat("_EmissiveExposureWeight",0);mat.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(mat);
            mesh=kit.Keep(new Mesh{name="Salvos / live ordnance"});mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Quads*4,new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
            var indices=new ushort[Quads*6];
            for(int i=0,j=0;i<Quads*4;i+=4){
                indices[j++]=(ushort)i;indices[j++]=(ushort)(i+1);indices[j++]=(ushort)(i+2);
                indices[j++]=(ushort)i;indices[j++]=(ushort)(i+2);indices[j++]=(ushort)(i+3);
            }
            mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);mesh.SetIndexBufferData(indices,0,0,indices.Length,Flags);
            mesh.subMeshCount=1;
            renderer=kit.Part(mesh.name,null,mesh,mat,Vector3.zero,Vector3.one).GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;renderer.enabled=false;
        }
        public void Draw(World w,Ship s,Hand h,float dt){
            batch.Compose(w,s,h,dt);
            renderer.enabled=batch.count>0;if(!renderer.enabled)return;
            mesh.SetVertexBufferData(batch.vertices,0,0,batch.count,0,Flags);
            var bounds=new Bounds(StageKit.P(s.p),Vector3.one*1220);
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,batch.count/4*6){vertexCount=batch.count,bounds=bounds},Flags);
            mesh.bounds=bounds;
        }
        // Mesh, material and atlas are retained across watches, owned by StageKit.
        public void Reset(){batch.Clear();renderer.enabled=false;}
    }
}
