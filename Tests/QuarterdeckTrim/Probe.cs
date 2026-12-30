using System;
using System.Linq;
using Solar;
using UnityEngine;

// Standalone offline probe. The original Fitout and StationArt projects remain untouched.
static class Probe {
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    static GameSession Game(int design){
        var g=new GameSession();g.Begin(new Passage{design=design,crew=4,name="Rook"});return g;
    }
    static long Measure(Action a){
        for(int i=0;i<100;i++)a();
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<1000;i++)a();
        return GC.GetAllocatedBytesForCurrentThread()-start;
    }
    static void Diagnostics(){
        var g=Game(5);var h=g.Self;var s=g.Vessel;var w=g.State;
        var kit=new StageKit();var low=new GameObject();var high=new GameObject();var markers=new Stations(kit,low,high);
        h.room=Room.Deck; // Follow the exact StationArt steady draw fixture, retaining helm Z.
        Action draw=()=>markers.Draw(w,s,h),nearby=()=>w.Nearby(h,s),owner=()=>w.PostOwner(s.id,Room.Lookout,1);
        var prompt=w.Nearby(h,s);var bytes=Measure(draw);var baseRead=Measure(nearby);var query=Measure(owner);
        Console.Error.WriteLine($"At retained z={h.z} {prompt.type} #{prompt.slot}: 1000 station draws={bytes}, Nearby={baseRead}, PostOwner={query} bytes");
        Require(bytes==baseRead&&query==baseRead,"unexplained station draw cost");
        Require(g.Input(new Order{op="room",n=(int)Room.Cabin})&&g.Input(new Order{op="room",n=(int)Room.Deck}),"hatch");
        long atHatch=Measure(draw);Console.Error.WriteLine($"At actual deck entry z={h.z} {w.Nearby(h,s).type}: draws={atHatch} bytes");
        Require(atHatch==0,"unexpected hatch allocations");
        var below=low.transform.children.Single().renderer;var above=high.transform.children.Single().renderer;
        markers.Reset();Require(!below.enabled&&!above.enabled,"reset");
        draw();Require(above.enabled&&!below.enabled,"recovery");
        markers.Dispose();markers.Dispose();draw();Require(!above.enabled&&!below.enabled&&kit.kept.Count==4,"dispose");
        kit.Dispose();Console.Error.WriteLine("PASS independent station reset, recovery and double dispose");
    }
    static void Emit(string name,GameSession g){
        var ui=new Instruments(g).View();Console.WriteLine(Codec.Print(new{name,id=g.Id,world=g.State,ui}));
    }
    static void CheckService(int design,Fitting socket){
        var g=Game(design);var h=g.Self;var w=g.State;var s=g.Vessel;
        Require(g.Input(new Order{op="room",n=(int)Room.Deck}),"deck");
        Require(g.Input(new Order{op="assist"})&&s.hold,"manual repair");
        var b=w.Hit(s,Area.Hull,6,contact:new V(socket.x,0,socket.z));
        Require(b!=null&&b.outlet.y==2.12f&&b.outlet.x==socket.x&&b.outlet.z==socket.z,"outlet moved");
        bool witness=design==10&&socket.x>0&&socket.z>0;
        for(int i=0;i<42;i++){
            float dx=socket.x-h.x,dz=socket.z-h.z,dist=MathF.Sqrt(dx*dx+dz*dz);
            if(dist<1.38f)break;
            Require(g.Input(new Order{op="move",x=dx/dist,z=dz/dist}),"approach");g.Tick();
        }
        Require(g.Input(new Order{op="move"}),"release");
        var p=w.Nearby(h,s);Require(p.type==Touch.Patch&&p.slot==b.id,"socket E");
        if(witness)Emit("AtSocket",g);
        new Instruments(g).Press("use");
        for(int step=0;h.walk==b.id&&step<4;step++)g.Tick(); // 1.7 m E reach routes to the 1.1 m service radius.
        Require(h.job==b.id&&b.worker==h.id,"not claimed");
        for(int i=0;i<90;i++)g.Tick();
        Require(h.job==0&&b.done>w.frame&&b.worker==0,"robot handoff");
        if(witness)Emit("Robot",g);
        for(int i=0;i<450;i++)g.Tick();
        Require(!w.holes.Any(hole=>hole.id==b.id),"repair did not finish");
    }
    static void Main(){
        Diagnostics();int n=0;
        foreach(var d in new[]{2,5,10,24}){
            var game=Game(d);Emit("Hull"+d.ToString("00"),game);
            Require(game.Input(new Order{op="room",n=(int)Room.Deck}),"board");
            Emit("Entry"+d.ToString("00"),game);
            foreach(var socket in Compartment.Deck().Where(p=>p.tag=="socket")){CheckService(d,socket);n++;}
        }
        Require(n==16,"four service sockets per ship");Console.Error.WriteLine($"PASS {n} manual approaches, E claims, robot handoffs and completed repairs");
    }
}
