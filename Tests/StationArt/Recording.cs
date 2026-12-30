// The real Unity renderer runs against a recording boundary here. No editor,
// engine instance or shaders. The separate API compile uses installed DLLs.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine {
    public class Object {public string name;}
    public class GameObject:Object {
        public readonly Transform transform=new Transform();
        public MeshRenderer renderer;public Mesh mesh;public Material mat;
        public T GetComponent<T>() where T:class => renderer as T;
    }
    public class Transform {public readonly List<GameObject> children=new List<GameObject>();}
    public struct Vector2 {public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}}
    public struct Vector3 {
        public float x,y,z;public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 zero=>default;public static Vector3 one=>new Vector3(1,1,1);
    }
    public struct Color {
        public float r,g,b;public static Color black=>default;public static Color white=>new Color{r=1,g=1,b=1};
        public static Color operator *(Color c,float s)=>new Color{r=c.r*s,g=c.g*s,b=c.b*s};
    }
    public struct Color32 {
        public byte r,g,b,a;public Color32(byte r,byte g,byte b,byte a){this.r=r;this.g=g;this.b=b;this.a=a;}
    }
    public enum FilterMode {Bilinear,Point}
    public enum TextureFormat {RGBA32}
    public enum TextureWrapMode {Repeat,Clamp}
    public class Texture2D:Object {
        public Color32[] pixels;public FilterMode filterMode;public TextureWrapMode wrapMode;
        public Texture2D(int w,int h,TextureFormat format,bool mipChain,bool linear){
            if(h!=1||mipChain||!linear)throw new Exception("expected single row linear palette");pixels=new Color32[w];
        }
        public void SetPixels32(Color32[] colors){colors.CopyTo(pixels,0);}
        public void Apply(bool mip,bool clear){}
    }
    public class Material:Object {
        public Texture2D map;public Color gain;public bool validated;
        public Material(){}public Material(Material original){name=original.name;}
        public void SetTexture(string property,Texture2D texture){if(property=="_EmissiveColorMap")map=texture;}
        public void SetColor(string property,Color c){}
        public void SetFloat(string property,float value){}
    }
    public static class Resources {public static T Load<T>(string key) where T:Object,new()=>new T{name=key};}
    public class Mesh:Object {
        public Vector3[] vertices;public Vector2[] uv;public int[] indices;public int writes;
        public void RecalculateBounds(){}public void MarkDynamic(){}
        public void SetTriangles(int[] data,int offset,int count,int part,bool bounds){
            if(part!=0)throw new Exception("extra submesh");writes++;indices=data.AsSpan(offset,count).ToArray();
        }
    }
    public class MeshRenderer {public bool enabled=true,receiveShadows=true;public Rendering.ShadowCastingMode shadowCastingMode=Rendering.ShadowCastingMode.On;}
}
namespace UnityEngine.Rendering {public enum ShadowCastingMode {Off,On}}
namespace UnityEngine.Rendering.HighDefinition {
    public static class HDMaterial {
        public static void SetEmissiveColor(Material m,Color c){m.gain=c;}
        public static bool ValidateMaterial(Material m){m.validated=true;return true;}
    }
}
namespace Solar {
    sealed class StageKit:IDisposable {
        public readonly HashSet<UnityEngine.Object> kept=new HashSet<UnityEngine.Object>();
        public T Keep<T>(T obj) where T:UnityEngine.Object {if(!kept.Add(obj))throw new Exception("repeated Keep");return obj;}
        public GameObject Part(string name,Transform parent,Mesh mesh,Material material,Vector3 position,Vector3 scale){
            if((position.x,position.y,position.z)!=(0,0,0)||(scale.x,scale.y,scale.z)!=(1,1,1))throw new Exception("unexpected transformation");
            var obj=new GameObject{name=name,renderer=new MeshRenderer(),mesh=mesh,mat=material};parent.children.Add(obj);return obj;
        }
        public void Dispose(){kept.Clear();}
    }
}
