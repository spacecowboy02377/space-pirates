// CPU scene recorder, not a player. Bind Unity's actual value types; intercept
// only engine calls which require a running player. Use Unity's Y-X-Z order.
extern alias engine;
global using Vector3=engine::UnityEngine.Vector3;
global using Vector2=engine::UnityEngine.Vector2;
global using Matrix4x4=engine::UnityEngine.Matrix4x4;
global using BoneWeight=engine::UnityEngine.BoneWeight;
global using Bounds=engine::UnityEngine.Bounds;
global using Color=engine::UnityEngine.Color;
global using Color32=engine::UnityEngine.Color32;
global using TextureFormat=engine::UnityEngine.TextureFormat;
global using FilterMode=engine::UnityEngine.FilterMode;
global using TextureWrapMode=engine::UnityEngine.TextureWrapMode;
global using IndexFormat=engine::UnityEngine.Rendering.IndexFormat;
global using RuntimeInitializeOnLoadMethod=engine::UnityEngine.RuntimeInitializeOnLoadMethodAttribute;
global using RuntimeInitializeLoadType=engine::UnityEngine.RuntimeInitializeLoadType;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Q=System.Numerics.Quaternion;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityEngine {
    public static class Mathf {
        public const float PI=MathF.PI, Rad2Deg=180f/PI;
        public static float Sin(float a)=>MathF.Sin(a);
        public static float Cos(float a)=>MathF.Cos(a);
        public static float Sqrt(float a)=>MathF.Sqrt(a);
        public static float Pow(float a,float b)=>MathF.Pow(a,b);
        public static float Exp(float a)=>MathF.Exp(a);
        public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
        public static float Min(float a,float b)=>MathF.Min(a,b);
        public static float Max(float a,float b)=>MathF.Max(a,b);
        public static float Clamp01(float x)=>Math.Clamp(x,0,1);
        public static float Clamp(float x,float l,float h)=>Math.Clamp(x,l,h);
        public static int Clamp(int x,int l,int h)=>Math.Clamp(x,l,h);
        public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
    }
    public readonly struct Quaternion {
        public readonly Q q;
        Quaternion(Q value){ q=value; }
        public static Quaternion identity=>new(Q.Identity);
        public static Quaternion Euler(float x,float y,float z)=>new(Q.CreateFromYawPitchRoll(y/Mathf.Rad2Deg,x/Mathf.Rad2Deg,z/Mathf.Rad2Deg));
        public static Quaternion Inverse(Quaternion r)=>new(Q.Inverse(r.q));
        public static Quaternion FromToRotation(Vector3 a,Vector3 b){
            a.Normalize(); b.Normalize(); var c=Vector3.Cross(a,b);
            return new(Q.Normalize(new Q(c.x,c.y,c.z,1+Vector3.Dot(a,b))));
        }
        public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>new(Q.Slerp(a.q,b.q,t));
        public static Vector3 operator *(Quaternion a,Vector3 b)=>new engine::UnityEngine.Quaternion(a.q.X,a.q.Y,a.q.Z,a.q.W)*b;
        public static bool operator ==(Quaternion a,Quaternion b)=>Q.Dot(a.q,b.q)>.999999f;
        public static bool operator !=(Quaternion a,Quaternion b)=>!(a==b);
        public override bool Equals(object o)=>o is Quaternion r && q.Equals(r.q);
        public override int GetHashCode()=>q.GetHashCode();
    }
    public class Object {
        public string name;
        public int destroyed;
        public static implicit operator bool(Object o)=>o!=null;
        public static void Destroy(Object o){if(o && ++o.destroyed>1)throw new Exception("double destroy: "+o.name);}
    }
    public sealed class TextAsset:Object { public byte[] bytes; }
    public static class Resources {
        public static T Load<T>(string key) where T:class=>new TextAsset{bytes=File.ReadAllBytes("Unity/Assets/Resources/"+key+".bytes")} as T;
    }
    public sealed class GameObject:Object {
        public readonly Transform transform;
        public bool activeSelf=true;
        public int layer;
        readonly Dictionary<Type,object> components=new();
        public GameObject(string name){this.name=name;transform=new Transform{gameObject=this};}
        public T AddComponent<T>() where T:new(){var item=new T();components.Add(typeof(T),item);return item;}
        public T GetComponent<T>() where T:class=>components.GetValueOrDefault(typeof(T)) as T;
        public void SetActive(bool value)=>activeSelf=value;
    }
    public sealed class Transform:Object {
        public GameObject gameObject;
        public Transform parent;
        public Vector3 localPosition, localScale=Vector3.one;
        public Quaternion localRotation=Quaternion.identity;
        public List<Transform> children=new();
        public void SetParent(Transform next,bool preserve){
            if(preserve)throw new Exception("not local");
            parent?.children.Remove(this);parent=next;parent?.children.Add(this);
        }
        public T GetComponent<T>() where T:class=>gameObject.GetComponent<T>();
        public Transform Find(string n)=>children.SingleOrDefault(x=>x.gameObject.name==n);
        public Vector3 Apply(Vector3 v)=>localPosition+localRotation*Vector3.Scale(localScale,v);
    }
    public class MeshRenderer:Object {
        public Material sharedMaterial;
        public Material[] sharedMaterials;
        public bool enabled=true, receiveShadows=true;
        public ShadowCastingMode shadowCastingMode=ShadowCastingMode.On;
    }
    public enum SkinQuality { Bone1 }
    public sealed class SkinnedMeshRenderer:MeshRenderer {
        public Transform[] bones;
        public Transform rootBone;
        public Mesh sharedMesh;
        public Bounds localBounds;
        public SkinQuality quality;
        public Vector3 Point(int i)=>bones[sharedMesh.boneWeights[i].boneIndex0].Apply(sharedMesh.vertices[i]);
    }
    public sealed class MeshFilter:Object {public Mesh sharedMesh;}
    public sealed class Mesh:Object {
        public IndexFormat indexFormat;
        public int subMeshCount=1;
        public List<Vector3> vertices, normals;
        public List<Vector2> uv;
        public Matrix4x4[] bindposes;
        public BoneWeight[] boneWeights;
        public int vertexCount=>vertices.Count;
        public bool uploaded, tangent;
        public Dictionary<int,int[]> triangles=new();
        public void SetVertices(List<Vector3> v)=>vertices=new(v);
        public void SetNormals(List<Vector3> n)=>normals=new(n);
        public void SetUVs(int index,List<Vector2> values)=>uv=new(values);
        public void SetTriangles(int[] ix,int sub,bool calculate=true,int offset=0)=>triangles[sub]=ix.Select(i=>i+offset).ToArray();
        public void SetTriangles(List<int> ix,int sub,bool calculate=true)=>SetTriangles(ix.ToArray(),sub,calculate);
        public void UploadMeshData(bool release)=>uploaded=release;
        public void MarkDynamic(){} public void Clear()=>triangles.Clear();
        public void RecalculateNormals(){} public void RecalculateBounds(){} public void RecalculateTangents()=>tangent=true;
    }
    public sealed class Texture2D:Object {
        public FilterMode filterMode; public TextureWrapMode wrapMode;
        public Texture2D(int w,int h,TextureFormat f,bool m,bool l){}
        public void SetPixels32(Color32[] c){} public void Apply(bool m,bool r){}
    }
    public sealed class Material:Object {
        readonly Dictionary<string,Texture2D> maps=new();
        public Material(Material src=null){}
        public void SetTexture(string key,Texture2D t)=>maps[key]=t;
        public Texture2D GetTexture(string key)=>maps[key];
    }
}
namespace UnityEngine.Rendering {public enum ShadowCastingMode {On,Off}}
namespace UnityEngine.Rendering.HighDefinition {
    public static class HDMaterial {
        public static void SetEmissiveColor(Material mat,Color c){} public static void ValidateMaterial(Material mat){}
    }
}
namespace Solar {
    public static class Finish {public static Material Get(string k,Color t,float m,float s,Color e)=>new Material();}
    public class StageKit {
        public static Material Surface(string k,string hex,float glow)=>new Material();
        public GameObject Part(string n,Transform parent,Mesh mesh,Material mat,Vector3 pt,Vector3 size){
            var item=new GameObject(n); item.transform.SetParent(parent,false);
            item.AddComponent<MeshFilter>().sharedMesh=mesh; item.AddComponent<MeshRenderer>().sharedMaterial=mat;return item;
        }
    }
}
