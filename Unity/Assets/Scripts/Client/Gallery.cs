using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solar {
    // The raised gallery encloses the stern watch and obscures the wheel. Only the
    // occupied deck is opened. Never alter a shared mesh, collider or damage root.
    sealed class Gallery {
        // Art/Shipyard/cutaway.py --check proves both ranges against the authored
        // hull without the upper gallery. Units are indices, not triangles.
        static readonly (int design,string name,int total,int keep,int start,int end)[] Cuts={
            (2,"Stern_iron",39204,22224,36072,38820),
            (2,"Stern_shell",1752,1512,1608,1752),
            (2,"Stern_brass",98898,22464,81108,88722),
            (2,"Stern_inset",37524,9360,25848,32484),
            (2,"Stern_lamp",5766,3360,4920,5496),
            (2,"Stern_window",1608,0,1224,1224),
            (5,"Stern_iron",37716,22128,33096,37716),
            (5,"Stern_brass",36204,14904,24786,30012),
            (5,"Stern_inset",32796,12780,20016,26316),
            (5,"Stern_window",8148,0,8148,8148),
            (10,"Stern_iron",53172,25824,50136,53172),
            (10,"Stern_brass",123030,27216,103764,111654),
            (10,"Stern_inset",39648,11808,23268,28848),
            (10,"Stern_window",2208,0,2208,2208),
            (10,"Stern_lamp",3096,0,2280,3096),
            (24,"Stern_iron",41916,16992,37584,41532),
            (24,"Stern_shell",1392,1296,1392,1392),
            (24,"Stern_brass",121746,19776,102108,109650),
            (24,"Stern_inset",40104,13968,26604,33624),
            (24,"Stern_lamp",10146,6600,9300,9876),
            (24,"Stern_window",2736,840,2352,2352),
        };
        readonly Dictionary<Mesh,Mesh> views=new Dictionary<Mesh,Mesh>();
        readonly List<(MeshFilter filter,Mesh full,Mesh open,bool active)> bindings=new List<(MeshFilter,Mesh,Mesh,bool)>(6);
        Transform current,crest;
        bool badge;

        public void Show(StageKit kit,Transform stern,int design){
            if(ReferenceEquals(current,stern))return;
            foreach(var b in bindings){
                if(!b.filter)continue;
                if(b.full)b.filter.sharedMesh=b.full;
                b.filter.gameObject.SetActive(b.active);
            }
            if(crest)crest.gameObject.SetActive(badge);
            crest=null;bindings.Clear();current=null;
            if(!stern)return;
            // Prepare the entire set before changing any renderer. A different
            // asset revision keeps its original, complete hull.
            foreach(var cut in Cuts){
                if(cut.design!=design)continue;
                var part=stern.Find(cut.name);
                var filter=part?part.GetComponent<MeshFilter>():null;
                if(!filter||!filter.sharedMesh){bindings.Clear();return;}
                var full=filter.sharedMesh;
                if(!views.TryGetValue(full,out var open)){
                    var source=full.triangles;
                    if(source.Length!=cut.total){bindings.Clear();return;}
                    open=Make(kit,full,source,cut.keep,cut.start,cut.end);
                    views.Add(full,open);
                }
                bindings.Add((filter,full,open,filter.gameObject.activeSelf));
            }
            if(bindings.Count==0)return;
            foreach(var b in bindings){
                if(b.open)b.filter.sharedMesh=b.open;
                else b.filter.gameObject.SetActive(false);
            }
            current=stern;crest=stern.Find("Heraldry");
            if(crest){badge=crest.gameObject.activeSelf;crest.gameObject.SetActive(false);}
        }

        // Compact once per source mesh per voyage. Keep seams, vertex normals and
        // handedness from the SCF rather than recalculating them on the open hull.
        static Mesh Make(StageKit kit,Mesh full,int[] source,int keep,int start,int end){
            int count=keep+end-start;
            if(count==0)return null;
            var index=new int[count];
            Array.Copy(source,index,keep);
            Array.Copy(source,start,index,keep,end-start);
            var map=new int[full.vertexCount];
            foreach(int i in index)map[i]=1;
            int size=0;
            for(int i=0;i<map.Length;i++)map[i]=map[i]==0?-1:size++;
            for(int i=0;i<index.Length;i++)index[i]=map[index[i]];
            T[] Select<T>(T[] raw){
                var dest=new T[size];
                for(int i=0;i<map.Length;i++)if(map[i]>=0)dest[map[i]]=raw[i];
                return dest;
            }
            var view=kit.Keep(new Mesh());
            view.name=full.name+" / open";
            view.indexFormat=full.indexFormat;
            view.vertices=Select(full.vertices);view.normals=Select(full.normals);
            view.tangents=Select(full.tangents);view.uv=Select(full.uv);
            view.triangles=index;view.RecalculateBounds();
            return view;
        }
    }
}
