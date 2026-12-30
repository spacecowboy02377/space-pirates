// CLR-only adapters in Lens.cs; the stage's camera, pose and Draw dispatch come from source.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Loader;
using System.Text;
using Solar;
using UnityEngine;

partial class Capture {
    static V Vec(Vector3 v)=>new V(v.x,v.y,v.z);
    public object Frame(World w,Hand hand,Readout ui,float dt,bool focus,bool reset,int dx=0,int wheel=0){
        var ship=w.Find(World.On(hand));
        if(reset){azimuth=-117;elevation=12;zoom=80;Input.mousePosition=default;}
        Input.down=dx==1;Input.held=dx!=0;
        Input.mousePosition+=new Vector3(dx,0,0);
        Input.mouseScrollDelta=new Vector2(0,-wheel);
        station.position=StageKit.P(Orbit.Port());camera.aspect=16f/9;
        foreach(var k in fleet.Keys.Where(k=>w.Find(k)==null).ToArray())fleet.Remove(k);
        foreach(var a in w.ships){
            if(!fleet.TryGetValue(a.id,out var root))fleet[a.id]=root=new PoseNode();
            Pose(root,a,dt);
        }
        DrawLens(w,hand,ship,ui,dt,true,focus);
        var eye=camera.transform;
        return new {axis=Vec(eye.forward),up=Vec(eye.up),pos=Vec(eye.position),fov=camera.fieldOfView,
            goal=Vec(Tracked(ui,hand.room==Room.Gun||hand.room==Room.Lookout)),zoom};
    }
}

static class Replay {
    sealed class Snapshot { public World world {get;set;} public int id {get;set;} public Readout ui {get;set;} }
    sealed class Row { public string name {get;set;} public string tag {get;set;} public Snapshot eye {get;set;} }
    static Capture capture;
    static string run;
    static void Need(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static void Record(string scenario,string tag,GameSession game,Readout ui,int victim,float dt,bool focus=true,
                       bool control=false,int dx=0,int wheel=0,Readout legacy=null){
        bool reset=run!=scenario;
        if(reset){run=scenario;capture=new Capture();}
        var world=game.State;var before=Codec.Print(world);var readout=Codec.Print(ui);
        var managed=capture.Frame(world,game.Self,ui,dt,focus,reset,dx,wheel);
        Need(before==Codec.Print(world)&&readout==Codec.Print(ui),scenario+" camera changed the simulation/readout");
        Console.WriteLine(Codec.Print(new {scenario,tag,id=game.Id,world,ui,dt,focus,reset,control,victim,managed,dx,wheel,legacy}));
    }
    static void ReplayTape(List<Row> all,string name,string variant){
        var game=new GameSession();Instruments panel=null;int last=-1;
        foreach(var row in all.Where(row=>row.name==name)){
            var packet=row.eye;var w=packet.world;
            if(last<0){
                game.Receive(0,Codec.Pack(Codec.Accepted,new Welcome{id=packet.id,protocol=Codec.Protocol}));
                panel=new Instruments(game);
            }
            game.Receive(0,Codec.Snapshot(w));
            if(last<0)panel.Press("target:1");
            var u=panel.View();
            Need(u.locked==packet.ui.locked&&u.locked==panel.Target&&game.Self.room==Room.Helm,"observer drift: "+row.tag);
            float dt=MathF.Min(.14f,(last<0?3:Math.Max(1,w.frame-last))/30f);last=w.frame;
            var old=w.Find(1);
            if(variant=="pin"&&old.Lost()){
                // Counterfactual: change just the visual readout pointer in a disposable copy.
                u=Codec.Read<Readout>(Codec.Print(u));u.locked=1;u.point=old.p;
            }
            Record(name+"/"+variant,row.tag,game,u,1,dt,variant!="free",variant is "pin" or "free",legacy:packet.ui);
        }
    }
    static void Choice(string mode){
        var game=new GameSession();game.Begin(new Passage{name="Helm",design=2,crew=4});
        var w=game.State;w.automated=false;
        var home=game.Vessel;home.p=Orbit.Point(0);home.f=new V(0,0,1);
        var old=w.Launch(81,"Port",24);old.p=home.At(-105,0,0);old.f=home.f;
        var other=w.Launch(82,"Reserve",5);other.p=home.At(90,0,0);other.f=home.f;
        var panel=new Instruments(game);panel.Press("target:"+old.id);
        bool control=mode is "live" or "gun" or "look" or "orbit" or "turn";
        void Shot(string tag,bool y=true,float dt=1f/30,int dx=0,int wheel=0){
            var u=panel.View();Need(u.locked==panel.Target,"panel drift");
            Record(mode,tag,game,u,old.id,dt,y,control,dx,wheel);
        }
        if(mode=="gun"||mode=="look")panel.Press(mode+":1");
        if(mode=="stale"){
            other.p=Orbit.Port();panel.Press("target:"+other.id);
            Need(w.Act(82,new Order{op="dock"})&&panel.View().locked==old.id,"dock fallback");
            Need(w.Act(82,new Order{op="dock"})&&panel.View().locked==old.id,"cast off");
            other.p=home.At(90,0,0);
        }
        if(mode=="turn"){
            panel.Press("volley");Need(home.focus==old.id,"volley did not set focus");
            Shot("initial");
            for(int i=0;i<100;i++){
                if(i%6==0)Need(w.Act(81,new Order{op="move",x=.8f,z=1}),"rival turn");
                game.Tick();Shot("turn"+i);
                Need(panel.Target==old.id&&home.focus==old.id,"held focus changed");
            }
            panel.Press("volley");Need(home.focus==0,"volley did not clear focus");return;
        }
        Shot("initial",mode!="orbit",dx:mode=="orbit"?1:0);
        if(mode=="live"){
            panel.Press("next");Need(panel.Target==other.id,"T did not cycle");
            for(int i=0;i<16;i++)Shot("cycle"+i);
            panel.Press("target:"+old.id);Shot("chart",dt:1);return;
        }
        Need(w.Hit(old,Area.Hull,120)!=null&&old.Lost(),"failed split");
        if(mode=="coalesced")panel.Press("next");
        if(mode=="removed"){
            for(int i=0;i<155;i++)game.Tick();
            Need(w.Act(81,new Order{op="relaunch"})&&w.Find(old.id)==null,"replacement");
        }
        Need(panel.View().locked==(mode=="removed"?w.Player(81).ship:other.id),mode+": wrong fallback");
        Shot("loss",mode!="orbit");
        if(mode=="orbit"){Shot("down",false,dx:1);Shot("drag",false,1,430,5);return;}
        if(mode is "gun" or "look"){
            Shot("acquired",dt:1);panel.Press("target:-1");Shot("parked",dt:1);
            panel.Press("next");Shot("cycle",dt:1);return;
        }
        if(mode=="coalesced"){Shot("chosen",dt:1);return;}
        // Non-target commands, repeated UI reads and held Y may not silently switch to the new lock.
        panel.Press("sector");panel.Press("tab:1");panel.Press("tab:1");
        Shot("held",dt:1);
        switch(mode){
            case "stale":case "chart":panel.Press("target:"+other.id);break;
            case "next":panel.Press("next");Need(panel.Target==other.id,"same-id T");break;
            case "ore":panel.Press("ore");Need(w.nodes.Exists(n=>n.id==panel.Target),"N");break;
            case "home":panel.Press("home");Need(panel.Target==-1&&home.nav==-1,"P");break;
            case "toggle":Shot("off",false);break;
            case "to-gun":panel.Press("gun:1");break;
            case "to-look":panel.Press("look:1");break;
            case "removed":case "steer":
                Shot("zoom",dt:1,wheel:5);
                for(int i=0;i<45;i++){
                    if(i%6==0)Need(game.Input(new Order{op="move",x=1}),"helm turn");
                    game.Tick();
                }
                Shot("yaw",dt:1);return;
            case "volley":
                if(panel.View().secondary=="Confirm target")panel.Press("secondary");
                panel.Press("volley");Need(home.focus==other.id,"fallback volley did not target reserve");
                panel.Press("primary");Need(w.shots.Count==1&&w.shots[0].target==other.id,"wrong fallback shot");
                Shot("fire",dt:1);return;
        }
        Shot("chosen",dt:1);
        Record("reference-"+mode,"fresh",game,panel.View(),old.id,1,control:true);
    }
    static void Run(string path){
        var rows=new List<Row>();
        string[] tags={"tool","boarded","approach12","approach15","approach18","approach21","lost","age1","age2","age3","age6","age9","age12"};
        using var stream=new StreamReader(new GZipStream(File.OpenRead(path),CompressionMode.Decompress));
        while(stream.ReadLine() is string line){
            var row=Codec.Read<Row>(line);
            if((row.name=="hit"||row.name=="air")&&tags.Contains(row.tag))rows.Add(row);
        }
        foreach(string name in new[]{"hit","air"})foreach(string variant in new[]{"Y","free","pin","legacy"})ReplayTape(rows,name,variant);
        foreach(string mode in new[]{"live","gun","look","turn","orbit","next","chart","stale","coalesced","ore","home","toggle","to-gun","to-look","steer","removed","volley"})Choice(mode);
    }
    static void Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        AssemblyLoadContext.Default.Resolving+=(ctx,id)=>id.Name.StartsWith("UnityEngine.",StringComparison.Ordinal)?
            ctx.LoadFromAssemblyPath(Path.Combine(args[0],id.Name+".dll")):null;
        Run(args[1]);
    }
}
