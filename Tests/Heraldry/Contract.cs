// Recording scene and PBR boundaries only. Real production FleetMesh + Heraldry loaders.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using Solar;

namespace UnityEngine.Rendering { public enum IndexFormat { UInt16, UInt32 } }
namespace UnityEngine {
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {}
    }
    public class Object {
        public string name;
        public bool destroyed;
        public static void Destroy(Object value) { value.destroyed = true; }
    }
    public struct Vector3 { public float x,y,z; public Vector3(float a,float b,float c){x=a;y=b;z=c;} }
    public struct Vector2 { public Vector2(float x,float y){} }
    public struct Vector4 { public Vector4(float x,float y,float z,float w){} }
    public struct Color {
        public float r,g,b,a;
        public Color(float x,float y,float z,float w=1){r=x;g=y;b=z;a=w;}
        public static Color black => new Color(0,0,0);
        static float Gamma(float c) => c<=.0031308f ? c*12.92f : 1.055f*MathF.Pow(c,1/2.4f)-.055f;
        public Color gamma => new Color(Gamma(r),Gamma(g),Gamma(b),a);
    }
    public class TextAsset : Object { public byte[] bytes; }
    public static class Resources {
        public static string project,fixture;
        public static int reads;
        public static T Load<T>(string path) where T:class {
            bool crest=path.StartsWith("Heraldry/");
            if(crest)++reads;
            string file=Path.Combine(crest?fixture:project,"Unity/Assets/Resources",path+".bytes");
            return File.Exists(file)?new TextAsset{bytes=File.ReadAllBytes(file)} as T:null;
        }
    }
    public class Transform {
        public GameObject gameObject;
        public List<GameObject> children=new List<GameObject>();
        Transform parent;
        public Transform Find(string name)=>children.SingleOrDefault(c=>c.name==name)?.transform;
        public void SetParent(Transform next,bool world){
            if(world) throw new Exception("Expected local parenting");
            parent?.children.Remove(gameObject);parent=next;parent?.children.Add(gameObject);
        }
    }
    public class GameObject:Object {
        public Transform transform;
        readonly Dictionary<Type,object> parts=new Dictionary<Type,object>();
        public GameObject(string n){name=n;transform=new Transform{gameObject=this};}
        public T GetComponent<T>() where T:class => parts.GetValueOrDefault(typeof(T)) as T;
        public T AddComponent<T>() where T:class,new(){var value=new T(); parts.Add(typeof(T),value);return value;}
        public void SetActive(bool active){}
    }
    public class MeshFilter { public Mesh sharedMesh; }
    public class MeshRenderer { public Material sharedMaterial; public Material[] sharedMaterials; }
    public class Mesh:Object {
        public Rendering.IndexFormat indexFormat;
        public Vector3[] vertices,normals; public Vector4[] tangents;public Vector2[] uv;public int[] triangles;
        public int subMeshCount;
        public readonly List<int[]> groups=new List<int[]>();
        public bool bounds,uploaded;
        public void RecalculateBounds(){bounds=true;}
        public void UploadMeshData(bool release){uploaded=release;}
        public void SetTriangles(int[] faces,int group,bool updateBounds){groups.Insert(group,faces);}
    }
    public enum TextureFormat {RGBA32} public enum TextureWrapMode{Clamp} public enum FilterMode{Trilinear}
    public class Texture2D:Object {
        public int anisoLevel; public FilterMode filterMode;public TextureWrapMode wrapMode;
        public Texture2D(int x,int y,TextureFormat f,bool m,bool linear){}
        public bool LoadImage(byte[] data,bool release)=>data.Length>0;
    }
    public class Material:Object {
        public Color tint;public float metal,smooth;
        public Material(){} public Material(Material m){}
        public bool HasProperty(string key)=>false;
        public void SetTexture(string key,Texture2D texture){}
        public void SetFloat(string key,float value){
            if(key!="_AlbedoAffectEmissive"||value!=1f)throw new NotSupportedException(key);
        }
    }
}
namespace Solar {
    public static class Finish {
        public static Material Get(string key,Color tint,float metallic,float smoothness,Color emission) =>
            new Material{tint=tint,metal=metallic,smooth=smoothness};
    }
}

class Contract {
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static void Near(float x,float y){Check(Math.Abs(x-y)<1e-6f,$"{x} vs {y}");}
    static float Linear(float c)=>c<=.04045f?c/12.92f:MathF.Pow((c+.055f)/1.055f,2.4f);
    static void Compare(Vector3[] actual, JsonElement expected){
        Check(actual.Length*3==expected.GetArrayLength(),"element count");
        int i=0;
        foreach(var v in actual){Near(-v.x,expected[i++].GetSingle());Near(v.y,expected[i++].GetSingle());Near(v.z,expected[i++].GetSingle());}
    }
    static GameObject Find(GameObject ship,string side)=>ship.transform.Find(side).Find("Heraldry")?.gameObject;
    static Mesh MeshOf(GameObject go)=>go.GetComponent<MeshFilter>().sharedMesh;
    static Material[] Paint(GameObject go)=>go.GetComponent<MeshRenderer>().sharedMaterials;
    static void Main(string[] args){
        Resources.project=args[0];Resources.fixture=args[1];
        using var web=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(args[1],"web.json")));
        var shared=new List<Mesh>();
        foreach(var entry in web.RootElement.EnumerateObject()){
            int design=int.Parse(entry.Name);
            var a=FleetMesh.Create(design);var b=FleetMesh.Create(design);
            Heraldry.Detach(a); // Accept integration at either FleetMesh.Create or its caller.
            int[] Counts()=>a.transform.children.Select(go=>go.transform.children.Count).ToArray();
            var before=Counts();
            Heraldry.Attach(a,design);var initial=Find(a,"Bow");
            Heraldry.Attach(a,design);Heraldry.Attach(b,design);
            Check(initial!=null && initial==Find(a,"Bow"),"idempotent attach");
            foreach(var side in entry.Value.EnumerateObject()){
                var node=Find(a,side.Name);var other=Find(b,side.Name);
                var mesh=MeshOf(node);shared.Add(mesh);
                Check(node!=other && mesh==MeshOf(other) && Paint(node)[0]==Paint(other)[0],"independent vessels, shared GPU assets");
                Check(mesh.bounds&&mesh.uploaded,"static mesh");
                var expected=side.Value;
                Compare(mesh.vertices,expected.GetProperty("xyz"));Compare(mesh.normals,expected.GetProperty("normals"));
                var indices=expected.GetProperty("indices");int k=0;
                Check(mesh.subMeshCount==expected.GetProperty("groups").GetArrayLength(),"submesh count");
                for(int j=0;j<mesh.subMeshCount;j++){
                    var triangles=mesh.groups[j];Check(triangles.Length==expected.GetProperty("groups")[j].GetInt32(),"material coverage");
                    for(int i=0;i<triangles.Length;i+=3)foreach(int v in new[]{0,2,1})Check(triangles[i+v]==indices[k++].GetInt32(),"Unity winding");
                    var m=Paint(node)[j];var p=expected.GetProperty("pbr")[j];
                    Near(Linear(m.tint.r),p[0].GetSingle());Near(Linear(m.tint.g),p[1].GetSingle());Near(Linear(m.tint.b),p[2].GetSingle());
                    Near(m.metal,p[3].GetSingle());Near(1-m.smooth,p[4].GetSingle());
                }
            }
            Heraldry.Detach(a);Heraldry.Detach(a);
            Check(Counts().SequenceEqual(before)&&!MeshOf(Find(b,"Bow")).destroyed,"detach only this vessel");
            Heraldry.Attach(a,design);Check(MeshOf(Find(a,"Bow"))==MeshOf(initial),"cache reuse");
            Heraldry.Attach(a,design==2?5:2);
            Check(MeshOf(Find(a,"Bow"))!=MeshOf(Find(b,"Bow")),"refit must not mutate its sibling");
            Heraldry.Detach(a);Heraldry.Detach(b);
            Console.WriteLine(entry.Name+" managed FleetMesh hierarchy and Three parity OK");
        }
        Check(Resources.reads==4,"one resource read per design");
        Heraldry.ClearCache();Check(shared.All(mesh=>mesh.destroyed),"cache teardown");
    }
}
