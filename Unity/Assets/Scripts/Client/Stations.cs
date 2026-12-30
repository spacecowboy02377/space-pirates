using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Solar {
    internal sealed class Stations : IDisposable {
        // Bit zero is the companionway. The remaining bits follow the simulation's slot order.
        internal static (int show,int focus) Select(World w,Ship ship,Hand h){
            bool cabin=h.room==Room.Cabin;
            if(!cabin&&h.room!=Room.Deck&&h.room!=Room.Boarding || ship.id!=World.On(h) || ship.Lost() ||
                h.hp<=0||h.exiled||h.job!=0||h.walk!=0)return default;
            var home=ship;
            if(h.aboard!=0){
                home=null;
                foreach(var s in w.ships)if(s.id==h.ship){home=s;break;}
            }
            if(home==null||home.Lost()||home.mode==Mode.Surrendered)return default;
            var p=w.Nearby(h,home);
            if(p.type==Touch.Patch)return default;
            int focus=p.type==Touch.Up||p.type==Touch.Down?1:
                      p.type==Touch.Battery||p.type==Touch.Watch?2<<p.slot:0;
            int show=h.aboard!=0?1:cabin?511:31;
            // A human can relieve a hired watch, but cannot take another human's post.
            if(h.aboard==0)foreach(var other in w.people)
                if(other.ship==h.ship && other.hp>0 && (!other.bot||h.bot) && other.room==(cabin?Room.Gun:Room.Lookout))
                    show&=~(2<<other.slot);
            return (show,show&focus);
        }

        // Point-sampled linear enamel, twice the stored intensity. One opaque
        // submesh per room, one visible. The template is retained by RenderAssets.
        const int Ink=0,Bronze=1,Brass=2,Bone=3,Port=4,Starboard=5,Glass=6,Live=7;
        static Material Enamel(StageKit kit){
            var map=kit.Keep(new Texture2D(8,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp});
            map.SetPixels32(new[]{new Color32(1,3,6,255),new Color32(76,31,5,255),new Color32(188,81,12,255),new Color32(239,190,110,255),
                new Color32(240,14,4,255),new Color32(2,158,52,255),new Color32(3,112,106,255),new Color32(0,88,65,255)});
            map.Apply(false,true);
            var mat=kit.Keep(new Material(Resources.Load<Material>("SolarRendering/UnlitEmissive")));
            mat.SetColor("_UnlitColor",Color.black);mat.SetTexture("_EmissiveColorMap",map);
            HDMaterial.SetEmissiveColor(mat,Color.white*2);mat.SetFloat("_EmissiveExposureWeight",0);HDMaterial.ValidateMaterial(mat);
            return mat;
        }

        // WalkUp.Landing, not the elevated camera seats. The offline contract
        // enters each real control and verifies the centre of its focus bracket.
        static readonly V[] Landings={new V(0,0,14),new V(0,0,-8.55f),new V(3.01f,0,0),new V(0,0,-6.52f)};
        sealed class Die {
            public readonly List<Vector3> points=new List<Vector3>();
            public readonly List<Vector2> uv=new List<Vector2>();
            public readonly List<int> faces=new List<int>();
            float x,z,floor;
            // Convex cuts in ship centimetres, relief in millimetres. Reverse
            // reflected strokes, but never the station numerals themselves.
            void Cut(int color,int lift,params int[] p){
                int first=points.Count;
                bool reverse=(p[2]-p[0])*(p[5]-p[1])>(p[3]-p[1])*(p[4]-p[0]);
                for(int i=0;i<p.Length;i+=2){
                    points.Add(new Vector3(x+p[i]*.01f,floor+lift*.001f,z+p[i+1]*.01f));uv.Add(new Vector2((color+.5f)/8,.5f));
                    if(i<4)continue;
                    int end=first+i/2;faces.Add(first);faces.Add(reverse?end:end-1);faces.Add(reverse?end-1:end);
                }
            }
            void Rect(int c,int y,int a,int b,int d,int e)=>Cut(c,y,a,b,a,e,d,e,d,b);
            void Bevel(int c,int y,int w,int h,int r)=>Cut(c,y,-w+r,-h,-w,-h+r,-w,h-r,-w+r,h,w-r,h,w,h-r,w,-h+r,w-r,-h);
            void Tablet(int w,int h){Bevel(Bronze,91,w,h,14);Bevel(Brass,94,w-3,h-3,13);Bevel(Ink,97,w-7,h-7,11);}
            void Battery(int k,int s){
                Tablet(61,49);
                Cut(s<0?Port:Starboard,100,52*s,-26,78*s,0,52*s,26);
                Cut(Brass,101,-7*s,-3,-5*s,15,43*s,30,47*s,14,8*s,-3);
                Cut(Bone,104,33*s,31,42*s,34,49*s,13,40*s,10);
                Cut(Brass,101,-9*s,-24,-2*s,-7,22*s,-7,32*s,-24);
                Cut(Brass,104,0,-19,5*s,-8,16*s,-5,27*s,-10,30*s,-21,24*s,-31,12*s,-34,3*s,-29);
                Cut(Ink,108,6*s,-20,15*s,-11,24*s,-20,15*s,-29);
                int n=k/2+1,a=-31*s;
                if(n==1){Rect(Bone,103,a-5,-28,a+5,28);Cut(Bone,103,a-14,11,a-5,13,a-5,28,a-14,21);return;}
                if(n!=4){Rect(Bone,103,a-14,18,a+14,28);Rect(Bone,103,a-14,-28,a+14,-18);}
                Rect(Bone,103,a-14,-5,a+14,5);
                Rect(Bone,103,a+4,5,a+14,n==4?28:18);
                if(n==4)Rect(Bone,103,a-14,5,a-4,28);
                int l=a+(n==2?-14:4);Rect(Bone,103,l,n==4?-28:-18,l+10,-5);
            }
            void Lookout(int k){
                Tablet(55,49);
                Cut(Brass,101,-42,7,-22,24,0,29,22,24,42,7,22,-10,0,-15,-22,-10);
                Cut(Ink,104,-19,7,-13,20,0,25,13,20,19,7,13,-6,0,-11,-13,-6);
                Cut(Glass,108,-13,7,0,20,13,7,0,-6);
                Cut(Bone,111,-4,10,2,16,8,10,2,4);
                for(int j=0;j<=k;j++){int t=(2*j-k)*8;Rect(Bone,103,t-5,-34,t+5,-22);}
                if(k==2)Cut(Brass,100,-19,44,0,62,19,44);
                else Cut(Brass,100,50,-18,69,0,50,18);
            }
            void Hatch(int sign){
                // Stay within walk-up reach but clear the raised airlock dog and its light.
                Bevel(Bronze,107,50,54,14);Bevel(Brass,111,47,51,13);Bevel(Ink,116,43,47,11);
                for(int s=-1;s<=1;s+=2)Rect(Glass,119,28*s,-25,36*s,25);
                Cut(Bone,119,-25,6*sign,0,37*sign,25,6*sign);
                Rect(Bone,119,-8,6*sign,8,-18*sign);Rect(Brass,120,-22,-25*sign,22,-35*sign);
            }
            void Brackets(int w,int h){
                for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)for(int inset=0;inset<=3;inset+=3){
                    int u=w-inset,v=h-inset,t=16-2*inset,c=inset!=0?Live:Ink,y=inset!=0?118:114;
                    Cut(c,y,a*(w-44),b*v,a*(u-14),b*v,a*(u-14-t),b*(v-t),a*(w-44),b*(v-t));
                    Cut(c,y,a*(u-14),b*v,a*u,b*(v-14),a*(u-t),b*(v-14-t),a*(u-14-t),b*(v-t));
                    Cut(c,y,a*u,b*(v-14),a*u,b*(h-44),a*(u-t),b*(h-44),a*(u-t),b*(v-14-t));
                }
            }
            public (int start,int idle,int end) Strike(bool inside,int k){
                floor=inside?0:2;
                int start=faces.Count,side=k%2!=0?1:-1;
                V seat=k<0?default:inside?World.Seat(Room.Gun,k):Landings[k];
                if(k<0){x=0;z=inside?-.95f:-1.60f;Hatch(inside?1:-1);}
                else if(inside){x=seat.x-1.29f*side;z=seat.z;Battery(k,side);}
                else {x=seat.x-(k==2?.33f:1.27f);z=seat.z+(k==2?-1.24f:k==1?.14f:0);Lookout(k);}
                int idle=faces.Count;x=seat.x;z=seat.z;
                if(k<0)Brackets(inside?105:113,inside?159:113);
                else Brackets(inside?72:62,inside?89:66);
                return (start,idle,faces.Count);
            }
        }

        sealed class Batch {
            readonly (int start,int idle,int end)[] sites;
            readonly int[] faces,indices;
            readonly Mesh mesh;
            readonly MeshRenderer renderer;
            int lastShow,lastFocus;
            public Batch(StageKit kit,GameObject parent,Material mat,bool inside){
                var die=new Die();sites=new (int,int,int)[inside?9:5];
                for(int i=0;i<sites.Length;i++)sites[i]=die.Strike(inside,i-1);
                faces=die.faces.ToArray();indices=new int[faces.Length];
                mesh=kit.Keep(new Mesh{name="Companionway / signal enamel"});mesh.MarkDynamic();
                mesh.vertices=die.points.ToArray();mesh.uv=die.uv.ToArray();mesh.RecalculateBounds();
                renderer=kit.Part(mesh.name,parent.transform,mesh,mat,Vector3.zero,Vector3.one).GetComponent<MeshRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.enabled=false;
            }
            public void Display(int show,int focus){
                if((show!=0)!=renderer.enabled)renderer.enabled=show!=0;
                if(show==0||show==lastShow&&focus==lastFocus)return;
                lastShow=show;lastFocus=focus;
                int count=0;
                for(int i=0;i<sites.Length;i++)if((show&(1<<i))!=0){
                    var site=sites[i];int stop=(focus&(1<<i))!=0?site.end:site.idle;
                    Array.Copy(faces,site.start,indices,count,stop-site.start);count+=stop-site.start;
                }
                mesh.SetTriangles(indices,0,count,0,false);
            }
        }
        readonly Batch lower,upper;
        bool disposed;
        public Stations(StageKit kit,GameObject cabin,GameObject weather){
            var mat=Enamel(kit);lower=new Batch(kit,cabin,mat,true);upper=new Batch(kit,weather,mat,false);
        }
        public void Draw(World w,Ship ship,Hand h){
            if(disposed)return;
            var (show,focus)=Select(w,ship,h);
            lower.Display(h.room==Room.Cabin?show:0,focus);upper.Display(h.room==Room.Cabin?0:show,focus);
        }
        public void Reset(){if(!disposed){lower.Display(0,0);upper.Display(0,0);}}
        // StageKit owns the two child objects, their meshes and the shared finish.
        public void Dispose(){Reset();disposed=true;}
    }
}
