using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine.Rendering;
using static Contract;

namespace UnityEngine {
    public sealed class Mesh:Object {
        public Mesh([CallerFilePath]string file="", [CallerLineNumber]int line=0):base(file,line){}
        public Matrix4x4[] bindposes; public BoneWeight[] boneWeights;
        public IndexFormat indexFormat;
        public int subMeshCount=1;
        public Bounds bounds;
        public bool isReadable=true;
        internal bool dynamicMesh;
        internal int origin;
        internal static int cuts,updates,animatedTorn,bufferWrites;
        Vector3[] p=Array.Empty<Vector3>(),n=Array.Empty<Vector3>();
        int[] indices=Array.Empty<int>();
        public Vector3[] vertices {get {Check();return p.ToArray();}set{Check();p=value.ToArray();}}
        public Vector3[] normals {get {Check();return n.ToArray();}set{Check();n=value.ToArray();}}
        public Vector2[] uv=Array.Empty<Vector2>();
        public Vector4[] tangents=Array.Empty<Vector4>();
        public int[] triangles {get{Check();return indices.ToArray();}set{Check();indices=value.ToArray();}}
        public int vertexCount=>p.Length;
        internal Mesh Copy(string file,int line){
            Check();Require(isReadable&&!pending,"Cloning retired or unreadable mesh");
            if(key.Contains("SailDamage.cs"))animatedTorn++;
            return new Mesh(file,line) {name=name+"(Clone)",origin=id,vertices=p,normals=n,uv=uv.ToArray(),tangents=tangents.ToArray(),triangles=indices,bounds=bounds,indexFormat=indexFormat};
        }
        public void MarkDynamic(){Check();dynamicMesh=true;}
        public void SetVertices(List<Vector3> src){Check();p=src.ToArray();}
        public void SetNormals(List<Vector3> src){Check();n=src.ToArray();}
        public void SetUVs(int channel,List<Vector2> src){Check();uv=src.ToArray();}
        public void SetVertices(Vector3[] src,int start,int count,MeshUpdateFlags flags){
            Check();Require(!pending&&dynamicMesh&&origin!=0&&count==p.Length,"Invalid wind upload");
            Array.Copy(src,start,p,0,count);updates++;
        }
        public void SetNormals(Vector3[] src,int start,int count,MeshUpdateFlags flags){Check();Array.Copy(src,start,n,0,count);}
        public int[] GetTriangles(int slot){Check();Require(slot==0&&subMeshCount==1,"Non-SCF sail");return triangles;}
        public void SetTriangles(List<int> src,int slot,bool recalc=true){
            Check();if(origin!=0){Require(!pending&&!dynamicMesh&&key.Contains("SailDamage.cs"),"Invalid tear target");cuts++;}
            SetTriangles(src.ToArray(),slot,recalc);
        }
        public void SetTriangles(int[] src,int start,int count,int slot,bool recalc)=>SetTriangles(src[start..(start+count)],slot,recalc);
        public void SetTriangles(int[] src,int slot,bool recalc=true,int offset=0){
            Check();Require(slot<subMeshCount&&src.Length%3==0,"Invalid face range");if(slot==0)indices=src.ToArray();
        }
        public void SetVertexBufferParams(int count,params VertexAttributeDescriptor[] layout)=>Check();
        public void SetIndexBufferParams(int count,IndexFormat format)=>Check();
        public void SetIndexBufferData<T>(T[] src,int start,int dest,int count,MeshUpdateFlags flags)=>Check();
        public void SetVertexBufferData<T>(T[] src,int start,int dest,int count,int stream,MeshUpdateFlags flags){Check();bufferWrites++;}
        public void SetSubMesh(int index,SubMeshDescriptor subMesh,MeshUpdateFlags flags)=>Check();
        public void Clear(){Check();indices=Array.Empty<int>();}
        public void CombineMeshes(CombineInstance[] batch){Check();foreach(var b in batch)b.mesh.Check();}
        public void RecalculateNormals()=>Check();
        public void RecalculateTangents()=>Check();
        public void RecalculateBounds()=>Check();
        public void UploadMeshData(bool release){Check();isReadable=!release;}
    }
    public sealed class Shader:Object {public static Shader Find(string key)=>Resources.Load<Shader>(key);}
    public sealed class Texture2D:Object {
        public int anisoLevel; public FilterMode filterMode; public TextureWrapMode wrapMode;
        public Texture2D(int width,int height,TextureFormat format,bool mip,bool linear,[CallerFilePath]string file="",[CallerLineNumber]int line=0):base(file,line){}
        public bool LoadImage(byte[] data,bool release){Check();return Resources.fault!="png"&&data.Length>24&&BitConverter.ToUInt32(data,0)==0x474e5089;}
        public void SetPixels32(Color32[] p)=>Check();
        public void Apply(bool mip,bool release)=>Check();
    }
    public sealed class Material:Object {
        public readonly Shader shader;
        public HideFlags hideFlags;
        public int renderQueue;
        internal readonly Dictionary<string,Texture2D> maps=new();
        internal bool validated;
        public Material(Shader sh,[CallerFilePath]string file="",[CallerLineNumber]int line=0):base(file,line){shader=sh;sh.Check();}
        public Material(Material other,[CallerFilePath]string file="",[CallerLineNumber]int line=0):base(file,line){
            other.Check();shader=other.shader;maps=new(other.maps);validated=other.validated;
        }
        public bool HasProperty(string key)=>key=="_BaseColorMap";
        public void SetTexture(string key,Texture2D tex){Check();tex?.Check();maps[key]=tex;}
        public Texture2D GetTexture(string key){Check();return maps.GetValueOrDefault(key);}
        public void SetFloat(string key,float x)=>Check();
        public void SetColor(string key,Color x)=>Check();
        public void SetVector(string key,Vector4 x)=>Check();
        public void EnableKeyword(string key)=>Check();
        public void SetTextureScale(string key,Vector2 s)=>Check();
        public void SetTextureOffset(string key,Vector2 s)=>Check();
    }
    public sealed class TextAsset:Object {public byte[] bytes;}
    public static class Resources {
        static string root;
        static string[] templates;
        static readonly Dictionary<(Type,string),Object> loaded=new();
        internal static string fault="";
        internal static void Start(string project){root=Path.Combine(project,"Unity/Assets/Resources");templates=File.ReadAllLines("templates.txt");}
        static T Borrow<T>(string k,Func<T> create) where T:Object {
            var id=(typeof(T),k);
            if(!loaded.TryGetValue(id,out var value)) {
                bool prior=Ledger.borrowing;Ledger.borrowing=true;
                try{value=create();value.name=k;loaded.Add(id,value);}finally{Ledger.borrowing=prior;}
            }
            return (T)value;
        }
        internal static Mesh Primitive(PrimitiveType t)=>Borrow(t.ToString(),()=>new Mesh());
        public static T Load<T>(string k) where T:Object {
            if(fault=="stage"&&k=="Harbor/Market")return null;
            if(fault=="swap"&&k=="Fleet/05")return null;
            if(typeof(T)==typeof(TextAsset)) {
                bool corrupt=(fault=="fleet"&&k=="Fleet/02")||(fault=="far"&&k=="FleetLOD/02")||
                    (fault=="crest"&&k.StartsWith("Heraldry/"));
                return Borrow(k+(corrupt?" [tail]":""),()=>{
                    var bytes=File.ReadAllBytes(Path.Combine(root,k+".bytes"));
                    if(corrupt)Array.Resize(ref bytes,bytes.Length+1);
                    return new TextAsset{bytes=bytes};
                }) as T;
            }
            if(typeof(T)==typeof(Shader))return Borrow(k,()=>new Shader()) as T;
            if(typeof(T)==typeof(Texture2D)) {
                Require(File.Exists(Path.Combine(root,k+".png")),"Unknown texture "+k);
                return Borrow(k,()=>new Texture2D(1,1,TextureFormat.RGBA32,false,false)) as T;
            }
            if(typeof(T)==typeof(Material)&&k.StartsWith("SolarRendering/")&&templates.Contains(k.Split('/')[1]))
                return Borrow(k,()=>new Material(Shader.Find(k.Contains("/Unlit")?"HDRP/Unlit":"HDRP/Lit")){validated=true}) as T;
            throw new NotSupportedException(k);
        }
        public static T[] LoadAll<T>(string folder) where T:Object=>templates.Select(n=>Load<T>(folder+"/"+n)).ToArray();
    }
}
namespace UnityEngine.Rendering.HighDefinition {
    public static class HDMaterial {
        public enum RenderingPass {Default}
        internal static int validations;
        public static void SetEmissiveColor(Material mat,Color c)=>mat.Check();
        public static void SetRenderingPass(Material mat,RenderingPass pass)=>mat.Check();
        public static bool ValidateMaterial(Material mat){
            mat.Check();validations++;
            string owner=Resources.fault switch {"wake"=>"IonWake", "berth"=>"Berth", "finish"=>"Finish", "livery"=>"Livery", "lode"=>"Lodes", _=>null};
            if(owner!=null&&mat.key.Contains(owner+".cs"))throw new InvalidOperationException("forced validation exception: "+Resources.fault);
            return mat.validated=true;
        }
    }
}
