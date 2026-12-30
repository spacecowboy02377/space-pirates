// The Unity native object boundary cannot run without an editor/player. Record
// assignments and uploads here; the vectors, geometry, simulation, cuts and
// CanvasWind orchestration are the real managed code, not a second animation.
extern alias core;
global using Vector2=core::UnityEngine.Vector2;
global using Vector3=core::UnityEngine.Vector3;
global using Matrix4x4=core::UnityEngine.Matrix4x4;
global using Bounds=core::UnityEngine.Bounds;
global using Mathf=core::UnityEngine.Mathf;
using System;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace Solar {
    static class StageKit { public static Vector3 P(V v)=>new Vector3(v.x,v.y,v.z); }
}
namespace UnityEngine.Rendering { public enum MeshUpdateFlags { DontRecalculateBounds } }
namespace UnityEngine {
    static class Object {
        internal static int created,destroyed;
        internal static Mesh Instantiate(Mesh m){
            created++;
            return new Mesh{name=m.name,vertices=(Vector3[])m.vertices.Clone(),normals=(Vector3[])m.normals.Clone(),
                uv=(Vector2[])m.uv.Clone(),triangles=(int[])m.triangles.Clone(),bounds=m.bounds,owned=true};
        }
        internal static void Destroy(Mesh m){
            if(!m.owned||m.dead)throw new Exception("Double destroy or borrowed mesh destroyed");
            m.dead=true;destroyed++;
        }
    }
    sealed class Transform {
        public string name;
        public Transform parent;
        public Matrix4x4 localToWorldMatrix=>Matrix4x4.identity;
        public Matrix4x4 worldToLocalMatrix=>Matrix4x4.identity;
        public MeshFilter[] sheets;
        public T[] GetComponentsInChildren<T>(bool inactive)=>(T[])(object)sheets;
    }
    sealed class MeshFilter {
        public Transform transform;
        public string name=>transform.name;
        public Mesh sharedMesh;
    }
    sealed class Mesh {
        public string name;
        public Vector3[] vertices,normals;
        public Vector2[] uv;
        public int[] triangles;
        public Bounds bounds;
        public bool isReadable=>true;
        public int subMeshCount=>1;
        public int vertexCount=>vertices.Length;
        public static int positions,lighting,cuts;
        public bool owned,dead,dynamic;
        public void MarkDynamic()=>dynamic=true;
        public int[] GetTriangles(int sub)=>(int[])triangles.Clone();
        public void SetTriangles(List<int> next,int sub,bool update){
            if(!owned||dynamic||dead||sub!=0||update||next.Count%3!=0)throw new Exception("Bad cut");
            triangles=next.ToArray();cuts++;
        }
        void Upload(Vector3[] src,Vector3[] dst,int start,int count,MeshUpdateFlags flags){
            if(!owned||!dynamic||dead||start!=0||count!=vertexCount||flags!=MeshUpdateFlags.DontRecalculateBounds)
                throw new Exception("Invalid cloth upload");
            Array.Copy(src,dst,count);
        }
        public void SetVertices(Vector3[] src,int start,int count,MeshUpdateFlags flags){Upload(src,vertices,start,count,flags);positions++;}
        public void SetNormals(Vector3[] src,int start,int count,MeshUpdateFlags flags){Upload(src,normals,start,count,flags);lighting++;}
    }
}
