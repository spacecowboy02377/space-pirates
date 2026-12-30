// Exercise the actual simulation plus the managed Unity geometry builder; no scene or Editor.
using System;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;

class Check {
    static void Require(bool ok,string name){if(!ok)throw new Exception(name);}
    static void Capture(string key,int attacker,int victim,float distance,bool axial,string outcome=null){
        var w=new World();var a=w.Launch(17,"Raven",attacker);var b=w.Launch(68,"Finch",victim);
        a.p=Orbit.Point(0);b.p=axial?Orbit.Point(distance/1250):Orbit.Point(0,1250,distance/1250);
        if(axial)b.f=new V(0,0,-1).Plane(b.Up()).Unit();
        w.Hit(b,Area.Drive,41,a.id);
        var g=new Grapnels.Frame();var h=w.Player(17);
        var viewer=outcome==null?w.Player(68):h;
        var json=new JsonSerializerOptions{IncludeFields=true};
        void Emit(string stage,int ticks){
            bool visible=g.Build(w,w.Find(World.On(viewer)),viewer,World.Dt);
            Require(visible==(stage=="active"),$"{key} {stage} {ticks}");
            if(!visible)Require(g.vertices.Count==0&&g.faces.All(f=>f.Count==0),"stale geometry");
            // Send one copy of each real state. Managed ring midpoints are the exact
            // two cable and pulse spines, allowing a reflected comparison in WebGL.
            var line=Enumerable.Range(0,g.vertices.Count/8).Select(i=>{
                var start=(g.vertices[8*i]+g.vertices[8*i+4])*.5f;
                var end=(g.vertices[8*i+1]+g.vertices[8*i+5])*.5f;
                return new[]{start.x,start.y,start.z,end.x,end.y,end.z};
            });
            Console.WriteLine(JsonSerializer.Serialize(new{key,stage,ticks,viewer=viewer.id,world=w,line},json));
        }
        Emit("idle",0);
        Require(w.Act(17,new Order{op="board",n=b.id}),"launch");
        if(outcome==null){
            for(int tick=1;tick<=42;tick++){w.Step();Emit("active",tick);}
            Require(w.Act(h.id,new Order{op="return"}),"withdraw");Emit("released",43);return;
        }
        int tickId=1;
        Emit("active",tickId++);
        if(outcome=="return"){
            var crew=w.Enlist(29,"Mate",a.id);
            Require(crew!=null&&w.Act(crew.id,new Order{op="board",n=b.id}),"second boarder");
            Emit("active",tickId++);
        }
        Require(w.Act(68,new Order{op="yield"})&&b.mode==Mode.Surrendered,"offer terms");
        Emit("active",tickId++);
        if(outcome=="expire"){
            int deadline=b.termsUntil;
            while(w.frame<deadline){
                w.Step();
                if(w.frame<deadline)Emit("active",tickId++);
            }
            Require(b.mode==Mode.Drifting&&h.aboard==0,"terms expired");
        }else{
            Require(w.Act(h.id,new Order{op=outcome,n=b.id})&&h.aboard==0,outcome);
            Require(b.mode==(outcome=="return"?Mode.Surrendered:Mode.Prize),"terms disposition");
            if(outcome=="return"){
                Emit("active",tickId++); // Back at the helm with a mate still on the prize.
                Require(w.Act(29,new Order{op="return"}),"last hand home");
            }
        }
        Emit("released",tickId++); // The return command precedes CheckTerms by one tick.
        w.Step();Require(b.mode!=Mode.Surrendered,"lingering terms");Emit("released",tickId);
    }
    static void Main(string[] args){
        if(args.Contains("--web")||args.Contains("--parity")){
            Capture("broadside",2,24,39,false);Capture("bow",5,10,61,true);
            if(args.Contains("--parity"))foreach(string op in new[]{"return","accept","execute","expire"})
                Capture(op,2,24,39,false,op);
            return;
        }
        var w=new World();var a=w.Launch(17,"Raven",2);var b=w.Launch(68,"Finch",24);
        a.p=Orbit.Point(0);b.p=Orbit.Point(0,1250,.032f);
        var raider=w.Player(17);var guard=w.Player(68);
        var g=new Grapnels.Frame();
        bool Draw(Ship s,Hand h){
            bool visible=g.Build(w,s,h,World.Dt);
            if(!visible)Require(g.vertices.Count==0&&g.faces.All(f=>f.Count==0),"released crossing retains drawable cables");
            return visible;
        }
        bool Act(int id,string op,int n=0)=>w.Act(id,new Order{op=op,n=n});
        w.Hit(b,Area.Drive,41,a.id);
        Require(w.CanBoard(a,b)&&!Draw(a,raider),"disabled alone");
        Require(Act(17,"board",b.id)&&Draw(b,guard),"incoming crossing");
        Require(Draw(b,raider)&&g.vertices.Count>0,"occupied deck");
        Require(g.vertices.All(p=>p.x>3&&p.x<37&&p.y>1248&&p.y<1255),"opposing gunwales");
        for(int i=0;i<100;i++)Draw(b,raider);
        long before=GC.GetAllocatedBytesForCurrentThread();int peak=0;
        for(int i=0;i<1000;i++){
            Require(Draw(b,raider),"sustained crossing");
            int indices=0;foreach(var f in g.faces)indices+=f.Count;
            peak=Math.Max(peak,indices/3);
        }
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        Console.WriteLine($"1,000 warmed managed geometry frames: {bytes} B allocated; {peak} peak triangles");
        Require(bytes==0&&peak<=600,"bounded geometry");
        g.Reset();Require(g.vertices.Count==0&&g.faces.All(f=>f.Count==0),"clean reset");
        var pos=b.p;b.p=Orbit.Point(.057f);Require(!Draw(b,raider),"out of reach");b.p=pos;
        var mode=b.mode;b.mode=Mode.Split;Require(!Draw(b,raider),"split");b.mode=mode;
        raider.exiled=true;Require(!Draw(b,guard),"exile");raider.exiled=false;
        Require(Act(17,"room",(int)Room.Cabin)&&!Draw(b,raider)&&Draw(b,guard),"below decks");
        Require(Act(17,"return")&&!Draw(b,guard),"return");
        Require(Act(17,"board",b.id)&&Draw(b,raider),"reboard");
        Require(Act(68,"yield")&&Draw(b,raider),"surrendered, still occupied");
        Require(Act(17,"accept",b.id)&&!Draw(a,raider),"capture");
        Console.WriteLine("Actual World.Hit + board / cabin / return / yield / accept: OK");
    }
}
