// Link the unmodified factories/readers. Only record native-boundary writes; no rendered objects.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Solar;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityEngine {
    public class Object {
        public string name;
        public static implicit operator bool(Object o) => o != null;
        public static void Destroy(Object o) { }
    }
    public class Shader : Object { public static Shader Find(string s) => new Shader {name=s}; }
    public class Texture2D : Object {
        public int anisoLevel; public FilterMode filterMode; public TextureWrapMode wrapMode;
        public bool linear; public string file;
        public Texture2D(int w,int h,TextureFormat f,bool mip,bool linear) {this.linear=linear;}
        public Texture2D(string path) { file=path; }
        public bool LoadImage(byte[] bytes,bool release) {
            file=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()+".png";
            File.WriteAllBytes(file,bytes); return true;
        }
    }
    public class TextAsset : Object {public byte[] bytes;}
    public static class Resources {
        public static string root;
        public static T[] LoadAll<T>(string folder)=>Array.Empty<T>();
        public static T Load<T>(string key) where T:Object {
            if(typeof(T)==typeof(TextAsset))return new TextAsset{bytes=File.ReadAllBytes(Path.Combine(root,key+".bytes"))} as T;
            if(typeof(T)==typeof(Texture2D)&&File.Exists(Path.Combine(root,key+".png")))return new Texture2D(key+".png") as T;
            throw new FileNotFoundException(key);
        }
    }
    // Keep gamma-space values for the independent transfer check. Color.linear and HTML parsing are native.
    public readonly record struct Color(float r,float g,float b,float a=1) {
        public float[] Rgb()=>new[]{r,g,b};
        public static Color operator *(Color c,float k)=>new(c.r*k,c.g*k,c.b*k,c.a*k);
        static float L(float c)=>c<=.04045f?c/12.92f:c<1?MathF.Pow((c+.055f)/1.055f,2.4f):MathF.Pow(c,2.2f);
        public Color linear=>new(L(r),L(g),L(b),a);
    }
    public static class ColorUtility {
        public static bool TryParseHtmlString(string hex,out Color c) {
            var b=Convert.FromHexString(hex[1..]);c=new Color(b[0]/255f,b[1]/255f,b[2]/255f);return true;
        }
    }
    public class Material : Object {
        public HideFlags hideFlags; public Shader shader; public Color emission;
        public Dictionary<string,float> floats=new(); public Dictionary<string,Color> colors=new();
        public Dictionary<string,Texture2D> textures=new(); public bool submitted;
        public Material(Shader s){shader=s;}
        public Material(Material m){shader=m.shader;floats=new(m.floats);colors=new(m.colors);textures=new(m.textures);emission=m.emission;submitted=m.submitted;}
        public void SetFloat(string key,float n)=>floats[key]=n;
        public void SetColor(string key,Color c)=>colors[key]=c;
        public void SetTexture(string key,Texture2D t)=>textures[key]=t;
        public bool HasProperty(string key)=>key=="_BaseColorMap";
        public object Trace(){
            if(!submitted||shader.name!="HDRP/Lit")throw new Exception("unsubmitted material");
            var b=textures["_BaseColorMap"];
            return new {name, floats, tint=colors["_BaseColor"].Rgb(), emissionModel=emission.Rgb(),
                maps=textures.ToDictionary(x=>x.Key,x=>x.Value.file), paintLinear=b.linear,paintWrap=b.wrapMode.ToString()};
        }
    }
    public sealed class Mesh : Object {
        public IndexFormat indexFormat; public int subMeshCount; public bool calc;
        public Vector3[] vertices,normals; public Vector2[] uv; public Vector4[] tangents;
        public readonly List<(int[] ix,int start)> slots=new();
        public int[] triangles { set=>SetTriangles(value,0,false,0); }
        public void SetTriangles(int[] a,int slot,bool bounds,int offset){if(slot!=slots.Count)throw new Exception();slots.Add((a,offset));}
        public void SetVertices(List<Vector3> p)=>vertices=p.ToArray();
        public void SetNormals(List<Vector3> n)=>normals=n.ToArray();
        public void SetUVs(int channel,List<Vector2> u){if(channel!=0)throw new Exception();uv=u.ToArray();}
        public void RecalculateBounds(){} public void RecalculateTangents()=>calc=true;
        public void UploadMeshData(bool release){} public void RecalculateNormals()=>throw new NotSupportedException();
        public void CombineMeshes(CombineInstance[] b)=>throw new NotSupportedException();
        float[] Corner(int j){var p=vertices[j];var n=normals[j];var t=tangents?[j]??default;var u=uv[j];
            return new[]{p.x,p.y,p.z,n.x,n.y,n.z,t.x,t.y,t.z,t.w,u.x,u.y};}
        public object Trace(int slot,Material mat){
            var (ix,start)=slots[slot];int triangles=ix.Length/3;
            var sample=Enumerable.Range(0,Math.Min(12,triangles)).Select(k=>(int)((k+.371)*triangles/Math.Min(12,triangles)))
                .Select(i=>new {i, corners=ix.Skip(i*3).Take(3).Select(j=>Corner(j+start)).ToArray()}).ToArray();
            return new {name,slot,triangles,calc,explicitTangents=tangents!=null,sample,material=mat.Trace()};
        }
    }
    public class Transform {public Vector3 localPosition,localScale;public void SetParent(Transform p,bool preserve){}}
    public class MeshFilter {public Mesh sharedMesh;}
    public class MeshRenderer {
        public Material[] sharedMaterials;public Material sharedMaterial{set=>sharedMaterials=new[]{value};}
    }
    public class GameObject : Object {
        public Transform transform=new();public static List<GameObject> loaded=new();
        public GameObject(string s){name=s;loaded.Add(this);}
        readonly Dictionary<Type,object> components=new();
        public T AddComponent<T>()where T:new(){var c=new T();components.Add(typeof(T),c);return c;}
        public T GetComponent<T>()=>(T)components[typeof(T)];
        public static GameObject CreatePrimitive(PrimitiveType p)=>throw new NotSupportedException();
        public void SetActive(bool b)=>throw new NotSupportedException();
        public static object[] Export()=>loaded.Where(x=>x.components.Count!=0).SelectMany(x=>
            x.GetComponent<MeshRenderer>().sharedMaterials.Select((m,i)=>x.GetComponent<MeshFilter>().sharedMesh.Trace(i,m))).ToArray();
    }
    public struct CombineInstance {public Mesh mesh;public Matrix4x4 transform;}
}
namespace UnityEngine.Rendering.HighDefinition {
    public static class HDMaterial {
        public enum RenderingPass { Default }
        public static void SetEmissiveColor(Material m,Color c)=>m.emission=c;
        public static void SetRenderingPass(Material m,RenderingPass p)=>throw new NotSupportedException();
        public static void ValidateMaterial(Material m)=>m.submitted=true;
    }
}
static class Program {
    static void Main(string[] args){
        Resources.root=args[0];var models=new Dictionary<string,object>();
        foreach(var far in new[]{false,true})foreach(var id in new[]{2,5,10,24}){
            GameObject.loaded.Clear();FleetMesh.Create(id,far);models[(far?"lod/":"")+id.ToString("00")]=GameObject.Export();
        }
        foreach(var id in new[]{"Captain","Officer","Crew","Port","Market"}){
            GameObject.loaded.Clear();Harbor.Create(id);models[id]=GameObject.Export();
        }
        foreach(var id in new[]{"cabin","deck","robot"}){
            var layout=id=="cabin"?Compartment.Layout():id=="deck"?Compartment.Deck():Compartment.Drone();
            models[id]=layout.GroupBy(x=>(x.surface,x.hex,x.glow)).Select(g=>new {
                g.Key.surface,g.Key.hex,g.Key.glow,count=g.Count(),pipes=g.Count(x=>x.pipe),
                items=g.Select(t=>new {t.tag,t.pipe,t.x,t.y,t.z,t.w,t.h,t.d,t.bank,t.yaw}).ToArray(),
                material=StageKit.Surface(g.Key.surface,g.Key.hex,g.Key.glow).Trace()}).ToArray();
        }
        File.WriteAllText("native.json",JsonSerializer.Serialize(models));
    }
}
