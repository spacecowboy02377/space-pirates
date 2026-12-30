using System;
using System.Collections.Generic;
using UnityEngine;

// Capture the activation and rotation commands issued by the unmodified
// manometer. GPU resources are sinks, not a test of materials or rasterization.
namespace UnityEngine {
    public sealed partial class Quaternion {
        public Vector3 euler;
        public static Quaternion Euler(float x,float y,float z)=>new(){euler=new(x,y,z)};
    }
    public sealed partial class Transform {
        public Vector3 localPosition;
        public Quaternion localRotation;
    }
    sealed class GameObject {
        public readonly Transform transform=new();
        public bool activeSelf=true;
        public void SetActive(bool on)=>activeSelf=on;
        public static implicit operator bool(GameObject node)=>node!=null;
        public T GetComponent<T>() where T:new()=>new T();
    }
    sealed class MeshRenderer {public Rendering.ShadowCastingMode shadowCastingMode;public bool receiveShadows;}
    sealed class Mesh {
        public string name;
        public void SetVertices(List<Vector3> vertices){}
        public void SetUVs(int index,List<Vector2> uv){}
        public void SetTriangles(List<int> indices,int index){}
    }
    enum TextureFormat {RGBA32}
    enum FilterMode {Point}
    enum TextureWrapMode {Clamp}
    readonly struct Color32 {public Color32(byte r,byte g,byte b,byte a){}}
    sealed partial class Texture2D {
        public FilterMode filterMode;public TextureWrapMode wrapMode;
        public Texture2D(int width,int height,TextureFormat format,bool mip,bool linear){}
        public void SetPixels32(Color32[] values){}
        public void Apply(bool mip,bool release){}
    }
    sealed class Material {
        public Material(Material template){}
        public void SetColor(string name,Color value){}
        public void SetTexture(string name,Texture2D value){}
        public void SetFloat(string name,float value){}
    }
}
namespace UnityEngine.Rendering {enum ShadowCastingMode {Off}}
namespace UnityEngine.Rendering.HighDefinition {
    static class HDMaterial {
        public static void SetEmissiveColor(Material m,Color c){}
        public static void ValidateMaterial(Material m){}
    }
}
namespace Solar {
    sealed partial class StageKit {
        public readonly Dictionary<string,GameObject> nodes=new();
        public T Keep<T>(T item)=>item;
        public GameObject Group(string name,Transform parent)=>nodes[name]=new GameObject();
        public GameObject Part(string name,Transform parent,Mesh mesh,Material mat,Vector3 origin,Vector3 scale)=>Group(name,parent);
    }
    sealed class Dial : IDisposable {
        readonly StageKit kit=new();
        readonly GameObject cabin=new(),market=new();
        readonly Manometer meter;
        public Dial(){meter=new Manometer(kit,cabin);}
        public bool Visible=>kit.nodes["Fore lock / manometer"].activeSelf;
        public bool Inside=>cabin.activeSelf;
        public bool Alarm=>kit.nodes["Lock / low pressure"].activeSelf;
        public float Degrees=>kit.nodes["Lock / brass hand"].transform.localRotation.euler.z;
        public void Paint(GameSession g)=>OrbitalStage.DrawDial(g.State,g.Self,meter,cabin,market);
        public void Dispose()=>meter.Dispose();
    }
}
