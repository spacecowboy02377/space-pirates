using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static System.MathF;
using Obj = UnityEngine.Object;

namespace Solar {
    // Art/Anchors/fleet.json is authoritative for both clients. No child of a
    // shared FleetMesh batch is edited, even when colouring Ghost's blue glass.
    sealed class IonWake : IDisposable {
        internal readonly struct Slit {
            internal readonly float y, width, height;
            public Slit(float y, float width, float height) {
                this.y=y; this.width=width; this.height=height;
            }
        }

        internal readonly struct Mount {
            internal readonly Area area;
            internal readonly Vector3 at, axis;
            internal readonly float radius;
            internal readonly Slit[] slats;
            readonly int yaw, pitch;

            public Mount(Area area, Vector3 at, Vector3 axis, float radius=0, int yaw=0, int pitch=0, Slit[] slats=null) {
                this.area=area; this.at=at; this.axis=axis; this.radius=radius;
                this.yaw=yaw; this.pitch=pitch; this.slats=slats;
            }

            internal (float length,float opacity,float gain) Sample(Ship s,float time,int index) {
                if(s.docked || s.mode!=Mode.Sailing) return default;
                bool trim=area!=Area.Drive;
                float input=trim ? yaw*s.yaw+pitch*s.pitch : Abs(s.throttle);
                if(input<=.04f) return default;
                float power=Clamp((input-.04f)/.96f),phase=s.id*1.37f+index*2.11f;
                if(trim) {
                    float pulse=.5f+.5f*Sin(21*time+phase);pulse*=pulse;
                    return ((.35f+power)*(.58f+.42f*pulse),(.28f+.72f*power)*(.33f+.67f*pulse),3.9f);
                }
                float ripple=.065f*Sin(18*time+phase)+.034f*Sin(31*time-phase);
                return ((slats!=null?4.2f:7.2f)*(.24f+.76f*power)*(1+ripple),
                    Min(1,power*12)*(slats!=null ? .94f+.06f*power : .68f+.32f*power),(1.52f+1.16f*power)*(1+ripple));
            }
        }

        // BEGIN generated: python -B Tools/Wakes/bake.py
        internal static Mount[] Layout(int design) => design switch {
            2 => new[] { // Keelwing
                new Mount(Area.Drive, new Vector3(-2.24f, -3.59f, -21.639999f), new Vector3(0f, 0f, -1f), 0.57184f),
                new Mount(Area.Drive, new Vector3(2.24f, -3.59f, -21.639999f), new Vector3(0f, 0f, -1f), 0.57184f),
                new Mount(Area.Bow, new Vector3(-4.36771f, -2.613043f, 15.575284f), new Vector3(-0.747615f, -0.501565f, 0.435321f), 0.604f * .29f, 1, 1),
                new Mount(Area.Bow, new Vector3(4.36771f, -2.613043f, 15.575284f), new Vector3(0.747615f, -0.501565f, 0.435321f), 0.604f * .29f, -1, 1),
                new Mount(Area.Stern, new Vector3(-5.817186f, -3.229501f, -14.283626f), new Vector3(-0.747615f, -0.501565f, -0.435321f), 0.604f * .29f, -1, -1),
                new Mount(Area.Stern, new Vector3(5.817186f, -3.229501f, -14.283626f), new Vector3(0.747615f, -0.501565f, -0.435321f), 0.604f * .29f, 1, -1),
            },
            5 => new[] { // Silk Knife
                new Mount(Area.Drive, new Vector3(-3.01f, -1.042f, -21.07f), new Vector3(0f, 0f, -1f), 0.46016f),
                new Mount(Area.Drive, new Vector3(3.01f, -1.042f, -21.07f), new Vector3(0f, 0f, -1f), 0.46016f),
                new Mount(Area.Bow, new Vector3(-4.581403f, -2.31862f, 15.553042f), new Vector3(-0.747615f, -0.501565f, 0.43532f), 0.604f * .29f, 1, 1),
                new Mount(Area.Bow, new Vector3(4.581403f, -2.31862f, 15.553042f), new Vector3(0.747615f, -0.501565f, 0.43532f), 0.604f * .29f, -1, 1),
                new Mount(Area.Stern, new Vector3(-5.758048f, -2.648297f, -14.305273f), new Vector3(-0.747616f, -0.501565f, -0.43532f), 0.604f * .29f, -1, -1),
                new Mount(Area.Stern, new Vector3(5.758048f, -2.648297f, -14.305273f), new Vector3(0.747616f, -0.501565f, -0.43532f), 0.604f * .29f, 1, -1),
            },
            10 => new[] { // Shearwater
                new Mount(Area.Drive, new Vector3(-2.174f, -1.01f, -21.35f), new Vector3(0f, 0f, -1f), 0.4416f),
                new Mount(Area.Drive, new Vector3(2.174f, -1.01f, -21.35f), new Vector3(0f, 0f, -1f), 0.4416f),
                new Mount(Area.Bow, new Vector3(-4.520216f, -2.297964f, 15.597114f), new Vector3(-0.747615f, -0.501565f, 0.43532f), 0.604f * .29f, 1, 1),
                new Mount(Area.Bow, new Vector3(4.520216f, -2.297964f, 15.597114f), new Vector3(0.747615f, -0.501565f, 0.43532f), 0.604f * .29f, -1, 1),
                new Mount(Area.Stern, new Vector3(-6.434335f, -3.244016f, -14.297542f), new Vector3(-0.747616f, -0.501565f, -0.43532f), 0.604f * .29f, -1, -1),
                new Mount(Area.Stern, new Vector3(6.434335f, -3.244016f, -14.297542f), new Vector3(0.747616f, -0.501565f, -0.43532f), 0.604f * .29f, 1, -1),
            },
            24 => new[] { // Secondhand Ghost
                new Mount(Area.Drive, new Vector3(-2.606f, -1.72f, -20.42f), new Vector3(0f, 0f, -1f), slats: new[] { new Slit(-0.527f, 2.51f, 0.297f), new Slit(0.0f, 2.924f, 0.297f), new Slit(0.527f, 2.51f, 0.297f) }),
                new Mount(Area.Drive, new Vector3(2.606f, -1.72f, -20.42f), new Vector3(0f, 0f, -1f), slats: new[] { new Slit(-0.527f, 2.51f, 0.297f), new Slit(0.0f, 2.924f, 0.297f), new Slit(0.527f, 2.51f, 0.297f) }),
                new Mount(Area.Bow, new Vector3(-3.782013f, -2.487711f, 14.749582f), new Vector3(-0.79661f, -0.561926f, 0.222826f), 0.688f * .29f, 1, 1),
                new Mount(Area.Bow, new Vector3(3.782013f, -2.487711f, 14.749582f), new Vector3(0.79661f, -0.561926f, 0.222826f), 0.688f * .29f, -1, 1),
                new Mount(Area.Stern, new Vector3(-5.210356f, -2.900569f, -13.445645f), new Vector3(-0.764503f, -0.644561f, 0.008763f), 0.688f * .29f, -1, -1),
                new Mount(Area.Stern, new Vector3(5.210356f, -2.900569f, -13.445645f), new Vector3(0.764503f, -0.644561f, 0.008763f), 0.688f * .29f, 1, -1),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(design))
        };
        // END generated

        const int Size=64;
        static readonly Color32[][] palettes=new Color32[2][];
        static float Clamp(float value)=>Max(0,Min(1,value));

        // Same three linear-light tiles and half-texel gutters as Playtest/src/wakes.js.
        static Color32[] Atlas(bool ghost) {
            var rgba=new Color32[Size*Size*3];int k=0;
            for(int tile=0;tile<3;tile++) for(int j=0;j<Size;j++) for(int i=0;i<Size;i++) {
                float x=Abs(2f*i/(Size-1)-1), t=(float)j/(Size-1), y=Abs(2*t-1), alpha, heat;
                if(tile==0) {
                    float r=x*x+y*y;alpha=.44f*Pow(Clamp(1-r),3);heat=.55f*Clamp(1-4*r);
                } else if(tile==1) {
                    float core=Exp(-14*x*x),edge=Pow(Clamp(1-x*x),3);
                    alpha=(.52f*core+.23f*edge)*Pow(1-t,1.75f);heat=core*Pow(1-t,3);
                } else {
                    alpha=.995f*Clamp((1-x-.11f*y)*32)*Clamp((1-y)*10);heat=.16f+.84f*Pow(1-y*y,3)*(1-Pow(x,4));
                }
                float red=ghost ? .16f+.14f*heat : .025f+.56f*heat;
                float green=ghost ? .015f+.083f*heat : .35f+.56f*heat;
                rgba[k++]=new Color32((byte)(255*red),(byte)(255*green),255,(byte)(255*alpha));
            }
            return rgba;
        }

        // Open, feathered sheets only. Each transom bank (including its three
        // slit faces) takes a single transparent draw. Local Z is the exhaust axis.
        static void Plume(Mount a,out Mesh mesh) {
            var pos=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
            void Quad(int tile,Vector3 p,Vector3 q,Vector3 r,Vector3 s) {
                int k=pos.Count;pos.Add(p);pos.Add(q);pos.Add(r);pos.Add(s);
                indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
                const float pad=.5f/Size;
                float lo=(tile+pad)/3,hi=(tile+1-pad)/3;
                uv.Add(new Vector2(pad,lo));uv.Add(new Vector2(1-pad,lo));
                uv.Add(new Vector2(1-pad,hi));uv.Add(new Vector2(pad,hi));
            }
            void Face(int tile,float y,float w,float h) {
                const float z=.005f;
                Quad(tile,new Vector3(-w,y-h,z),new Vector3(w,y-h,z),new Vector3(w,y+h,z),new Vector3(-w,y+h,z));
            }
            void Trail(float x,float y,float w,float h,float l) {
                Quad(1,new Vector3(x-w,y-h,0),new Vector3(x+w,y+h,0),
                    new Vector3(.5f*x+.68f*w,y+.68f*h,l),new Vector3(.5f*x-.68f*w,y-.68f*h,l));
            }
            if(a.slats!=null) {
                foreach(var slit in a.slats) {
                    float y=slit.y,w=slit.width*.5f,h=slit.height*.5f,l=y==0?1:.86f;
                    Face(2,y,w,h);Face(0,y,w*1.35f,h*2.9f);
                    Trail(0,y,w*1.12f,0,l);
                    for(int n=-1;n<=1;n++) Trail(w*.56f*n,y,0,h*2.15f,l*(1-.32f*Abs(.56f*n)));
                }
            } else {
                float radius=a.radius;Face(0,0,2.2f*radius,2.2f*radius);
                for(int j=0;j<3;j++) Trail(0,0,1.85f*radius*Cos(j*PI/3),1.85f*radius*Sin(j*PI/3),1);
            }
            // The array slot owns this mesh even if a native upload throws.
            mesh=new Mesh();mesh.name="Ion / feathered sheets";
            mesh.SetVertices(pos);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.UploadMeshData(true);
        }

        readonly Mount[] mounts;
        readonly Mesh[] meshes;
        readonly Renderer[] jets;
        readonly Texture2D map;
        readonly Material material;
        readonly MaterialPropertyBlock glow=new MaterialPropertyBlock();
        float time;
        bool disposed;

        public IonWake(StageKit kit,Transform root,Ship ship) {
            mounts=Layout(ship.design);meshes=new Mesh[mounts.Length];jets=new Renderer[mounts.Length];
            try {
                int palette=ship.design==24?1:0;
                map=new Texture2D(Size,Size*3,TextureFormat.RGBA32,false,true);
                map.name="Ion / falloff";map.filterMode=FilterMode.Bilinear;map.wrapMode=TextureWrapMode.Clamp;
                map.SetPixels32(palettes[palette]??=Atlas(palette==1));map.Apply(false,true);
                // This transparent/emissive shader variant is retained by RenderAssets.
                material=new Material(Resources.Load<Material>("SolarRendering/UnlitAlphaEmissive"));
                material.SetTexture("_UnlitColorMap",map);material.SetColor("_UnlitColor",Color.black);
                material.SetTexture("_EmissiveColorMap",map);HDMaterial.SetEmissiveColor(material,Color.white);
                material.SetFloat("_EmissiveExposureWeight",0);material.SetFloat("_DoubleSidedEnable",1);
                HDMaterial.ValidateMaterial(material);
                for(int i=0;i<mounts.Length;i++) {
                    var a=mounts[i];Plume(a,out meshes[i]);
                    var part=kit.Part(a.area==Area.Drive?"Ion wake":"Trim pulse",root.Find(a.area.ToString()),meshes[i],material,a.at,Vector3.one);
                    var jet=jets[i]=part.GetComponent<MeshRenderer>();
                    part.transform.localRotation=Quaternion.LookRotation(a.axis,Vector3.up);
                    jet.shadowCastingMode=ShadowCastingMode.Off;jet.receiveShadows=false;jet.enabled=false;
                }
            } catch {
                // A caller may retry on the same hull after a later plume fails.
                foreach(var jet in jets)if(jet)Obj.Destroy(jet.gameObject);
                Dispose();throw;
            }
        }

        internal void Rebind(Transform model) {
            for(int i=0;i<jets.Length;i++)jets[i].transform.SetParent(model.Find(mounts[i].area.ToString()),false);
        }

        public void Draw(Ship ship,float dt) {
            time+=dt;
            for(int i=0;i<jets.Length;i++) {
                var jet=jets[i];var output=mounts[i].Sample(ship,time,i);
                jet.enabled=output.length>0;if(!jet.enabled)continue;
                jet.transform.localScale=new Vector3(1,1,output.length);
                glow.SetColor("_UnlitColor",new Color(0,0,0,output.opacity));
                // Gain is already linear HDR, not a display colour.
                glow.SetVector("_EmissiveColor",Vector4.one*output.gain);jet.SetPropertyBlock(glow);
            }
        }

        public void Dispose() {
            if(disposed)return;
            disposed=true;
            foreach(var mesh in meshes)if(mesh)Obj.Destroy(mesh);
            if(material)Obj.Destroy(material);
            if(map)Obj.Destroy(map);
        }
    }
}
