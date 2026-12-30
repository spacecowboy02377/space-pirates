// Actual World commands / damage and managed Unity vertices. No Editor or native scene.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Solar;
using UnityEngine;

class Contract {
    static readonly JsonSerializerOptions Json=new JsonSerializerOptions{IncludeFields=true};
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}

    static (World,Ship,Hand) Sailing(int design,float throttle=.064f,Action<World,Hand> onApproach=null){
        var w=new World();var s=w.Launch(7,"Test helm",design);var h=w.Player(7);
        for(int i=0;i<53;i++){
            Check(w.Act(h.id,new Order{op="move",z=throttle,x=i<20?.66f:0,y=i<14?.18f:0}),"steer");
            w.Step();if(w.frame>=31&&w.frame<53)onApproach?.Invoke(w,h);
        }
        Check(s.v.Length()>2&&s.v.x!=0,"moving ship and non-axis-aligned bow");
        return (w,s,h);
    }

    static string Snapshot(World w,Hand h,int count)=>JsonSerializer.Serialize(new{w.frame,w.ships,w.events,w.holes,w.shots,w.nodes,h,count,
        ui=new{moon=Orbit.Moon(w.Time()),port=Orbit.Port()}},Json);
    static object Trace(int design,StreamWriter trace,Stream vertices){
        var (w,s,h)=Sailing(design);var batch=new Wreckage.Batch();
        int peak=0,lastActive=0,total=0;
        void Sample(){
            var ship=w.Find(h.ship);
            batch.Compose(w,ship,h,World.Dt);
            if(ship.mode!=Mode.Split)Check(batch.count==0,"debris on a non-split");
            if(ship.mode==Mode.Split&&ship.wreck==30)Check(batch.count>0,"no fracture on explosion");
            Check(batch.count%4==0&&batch.count<=batch.vertices.Length,"batch capacity");
            peak=Math.Max(peak,batch.count);if(batch.count!=0)lastActive=w.frame;
            total+=batch.count;
            vertices.Write(MemoryMarshal.AsBytes(batch.vertices.AsSpan(0,batch.count)));
            trace.WriteLine(Snapshot(w,h,batch.count));
        }
        Sample();w.Hit(s,Area.Drive,40);Check(s.mode==Mode.Drifting,"disabled");Sample();
        w.Step();w.Hit(s,Area.Hull,101);Check(s.mode==Mode.Split&&w.events.Last().kind=="explosion","split");Sample();
        int start=w.frame;var drift=s.v;
        for(int i=0;i<155;i++){w.Step();Sample();}
        Check(batch.count==0&&lastActive-start>100&&lastActive-start<132,"fragment lifetime");
        Check(w.Act(h.id,new Order{op="relaunch"})&&s.id!=h.ship,"relaunch");Sample();
        batch.Clear();(w,s,h)=Sailing(design);s.air=.001f;w.Hit(s,Area.Hull,1);w.Step();
        Check(s.mode==Mode.Suffocated,"air loss");Sample();
        return new{design,start,drift,lastActive,peak,total};
    }

    static void Shift(Wreckage.Batch a,Wreckage.Batch b,V expected){
        Check(a.count==b.count&&a.count!=0,"comparable geometry");
        for(int i=0;i<a.count;i++){
            var delta=a.vertices[i].point-b.vertices[i].point-StageKit.P(expected);
            Check(delta.sqrMagnitude<.001f*.001f,"wrong world-space velocity");
        }
    }
    static void Lifecycle(){
        var (w,s,h)=Sailing(2,1);var live=new Wreckage.Batch();var late=new Wreckage.Batch();
        var basis=new Wreckage.Batch();var blank=new Wreckage.Batch();
        late.Compose(w,s,h,0);var prior=s.v;w.Step();w.Hit(s,Area.Bow,110);
        var impact=s.v;Check(impact.Length()>30,"fast helm");live.Compose(w,s,h,0);
        int peak=live.count;var edge=live.vertices[1].point-live.vertices[0].point;
        for(int i=0;i<3;i++)w.Step();
        Check(s.v.Length()==0,"simulation no longer carries velocity");
        late.Compose(w,s,h,0);basis.Compose(w,s,h,0);live.Compose(w,s,h,0);
        Shift(live,basis,impact*.1f);Shift(late,basis,prior*.1f);
        var spun=live.vertices[1].point-live.vertices[0].point;
        Check((spun-edge).magnitude>.01f&&Math.Abs(spun.magnitude-edge.magnitude)<.001f,"rigid rotation");
        live.Compose(w,s,h,5);Check(live.count==0,"long render stall expiry");
        for(int i=0;i<30;i++)live.Compose(w,s,h,World.Dt);
        Check(live.count==0,"repeated snapshots resurrected the effect");
        for(int i=0;i<15;i++)w.Step();blank.Compose(w,s,h,0);Check(blank.count==0,"late join");
        for(int i=0;i<120;i++)w.Step();late.Compose(w,s,h,0);Check(late.count==0,"frame skip expiry");
        (w,s,h)=Sailing(10);blank.Clear();blank.Compose(w,s,h,0);w.Step();w.Hit(s,Area.Keel,110);
        for(int i=0;i<24;i++)w.Say(s,"impact","log rollover");
        Check(w.events.All(e=>e.kind!="explosion"),"signal was evicted");
        blank.Compose(w,s,h,0);Check(blank.count==peak,"witnessed loss during event rollover");
        blank.Clear();blank.Compose(w,s,h,0);Check(blank.count==0,"no unwitnessed replay on reset");
        (w,s,h)=Sailing(24);live.Clear();blank.Clear();
        live.Compose(w,s,h,0);w.Step();s.v=default;w.Hit(s,Area.Hull,120);
        live.Compose(w,s,h,0);blank.Compose(w,s,h,0);
        live.Compose(w,s,h,.2f);blank.Compose(w,s,h,.2f);
        Shift(live,blank,default);
        Console.WriteLine("Managed: inertia, stationary hit, 10 Hz fallback, rigid spin, render/tick expiry, stale join, log rollover and reset OK");
    }

    // Unlike Hit() between ticks, Ballistics emits salvage and impact signals
    // after the explosion, and Step has already counted down both loss timers.
    static void Production(string path){
        var w=new World();var helm=w.Launch(1,"Helm",2);var h=w.Player(1);
        var target=w.Launch(2,"Target",24);var air=w.Launch(3,"Air",10);
        var batch=new Wreckage.Batch();var missed=new Wreckage.Batch();
        using var log=new StreamWriter(path+"production.jsonl");
        void Sample(){
            batch.Compose(w,helm,h,0);
            log.WriteLine(Snapshot(w,h,batch.count));
        }
        w.Hit(target,Area.Hull,75);w.Hit(air,Area.Hull,1);air.air=.001f;
        Check(w.Act(h.id,new Order{op="special",n=target.id,m=(int)Area.Hull}),"launch lance");
        Sample();w.Step();Sample();
        Check(air.mode==Mode.Suffocated&&air.wreck<30&&w.events.Last().kind=="alarm"&&batch.count==0,"air alone produced a burst");
        for(int i=0;i<24&&w.shots.Count>0;i++){
            if(w.frame%3==0){Sample();missed.Compose(w,helm,h,0);}
            w.Step();
        }
        Check(target.mode==Mode.Split&&target.wreck==30-World.Dt&&w.events.Last().kind=="impact", "swept lance split");
        Check(w.events.Single(e=>e.kind=="explosion").ship==target.id,"explosion ownership");
        Sample();Check(batch.count>0,"lost explosion behind impact");
        for(int i=0;i<24;i++)w.Say(helm,"impact","rollover");
        for(int i=0;i<3;i++)w.Step();
        Sample();missed.Compose(w,helm,h,0);Shift(missed,batch,default);
        for(int i=0;i<130;i++)w.Step();
        Sample();Check(batch.count==0,"expiry after mixed losses");
    }

    static object Budget(){
        var w=new World();var batch=new Wreckage.Batch();
        for(int i=1;i<=12;i++)Check(w.Launch(i,"Helm",24)!=null,"launch");
        var h=w.Player(1);var s=w.Find(h.ship);w.Step();batch.Compose(w,s,h,0);
        w.Hit(s,Area.Hull,100);batch.Compose(w,s,h,0);int single=batch.count;
        foreach(var ship in w.ships)w.Hit(ship,Area.Hull,100);
        batch.Compose(w,s,h,0);Check(batch.count==3*single,"fleet cap");
        for(int i=0;i<128;i++)batch.Compose(w,s,h,0);
        int samples=2048;var watch=Stopwatch.StartNew();long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<samples;i++)batch.Compose(w,s,h,0);
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;watch.Stop();
        Check(allocated==0,"per-frame managed allocations: "+allocated);
        Check(batch.count==3*single,"pool changed during pause");
        return new{losses=w.ships.Count,concurrent=batch.count/single,peakVertices=batch.count,samples,allocated,
            managedComposeUs=watch.Elapsed.TotalMicroseconds/samples};
    }
    static void Main(){
        const string path="Evidence/Wreckage/";Directory.CreateDirectory(path);
        Lifecycle();Production(path);var budget=Budget();
        using var prelude=new StreamWriter(path+"approach.jsonl");
        Sailing(24,onApproach:(w,h)=>prelude.WriteLine(Snapshot(w,h,0)));
        using var trace=new StreamWriter(path+"trace.jsonl");
        using var verts=File.Create("Tests/Wreckage/obj/geometry.bin");
        verts.Write(MemoryMarshal.AsBytes(Wreckage.Palette().AsSpan()));
        var ships=new[]{24,2,5,10}.Select(id=>Trace(id,trace,verts)).ToArray();
        string details=JsonSerializer.Serialize(new{budget,ships},new JsonSerializerOptions{IncludeFields=true,WriteIndented=true});
        File.WriteAllText(path+"managed.json",details+"\n");Console.WriteLine(details);
    }
}
