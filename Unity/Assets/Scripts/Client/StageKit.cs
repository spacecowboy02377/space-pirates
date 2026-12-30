using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Obj=UnityEngine.Object;
namespace Solar {
    sealed class StageKit : IDisposable {
        readonly Dictionary<PrimitiveType,Mesh> figures=new Dictionary<PrimitiveType,Mesh>();
        readonly List<Obj> owned=new List<Obj>();
        public readonly GameObject root=new GameObject("Low Orbit   /   3000");
        public T Keep<T>(T item) where T:Obj {owned.Add(item);return item;}
        public static Vector3 P(V v)=>new Vector3(v.x,v.y,v.z);
        public static Color Rgb(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        public static Material Surface(string key,string hex,float glow=0){
            Color c=Rgb(hex);return Finish.Get(key,c,key=="metal"?.73f:key=="gold"?.92f:.05f,key=="wood"?.34f:key=="rock"?.21f:.64f,c*glow);
        }
        public GameObject Group(string name,Transform parent=null){var item=new GameObject(name);item.transform.SetParent(parent??root.transform,false);return item;}
        public GameObject Shape(string name,Transform parent,PrimitiveType type,Material mat,Vector3 point,Vector3 size){
            if(!figures.TryGetValue(type,out var form)){
                var template=GameObject.CreatePrimitive(type);figures[type]=form=template.GetComponent<MeshFilter>().sharedMesh;template.SetActive(false);Obj.Destroy(template);
            }
            return Part(name,parent,form,mat,point,size);
        }
        public GameObject Part(string name,Transform parent,Mesh mesh,Material mat,Vector3 pt,Vector3 size){
            var o=Group(name,parent);o.transform.localPosition=pt;o.transform.localScale=size;
            o.AddComponent<MeshFilter>().sharedMesh=mesh;o.AddComponent<MeshRenderer>().sharedMaterial=mat;return o;
        }
        public GameObject Fittings(bool weather=false,bool drone=false,Action<GameObject> railLamp=null){
            var room=Group(drone?"Applicator / Mk. III":weather?"Weather deck / rigging":"Compartment / under sail");var batches=new Dictionary<Material,List<CombineInstance>>();
            foreach(var a in drone?Compartment.Drone():weather?Compartment.Deck():Compartment.Layout()){
                var mat=Surface(a.surface,a.hex,a.glow);var p=new Vector3(a.x,a.y,a.z);var scale=new Vector3(a.w,a.pipe?a.h*.5f:a.h,a.d);
                // Preserve the glass centres before these parts disappear into material batches.
                if(railLamp!=null&&a.tag=="lantern"){
                    var item=Group("Rail lamp",room.transform);item.transform.localPosition=p;railLamp(item);
                }
                var type=a.pipe?PrimitiveType.Cylinder:PrimitiveType.Cube;
                if(!figures.ContainsKey(type)){var tmp=Shape("sample",room.transform,type,mat,p,scale);tmp.SetActive(false);Obj.Destroy(tmp);}
                if(!batches.TryGetValue(mat,out var list))batches[mat]=list=new List<CombineInstance>();
                list.Add(new CombineInstance{mesh=figures[type],transform=Matrix4x4.TRS(p,Quaternion.Euler(0,a.yaw,a.bank),scale)});
            }
            foreach(var b in batches){var mesh=Keep(new Mesh{name="Berth hardware"});mesh.CombineMeshes(b.Value.ToArray());Part(weather?"Rigging":"Cabin",room.transform,mesh,b.Key,Vector3.zero,Vector3.one);}
            room.SetActive(false);return room;
        }
        // Project Earth's silhouette onto a plane normal to the key. In orbit the same parallel
        // rays meet this disc as the sphere. No moving globe or transparent layers in the atlas.
        public Mesh SolarLimb(){
            const int sides=384; // < 33 mm maximum chord error at the planetary limb.
            var points=new Vector3[sides+1];var normals=new Vector3[sides+1];
            var uv=new Vector2[sides+1];var triangles=new int[3*sides];
            normals[0]=Vector3.back;uv[0]=Vector2.one*.5f;
            for(int i=0;i<sides;i++){
                float a=2*Mathf.PI*i/sides;
                var p=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                points[i+1]=p;normals[i+1]=Vector3.back;uv[i+1]=new Vector2(p.x+1,p.y+1)*.5f;
                // Local +Z is the incoming direction. Wind the fan to face the source.
                triangles[3*i+1]=1+(i+1)%sides;triangles[3*i+2]=1+i;
            }
            var mesh=Keep(new Mesh{name="Solar limb",vertices=points,normals=normals,uv=uv,triangles=triangles});
            mesh.RecalculateTangents();mesh.RecalculateBounds();
            return mesh;
        }
        public Mesh Globe(int n,bool rough=false){
            int rows=n/2;var vertices=new Vector3[(n+1)*(rows+1)];var normals=new Vector3[vertices.Length];var uv=new Vector2[vertices.Length];var tri=new int[n*rows*6];int k=0;
            for(int j=0;j<=rows;j++)for(int i=0;i<=n;i++){
                float u=(float)i/n,v=(float)j/rows,az=u*2*Mathf.PI,lat=(v-.5f)*Mathf.PI;int t=j*(n+1)+i;
                var a=new Vector3(Mathf.Cos(az)*Mathf.Cos(lat),Mathf.Sin(lat),Mathf.Sin(az)*Mathf.Cos(lat));
                // Reflecting X already maps this sphere to Flight's. U increases eastward on both.
                vertices[t]=a*(rough?.76f+.43f*Mathf.PerlinNoise(2*a.x+a.z,2*a.y+7*a.z):1);normals[t]=a;uv[t]=new Vector2(u,v);
                if(i<n&&j<rows){tri[k++]=t;tri[k++]=t+n+1;tri[k++]=t+1;tri[k++]=t+1;tri[k++]=t+n+1;tri[k++]=t+n+2;}
            }
            var m=Keep(new Mesh{name=rough?"Pallas fragment":"Orbital sphere",vertices=vertices,normals=normals,uv=uv,triangles=tri});
            if(rough)m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();return m;
        }
        public void Dispose(){Obj.Destroy(root);foreach(var o in owned)if(o!=null)Obj.Destroy(o);owned.Clear();}
    }
}
