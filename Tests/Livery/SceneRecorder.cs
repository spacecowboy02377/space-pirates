// Test-only native-call recorder. Real Unity structs plus production Harbor
// parser, simulation and Livery; no attempt to simulate a renderer or shader.
extern alias engine;
global using Color=engine::UnityEngine.Color;
global using Color32=engine::UnityEngine.Color32;
global using Vector2=engine::UnityEngine.Vector2;
global using Vector3=engine::UnityEngine.Vector3;
global using TextureFormat=engine::UnityEngine.TextureFormat;
global using FilterMode=engine::UnityEngine.FilterMode;
global using TextureWrapMode=engine::UnityEngine.TextureWrapMode;
global using IndexFormat=engine::UnityEngine.Rendering.IndexFormat;
global using ShadowCastingMode=engine::UnityEngine.Rendering.ShadowCastingMode;
global using RuntimeInitializeOnLoadMethod=engine::UnityEngine.RuntimeInitializeOnLoadMethodAttribute;
global using RuntimeInitializeLoadType=engine::UnityEngine.RuntimeInitializeLoadType;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace UnityEngine {
    public class Object {
        public string name;
        public int destroyRequests;
        // Destroy is deferred. A still-live reference must not mask a second request.
        public static void Destroy(Object o){if(o!=null)o.destroyRequests++;}
        public static implicit operator bool(Object o)=>o!=null;
    }
    public sealed class TextAsset:Object { public byte[] bytes; }
    public static class Resources {
        public static T Load<T>(string key) where T:class=>
            new TextAsset{bytes=File.ReadAllBytes("Unity/Assets/Resources/"+key+".bytes")} as T;
    }
    public class GameObject:Object {
        public readonly Transform transform;
        public int layer;
        public bool activeSelf=true;
        readonly Dictionary<Type,object> components=new();
        public GameObject(string n){name=n;transform=new Transform{gameObject=this};}
        public T AddComponent<T>() where T:new(){var component=new T();components.Add(typeof(T),component);return component;}
        public T GetComponent<T>() where T:class=>components.GetValueOrDefault(typeof(T)) as T;
        public void SetActive(bool active)=>activeSelf=active;
    }
    public class Transform:Object {
        public GameObject gameObject;
        public Vector3 localScale=new(1,1,1);
        public readonly List<Transform> children=new();
        Transform parent;
        public T GetComponent<T>() where T:class=>gameObject.GetComponent<T>();
        public Transform Find(string child)=>children.SingleOrDefault(x=>x.gameObject.name==child);
        public void SetParent(Transform next,bool preserve) {
            if(preserve)throw new Exception("Expected local attachment");
            parent?.children.Remove(this); parent=next; parent?.children.Add(this);
        }
    }
    public class MeshRenderer {
        public Material sharedMaterial;
        public Material[] sharedMaterials;
        public ShadowCastingMode shadowCastingMode=ShadowCastingMode.On;
        public bool receiveShadows=true;
    }
    public class MeshFilter {public Mesh sharedMesh;}
    public class Mesh:Object {
        public List<Vector3> vertices;
        public List<Vector2> uv;
        public List<int> triangles;
        public IndexFormat indexFormat;
        public int subMeshCount=1;
        public bool normals,uploaded;
        public void SetVertices(List<Vector3> v)=>vertices=v;
        public void SetUVs(int channel,List<Vector2> v){if(channel==0)uv=v;}
        public void SetTriangles(List<int> t,int index){if(index==0)triangles=t;}
        public void SetTriangles(int[] t,int index,bool calculateBounds,int offset){
            if(index>=subMeshCount || t.Max()+offset>=vertices.Count)throw new Exception("Harbor submesh");
        }
        public void SetNormals(List<Vector3> n)=>normals=n.Count==vertices.Count;
        public void RecalculateNormals()=>normals=true;
        public void RecalculateBounds(){}
        public void RecalculateTangents(){}
        public void UploadMeshData(bool release)=>uploaded=release;
    }
    public class Texture2D:Object {
        public Color32[] pixels;
        public bool immutable;
        public FilterMode filterMode=FilterMode.Bilinear;
        public TextureWrapMode wrapMode=TextureWrapMode.Repeat;
        public Texture2D(int width,int height,TextureFormat format,bool mip,bool linear){
            if(width!=32 || height!=1 || format!=TextureFormat.RGBA32 || mip || linear)throw new Exception("Palette format");
        }
        public void SetPixels32(Color32[] data)=>pixels=data;
        public void Apply(bool mip,bool release)=>immutable=release&&!mip;
    }
    public class Material:Object {
        public readonly Material template;
        public readonly Dictionary<string,Texture2D> maps=new();
        public bool validated;
        public Color emission;
        public Material(Material original=null){template=original;}
        public void SetTexture(string key,Texture2D t)=>maps[key]=t;
        public Texture2D GetTexture(string key)=>maps.GetValueOrDefault(key);
    }
}
namespace UnityEngine.Rendering.HighDefinition {
    public static class HDMaterial {
        public static void SetEmissiveColor(Material mat,Color colour)=>mat.emission=colour;
        public static bool ValidateMaterial(Material mat)=>mat.validated=true;
    }
}
namespace Solar {
    public static class Finish {
        public static readonly Material Blank=new();
        public static Material Get(string key,Color tint,float metal,float smooth,Color emission)=>
            key==""?Blank:new Material();
    }
}
