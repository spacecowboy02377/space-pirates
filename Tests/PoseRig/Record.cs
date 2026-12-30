// Drive production Solar.Fencing with the real Harbor reader and Livery. Capture
// local joint transforms and FX geometry for independent cross-client projection.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;

class Record {
    static void Need(bool pass,string message){if(!pass)throw new Exception(message);}
    static float[] TRS(Transform t){
        var p=t.localPosition; var s=t.localScale; var q=t.localRotation.q;
        return new[]{p.x,p.y,p.z,q.X,q.Y,q.Z,q.W,s.x,s.y,s.z};
    }
    static float[] Pack(Vector3 p)=>new[]{p.x,p.y,p.z};
    static void Check(int rank,string name,string directory){
        var world=new World{frame=10}; var ship=new Ship{id=3};world.ships.Add(ship);
        var parent=new GameObject("deck").transform;
        var fence=new Fencing(new StageKit());var people=new Dictionary<int,GameObject>();
        GameObject Spawn(Hand h,string key){
            var actor=Harbor.Create(key); people[h.id]=actor; world.people.Add(h);
            actor.transform.SetParent(parent,false);Livery.Fit(actor,h,ship);return actor;
        }
        var hand=new Hand{id=-7,rank=rank,room=Room.Cabin,ship=3,hp=120};
        var item=Spawn(hand,name);var t=item.transform;
        var other=Spawn(new Hand{id=2,rank=0,room=Room.Cabin,ship=2,hp=120},"Crew").transform;
        other.localPosition=new Vector3(3,0,0);
        var original=item.GetComponent<MeshRenderer>();var bind=item.GetComponent<MeshFilter>().sharedMesh;
        var livery=t.Find("Livery");var badge=livery.GetComponent<MeshFilter>().sharedMesh;
        var frames=new List<object>(); Mesh skin=null;Transform rig=null;
        void Draw()=>fence.Draw(world,ship,hand,people,1f/60);
        float min=0,max=0;
        for(int i=0;i<172;i++){
            if(i>=10 && i<60)t.localPosition+=new Vector3(.075f,0,0);
            other.localPosition=new Vector3(6.25f,0,.15f);
            if(i==90 || i==120)world.events.Add(new Signal{id=-i,frame=10,ship=3,who=-7,victim=2,kind=i==90?"cutlass":"bullet"});
            var anchor=t.localPosition;Draw();
            Need(anchor==t.localPosition && t.Find("Livery")==livery && livery.GetComponent<MeshFilter>().sharedMesh==badge,"moved actor or replaced livery");
            Need(bind.uploaded && bind.destroyed==0 && item.GetComponent<MeshFilter>().sharedMesh==bind,"changed shared Harbor asset");
            if(i<10)Need(t.children.Count==1 && original.enabled,"idle must use Harbor");
            if(i==10){
                rig=t.Find("PoseRig");Need(rig && !original.enabled,"no native leg rig while walking");
                var draw=rig.GetComponent<SkinnedMeshRenderer>();skin=draw.sharedMesh;
                Need(draw.sharedMaterials.SequenceEqual(original.sharedMaterials),"materials replaced");
                Need(!ReferenceEquals(bind,skin) && skin.tangent && skin.vertices.SequenceEqual(bind.vertices) && skin.normals.SequenceEqual(bind.normals) && skin.uv.SequenceEqual(bind.uv),"missing finish attributes");
                Need(skin.subMeshCount==bind.subMeshCount && bind.triangles.All(p=>skin.triangles[p.Key].SequenceEqual(p.Value)),"changed triangle or material order");
                Need(skin.boneWeights.Length==skin.vertexCount && skin.boneWeights.All(w=>w.weight0==1) && skin.bindposes.All(b=>b==Matrix4x4.identity),"unexpected bone mapping");
            }
            bool active=!original.enabled;
            var r=active ? rig.GetComponent<SkinnedMeshRenderer>() : null;
            if(r)Need(rig.gameObject.activeSelf && r.enabled && r.sharedMesh==skin,"hidden or recreated rig");
            if(i>=25 && i<60){
                Need(active,"lost rig");
                Need(r.bones.All(b=>MathF.Abs(b.localScale.x-1)<.065f),"native armour stretches by more than 6.5%");
                int left=Array.FindIndex(skin.boneWeights,w=>w.boneIndex0==3), right=Array.FindIndex(skin.boneWeights,w=>w.boneIndex0==6);
                float diff=(r.Point(right)-skin.vertices[right]).z-(r.Point(left)-skin.vertices[left]).z;
                min=Math.Min(diff,min);max=Math.Max(diff,max);
            }
            var fx=parent.Find("Boarding / blade & coil");
            var verts=fx && fx.gameObject.activeSelf ? fx.GetComponent<MeshFilter>().sharedMesh.vertices : null;
            if(i==95 || i==123){
                Need(r && verts!=null,"no active pose during hit");
                Vector3 socket=i==95 ? new[]{new Vector3(1.067035f,.708783f,.724199f),new Vector3(1.014278f,.585547f,.724199f),new Vector3(1.092727f,.818759f,.724199f)}[rank] :
                    new[]{new Vector3(-.353f,.87f,.144f),new Vector3(-.457165f,1.082422f,.565678f),new Vector3(-.449632f,.919924f,.563924f)}[rank];
                var moved=r.bones[i==95?12:9].Apply(socket);
                Need((moved-socket).magnitude>.14f && (t.Apply(moved)-verts[0]).magnitude<.001f,"trail did not originate on moved weapon");
            }
            if(i==89 || i>=150) Need(!active && !rig.gameObject.activeSelf,"idle kept skin active");
            frames.Add(new {body=TRS(t),victim=TRS(other),bones=r?r.bones.Select(TRS).ToArray():null,
                            origin=verts!=null?Pack(verts[0]):null,
                            fx=(i==95 || i==123)?verts.SelectMany(Pack).ToArray():null});
        }
        Need(min<-.38f && max>.38f,"native boots did not alternate");
        var cloth=Livery.Cut(Livery.Select(hand,ship));
        var data=new {rank,name,frames,joints=skin.boneWeights.Select(w=>w.boneIndex0),
            badge=new {positions=cloth.Points.SelectMany(Pack),uv=cloth.UV.SelectMany(p=>new[]{p.x,p.y}),index=cloth.Triangles,side=livery.localScale.x}};
        File.WriteAllText(Path.Combine(directory,name+".pose"),JsonSerializer.Serialize(data));
        hand.room=Room.Helm;Draw();
        Need(original.enabled && t.children.Count==1 && rig.gameObject.destroyed==1 && !rig.gameObject.activeSelf,"view did not release rig");
        hand.room=Room.Cabin;Draw();t.localPosition+=Vector3.right*.09f;Draw();
        Need(t.Find("PoseRig").GetComponent<SkinnedMeshRenderer>().sharedMesh==skin,"not reusing rank data");
        hand.hp=0; Draw(); Need(original.enabled && t.children.Count==1,"death left pose attached");
        fence.Reset();fence.Reset();Need(skin.destroyed==1 && bind.destroyed==0 && badge.destroyed==0,"bad release ownership");
        Console.WriteLine($"PASS native {name}: boots [{min:F3},{max:F3}], held weapon, materials, Livery, settle, remount, death & double reset");
    }
    public static void Main(string[] args){
        string[] names={"Crew","Officer","Captain"};for(int i=0;i<3;i++)Check(i,names[i],args[0]);
        Livery.ClearCache();
    }
}
