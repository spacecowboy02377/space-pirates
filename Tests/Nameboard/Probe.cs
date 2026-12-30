// Managed geometry recorder only. No Unity runtime or API assemblies.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;
namespace UnityEngine.Rendering {enum ShadowCastingMode {Off,On}}
namespace UnityEngine {
    struct Vector3 {
        internal float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 zero=>default;public static Vector3 one=>new Vector3(1,1,1);
    }
    struct Vector2 {internal float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}}
    sealed class Transform {internal readonly List<GameObject> children=new List<GameObject>();}
    sealed class GameObject {
        public Transform transform=new Transform();internal bool activeSelf=true;internal Mesh shape;internal MeshRenderer renderer=new MeshRenderer();
        public void SetActive(bool v)=>activeSelf=v;
        public T GetComponent<T>() where T:class=>renderer as T;
    }
    sealed class MeshRenderer {
        public Material sharedMaterial;public Rendering.ShadowCastingMode shadowCastingMode=Rendering.ShadowCastingMode.On;
        public bool receiveShadows=true;
    }
    sealed class Material {public object[] code;}
    sealed class Mesh {
        public string name;internal float[] pos,uv;internal int[] ids;internal int writes;
        internal bool normals,tangents,bounds;
        public void Clear(){writes++;normals=tangents=bounds=false;}
        public void SetVertices(List<Vector3> data)=>pos=data.SelectMany(p=>new[]{p.x,p.y,p.z}).ToArray();
        public void SetUVs(int channel,List<Vector2> data)=>uv=data.SelectMany(p=>new[]{p.x,p.y}).ToArray();
        public void SetTriangles(List<int> data,int slot)=>ids=data.ToArray();
        public void RecalculateNormals()=>normals=true;
        public void RecalculateTangents()=>tangents=true;
        public void RecalculateBounds()=>bounds=true;
    }
}
namespace Solar {
    sealed class StageKit {
        public int kept;
        public T Keep<T>(T mesh){kept++;return mesh;}
        public GameObject Group(string name,Transform parent){var o=new GameObject();parent.children.Add(o);return o;}
        public static Material Surface(string family,string colour,float gain)=>new Material{code=new object[]{family,colour,gain}};
        public GameObject Part(string name,Transform parent,Mesh mesh,Material mat,Vector3 p,Vector3 size){
            if(!p.Equals(Vector3.zero)||!size.Equals(Vector3.one))throw new Exception("unexpected local pose");
            var o=Group(name,parent);o.shape=mesh;o.renderer.sharedMaterial=mat;return o;
        }
    }
}
static class Probe {
    static void Main(string[] args){
        using var doc=JsonDocument.Parse(File.ReadAllText(args[0]));var frames=doc.RootElement;
        var world=Codec.Read<World>(frames.GetProperty("02-hatch").GetProperty("world").GetRawText());
        var kit=new StageKit();var cabin=new GameObject();var record=new Dictionary<string,object>();
        var mark=new Nameboard(kit,cabin);var root=cabin.transform.children.Single();
        object Draw(World w){
            var s=w.Find(1);var h=w.Player(1);mark.Draw(w,s,h);
            if(!root.activeSelf||root.transform.children.Count!=4||kit.kept!=4)throw new Exception("mount");
            return root.transform.children.Select(o=>{
                var m=o.shape;
                if(!m.normals||!m.tangents||!m.bounds||!o.renderer.receiveShadows||(int)o.renderer.shadowCastingMode!=0)throw new Exception("PBR mesh setup");
                return new{m.pos,m.uv,m.ids,finish=o.renderer.sharedMaterial.code};
            }).ToArray();
        }
        foreach(string name in new[]{"02-hatch","05-hatch","10-hatch","24-hatch","24-hatch-long"})
            record[name]=Draw(Codec.Read<World>(frames.GetProperty(name).GetProperty("world").GetRawText()));
        var cap=world.Captain(1);
        foreach(string text in new[]{"WWWWWWWWWWWWWWWWWW","888888888888888888","abcdefghijklmnopqrstuvwxyz","港","Åse","___",""}){
            cap.name=text;record["case:"+text]=Draw(world);
        }
        cap.rank=0;record["vacant"]=Draw(world);cap.rank=2;cap.name="Rook";Draw(world);
        var s=world.Find(1);var p=world.Player(1);
        int count=root.transform.children.Sum(o=>o.shape.writes);
        for(int i=0;i<20;i++)mark.Draw(world,s,p);
        long b=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<10000;i++)mark.Draw(world,s,p);
        long steady=GC.GetAllocatedBytesForCurrentThread()-b;
        if(steady!=0||count!=root.transform.children.Sum(o=>o.shape.writes))throw new Exception("repeated bindings: "+steady);
        s.mode=Mode.Split;mark.Draw(world,s,p);if(root.activeSelf)throw new Exception("lost ship");
        File.WriteAllText(args[1],JsonSerializer.Serialize(record));
        Console.WriteLine($"PASS {record.Count} managed plate captures; {kit.kept} stage-owned meshes; 10000 unchanged bindings / {steady} managed bytes");
    }
}
