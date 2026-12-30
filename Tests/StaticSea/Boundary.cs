// No rendering or UnityEngine.Object allocation. The stage writes to recording sinks with
// the same API. Native rotation primitives alone use a managed, right/up/forward basis.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using N=System.Numerics;

static class EngineMath {
    static Quaternion ToUnity(N.Quaternion q)=>new Quaternion(q.X,q.Y,q.Z,q.W);
    public static Quaternion Euler(float x,float y,float z)=>ToUnity(N.Quaternion.CreateFromYawPitchRoll(
        y*Mathf.Deg2Rad,x*Mathf.Deg2Rad,z*Mathf.Deg2Rad));
    public static Quaternion LookRotation(Vector3 f)=>LookRotation(f,Vector3.up);
    // Preserve the actual camera call inputs for the independent near-pole reconstruction.
    public static Vector3 lastAxis,lastUp;
    public static Quaternion LookRotation(Vector3 f,Vector3 up){
        lastAxis=f;lastUp=up;
        var z=f.normalized;var x=Vector3.Cross(up,z).normalized;var y=Vector3.Cross(z,x);
        if(!(y.sqrMagnitude>.999f))throw new Exception("undefined forward/roll");
        return ToUnity(N.Quaternion.Normalize(N.Quaternion.CreateFromRotationMatrix(new N.Matrix4x4(
            x.x,x.y,x.z,0,y.x,y.y,y.z,0,z.x,z.y,z.z,0,0,0,0,1))));
    }
    public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>ToUnity(N.Quaternion.Slerp(
        new N.Quaternion(a.x,a.y,a.z,a.w),new N.Quaternion(b.x,b.y,b.z,b.w),Math.Clamp(t,0,1)));
    public static float PerlinNoise(float a,float b)=>throw new NotSupportedException("rock noise");
}
namespace UnityEngine {
    public class Object {
        public string name;
        public static implicit operator bool(Object o)=>o!=null;
        public static void Destroy(Object o){} // StageKit.Dispose on failed construction: no native allocations.
    }
    public class Component:Object {
        public GameObject gameObject;
        public Transform transform=>gameObject.transform;
        public T GetComponent<T>() where T:Component=>gameObject.GetComponent<T>();
        public bool TryGetComponent<T>(out T result) where T:Component=>result=GetComponent<T>();
    }
    public class GameObject:Object {
        readonly List<Component> parts=new();
        public readonly Transform transform;
        public GameObject(string name){this.name=name;transform=AddComponent<Transform>();}
        public void SetActive(bool active){}
        public T AddComponent<T>() where T:Component,new(){var t=new T{gameObject=this};parts.Add(t);return t;}
        public T GetComponent<T>() where T:Component=>parts.OfType<T>().SingleOrDefault();
    }
    public class Transform:Component {
        public Vector3 position,localScale=Vector3.one;
        public Vector3 localPosition {get=>position;set=>position=value;}
        public Quaternion rotation=Quaternion.identity;
        public Vector3 right=>rotation*Vector3.right;
        public Vector3 up=>rotation*Vector3.up;
        public Vector3 forward=>rotation*Vector3.forward;
        public List<Transform> children=new();
        public void SetParent(Transform parent,bool world){
            if(world||parent.position!=Vector3.zero||parent.rotation!=Quaternion.identity||parent.localScale!=Vector3.one)
                throw new NotSupportedException("only identity roots in this capture");
            parent.children.Add(this);
        }
        public void SetPositionAndRotation(Vector3 p,Quaternion q){position=p;rotation=q;}
        public Vector3 TransformPoint(Vector3 p)=>position+rotation*p;
        public Vector3 TransformDirection(Vector3 p)=>rotation*p;
    }
    public class Camera:Component {
        public float aspect=16f/9,nearClipPlane=.3f,farClipPlane=1000,fieldOfView=60;
        public bool allowHDR,allowMSAA;
        public DepthTextureMode depthTextureMode;
    }
    public static class Input {
        public static bool begin,held;
        public static Vector3 mousePosition;
        public static Vector2 mouseScrollDelta;
        public static bool GetMouseButtonDown(int b)=>b==1&&begin;
        public static bool GetMouseButton(int b)=>b==1&&held;
    }
    public class Mesh:Object {
        public Vector3[] vertices,normals; public Vector2[] uv; public int[] triangles;
        public void RecalculateNormals()=>throw new NotSupportedException();
        public void RecalculateTangents(){} public void RecalculateBounds(){}
    }
    public class MeshFilter:Component {public Mesh sharedMesh;}
    public class Renderer:Component {
        public Material sharedMaterial;
        public ShadowCastingMode shadowCastingMode=ShadowCastingMode.On;
    }
    public class MeshRenderer:Renderer {}
    public class Texture2D:Object {}
    public class Cubemap:Object {}
    public class Shader:Object {
        public static readonly Dictionary<string,Vector4> globals=new();
        public static void SetGlobalVector(string key,Vector4 value)=>globals[key]=value;
    }
    public class Material:Object {
        public readonly Shader shader; public int renderQueue;
        public readonly Dictionary<string,Texture2D> maps=new();
        public readonly Dictionary<string,float> numbers=new();
        public readonly Dictionary<string,Color> colors=new();
        public readonly Dictionary<string,Vector2> scales=new();
        public Material(Shader s){shader=s;}
        public Material(Material m){shader=m.shader;}
        public void SetTexture(string k,Texture2D x)=>maps[k]=x;
        public void SetTextureScale(string k,Vector2 x)=>scales[k]=x;
        public void SetFloat(string k,float x)=>numbers[k]=x;
        public void SetColor(string k,Color x)=>colors[k]=x;
        public void EnableKeyword(string k){}
    }
    public static class Resources {
        public static string root,cubes;
        public static T Load<T>(string key) where T:Object,new(){
            var path=typeof(T)==typeof(Cubemap)?Path.Combine(cubes,key+".hdr"):
                Path.Combine(root,key+(typeof(T)==typeof(Shader)?".shader":".png"));
            if(!File.Exists(path))return null;
            return new T{name=key};
        }
    }
    public static class Debug {public static string warning; public static void LogWarning(string s)=>warning=s;}
    public class Light:Component {}
    public static class RenderSettings {public static Light sun;}
}
namespace Solar {
    static class Finish {
        public static void Preload(){}
        public static Material Get(string k,Color c,float a,float b,Color e)=>new Material(new Shader{name=k});
    }
    static class Harbor {public static GameObject Create(string k)=>new GameObject(k);}
    public sealed partial class OrbitalStage {
        sealed class Craft {
            public readonly Transform root;
            public readonly int design;
            public Craft(StageKit kit,Ship s,bool far){root=kit.Group(s.name).transform;design=s.design;}
            public void Draw(World w,Ship s,float dt,bool hidden,bool deck,float metres,float eye)=>Pose(root,s,dt);
            public void Dispose(){}
        }
    }
}
