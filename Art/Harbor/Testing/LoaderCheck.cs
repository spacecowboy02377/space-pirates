// Standalone contract fixture, not part of the game. Compile together with Harbor.cs using csc.
// Test actual file reads, shared cached assets, index ranges, material requests and error handling.
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace UnityEngine.Rendering { public enum IndexFormat { UInt16, UInt32 } }
namespace UnityEngine
{
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) {} }
    public struct Color { public float r,g,b; public Color(float x,float y,float z) {r=x;g=y;b=z;} }
    public struct Vector2 { public float x,y; public Vector2(float a,float b){x=a;y=b;} }
    public struct Vector3 { public float x,y,z; public Vector3(float a,float b,float c){x=a;y=b;z=c;} }
    public class Asset { public static implicit operator bool(Asset a) {return a!=null;} }
    public class TextAsset : Asset { public byte[] bytes; }
    public class Material : Asset { public string name; }
    public static class Resources
    {
        public static int reads;
        public static byte[] substitute;
        public static T Load<T>(string path) where T:Asset {
            reads++;
            string file="../../Unity/Assets/Resources/"+path+".bytes";
            if(substitute==null && !File.Exists(file)) return null;
            return new TextAsset{bytes=substitute??File.ReadAllBytes(file)} as T;
        }
    }
    public class MeshFilter { public Mesh sharedMesh; }
    public class MeshRenderer { public Material[] sharedMaterials; }
    public class GameObject {
        public MeshFilter filter; public MeshRenderer renderer; public string name;
        public GameObject(string n) {name=n;}
        public T AddComponent<T>() where T:class,new() {
            var t=new T(); if(t is MeshFilter) filter=t as MeshFilter; if(t is MeshRenderer) renderer=t as MeshRenderer; return t;
        }
    }
    public class Mesh : Asset {
        public string name; public int subMeshCount; public Rendering.IndexFormat indexFormat;
        public int points, normals, uvs, faces, groups, used; public bool bounds, tangents, sent;
        public void SetVertices(List<Vector3> data) {points=data.Count;}
        public void SetNormals(List<Vector3> data) {normals=data.Count;}
        public void SetUVs(int channel,List<Vector2> data) {if(channel!=0)throw new Exception();uvs=data.Count;}
        public void SetTriangles(int[] data,int sub,bool calculateBounds,int baseVertex=0) {
            if(sub!=groups++||sub>=subMeshCount||data.Length%3!=0||data.Length==0)throw new Exception("bad submesh");
            if(baseVertex!=used)throw new Exception("bad base vertex");
            foreach(int i in data) {
                if(i<0 || i>=65535 || i+baseVertex>=points) throw new Exception("bad index");
                used=Math.Max(i+baseVertex+1,used);
            }
            faces+=data.Length/3;
        }
        public void RecalculateBounds(){bounds=true;}
        public void RecalculateTangents(){tangents=true;}
        public void UploadMeshData(bool release){sent=release;}
    }
}
namespace Solar {
    public static class Finish {
        public static Material Get(string key, Color tint, float metallic, float smoothness, Color emission) {
            if(!Array.Exists(new[]{"metal","gold","wood","cloth","glass"},delegate(string s){return key==s;})||metallic<0||metallic>1||smoothness<0||smoothness>1) throw new Exception("bad material");
            return new Material{name=key};
        }
    }
    static class LoaderCheck {
        static int Main(string[] args) {
            try { Run(args); return 0; } catch(Exception e) { Console.Error.WriteLine(e.Message); return 1; }
        }
        static void Run(string[] args) {
            try { Harbor.Create("../Market"); throw new Exception("accepted path"); } catch(ArgumentException) {}
            if(Resources.reads!=0)throw new Exception("read before key check");
            Resources.substitute=new byte[12];
            try { Harbor.Create("Captain"); throw new Exception("accepted corrupt header"); } catch(InvalidDataException) {}
            Resources.substitute=File.ReadAllBytes("../../Unity/Assets/Resources/Harbor/Captain.bytes");
            int offset=52+32*BitConverter.ToInt32(Resources.substitute,44);
            Resources.substitute[offset]=Resources.substitute[offset+1]=255;
            try { Harbor.Create("Captain"); throw new Exception("accepted invalid triangle"); } catch(InvalidDataException) {}
            Array.Resize(ref Resources.substitute,57);
            try { Harbor.Create("Captain"); throw new Exception("accepted truncated batch"); } catch(InvalidDataException) {}
            Resources.substitute=null;
            foreach(string name in args) {
                int reads=Resources.reads;
                GameObject a=Harbor.Create(name),b=Harbor.Create(name); Mesh m=a.filter.sharedMesh;
                if(a==b||a.name!=name||m!=b.filter.sharedMesh||Resources.reads!=reads+1) throw new Exception("cache contract");
                if(m.points<1000||m.uvs!=m.points||m.normals!=m.points||m.used!=m.points||!m.sent||!m.bounds||!m.tangents)throw new Exception("mesh incomplete");
                if(m.indexFormat!=UnityEngine.Rendering.IndexFormat.UInt16)throw new Exception("wide indices waste GPU memory");
                if(m.groups!=a.renderer.sharedMaterials.Length||m.groups!=m.subMeshCount||m.groups>18)throw new Exception("batch mismatch");
                for(int i=0;i<m.groups;i++)if(a.renderer.sharedMaterials[i]!=b.renderer.sharedMaterials[i])throw new Exception("unshared materials");
                Console.WriteLine("PASS {0} {1} vertices {2} triangles {3} submeshes shared across instances",name,m.points,m.faces,m.groups);
            }
        }
    }
}
