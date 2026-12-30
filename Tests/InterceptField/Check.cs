using System;
using System.IO;
using System.Runtime.InteropServices;
using Solar;

// Run the renderer's managed vertex composer, not a substitute engine.
static class Check {
    static void Expect(bool pass,string reason){if(!pass)throw new Exception(reason);}
    static void Field(){
        var w=new World();var s=w.Launch(1,"Lookout",24);var h=w.Player(1);
        var b=new InterceptField.Batch();
        int Draw(){b.Compose(w,s,h,0);return b.count;}
        Expect(Draw()==0,"inactive hull");
        Expect(!w.Act(1,new Order{op="flare"})&&Draw()==0,"helm cannot deploy");
        s.protection=6;int quiet=Draw();Expect(quiet>0,"spawn guard");s.protection=0;
        Expect(w.Act(1,new Order{op="room",n=(int)Room.Lookout}),"take watch");
        Expect(w.Act(1,new Order{op="flare"}),"deploy");
        Expect(w.Act(1,new Order{op="room",n=(int)Room.Helm}),"return to helm");
        int deploy=Draw();Expect(deploy>quiet,"lattice, not spawn guard");
        for(int i=0;i<30;i++)w.Step();int armed=Draw();
        Expect(quiet<armed&&armed<deploy,"opening wave ends before screen expires");
        while(w.frame<112)w.Step();Expect(Draw()==0,"no linger during cooldown");
        Console.WriteLine($"Managed vertices: spawn {quiet}, opening {deploy}, armed {armed}, cooldown 0");
    }
    static void Signals(){
        var w=new World();var s=w.Launch(1,"Captain",24);var t=w.Launch(2,"Gunner",5);
        t.p=Orbit.Point(0,Orbit.Radius,-.102f);
        var h=w.Player(1);var b=new InterceptField.Batch();var other=new InterceptField.Batch();
        int Draw(float dt=0){b.Compose(w,s,h,dt);return b.count;}
        Expect(w.Act(1,new Order{op="room",n=4})&&w.Act(1,new Order{op="flare"})&&w.Act(1,new Order{op="room",n=1}),"deploy from watch");
        for(int i=0;i<18;i++)w.Step();int armed=Draw();
        Expect(w.Act(2,new Order{op="room",n=3,m=1})&&w.Act(2,new Order{op="fire",n=s.id,m=1,k=0}),"broadside");
        while(w.shots.Count!=0&&w.frame<80)w.Step();var e=w.events[^1];
        Expect(w.shots.Count==0&&w.holes.Count==0&&e.ship==t.id&&e.kind=="flare"&&e.text=="Shot deflected","real deflection belongs to shooter");
        int hit=Draw();Expect(hit>armed,"deflection adds a burst");
        Expect(hit==Draw(),"same retained signal once");other.Compose(w,s,h,0);Expect(hit==other.count,"fresh second client");
        for(int i=armed;i<hit;i++){
            var p=b.vertices[i].point;Expect(V.Distance(new V(p.x,p.y,p.z),e.at)<12,"burst at true contact, not shooter");
        }
        Expect(Draw(.65f)==armed&&Draw()==armed,"finished burst cannot restart from retained signal");
        h.room=Room.Cabin;w.Say(t,"flare","Shot deflected",0,e.at);Expect(Draw()==0,"cabin");
        h.room=Room.Helm;Expect(Draw()==armed,"no catch-up on return");
        w.Say(t,"flare","Shot deflected",0,e.at);Expect(Draw()==hit,"new signal, same tick");
        h.room=Room.Market;Expect(Draw()==0,"market clears in-flight flecks");h.room=Room.Helm;
        Expect(Draw()==armed,"hidden flecks stay gone");
        w.Say(t,"flare","Shot deflected",0,e.at);for(int i=0;i<20;i++)w.Step();Expect(Draw()==armed,"ignore stale signal");
        w.Say(t,"flare","Shot deflected",0,s.At(700,0,0));Expect(Draw()==armed,"distant burst");
        b.Clear();Expect(Draw()==armed,"reset clears all live geometry");
        Console.WriteLine($"World.Act / Ballistics, frame {e.frame}: burst at {V.Distance(s.p,e.at):0.0} m, {hit-armed} extra vertices, independent clients, hidden views and replay OK");
    }
    static void Limits(){
        var w=new World();var s=w.Launch(1,"Captain",2);var h=w.Player(1);
        var b=new InterceptField.Batch();var t=w.Launch(2,"Contact",10);t.shield=2;
        int Draw(){b.Compose(w,s,h,0);return b.count;}
        int near=Draw();t.p=s.At(245,0,0);int far=Draw();Expect(far>0&&far<near,"reduced LOD");
        t.p=s.At(530,0,0);Expect(Draw()==0,"outside lean cull");
        t.p=s.At(40,0,0);t.docked=true;Expect(Draw()==0,"docked");t.docked=false;
        foreach(var mode in new[]{Mode.Split,Mode.Suffocated}){t.mode=mode;Expect(Draw()==0,"lost ship");}
        t.shield=0;s.shield=2;
        foreach(var room in new[]{Room.Lookout,Room.Gun}){
            h.room=room;Expect(Draw()==0,"do not draw lattice around hidden first-person hull");
            t.mode=Mode.Sailing;t.shield=1;Expect(Draw()==near,"remote guard remains readable");t.shield=0;
        }
        h.room=Room.Helm;t.mode=Mode.Sailing;
        for(int i=3;i<=12;i++){var ship=w.Launch(i,"Watch",5);ship.p=s.At(9*i,0,0);}
        foreach(var ship in w.ships){ship.shield=3.6f;ship.protection=6;}
        for(int i=0;i<24;i++)w.Say(t,"flare","Shot deflected",0,s.At(i,0,25));
        var wire=Codec.Print(w);int nmax=Draw();
        for(int i=0;i<30;i++)Draw();
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<500;i++)Draw();
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        Expect(nmax==b.count&&b.count<=b.vertices.Length&&b.count>20000,"batch capacity");
        Expect(bytes==0&&Codec.Print(w)==wire,"steady allocations or simulation mutation");
        Console.WriteLine($"12 ships + 24 contacts: {nmax}/{b.vertices.Length} vertices, 500 compositions {bytes} managed bytes; LOD, scope and state isolation OK");
    }
    // Binary vertex stream accompanies the real 30 Hz wire snapshots, including
    // the pre-deployment launch grace, projectile flight and post-hit cooldown.
    static void Trace(string path){
        var w=new World();var s=w.Launch(1,"Watch",24);var t=w.Launch(2,"Battery",5);
        t.p=Orbit.Point(0,Orbit.Radius,-.102f);
        var b=new InterceptField.Batch();
        using var output=new StreamWriter(path+".jsonl");using var vertices=new BinaryWriter(File.Create(path+".bin"));
        vertices.Write(MemoryMarshal.AsBytes(InterceptField.Palette().AsSpan()));
        void Record(int phase){
            var packet=Codec.Decode(Codec.Snapshot(w));var viewer=packet.Find(s.id);var hand=packet.Player(1);
            b.Compose(packet,viewer,hand,World.Dt);
            output.WriteLine(Codec.Print(new Sample{w=packet,phase=phase,count=b.count,moon=Orbit.Moon(w.Time()),port=Orbit.Port(),
                watch=World.Seat(Room.Lookout,0),gun=World.Muzzle(s.design,0)}));
            vertices.Write(MemoryMarshal.AsBytes(b.vertices.AsSpan(0,b.count)));
        }
        Record(-2);w.Step();Expect(w.Act(1,new Order{op="dock"})&&w.Act(1,new Order{op="dock"}),"cast off");Record(-1);
        while(s.protection>0)w.Step();
        Expect(w.Act(1,new Order{op="room",n=4})&&w.Act(1,new Order{op="flare"})&&w.Act(1,new Order{op="room",n=1}),"launch screen");
        Expect(w.Act(2,new Order{op="room",n=3,m=1}),"take battery");
        int start=w.frame,hit=-1;
        for(int i=0;i<120;i++){
            if(i==18)Expect(w.Act(2,new Order{op="fire",n=s.id,m=1,k=0}),"cannon order");
            if(w.events[^1].frame==w.frame&&w.events[^1].text=="Shot deflected")hit=w.frame-start;
            Record(i);w.Step();
        }
        Expect(hit>18&&s.shield==0&&s.hull==100&&w.holes.Count==0,"no hull impact");
        Console.WriteLine($"122 wire samples: launched, deployed, round fired at +18, deflected at +{hit}, expired; hull {s.hull}");
    }
    sealed class Sample {public World w; public int phase,count;public V moon,port,watch,gun;}
    static void Main(string[] args){Field();Signals();Limits();if(args.Length>0)Trace(args[0]);}
}
