// Standalone, no Unity process: tiny recording doubles at the scene/material boundary.
// The production loader itself opens the four real SCF2 payloads and builds the hierarchy.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace UnityEngine.Rendering { public enum IndexFormat {UInt16, UInt32} }
namespace UnityEngine {
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {}
    }
    public class Object {
        public string name;
        // These geometry tests never reset the subsystem or invalidate a material.
        public static void Destroy(Object item) => throw new InvalidOperationException("Unexpected template release");
    }
    public struct Vector3 { public float x,y,z; public Vector3(float a,float b,float c){x=a;y=b;z=c;} }
    public struct Vector4 { public float x,y,z,w; public Vector4(float a,float b,float c,float d){x=a;y=b;z=c;w=d;} }
    public struct Vector2 { public float x,y; public Vector2(float a,float b){x=a;y=b;} }
    public struct Color { public float r,g,b,a; public Color(float x,float y,float z,float w=1){r=x;g=y;b=z;a=w;} }
    public class TextAsset { public byte[] bytes; }
    public static class Resources {
        public static int reads;
        public static T Load<T>(string path) where T:class {
            ++reads; string file=Path.Combine("Unity/Assets/Resources",path+".bytes");
            if (!File.Exists(file)) return null; return new TextAsset{bytes=File.ReadAllBytes(file)} as T;
        }
    }
    public class Transform {
        public GameObject owner; public List<GameObject> children=new List<GameObject>();
        public void SetParent(Transform p,bool world){ if(world)throw new Exception("expected local");p.children.Add(owner); }
    }
    public class GameObject:Object {
        public Transform transform; public MeshFilter mf;public MeshRenderer mr;
        public GameObject(string n){name=n;transform=new Transform{owner=this};}
        public T AddComponent<T>() where T:class,new(){var t=new T(); if(t is MeshFilter)mf=t as MeshFilter; if(t is MeshRenderer)mr=t as MeshRenderer; return t;}
    }
    public class MeshFilter {public Mesh sharedMesh;} public class MeshRenderer {public Material sharedMaterial;}
    public class Mesh:Object {
        public Vector3[] vertices,normals; public Vector4[] tangents;public Vector2[] uv;public int[] triangles;
        public UnityEngine.Rendering.IndexFormat indexFormat; public bool bounds; public void RecalculateBounds(){bounds=true;}
    }
    public enum TextureFormat {RGBA32} public enum TextureWrapMode{Clamp} public enum FilterMode{Trilinear}
    public class Texture2D:Object {
        public int anisoLevel; public FilterMode filterMode;public TextureWrapMode wrapMode;
        public Texture2D(int x,int y,TextureFormat f,bool m,bool linear){if(!m || linear)throw new Exception("mips / sRGB");}
        public bool LoadImage(byte[] b,bool unreadable){return b.Length>1000 && b[0]==137 && b[1]==80 && b[2]==78 && b[3]==71;}
    }
    public class Material:Object {
        public bool copied,glowFollowsPaint; public string key; public Dictionary<string,Texture2D> maps=new Dictionary<string,Texture2D>();
        public Material(string k){key=k;} public Material(Material m){key=m.key;copied=true;}
        public void SetFloat(string slot,float value){
            if(!copied||slot!="_AlbedoAffectEmissive"||value!=1||key!="cloth")throw new Exception("unexpected glow property");
            glowFollowsPaint=true;
        }
        public bool HasProperty(string k){return k=="_BaseMap"||k=="_BaseColorMap"||k=="_MainTex";}
        public void SetTexture(string slot,Texture2D map){ if(!copied)throw new Exception("mutated shared material");maps.Add(slot,map);}
    }
}
namespace Solar {
    public static class Finish {
        public static Material Get(string key,Color tint,float metallic,float smoothness,Color emission){
            if(!new[]{"metal","wood","gold","glass","cloth"}.Contains(key)||metallic<0||metallic>1||smoothness<0||smoothness>1)throw new Exception("invalid finish"); return new Material(key);
        }
    }
    public class LoaderContract {
        static void Check(bool good,string message){if(!good)throw new Exception(message);}
        static void Main(){
            string[] names={"Bow","Hull","Stern","Keel","Drive","ForeSail","AftSail"};
            foreach(int d in new[]{2,5,10,24}){
                GameObject a=FleetMesh.Create(d),b=FleetMesh.Create(d); Check(a!=b,"reused instance");
                var parents=a.transform.children;Check(parents.Select(p=>p.name).SequenceEqual(names),"damage roots");
                int faces=0,curtains=0,renderers=0;
                for(int i=0;i<7;i++){
                    var children=parents[i].transform.children;Check(children.Count>0,"empty "+names[i]);
                    for(int k=0;k<children.Count;k++){
                        var child=children[k];var other=b.transform.children[i].transform.children[k];
                        var m=child.mf.sharedMesh;var mat=child.mr.sharedMaterial;
                        Check(m==other.mf.sharedMesh && mat==other.mr.sharedMaterial && child!=other,"mesh sharing");
                        int n=m.vertices.Length;Check(m.bounds && n==m.normals.Length && n==m.tangents.Length && n==m.uv.Length,"layout");
                        Check(m.triangles.All(j=>j>=0 && j<n),"indices");faces+=m.triangles.Length/3;renderers++;
                        Check(mat.glowFollowsPaint==child.name.StartsWith("Curtain_"),"dyed sail emission");
                        if(child.name.StartsWith("Curtain")){
                            Check(i>=5 && mat.key=="cloth" && mat.maps.Count==3 && mat.copied,"curtain material");
                            Check(m.uv.All(p=>p.x>=0 && p.y>=0 && p.x<=1 && p.y<=1),"cloth UVs");curtains++;
                        }
                    }
                }
                Check(curtains>=2 && faces>50000 && renderers<65,"geometry"); Console.WriteLine("{0}: {1} batches, {2} faces, {3} curtains",d,renderers,faces,curtains);
            }
            Check(Resources.reads==4,"expected design cache");bool invalid=false;try{FleetMesh.Create(-1);}catch(ArgumentOutOfRangeException){invalid=true;} Check(invalid,"design validation");
        }
    }
}
