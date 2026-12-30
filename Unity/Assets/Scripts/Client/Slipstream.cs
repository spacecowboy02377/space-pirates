using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static Solar.StageKit;
using static System.MathF;

namespace Solar {
    // One helm-local volume, in inertial axes. Turning the hull must not turn the wind.
    internal sealed class Slipstream : IDisposable {
        const int Grains=24;
        static float Ease(float x){x=Min(1,Max(0,x));return x*x*(3-2*x);}
        // Leave docking and cutting approaches clear, including the last few metres
        // before the helm's actions become available (Exchange.Dock / PortOrder).
        static float OpenWater(World w,Ship s,Hand h){
            if(!World.Helm(h,s)||h.exiled||h.aboard!=0||h.mine!=0)return 0;
            float fade=Ease((V.Distance(s.p,Orbit.Port())-99)/42);
            float nearest=84*84;
            foreach(var n in w.nodes){
                if(n.cool>0)continue;
                var d=n.p-s.p;nearest=Min(nearest,V.Dot(d,d));
            }
            return fade*Ease((Sqrt(nearest)-54)/30);
        }

        // Two linear pigments, transparent -> opaque across each pair of rows.
        // The cross section softens subpixel edges without a glow or a second pass.
        internal static Color32[] Palette(){
            var map=new Color32[16*4];
            for(int y=0;y<4;y++)for(int x=0;x<16;x++){
                byte a=(byte)(y%2*255*Ease(1-Abs(2*x/15f-1)));
                map[y*16+x]=y<2?new Color32(145,193,207,a):new Color32(226,171,103,a);
            }
            return map;
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct Vertex {internal Vector3 point;internal Vector2 uv;}
        internal sealed class Batch {
            internal readonly Vertex[] vertices=new Vertex[Grains*8];
            internal int count;
            internal Vector3 origin;
            Vector3 wind,eye,sight;
            int frame=-1,holder;
            double tick;
            float ink;

            internal void Clear(){frame=-1;count=0;}
            void Pair(Vector3 point,float width,float alpha){
                var ray=point-eye;
                float depth=Vector3.Dot(ray,sight);
                // Clear the lens during an orbit/zoom, and reserve the sight line.
                float angle=(ray-sight*depth).magnitude/Max(1,depth);
                alpha*=Ease((depth-24)/26)*Ease((angle-.10f)/.15f);
                // Keep the foil edge legible at helm zooms. Never stretch length.
                width*=Max(.5f,Min(1.65f,depth/85));
                var side=Vector3.Cross(wind,ray).normalized*width;
                float v=(ink+.5f+alpha)*.25f;
                vertices[count++]=new Vertex{point=point-side,uv=new Vector2(.5f/16,v)};
                vertices[count++]=new Vertex{point=point+side,uv=new Vector2(15.5f/16,v)};
            }
            internal void Compose(World w,Ship s,Hand h,float dt,Vector3 camera,Vector3 forward){
                float clear=OpenWater(w,s,h);if(!(clear>0)){Clear();return;}
                wind=P(Orbit.Wind(s.p,w.Time()));
                if(!(wind.sqrMagnitude>.5f)){Clear();return;}
                // Follow OrbitalStage.Pose's translation only. Predict dust motion
                // by no more than one 10 Hz snapshot, never the tactical wind.
                var target=P(s.p);
                bool cut=frame<0||w.frame<frame||w.frame-frame>9||holder!=s.id||(target-origin).sqrMagnitude>2600;
                origin=cut?target:Vector3.Lerp(origin,target,1-Exp(-22*dt));
                tick=cut?w.frame:Math.Min(w.frame+3d,Math.Max(w.frame,tick+Max(0,dt)*30));
                frame=w.frame;holder=s.id;count=0;eye=camera-origin;sight=forward;
                // Stagger lifetimes and change lanes only at zero opacity. Only the
                // short run along each lane follows the wind, not the whole shell.
                for(int i=0;i<Grains;i++){
                    int life=81+i*29%46;
                    double age=(tick+37*i+13)/life;
                    float phase=(float)(age-Math.Floor(age));
                    float y=(i+.5f)*(2f/Grains)-1,r=Sqrt(1-y*y);
                    float a=2.399963f*i+.48f*Sin(i*1.71f+(float)Math.Floor(age)*1.34f);
                    var lane=new Vector3(r*Cos(a),y,r*Sin(a))*(44+i*17%25);
                    var head=lane+wind*((phase-.5f)*(24+i*13%8));
                    float gleam=.5f+.5f*Cos(phase*10+i*2.13f);
                    float alpha=clear*Ease((head.magnitude-35)/8)*Ease(phase*5)*Ease((1-phase)*5)*(.40f+.25f*gleam*gleam*gleam*gleam);
                    float width=.14f+.012f*(i*5%7),length=1.43f+.16f*(i*7%9);
                    ink=i%4==0?2:0;
                    Pair(head-wind*length,width*.16f,0);
                    Pair(head-wind*(length*.25f),width*.68f,alpha*.48f);
                    Pair(head-wind*.18f,width,alpha);
                    Pair(head,width*.06f,0);
                }
            }
        }

        readonly Batch batch=new Batch();
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        Camera lens;
        bool disposed;
        public Slipstream(StageKit kit){
            var map=kit.Keep(new Texture2D(16,4,TextureFormat.RGBA32,false,true){name="Wind / metal dust",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear});
            map.SetPixels32(Palette());map.Apply(false,true);
            var mat=kit.Keep(new Material(Resources.Load<Material>("SolarRendering/UnlitAlphaEmissive")));
            mat.SetTexture("_UnlitColorMap",map);mat.SetColor("_UnlitColor",Color.black);
            mat.SetTexture("_EmissiveColorMap",map);HDMaterial.SetEmissiveColor(mat,Color.white);
            mat.SetFloat("_EmissiveExposureWeight",0);mat.SetFloat("_DoubleSidedEnable",1);HDMaterial.ValidateMaterial(mat);
            mesh=kit.Keep(new Mesh{name="Solar wind / metallic dust"});mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Grains*8,new VertexAttributeDescriptor(VertexAttribute.Position),new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
            var index=new int[Grains*18];
            for(int i=0,j=0;i<Grains*8;i+=8)for(int k=i;k<i+6;k+=2){
                index[j++]=k;index[j++]=k+1;index[j++]=k+2;index[j++]=k+2;index[j++]=k+1;index[j++]=k+3;
            }
            mesh.SetTriangles(index,0,false);mesh.bounds=new Bounds(Vector3.zero,Vector3.one*180);
            renderer=kit.Part(mesh.name,null,mesh,mat,Vector3.zero,Vector3.one).GetComponent<MeshRenderer>();
            renderer.enabled=false;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        public void Draw(World w,Ship s,Hand h,float dt){
            if(disposed)return;
            if(lens==null)lens=Camera.main;
            if(lens==null){renderer.enabled=false;return;}
            var camera=lens.transform;
            batch.Compose(w,s,h,dt,camera.position,camera.forward);
            renderer.enabled=batch.count!=0;if(!renderer.enabled)return;
            renderer.transform.position=batch.origin;
            mesh.SetVertexBufferData(batch.vertices,0,0,batch.count,0,MeshUpdateFlags.DontRecalculateBounds);
        }
        public void Reset(){batch.Clear();if(renderer!=null)renderer.enabled=false;lens=null;}
        // All native objects belong to StageKit.
        public void Dispose(){Reset();disposed=true;}
    }
}
