using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
namespace Solar {
    // Same ship-local stamping as nameboard.js. +X starboard, Z forward; only Flight mirrors X.
    internal sealed class Nameboard {
        const int Ink=0,Gold=1,Bone=2,Enamel=3;
        const string Type="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_";
        static readonly string[] Die={
            "003960 1353","000959686655056564615000","6859190801105061","00094967624000","69090060 0545",
            "000969 0545","68591908011050616434","0009 6069 0565","0969 3930 0060","196961501001",
            "0009 0369 2460","090060","0009346960","00096069","011050616859190801",
            "00095968665505","011050616859190801 3360","00095968665505 3560","685919080615556461501001","0969 3930",
            "090110506169","093069","0910345069","0960 0069","093469 3430","09690060",
            "011050616859190801 1257","173930 1050","0819596866020060","095968665564615000 5515","190464 5950",
            "690905556461501001","59190801105061645505","096920","15556668591908061504011050616455","10506168591908061565",
            "0565","0060"
        };
        sealed class Cut {
            public readonly List<Vector3> pos=new List<Vector3>();
            public readonly List<Vector2> uv=new List<Vector2>();
            public readonly List<int> ids=new List<int>();
            public void Apply(Mesh m){
                m.Clear();m.SetVertices(pos);m.SetUVs(0,uv);m.SetTriangles(ids,0);
                m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
                pos.Clear();uv.Clear();ids.Clear();
            }
        }
        readonly Cut[] batches={new Cut(),new Cut(),new Cut(),new Cut()};
        readonly Mesh[] parts=new Mesh[4];
        readonly GameObject root;
        readonly MeshRenderer device;
        int design,id;
        string name;
        public Nameboard(StageKit kit,GameObject cabin){
            root=kit.Group("Companionway / commission",cabin.transform);root.SetActive(false);
            var steel=StageKit.Surface("metal","102035",.06f);
            var materials=new[]{steel,StageKit.Surface("gold","FFBD64",.64f),StageKit.Surface("metal","FFEEC7",.56f),steel};
            for(int i=0;i<parts.Length;i++){
                parts[i]=kit.Keep(new Mesh{name="Commission / stamp"});
                var r=kit.Part("Commission",root.transform,parts[i],materials[i],Vector3.zero,Vector3.one).GetComponent<MeshRenderer>();
                r.shadowCastingMode=ShadowCastingMode.Off;
                if(i==Enamel)device=r;
            }
        }
        static string Legend(Hand p){
            if(p==null)return "VACANT";
            string n=p.name;
            if(!string.IsNullOrEmpty(n)&&n.Length<=18){
                bool valid=true;
                foreach(char c in n)if(c!=' '&&(c<'a'||c>'z')&&Type.IndexOf(c)<0){valid=false;break;}
                if(valid)return n.ToUpperInvariant();
            }
            return (p.id<0?"B":"P")+Math.Abs((long)p.id).ToString(CultureInfo.InvariantCulture);
        }
        public void Draw(World w,Ship s,Hand h){
            string hue=s.design switch {2=>"57EFFF",5=>"FF89BE",10=>"FF9965",24=>"C899FF",_=>null};
            if(h.room!=Room.Cabin||s.id!=World.On(h)||s.Lost()||hue==null){root.SetActive(false);return;}
            // Match World.Captain without allocating a capturing predicate on every draw.
            Hand captain=null;
            foreach(var p in w.people)if(p.ship==s.id&&p.rank==2){captain=p;break;}
            if(!root.activeSelf)root.SetActive(true);
            if(design==s.design&&id==(captain?.id??0)&&name==captain?.name)return;
            device.sharedMaterial=StageKit.Surface("glass",hue,.85f);
            Stamp(s,Legend(captain));
            for(int i=0;i<parts.Length;i++)batches[i].Apply(parts[i]);
            design=s.design;id=captain?.id??0;name=captain?.name;
        }
        // All dimensions in mm. Only the outer bevel rises from the planks.
        void Face(int slot,float lift,params float[] q){
            var b=batches[slot];int a=b.pos.Count;
            bool flip=(q[2]-q[0])*(q[5]-q[1])>(q[3]-q[1])*(q[4]-q[0]);
            for(int j=0;j<q.Length;j+=2){
                float x=q[j],z=q[j+1],y=lift<0?(j<4?0:19):lift;int n=b.pos.Count;
                b.pos.Add(new Vector3(x*.001f,y*.001f,(z+2755)*.001f));b.uv.Add(new Vector2(x*.0007f,z*.0007f));
                if(j<4)continue;
                b.ids.Add(a);b.ids.Add(flip?n:n-1);b.ids.Add(flip?n-1:n);
            }
        }
        static float[] Rim(float w,float h,float r)=>new[]{-w+r,-h,-w,-h+r,-w,h-r,-w+r,h,w-r,h,w,h-r,w,-h+r,w-r,-h};
        void Crest(params float[] q){
            for(int i=0;i<q.Length;i++)q[i]=i%2==1?407+q[i]*1.16f:-181+q[i]*1.22f;
            Face(Enamel,25,q);
        }
        void Stamp(Ship s,string who){
            var edge=Rim(1380,655,198);var lip=Rim(1332,607,172);
            for(int j=0;j<16;j+=2){
                int k=(j+2)%16;
                Face(Gold,-1,edge[j],edge[j+1],edge[k],edge[k+1],lip[k],lip[k+1],lip[j],lip[j+1]);
            }
            Face(Gold,19,lip);Face(Ink,21,Rim(1296,572,150));
            for(int a=-1;a<=1;a+=2){
                for(int b=-1;b<=1;b+=2){
                    int x=1227*a,z=403*b;
                    Face(Gold,24,x-34,z,x,z+51,x+34,z,x,z-51);
                }
                Face(Gold,24,492*a,407,998*a,366,1115*a,407,998*a,448);
                Face(Enamel,24,371*a,407,424*a,471,477*a,407,424*a,343);
            }
            switch(s.design){
                case 2:for(int a=-1;a<=1;a+=2){Crest(0,18,a*142,121,a*91,13);Crest(0,-14,a*91,-16,a*35,-113);}break;
                case 5:Crest(-133,-73,-11,-72,44,-9,8,22);Crest(-133,-73,-94,55,8,22);Crest(-11,-72,121,71,107,118,8,22);break;
                case 10:Crest(-19,-113,19,-113,19,63,0,128,-19,63);for(int a=-1;a<=1;a+=2)Crest(0,-88,a*103,-4,a*113,91,a*56,7,0,-24);break;
                case 24:Crest(-107,-12,-109,55,-61,115,61,115,109,55,107,-12,56,-60,-56,-60);
                    for(int a=-1;a<=1;a+=2)Face(Ink,28,-181+a*14,442,-181+a*106,468,-181+a*81,386,-181+a*26,386);
                    for(int x=-41;x<=41;x+=41)Crest(x-14,-100,x+14,-100,x+14,-46,x-14,-46);break;
            }
            Letters(s.design.ToString("00",CultureInfo.InvariantCulture),172,407,285,249,18,false);
            Letters(s.name.ToUpperInvariant(),0,35,2390,367,26,false);
            Letters("CAPT "+who,0,-343,2340,286,19,true);
        }
        void Letters(string text,float centre,float z,float width,float height,float advance,bool rank){
            float sx=Math.Min(advance,width/(text.Length*10-4)),sy=height/11;
            float x=centre-(text.Length*10-4)*sx/2;
            for(int i=0;i<text.Length;i++,x+=10*sx){
                int at=Type.IndexOf(text[i]);if(at<0)continue;
                foreach(string path in Die[at].Split(' '))for(int j=2;j<path.Length;j+=2){
                    float u=path[j-2]-'0',v=path[j-1]-'0',dx=path[j]-'0'-u,dz=path[j+1]-'0'-v;
                    float len=MathF.Sqrt(dx*dx+dz*dz),a=dx/len,b=dz/len;
                    float X(float t,int r)=>x+(u+a*t-b*1.02f*r)*sx;
                    float Z(float t,int r)=>z+(v-4.5f+b*t+a*.88f*r)*sy;
                    float l=-.72f,h=len+.72f;
                    Face(rank&&i<4?Gold:Bone,26,X(l,1),Z(l,1),X(l,-1),Z(l,-1),X(h,-1),Z(h,-1),X(h,1),Z(h,1));
                }
            }
        }
    }
}
