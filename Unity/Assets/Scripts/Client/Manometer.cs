using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Solar {
    // Pressure-door lintel, above the wheel and both crew and station envelopes.
    // See Playtest/src/manometer.js. Dial-local millimetres, -Z faces aft.
    internal sealed class Manometer : IDisposable {
        const int Ink=0,Iron=1,Umber=2,Bronze=3,Brass=4,Edge=5,Bone=6,Sea=7,Ember=8,Signal=9;
        const float Low=28; // pressure branch of Soundings; reserve gas isn't cabin pressure
        static float Bearing(float kPa)=>2.5f*kPa-125;
        static Material Enamel(StageKit kit){
            var map=kit.Keep(new Texture2D(10,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp});
            map.SetPixels32(new[]{
                new Color32(1,3,6,255),new Color32(7,14,21,255),new Color32(34,12,3,255),new Color32(104,46,10,255),new Color32(194,98,19,255),
                new Color32(255,182,58,255),new Color32(222,210,151,255),new Color32(5,150,141,255),new Color32(184,28,6,255),new Color32(255,33,4,255)
            });
            map.Apply(false,true);
            var mat=kit.Keep(new Material(Resources.Load<Material>("SolarRendering/UnlitEmissive")));
            mat.SetColor("_UnlitColor",Color.black);mat.SetTexture("_EmissiveColorMap",map);
            HDMaterial.SetEmissiveColor(mat,Color.white);mat.SetFloat("_EmissiveExposureWeight",0);HDMaterial.ValidateMaterial(mat);
            return mat;
        }
        sealed class Die {
            readonly List<Vector3> xyz=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();
            readonly List<int> faces=new List<int>();
            static Vector3 Polar(float r,float a,float lift)=>new Vector3(r*MathF.Sin(a*Mathf.Deg2Rad),r*MathF.Cos(a*Mathf.Deg2Rad),-lift);
            void Cut(int c,params Vector3[] points){
                int start=xyz.Count;
                foreach(var point in points){
                    int i=xyz.Count;xyz.Add(point*.001f);uv.Add(new Vector2((c+.5f)/10,.5f));
                    if(i>=start+2){faces.Add(start);faces.Add(i-1);faces.Add(i);}
                }
            }
            void Disk(int c,float r,float lift,int n,float x=0,float y=0){
                var rim=new Vector3[n];
                for(int i=0;i<n;i++)rim[i]=Polar(r,360f*i/n,lift)+new Vector3(x,y,0);
                Cut(c,rim);
            }
            void Arc(int c,float r1,float r2,float lift,float start,float end,int n){
                for(int i=0;i<n;i++){
                    float a=start+(end-start)*i/n,b=start+(end-start)*(i+1)/n;
                    Cut(c,Polar(r1,a,lift),Polar(r2,a,lift),Polar(r2,b,lift),Polar(r1,b,lift));
                }
            }
            // Undo the face inclination for the two unions. Their backs contact
            // Compartment.PressureDoor's straight lintel at local z=16.698 m.
            void Rail(int c,int x1,int x2,int r,int front){
                Vector3 P(int x,int y,int z)=>new Vector3(x,.8f*y+.6f*z,-.6f*y+.8f*z);
                Cut(c,P(x1,-r,front),P(x1,r,front),P(x2,r,front),P(x2,-r,front));
                Cut(c+1,P(x1,r,front),P(x1,r,336),P(x2,r,336),P(x2,r,front));
                foreach(int x in new[]{x1,x2}){
                    int a=x==x1?r:-r;
                    Cut(Iron,P(x,a,front),P(x,-a,front),P(x,-a,336),P(x,a,336));
                }
            }
            public void Face(){
                Rail(Umber,-685,685,43,124);
                for(int s=-1;s<=1;s+=2)Rail(Bronze,590*s-41,590*s+41,67,109);
                for(int i=0;i<40;i++){
                    int a=i*9,b=a+9,shade=i<6||i>=30?Brass:i<12||i>=24?Bronze:Umber;
                    Cut(Iron,Polar(500,a,-14),Polar(500,a,-136),Polar(500,b,-136),Polar(500,b,-14));
                    Cut(shade,Polar(475,a,12),Polar(500,a,-14),Polar(500,b,-14),Polar(475,b,12));
                    Cut(shade+1,Polar(418,a,12),Polar(475,a,12),Polar(475,b,12),Polar(418,b,12));
                    Cut(Bronze,Polar(403,a,0),Polar(418,a,12),Polar(418,b,12),Polar(403,b,0));
                }
                Disk(Ink,404,0,40);
                for(int i=0;i<8;i++){
                    var p=Polar(447,22.5f+45*i,0);
                    Disk(Iron,24,15,6,p.x,p.y);Disk(Edge,12,18,6,p.x,p.y);
                }
                // Four separate red shoes below the stop, a continuous green arc above.
                for(int i=0;i<4;i++)Arc(Ember,324,381,5,Bearing(7*i),Bearing(7*i+5.5f),3);
                Arc(Sea,336,381,5,Bearing(Low)+3,Bearing(100),24);
                for(int i=0;i<=20;i++){
                    float a=Bearing(i*5);bool major=i%5==0;float d=major?3:1.8f;
                    Arc(major?Bone:Brass,major?239:277,312,6,a-d,a+d,1);
                }
                Arc(Bone,303,390,9,Bearing(Low)-2,Bearing(Low)+2,1);
                Arc(Bronze,365,380,5,145,215,10);
            }
            public void Pointer(){
                Disk(Bronze,47,14,10,0,-95);
                Cut(Ink,new(-46,-86,-17),new(-52,264,-17),new(0,392,-17),new(52,264,-17),new(46,-86,-17));
                Cut(Edge,new(-29,-85,-21),new(-35,254,-21),new(0,362,-21),new(0,-85,-21));
                Cut(Brass,new(0,-85,-21),new(0,362,-21),new(35,254,-21),new(29,-85,-21));
                Disk(Umber,79,24,16);Disk(Edge,61,28,16);Disk(Iron,32,32,10);
            }
            public void Flag(){
                for(int i=0;i<2;i++)for(int s=-1;s<=1;s+=2){
                    int y=-136-93*i,x=143*s;
                    Vector3[] side={new(0,y-62,-12),new(x,y,-12),new(x,y-62,-12),new(0,y-124,-12)};
                    if(s<0)Array.Reverse(side);
                    Cut(i==0?Signal:Edge,side);
                }
            }
            public GameObject Strike(StageKit kit,Transform parent,Material mat,string name){
                var mesh=kit.Keep(new Mesh{name=name});
                mesh.SetVertices(xyz);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
                var part=kit.Part(name,parent,mesh,mat,Vector3.zero,Vector3.one);
                var paint=part.GetComponent<MeshRenderer>();paint.shadowCastingMode=ShadowCastingMode.Off;paint.receiveShadows=false;
                xyz.Clear();uv.Clear();faces.Clear();return part;
            }
        }
        readonly GameObject root,flag;
        readonly Transform needle;
        float last=float.NaN;
        bool disposed;
        public Manometer(StageKit kit,GameObject cabin){
            var die=new Die();var mat=Enamel(kit);
            root=kit.Group("Fore lock / manometer",cabin.transform);root.SetActive(false);
            root.transform.localPosition=new Vector3(0,3.177f,16.362f);
            root.transform.localRotation=Quaternion.Euler(MathF.Atan2(3,4)*Mathf.Rad2Deg,0,0);
            die.Face();die.Strike(kit,root.transform,mat,"Lock / turned bezel");
            die.Pointer();needle=die.Strike(kit,root.transform,mat,"Lock / brass hand").transform;
            die.Flag();flag=die.Strike(kit,root.transform,mat,"Lock / low pressure");
        }
        public void Draw(Ship ship,Hand hand){
            if(disposed)return;
            float kPa=ship.pressure;
            if(hand.room!=Room.Cabin||ship.id!=World.On(hand)||ship.Lost()||float.IsNaN(kPa)||float.IsInfinity(kPa)){
                Reset();return;
            }
            if(last==kPa)return;
            if(!root.activeSelf)root.SetActive(true);
            last=kPa;needle.localRotation=Quaternion.Euler(0,0,-Bearing(Mathf.Clamp(kPa,0,100)));
            if(flag.activeSelf!=(kPa<=Low))flag.SetActive(kPa<=Low);
        }
        public void Reset(){if(!disposed&&!float.IsNaN(last)){if(root)root.SetActive(false);last=float.NaN;}}
        // StageKit owns all three meshes, their finish, the palette and the cabin subtree.
        public void Dispose(){Reset();disposed=true;}
    }
}
