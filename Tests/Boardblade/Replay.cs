// Replay real snapshots through Solar.Fencing and the HBR1 importer. Use the existing
// engine-call interception seam, not a port of the rig. This is CPU, not HDRP.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Solar;
using UnityEngine;

class Replay {
    static float[] Pack(Vector3 v)=>new[]{v.x,v.y,v.z};
    static float[] TRS(Transform t){
        var p=t.localPosition; var s=t.localScale; var q=t.localRotation.q;
        return new[]{p.x,p.y,p.z,q.X,q.Y,q.Z,q.W,s.x,s.y,s.z};
    }
    static void Play(Dictionary<int,JsonElement> rows,StreamWriter stream,bool reflect){
        var record=rows[24];int I(string k)=>record.GetProperty(k).GetInt32();
        string key=record.GetProperty("key").GetString(); bool gun=record.GetProperty("action").GetString()=="bullet";
        int id=record.GetProperty("packet").GetProperty("id").GetInt32(),who=I("who"),victim=I("target"),idle=I("idle"),rank=I("rank");
        var parent=new GameObject("deck").transform;var cast=new Dictionary<int,GameObject>();
        var fence=new Fencing(new StageKit());
        string[] keys={"Crew","Officer","Captain"};
        var inputs=rows.ToDictionary(k=>k.Key,k=>Codec.Read<World>(k.Value.GetProperty("packet").GetProperty("world").GetRawText()));
        var first=inputs[12];int hull=World.On(first.Player(id));
        foreach(var p in first.people){
            if(p.hp<=0||World.On(p)!=hull||World.Layer(p)!=1)continue;
            var a=Harbor.Create(keys[p.rank]);a.transform.SetParent(parent,false);cast.Add(p.id,a);
            a.transform.localPosition=new Vector3((reflect?-1:1)*p.x,2.1f,p.z);Livery.Fit(a,p,first.Find(p.ship));
        }
        var actor=cast[who].transform;
        var anchor=(gun?PoseRig.Muzzles:PoseRig.Tips)[rank];
        var axis=rank==1?new Vector3(-.245652f,-.226195f,.942598f):new Vector3(-.196155f,-.511853f,.836379f);
        var bind=actor.GetComponent<MeshFilter>().sharedMesh;
        var ring=Enumerable.Range(0,bind.vertexCount).Where(i=>{
            var delta=bind.vertices[i]-anchor;
            return gun ? delta.magnitude<.041f&&MathF.Abs(Vector3.Dot(delta,axis))<2e-6f : delta.magnitude<.0121f;
        }).GroupBy(i=>bind.vertices[i]).Select(g=>g.First()).ToArray();
        if(ring.Length<(gun?10:2))throw new Exception("missing real weapon bevels "+key);
        for(int i=-24;i<=33;i++){
            var w=inputs[12+3*((i+24)/6)];
            foreach(var p in w.people)if(cast.TryGetValue(p.id,out var go))go.transform.localRotation=Quaternion.Euler(0,p.aboard!=0?180:0,0);
            fence.Draw(w,w.Find(hull),w.Player(id),cast,1f/60);
            if(i<0)continue;
            var fx=parent.children.SingleOrDefault(t=>t.gameObject.name=="Boarding / blade & coil"&&t.gameObject.activeSelf);
            var mesh=fx?.GetComponent<MeshFilter>().sharedMesh;
            var line=new List<float[]>();
            if(mesh!=null&&(gun||mesh.vertexCount!=48)){ // six double-sided impact quads are not a blade
                int n=gun?6:12;
                if(mesh.vertexCount<n*32)throw new Exception("missing sections");
                for(int j=0;j<=n;j++){
                    int offset=j==n?(n-1)*32+3:j*32;
                    line.Add(Pack((mesh.vertices[offset+8]+mesh.vertices[offset+24])*.5f));
                }
            }
            var rig=actor.Find("PoseRig");var skin=rig&&rig.gameObject.activeSelf?rig.GetComponent<SkinnedMeshRenderer>():null;
            var center=ring.Aggregate(Vector3.zero,(v,i0)=>v+actor.Apply(skin?skin.Point(i0):bind.vertices[i0]))/ring.Length;
            stream.WriteLine(JsonSerializer.Serialize(new {key,reflect,i,from=TRS(actor),to=TRS(cast[victim].transform),idle=TRS(cast[idle].transform),bones=skin?skin.bones.Select(TRS).ToArray():null,line,center=Pack(center),vertices=ring.Length}));
        }
        fence.Reset();
    }
    public static void Main(string[] args){
        using var stream=new StreamWriter(args[1]);
        foreach(var group in File.ReadLines(args[0]).Select(s=>JsonSerializer.Deserialize<JsonElement>(s)).GroupBy(r=>r.GetProperty("key").GetString())){
            var rows=group.ToDictionary(k=>k.GetProperty("t").GetInt32());Play(rows,stream,false);Play(rows,stream,true);
        }
        Livery.ClearCache();
    }
}
