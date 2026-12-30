// A registry stands in for Unity native handles. Dropping a C# reference never
// destroys a handle. Destroy(GameObject) cascades only through the scene graph.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Obj = UnityEngine.Object;
using static Contract;

static class Ledger {
    internal static readonly HashSet<Obj> Live = new();
    static readonly List<Obj> queue = new();
    static readonly Dictionary<string,int> births = new(), releases = new(), peaks = new(), counts = new();
    internal static int issued, deferred, direct, cascaded, frames, high, duplicateRoots, duplicateAssets;
    internal static bool borrowing;
    internal static int Add(Obj o) {
        Live.Add(o);
        if(!o.borrowed) {
            var k=o.key;
            births[k]=births.GetValueOrDefault(k)+1;
            counts[k]=counts.GetValueOrDefault(k)+1;
            peaks[k]=Math.Max(peaks.GetValueOrDefault(k),counts[k]);
            high=Math.Max(high,Live.Count);
        }
        return ++issued;
    }
    internal static void Queue(Obj o) {
        if(ReferenceEquals(o,null))return;
        Require(!o.borrowed,"Destroy borrowed: "+o.tagged);
        // Destroy itself is idempotent. Record repeated ownership claims, but
        // do not manufacture an exception before an actual stale property access.
        if(o.dead||o.pending){
            if(o is not GameObject)duplicateAssets++;
            else if(!o.dead)duplicateRoots++;
            return;
        }
        o.pending=true;queue.Add(o);deferred++;
    }
    static void Retire(Obj o) {
        if(o.dead)return;
        if(o is GameObject go){
            foreach(var child in go.transform.children.ToArray())Retire(child.gameObject);
            go.transform.SetParent(null,false);
            foreach(var c in go.parts)Retire(c);
        }
        Require(Live.Remove(o),"Unknown release");
        if(o.pending)direct++;else cascaded++;
        o.dead=true;releases[o.key]=releases.GetValueOrDefault(o.key)+1;counts[o.key]--;
    }
    internal static void Flush() {
        frames++;
        foreach(var o in queue)Retire(o);
        queue.Clear();
        foreach(var o in Live) {
            Require(!o.pending&&!o.dead,"stale handle");
            if(o is MeshFilter mf) Require(mf.sharedMesh,"Missing/destroyed mesh on "+mf.name);
            if(o is Renderer r) foreach(var m in r.sharedMaterials) Require(m,"Dead material on "+r.name);
            if(o is SkinnedMeshRenderer skin) Require(skin.sharedMesh && skin.rootBone && skin.bones.All(t=>t) &&
                skin.bones.Length==skin.sharedMesh.bindposes.Length && skin.sharedMesh.vertexCount==skin.sharedMesh.boneWeights.Length,"Invalid skinned actor");
            if(o is Material mat)foreach(var tex in mat.maps.Values)Require(tex,"Dead texture on "+mat.tagged);
            if(o is Transform t)Require(ReferenceEquals(t.parent,null)||t.parent,"Dangling parent");
        }
    }
    internal static SortedDictionary<string,int> Group(IEnumerable<Obj> seq)=>
        new(seq.GroupBy(x=>x.key).ToDictionary(g=>g.Key,g=>g.Count()));
    internal static object Totals() {
        Require(births.Values.Sum()==direct+cascaded+counts.Values.Sum()&&deferred==direct,"Ledger imbalance");
        return new {frames, highIncludingBorrowed=high, direct, cascaded, duplicateRoots, duplicateAssets,
            created=births.Values.Sum(), retired=direct+cascaded, borrowed=Live.Count(x=>x.borrowed),
            sites=births.Keys.OrderBy(x=>x).Select(k=>new{site=k,created=births[k],retired=releases.GetValueOrDefault(k),live=counts[k],peak=peaks[k]})};
    }
}

namespace UnityEngine {
    public abstract class Object {
        public string name="";
        internal bool pending,dead;
        internal readonly bool borrowed=Ledger.borrowing;
        internal readonly int id;
        internal readonly string key;
        internal string tagged=>$"{id} / {key} / {name}";
        protected Object(string path="",int line=0) {
            key=GetType().Name+(path.Length==0?"":" "+Path.GetFileName(path)+":"+line);
            id=Ledger.Add(this);
        }
        internal void Check()=>Require(!dead,"Use after release "+tagged);
        public static implicit operator bool(Object o)=>!ReferenceEquals(o,null)&&!o.dead;
        public static bool operator ==(Object a,Object b)=>ReferenceEquals(a,b)||
            (ReferenceEquals(a,null)&&b.dead)||(ReferenceEquals(b,null)&&a.dead);
        public static bool operator !=(Object a,Object b)=>!(a==b);
        public override int GetHashCode()=>RuntimeHelpers.GetHashCode(this);
        public override bool Equals(object other)=>ReferenceEquals(this,other);
        public static void Destroy(Object o)=>Ledger.Queue(o);
        public static Mesh Instantiate(Mesh m,[CallerFilePath]string file="",[CallerLineNumber]int line=0)=>m.Copy(file,line);
        public static GameObject Instantiate(GameObject g,Transform parent,bool world) {
            Require(!world,"Expected local clone");return g.Copy(parent);
        }
        public static T FindObjectOfType<T>() where T:Object=>Ledger.Live.OfType<T>().FirstOrDefault();
    }
    public class Component:Object {
        public GameObject gameObject;
        public Transform transform=>gameObject.transform;
        public new string name=>gameObject.name;
        public T GetComponent<T>() where T:Component=>gameObject.GetComponent<T>();
        public T[] GetComponentsInChildren<T>(bool inactive) where T:Component=>gameObject.Tree<T>(inactive).ToArray();
    }
    public sealed class GameObject:Object {
        internal readonly List<Component> parts=new();
        public int layer;
        public readonly Transform transform;
        public bool activeSelf=true;
        public bool activeInHierarchy=>activeSelf&&(!transform.parent||transform.parent.gameObject.activeInHierarchy);
        public GameObject(string n) {name=n;transform=AddComponent<Transform>();}
        public T AddComponent<T>() where T:Component,new() {Check();var t=new T{gameObject=this};parts.Add(t);return t;}
        public T GetComponent<T>() where T:Component {Check();return parts.OfType<T>().FirstOrDefault();}
        public void SetActive(bool yes){Check();activeSelf=yes;}
        internal IEnumerable<T> Tree<T>(bool inactive) where T:Component {
            if(!inactive&&!activeInHierarchy)yield break;
            foreach(var p in parts)if(p is T t)yield return t;
            foreach(var child in transform.children)foreach(var item in child.gameObject.Tree<T>(inactive))yield return item;
        }
        public static GameObject CreatePrimitive(PrimitiveType type) {
            var go=new GameObject(type.ToString());
            go.AddComponent<MeshFilter>().sharedMesh=Resources.Primitive(type);
            go.AddComponent<MeshRenderer>();return go;
        }
        internal GameObject Copy(Transform parent) {
            Check();var copy=new GameObject(name){activeSelf=activeSelf,layer=layer};
            copy.transform.SetParent(parent,false);copy.transform.localPosition=transform.localPosition;
            copy.transform.localRotation=transform.localRotation;copy.transform.localScale=transform.localScale;
            foreach(var c in parts)switch(c) {
                case Transform:break;
                case MeshFilter f:copy.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;break;
                case MeshRenderer r:copy.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;break;
                default:throw new NotSupportedException("Unmodelled clone: "+c);
            }
            foreach(var child in transform.children)child.gameObject.Copy(copy.transform);
            return copy;
        }
    }
    public sealed class Transform:Component {
        internal readonly List<Transform> children=new();
        public Transform parent {get;private set;}
        public Vector3 localScale=Vector3.one,localPosition;
        public Quaternion localRotation=Quaternion.identity;
        public Vector3 position {get=>parent?parent.TransformPoint(localPosition):localPosition;set=>localPosition=parent?parent.InverseTransformPoint(value):value;}
        public Quaternion rotation {get=>parent?parent.rotation*localRotation:localRotation;set=>localRotation=parent?parent.rotation.Inverse()*value:value;}
        public Vector3 right=>rotation*Vector3.right;
        public Vector3 up=>rotation*Vector3.up;
        public Vector3 forward=>rotation*Vector3.forward;
        public Vector3 TransformDirection(Vector3 v)=>rotation*v;
        public Vector3 TransformPoint(Vector3 v)=>position+rotation*Vector3.Scale(v,localScale);
        public Vector3 InverseTransformPoint(Vector3 v){var a=rotation.Inverse()*(v-position);return new(a.x/localScale.x,a.y/localScale.y,a.z/localScale.z);}
        public void SetPositionAndRotation(Vector3 p,Quaternion r){Check();position=p;rotation=r;}
        public Transform GetChild(int index){Check();return children[index];}
        public Transform Find(string n){Check();return children.FirstOrDefault(c=>c.name==n);}
        public void SetParent(Transform next,bool world){
            Check();Require(!world,"Expected local attachment");next?.Check();
            parent?.children.Remove(this);parent=next;next?.children.Add(this);
        }
    }
    public class MeshFilter:Component {
        Mesh mesh;
        public Mesh sharedMesh { get {Check();return mesh;} set {Check();value?.Check();mesh=value;} }
    }
    public class Renderer:Component {
        public Material[] sharedMaterials=Array.Empty<Material>();
        public Material sharedMaterial { get=>sharedMaterials.FirstOrDefault();set {Check();value.Check();sharedMaterials=new[]{value};} }
        public Rendering.ShadowCastingMode shadowCastingMode;
        public MotionVectorGenerationMode motionVectorGenerationMode;
        bool visible=true;
        public bool enabled { get{Check();return visible;}set{Check();visible=value;} }
        public bool receiveShadows=true;
        public void SetPropertyBlock(MaterialPropertyBlock block)=>Check();
    }
    public sealed class MeshRenderer:Renderer {}
    public sealed class SkinnedMeshRenderer:Renderer {
        public Mesh sharedMesh;public Transform[] bones;public Transform rootBone;
        public Bounds localBounds;public SkinQuality quality;
    }
    public sealed class MaterialPropertyBlock {
        internal static readonly List<WeakReference> probes=new();
        public MaterialPropertyBlock()=>probes.Add(new WeakReference(this));
        public void SetColor(string k,Color c){}
        public void SetVector(string k,Vector4 c){}
    }
}
