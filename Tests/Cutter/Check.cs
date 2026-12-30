// Run the actual batch generator used by Cutter.Draw; engine object creation is not a CPU test.
using System;
using System.IO;
using System.Text.Json;
using Solar;
using UnityEngine;
using static Solar.StageKit;

static class Check {
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    static V Vec(Vector3 v)=>new V(v.x,v.y,v.z);
    static void Animated(){
        var w=new World();var s=w.Launch(31,"pilot",24);var h=w.Player(31);
        var ore=new Deposit{id=1542,owner=s.id,duration=60,progress=1,p=s.At(50,1,3)};h.mine=ore.id;w.nodes.Add(ore);
        var frame=new Cutter.Frame();
        var blockade=new Ship{id=106,design=5,p=s.At(24,0,0),f=s.f};w.ships.Add(blockade);
        frame.Update(w,s,h,World.Dt);Require(frame.count==0,"beam crosses a passing ship");w.ships.Remove(blockade);
        foreach(int z in new[]{-26,18}){
            ore.p=s.At(0,0,z);ore.progress=.1f;frame.Update(w,s,h,World.Dt);
            Require(frame.count==1&&frame.cuts[0].length>1,"collector inside a large lode");
        }
        ore.p=s.At(32,1,3);
        foreach(float progress in new[]{.01f,.25f,.5f,.99f}){
            ore.progress=progress*ore.duration;frame.Update(w,s,h,0);
            var cut=frame.cuts[0];Require(MathF.Abs(cut.Cooled/cut.length-progress)<.00001f,"progress sleeve length");
        }
        var before=frame.cuts[0];frame.Update(w,s,h,.06f);var after=frame.cuts[0];
        Require(before.Glow!=after.Glow,"frozen pulse");int inbound=0;
        for(int i=0;i<4;i++){
            var mote=after.Mote(i);if(mote.z<before.Mote(i).z)inbound++;
            Require(mote.z>0&&mote.z<after.length&&mote.x*mote.x+mote.y*mote.y<2,"mote out of bounds");
        }
        Require(inbound>=3,"no ore flow");
        for(int i=1;i<48;i++){
            w.nodes.Add(new Deposit{id=i,owner=s.id,duration=20,progress=10,p=s.At(-31,0,4)});
            w.people.Add(new Hand{ship=s.id,hp=100,mine=i});
        }
        for(int i=0;i<1000;i++)frame.Update(w,s,h,1f/60);
        Require(frame.count==32,"pool cap");
        long start=GC.GetAllocatedBytesForCurrentThread();float sum=0;
        for(int i=0;i<5000;i++){
            h.mine=ore.id=i+1700;frame.Update(w,s,h,1f/60);
            for(int j=0;j<frame.count;j++)for(int k=0;k<4;k++)sum+=frame.cuts[j].Mote(k).z;
        }
        long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
        Require(allocated==0&&sum>0,"managed frame allocated "+allocated);
        Console.WriteLine($"Unity CPU: 5000 frames at {frame.count} cuts, {allocated} B managed generator allocations; cooling and inbound motes passed");
    }
    static void Trace(){
        var options=new JsonSerializerOptions{IncludeFields=true};
        using var log=new StreamWriter("endpoints.ndjson");
        foreach(int design in new[]{2,5,10,24}){
            var w=new World();w.SeedBelt();var s=w.Launch(7,"pilot",design);var h=w.Player(7);var n=w.nodes[0];
            var frame=new Cutter.Frame();
            Require(w.Act(h.id,new Order{op="course",n=n.id}),"course refused");
            for(int i=0;i<650&&(s.nav!=0||s.v.Length()>1);i++)w.Step();
            Require(w.Act(h.id,new Order{op="mine",n=n.id}),"pilot failed to reach first ore");
            w.Step();
            float angle=0,radius=0;
            Cutter.Pose Lode(){
                float c=MathF.Cos(angle)*radius,t=MathF.Sin(angle)*radius;
                return new Cutter.Pose(P(n.p),new Vector3(c,0,-t),Vector3.up*radius,new Vector3(t,0,c));
            }
            void Record(){
                angle+=.12f;radius=(5+n.duration*.15f)*(1-.24f*n.progress/n.duration);
                frame.Update(w,s,h,World.Dt);Require(frame.count==1,$"{design} missing active beam, angle {angle}, owner-space X/Y/Z = {V.Dot(n.p-s.p,s.Right())}, {V.Dot(n.p-s.p,s.Up())}, {V.Dot(n.p-s.p,s.f)}");
                var cut=frame.cuts[0];var a=Vec(cut.start);var b=Vec(cut.start+cut.axis*cut.length);
                Require(V.Distance(b,n.p)>.3f*radius&&V.Distance(b,n.p)<radius+.001f,"first deposit surface");
                log.WriteLine(JsonSerializer.Serialize(new{s,h,n,a,b,angle,radius,bind=frame.Lode!=null,
                    cooled=cut.Cooled,glow=cut.Glow,mote=cut.Mote(0).z},options));
            }
            Record();frame.Lode=id=>Lode();Record();s.p=Orbit.Point(0);s.f=new V(0,0,1);s.v=default;
            foreach(float progress in new[]{.1f,9.92f}){
                n.progress=progress;
                foreach(var direction in new[]{new V(0,0,1),new V(0,0,-1),new V(1,0,0),new V(-1,0,0),
                    new V(0,1,0),new V(0,-1,0),new V(.07f,.11f,1),new V(-.1f,-.08f,-1),new V(.02f,-.04f,-1)})
                    foreach(float d in new[]{26,34,47}){n.p=s.p+direction.Unit()*d;Record();}
            }
            for(int i=0;i<16;i++){h.mine=n.id=128+i;n.gold=i>=8;n.duration=10+10*(i%6);n.p=s.At(34,4,12);Record();}
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<1000;i++){angle+=.001f;frame.Update(w,s,h,1f/60);}
            Require(GC.GetAllocatedBytesForCurrentThread()==start,"lode targeting allocated after warm-up");
        }
    }
    static void Main(){
        var w=new World();var s=w.Launch(31,"pilot",2);var h=w.Player(31);
        var n=new Deposit{id=621,duration=20,p=s.At(43,-5,8)};w.nodes.Add(n);
        Require(w.Act(h.id,new Order{op="mine",n=n.id}),"mine order");
        for(int i=0;i<120;i++)w.Step();
        var frame=new Cutter.Frame();frame.Update(w,s,h,World.Dt);
        Require(frame.count==1,"no active beam");
        var beam=frame.cuts[0];var a=beam.start;var b=a+beam.axis*beam.length;
        Require(a.x>5.2f&&a.x<9&&Math.Abs(a.z)<12,"off the starboard rail");
        float radius=(b-P(n.p)).magnitude;
        Require(radius>6&&radius<8.1f&&beam.length<(P(n.p)-a).magnitude,"wrong world-space endpoint");
        Console.WriteLine($"Unity CPU: World.Act/Step cut, beam {beam.length:F3} m, contact radius {radius:F3} m");
        void Count(int expected,string why){frame.Update(w,s,h,World.Dt);Require(frame.count==expected,why);}
        frame.Resolve=id=>null;Count(0,"owner no longer displayed");
        frame.Resolve=id=>new Cutter.Pose(P(s.p)+Vector3.up,Vector3.right,Vector3.up,Vector3.forward);
        Count(1,"displayed owner");Require(Math.Abs(frame.cuts[0].start.y-a.y-1)<.001f,"did not follow displayed origin");frame.Resolve=null;
        Require(w.Act(h.id,new Order{op="mine",n=n.id}),"cancel order");
        Count(0,"cancel before owner/progress have been cleared by Step");w.Step();Count(0,"cancel after Step");
        w.Act(h.id,new Order{op="mine",n=n.id});Count(0,"not yet drilling");w.Step();Count(1,"resume");
        s.v=new V(8.99f,0,0);n.p=s.At(54,0,0);Count(1,"inclusive range");
        s.v.x=9;Count(0,"overspeed");s.v=default;n.p.x=54.01f;Count(0,"outside range");n.p.x=43;
        s.docked=true;Count(0,"dock");s.docked=false;
        foreach(Mode m in Enum.GetValues(typeof(Mode)))if(m!=Mode.Sailing){s.mode=m;Count(0,m.ToString());}
        s.mode=Mode.Sailing;h.hp=0;Count(0,"dead worker");h.hp=120;
        foreach(Room room in new[]{Room.Cabin,Room.Market,Room.Gun,Room.Lookout}){h.room=room;Count(0,room.ToString());}
        h.room=Room.Helm;
        var other=w.Launch(103,"rival",10);other.p=s.At(-125,0,0);
        var gold=new Deposit{id=142,p=other.At(-29,1,15),duration=10,gold=true};w.nodes.Insert(0,gold);
        Require(w.Act(103,new Order{op="mine",n=gold.id}),"remote order");w.Step();Count(2,"other crew");
        var hand=w.Player(103);w.people.Add(new Hand{id=199,ship=other.id,mine=gold.id,hp=120});
        Count(2,"duplicate hands");w.Act(h.id,new Order{op="mine"});Count(1,"only remote left");
        beam=frame.cuts[0];Require((beam.start-P(other.p)).magnitude<12&&(beam.start+beam.axis*beam.length-P(gold.p)).magnitude<8,"remote endpoints");
        other.p.x-=500;gold.p.x-=500;Count(0,"outside low-quality fallback");
        frame.Resolve=id=>id==other.id?new Cutter.Pose(P(other.p),P(other.Right()),P(other.Up()),P(other.f)):null;
        Count(1,"in sight at high quality");
        other.p.x-=700;gold.p.x-=700;Count(0,"far hull");other.p.x+=1200;gold.p.x+=1200;frame.Resolve=null;
        while(gold.cool==0&&w.frame<500)w.Step();
        Require(gold.cool>0&&hand.mine==0,"simulation did not complete");Count(0,"collection / cooldown");
        Console.WriteLine("Unity CPU: visibility, two crews, extraction gates, pre-tick cancel, restart and completion passed");
        Trace();Animated();
    }
}
