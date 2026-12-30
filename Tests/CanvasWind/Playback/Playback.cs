// Replay the same packet sequence through the real managed CanvasWind.Update
// and SailDamage.Apply; only engine object allocation and uploads are recorded.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Solar;
using UnityEngine;
using Obj=UnityEngine.Object;

static class Playback {
    static readonly JsonSerializerOptions Json=new(){IncludeFields=true};
    static void Need(bool ok,string what){if(!ok)throw new Exception(what);}
    static Transform Mount((Mesh mesh,Area zone)[] sheets){
        var root=new Transform{name="Ship"};
        var fore=new Transform{name="ForeSail",parent=root};var aft=new Transform{name="AftSail",parent=root};
        root.sheets=sheets.Select(pair=>new MeshFilter{sharedMesh=pair.mesh,
            transform=new Transform{name=pair.mesh.name,parent=pair.zone==Area.ForeSail?fore:aft}}).ToArray();
        return root;
    }
    static void CheckRim(Mesh clean, Mesh posed){
        var visible=new HashSet<(int,int,int)>();var idx=posed.triangles;
        for(int k=0;k<idx.Length;k+=3)visible.Add((idx[k],idx[k+1],idx[k+2]));
        idx=clean.triangles;
        for(int k=0;k<idx.Length;k+=3){
            if(visible.Contains((idx[k],idx[k+1],idx[k+2])))continue;
            for(int j=k;j<k+3;j++)Need(posed.vertices[idx[j]].Equals(clean.vertices[idx[j]]),clean.name+" moving cut rim");
        }
    }
    static void Store(BinaryWriter data,Vector3[] knots){foreach(var p in knots){data.Write(p.x);data.Write(p.y);data.Write(p.z);}}
    static object Play(int design,JsonElement layout,StreamWriter log,BinaryWriter data){
        var (w,s,hit,_)=Survey.Lance(design,layout);
        var sheets=Check.Read($"Unity/Assets/Resources/Fleet/{design:00}.bytes").Select(a=>(mesh:new Mesh{
            name=a.Item1,vertices=a.Item3,normals=a.Item4,uv=a.Item5,triangles=a.Item6},zone:a.Item2)).ToArray();
        var subject=Mount(sheets);var reference=Mount(sheets);
        using var damage=new SailDamage(subject);using var control=new SailDamage(reference);
        using var wind=new CanvasWind(subject,damage);
        int draws=0,poses=0,initial=Obj.created,peakCut=0,peakLive=0,cuts=Mesh.cuts;
        var lengths=sheets.Select(a=>a.mesh.triangles.Length).ToArray();
        void Render(string label,bool writes,float metres=0,float dt=0,bool record=true){
            int before=Mesh.positions,created=Obj.created,beforeCut=Mesh.cuts;
            wind.Update(w,s,metres,dt);control.Apply(w,s.id);draws++;
            int updates=Mesh.positions-before;
            Need(updates==(writes?sheets.Length:0)&&Mesh.positions==Mesh.lighting,$"{design} {label}: unexpected uploads {updates}");
            if(writes)poses++;
            if(label=="held"||label=="sparse"||label=="stall")Need(created==Obj.created&&beforeCut==Mesh.cuts,"recreated unchanged damage");
            int alive=Obj.created-Obj.destroyed;peakLive=Math.Max(peakLive,alive);
            Need(alive<=3*sheets.Length,"private mesh budget");
            if(!record)return;
            long offset=data.BaseStream.Position;int missing=0;
            for(int i=0;i<sheets.Length;i++){
                var clean=sheets[i].mesh;var source=reference.sheets[i].sharedMesh;var mesh=subject.sheets[i].sharedMesh;
                Need(!mesh.dead&&mesh.dynamic==(metres<180&&!s.Lost()),label+" detail/ownership");
                Need(clean.triangles.Length==lengths[i]&&mesh.triangles.SequenceEqual(source.triangles),label+" tear index mismatch");
                if(mesh.triangles.Length<lengths[i]){
                    missing+=(lengths[i]-mesh.triangles.Length)/3;
                    CheckRim(clean,mesh);
                }
                if(!mesh.dynamic)Need(mesh.vertices.SequenceEqual(clean.vertices),label+" deformed far mesh");
                if(writes){Store(data,mesh.vertices);Store(data,mesh.normals);}
            }
            peakCut=Math.Max(peakCut,missing);
            Need((missing>0)==(w.holes.Count>0),label+" tear not cut or not repaired");
            var anchors=w.holes.Select(b=>{var p=damage.Point(b);Need(p.Equals(control.Point(b)),"anchor drift");return new[]{p.x,p.y,p.z};});
            log.WriteLine(JsonSerializer.Serialize(new{label,ship=s,w.frame,w.holes,metres,dt,updates,missing,anchors,offset},Json));
        }
        // Attach the real lance wound on an already animated, paused hull.
        w.holes.Remove(hit);Render("clean",true);w.holes.Add(hit);Render("lance",true);
        for(int j=0;j<18;j++)Render("held",false,0,1f/60,j<2);
        const int packets=12;
        int start=poses;
        for(int i=0;i<packets;i++){
            for(int j=0;j<3;j++)w.Step();
            for(int j=0;j<6;j++)Render("sparse",j%2==0,0,1f/60);
        }
        int sparsePoses=poses-start;
        for(int i=0;i<240;i++)Render("stall",false,0,1f/60,i==0||i==239);
        for(int i=0;i<3;i++)w.Step();
        Render("resume",true,0,1f/60);Render("long draw",true,0,.6f);Render("stall",false,0,.6f);
        var second=w.Hit(s,Area.ForeSail,17,0,World.Aim(s,(int)Area.ForeSail)-s.p);
        Render("both banks",true);
        int beforeFade=Obj.created;
        Render("fade end",false,180);Render("reenter",true,175);
        Need(Obj.created==beforeFade,"re-allocated meshes around 180 m");
        // An additional overlapping wound arrives with meshes parked. It must
        // survive rebind, then survive the first wound's repair on the same bank.
        Render("park",false,189);
        var third=w.Hit(s,Area.AftSail,9,0,hit.at+new V(0,1.92f,0));
        Render("parked cut",false,190);Render("rebind",true);
        Render("LOD",false,500);Render("back",true);
        w.Step();Render("half fade",true,140);
        var frame=w.frame;
        foreach(var hole in new[]{hit,second,third}){
            Need(w.Act(2,new Order{op="room",n=(int)Room.Deck})&&w.Act(2,new Order{op="patch",n=hole.id}),"deck order");
            int limit=w.frame+800;
            while(hole.done==0&&w.frame<limit)w.Step();
            Need(hole.done>w.frame&&w.Act(2,new Order{op="room",n=(int)Room.Cabin}),"tool deployed");
            Render("worker",true);
            while(w.holes.Contains(hole)&&w.frame<limit)w.Step();
            Need(!w.holes.Contains(hole),"patch did not retire wound");
            Render("patched",true);
        }
        int repairTicks=w.frame-frame;
        Need(w.holes.Count==0,"clean indexes after all repairs");
        foreach(int tick in new[]{108001,2592011,18}){w.frame=tick;Render("seek",true);}
        foreach(var mode in new[]{Mode.Split,Mode.Suffocated}){
            s.mode=mode;Render("lost",false);s.mode=Mode.Sailing;Render("return",true);
        }
        wind.Dispose();wind.Dispose();damage.Dispose();control.Dispose();
        for(int i=0;i<sheets.Length;i++)Need(subject.sheets[i].sharedMesh==sheets[i].mesh,"template return");
        Need(Obj.destroyed==Obj.created,"dynamic mesh leak");
        return new{design,draws,poses,packets,sparsePoses,stallDraws=240,peakCut,repairTicks,peakLive,
            privateCreated=Obj.created-initial,privateDestroyed=Obj.destroyed-initial,indexWritesIncludingControl=Mesh.cuts-cuts};
    }
    public static void Main(){
        Directory.CreateDirectory("Tests/CanvasWind/obj");Directory.CreateDirectory("Evidence/CanvasWind");
        using var fleet=JsonDocument.Parse(File.ReadAllBytes("Art/Anchors/fleet.json"));
        using var log=new StreamWriter("Tests/CanvasWind/obj/sparse.jsonl");
        using var data=new BinaryWriter(File.Create("Tests/CanvasWind/obj/sparse.bin"));
        var stats=new List<object>();
        foreach(int design in new[]{2,5,10,24}){
            var row=Play(design,fleet.RootElement.GetProperty($"{design:00}"),log,data);stats.Add(row);
            Console.WriteLine(JsonSerializer.Serialize(row));
        }
        File.WriteAllText("Evidence/CanvasWind/playback.json",JsonSerializer.Serialize(stats,new JsonSerializerOptions{WriteIndented=true}));
    }
}
