// CPU scene boundary only. As in Art/Shipyard/Tests/LoaderContract.cs, FleetMesh
// itself reads Resources. All local transforms in the unposed ship are identity.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace UnityEngine.Rendering {
    public enum IndexFormat { UInt16, UInt32 }
    public enum MeshUpdateFlags { DontRecalculateBounds }
}
namespace UnityEngine.Rendering.HighDefinition { }
namespace UnityEngine {
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { }
    }
    public class Object {
        public static void Destroy(Object item)=>throw new InvalidOperationException("Unexpected template release");
        public string name;
        public static int live;
        public static Mesh Instantiate(Mesh clean) { live++;return clean.Copy(); }
        public static void Destroy(Mesh mesh) {
            if(!mesh.owned||mesh.dead)throw new Exception("Invalid mesh disposal");
            mesh.dead=true;live--;
        }
        public static void Destroy(GameObject obj) {
            if(obj.activeSelf)throw new Exception("Tier still active at disposal");
            obj.transform.parent?.children.Remove(obj.transform);
        }
    }
    public struct Vector3 {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 zero=>default;
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator *(Vector3 a,float s)=>new(a.x*s,a.y*s,a.z*s);
        public static Vector3 operator /(Vector3 a,float s)=>new(a.x/s,a.y/s,a.z/s);
        public float sqrMagnitude=>x*x+y*y+z*z;
        public float magnitude=>MathF.Sqrt(sqrMagnitude);
        public Vector3 normalized=>this/magnitude;
        public static Vector3 Cross(Vector3 a,Vector3 b)=>new(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
        public static float SqrMagnitude(Vector3 a)=>a.sqrMagnitude;
        public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
    }
    public record struct Vector2(float x,float y);
    public record struct Vector4(float x,float y,float z,float w);
    public record struct Color(float r,float g,float b,float a);
    public static class Mathf {
        public static float Sin(float v)=>MathF.Sin(v);
        public static float Cos(float v)=>MathF.Cos(v);
        public static float Min(float x,float y)=>Math.Min(x,y);
    }
    public struct Quaternion {
        public static Quaternion operator *(Quaternion a,Quaternion b)=>default;
        public static Quaternion Euler(float x,float y,float z)=>x==0&&y==0&&z==0?default:throw new Exception("Posed tier");
    }
    public struct Bounds { public void Expand(float padding)=>throw new Exception("Unexpected flutter at LOD boundary"); }
    public struct Matrix4x4 {
        public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>default;
        public Vector3 MultiplyPoint3x4(Vector3 p)=>p;
    }
    public class TextAsset { public byte[] bytes; }
    public static class Resources {
        public static T Load<T>(string path) where T:class => new TextAsset {
            bytes=File.ReadAllBytes(Path.Combine(Environment.GetEnvironmentVariable("FAR_RESOURCES"),path+".bytes")) } as T;
    }
    public class Transform {
        public string name;
        public GameObject gameObject;
        public Vector3 localPosition;
        public Quaternion localRotation;
        public Transform parent;
        public List<Transform> children=new();
        public MeshFilter mesh;
        public void SetParent(Transform p,bool world) { if(world)throw new Exception("Non-local"); parent=p; p.children.Add(this); }
        public Transform Find(string key)=>children.Single(child=>child.name==key);
        public Vector3 TransformPoint(Vector3 p)=>p+localPosition;
        public Vector3 InverseTransformPoint(Vector3 p)=>p-localPosition;
        public Matrix4x4 worldToLocalMatrix=>default;
        public Matrix4x4 localToWorldMatrix=>default;
        public T[] GetComponentsInChildren<T>(bool all) => children.SelectMany(t=>t.GetComponentsInChildren<T>(all))
            .Concat(mesh is T part ? new[]{part} : Array.Empty<T>()).ToArray();
    }
    public class GameObject:Object {
        public Transform transform;
        public bool activeSelf=true;
        public void SetActive(bool active)=>activeSelf=active;
        public GameObject(string n){name=n;transform=new Transform{name=n,gameObject=this};}
        public T AddComponent<T>() where T:new(){var t=new T();if(t is MeshFilter m){m.transform=transform;transform.mesh=m;}return t;}
    }
    public class MeshFilter {public Mesh sharedMesh;public Transform transform;public string name=>transform.name;}
    public class MeshRenderer {public Material sharedMaterial;}
    public class Mesh:Object {
        public Vector3[] vertices,normals; public Vector4[] tangents; public Vector2[] uv; public int[] triangles;
        public Rendering.IndexFormat indexFormat;
        public bool isReadable=>true;
        public int subMeshCount=>1;
        public int vertexCount=>vertices.Length;
        public bool owned,dead;
        public static int writes;
        public Bounds bounds;
        public void MarkDynamic()=>throw new Exception("Unexpected dynamic mesh at LOD boundary");
        public void SetVertices(Vector3[] p,int start,int end,Rendering.MeshUpdateFlags flags)=>throw new Exception("Posed cloth");
        public void SetNormals(Vector3[] p,int start,int end,Rendering.MeshUpdateFlags flags)=>throw new Exception("Posed normals");
        public Mesh Copy()=>new Mesh { name=name, owned=true, vertices=vertices.ToArray(),triangles=triangles.ToArray(),uv=uv.ToArray() };
        public int[] GetTriangles(int n)=>n==0 ? triangles.ToArray() : throw new ArgumentOutOfRangeException();
        public void SetTriangles(List<int> indices,int n,bool bounds){
            if(n!=0||!owned||dead||bounds||indices.Count%3!=0)throw new Exception("Invalid index update");
            writes++;triangles=indices.ToArray();
        }
        public void RecalculateBounds(){ }
    }
    public enum TextureFormat {RGBA32} public enum TextureWrapMode{Clamp} public enum FilterMode{Trilinear}
    public class Texture2D:Object {
        public int anisoLevel; public FilterMode filterMode; public TextureWrapMode wrapMode;
        public Texture2D(int x,int y,TextureFormat f,bool m,bool linear){ }
        public bool LoadImage(byte[] b,bool unreadable)=>b.Length>4 && b[0]==137 && b[1]==80 && b[2]==78 && b[3]==71;
    }
    public class Material:Object {
        public Material(Material source=null){ }
        public bool HasProperty(string k)=>false;
        public void SetTexture(string slot,Texture2D map)=>throw new NotSupportedException();
        public void SetFloat(string key,float value){
            if(key!="_AlbedoAffectEmissive"||value!=1f)throw new NotSupportedException(key);
        }
    }
}
namespace Solar {
    public static class Finish { public static Material Get(string key,Color tint,float metallic,float smoothness,Color emission)=>new(); }
    public class StageKit {
        public static Vector3 P(V v)=>new(v.x,v.y,v.z);
        public GameObject Group(string name)=>new(name);
    }
    public static class Heraldry { public static void Attach(GameObject ship,int design){ } }
    public class IonWake : IDisposable {
        public IonWake(StageKit kit,Transform model,Ship ship){ }
        public void Rebind(Transform next){ }
        public void Draw(Ship ship,float dt){ }
        public void Dispose(){ }
    }
}
