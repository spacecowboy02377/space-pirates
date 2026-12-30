// Isolated, recording Unity API boundary. Compile the production Attach unchanged.
using System;
using System.IO;
using UnityEngine;
using Solar;

namespace UnityEngine {
    public class Object { public string name; public static implicit operator bool(Object o)=>o!=null; }
    public class GameObject:Object {
        public Transform transform;
        public MeshFilter filter; public MeshRenderer renderer;
        public GameObject(string id){name=id;transform=new Transform {gameObject=this};}
        public T AddComponent<T>() where T:new(){var o=new T();if(o is MeshFilter f)filter=f;else if(o is MeshRenderer r)renderer=r;else throw new Exception("Unexpected component");return o;}
    }
    public class Transform:Object {
        public GameObject gameObject;public Transform child;
        public Transform Find(string name)=>child?.gameObject.name==name?child:null;
        public void SetParent(Transform parent,bool keep){if(keep||parent.child!=null)throw new Exception("Unexpected attachment");parent.child=this;}
    }
    public struct Vector3 {public float x,y,z;public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}}
    public struct Color {public float r,g,b;public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;}public Color gamma=>new Color(G(r),G(g),G(b));private static float G(float c)=>c<.0031308f?12.92f*c:1.055f*MathF.Pow(c,1f/2.4f)-.055f;}
    public class Material:Object { public Color glow; }
    public class Mesh:Object {
        public Vector3[] vertices;public int[][] faces;
        public int subMeshCount {set=>faces=new int[value][];}
        public void SetTriangles(int[] triangles,int slot,bool bounds){faces[slot]=triangles;}
        public void RecalculateNormals(){} public void RecalculateBounds(){} public void UploadMeshData(bool free){}
    }
    public class MeshFilter {public Mesh sharedMesh;}
    public class MeshRenderer {public Material[] sharedMaterials;public Rendering.ShadowCastingMode shadowCastingMode;public bool receiveShadows;}
    public enum RuntimeInitializeLoadType {SubsystemRegistration}
    public class RuntimeInitializeOnLoadMethodAttribute:Attribute {public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t){}}
}
namespace UnityEngine.Rendering {public enum ShadowCastingMode {Off,On}}
namespace Solar {
    public static class Finish {
        public static Material Get(string key,Color tint,float metal,float smooth,Color emission)=>new Material {glow=emission};
    }
}
class Contract {
    static void Main(string[] args){
        var a=new GameObject("Market");var b=new GameObject("Market");
        StallSigns.Attach(a);StallSigns.Attach(a);StallSigns.Attach(b);
        var child=a.transform.child.gameObject;var mesh=child.filter.sharedMesh;
        if(mesh!=b.transform.child.gameObject.filter.sharedMesh || mesh.faces.Length!=5 || child.renderer.sharedMaterials.Length!=5)throw new Exception("Unexpected batching");
        using var output=new BinaryWriter(File.Create(args[0]));
        for(int i=0;i<mesh.faces.Length;i++){
            var glow=child.renderer.sharedMaterials[i].glow;
            if(i>=2 && Math.Max(glow.r,Math.Max(glow.g,glow.b))<1)throw new Exception("Missing lamp");
            output.Write(mesh.faces[i].Length);
            foreach(int index in mesh.faces[i]){
                var p=mesh.vertices[index];output.Write(p.x);output.Write(p.y);output.Write(p.z);
            }
        }
    }
}
