using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Solar;
using static Solar.V;
using static System.Math;

static partial class Orbital {
    static Breach Strike(World w, Ship s, Ship attacker, Area zone) {
        Act(w,"room",(int)Room.Gun,zone==Area.ForeSail?1:7,id:2);
        Act(w,"fire",s.id,(int)zone,id:2);
        var b=w.shots.Single();
        while(w.shots.Count!=0 && w.frame<Hz) w.Step();
        var tear=w.holes.SingleOrDefault();
        Need(tear!=null && tear.zone==zone && tear.ship==s.id && tear.loss==b.damage && !tear.skin &&
             s.lastHit==attacker.id && b.kind==0 && s.hull==100 && w.Leaks(s)==0 && w.Rigging(s)<1 &&
             Distance(s.At(tear.at.x,tear.at.y,tear.at.z),b.p)<.001 && w.events.Any(e=>e.kind=="tear" && e.ship==s.id),
             $"unconfirmed {s.design} {zone} cannon hit: {tear?.zone}");
        return tear;
    }
    static void Restored(World w,Ship s) => Need(w.Rigging(s)==1 && !w.holes.Any(h=>h.ship==s.id),"tear still impairs sail");
    record Traverse(double turn, double speed, double path, int quarter, List<V> positions);
    static Traverse TraverseSail(StreamWriter csv,int d,Area zone,string state) {
        var w=new World(); var s=w.Launch(1,"Runner",d); w.Populate(false); var enemy=w.Launch(2,"Gunner",d);
        if(state!="watch") Act(w,"assist");
        var tear=state=="intact"?null:Strike(w,s,enemy,zone);
        int hit=w.frame, work=0, robot=0, seal=0, installer=0;
        if(state=="patch") Act(w,"patch",tear.id,1);
        while(w.frame<30*Hz) {
            w.Step();
            if(tear==null || seal>0) continue;
            if(tear.worker!=0 && work==0) {
                work=w.frame; installer=tear.worker;
                Need(tear.install==work+90 && w.Player(installer).room==Room.Deck,"tool placement");
            }
            if(tear.done!=0 && robot==0) {
                robot=w.frame;
                Need(work>0 && robot-work==90 && tear.done==robot+450 && tear.worker==0,"deployment duration");
                if(state=="patch") Act(w,"room",(int)Room.Helm);
            }
            if(w.holes.Contains(tear)) Need(w.Rigging(s)<1,"premature rigging recovery");
            else {
                seal=w.frame;
                Need(robot>0 && seal-robot==450 && w.events.Any(e=>e.ship==s.id && e.kind=="seal"),"robot duration");
                Restored(w,s);
            }
        }
        if(state=="held") {
            Need(w.holes.Single()==tear && installer==0 && w.Rigging(s)<1,"lost standby control");
            if(d==2 && zone==Area.ForeSail) Reject(()=>Restored(w,s),"tear still impairs sail",$"standby for 30 s, rig={w.Rigging(s):F4}");
        } else {
            Restored(w,s);
            Need(state=="intact" || seal>0 && (state=="patch"?installer==1:installer<0),"wrong repair crew");
        }
        Need(s.v.Length()==0 && s.throttle==0 && s.hull==100 && s.air==100 && World.Helm(w.Player(1),s),"bad start");
        var before=s.f; var right=s.Right(); Hold(w,Hz,x:1);
        double turn=Deg*Atan2(Dot(s.f,right),Dot(s.f,before));
        Hold(w,Hz,x:-1);
        Need(Distance(s.f,before)<.00001 && turn>0,"not at original bearing");
        var t=new Track(s.p,X); var positions=new List<V>();
        double speed=0, path=0; int start=w.frame;
        while(t.gates<4 && w.frame-start<450*Hz) {
            int i=w.frame-start;
            if(i<42 && i%6==0) Act(w,"move",z:1);
            if(i==42) Act(w,"move");
            var p=s.p; w.Step(); t.Add(p,s.p,i+1); positions.Add(s.p);
            if(i>=5*Hz && i<6*Hz) speed+=s.v.Length()/(double)Hz;
            if(i+1==6*Hz) path=t.path;
        }
        t.Accept(s.p,timed:state!="held");
        Need(t.Gap(s.p)<3 && s.throttle==1 && (w.Rigging(s)<1)==(state=="held"),"rig or return changed");
        csv.WriteLine($"{d:00},{zone},{state},{tear?.loss??0},{hit},{installer},{work},{robot},{seal},{w.Rigging(s):F5},{turn:F4},{speed:F4},{path:F4},{t.split[0]},{t.split[3]},{t.split[3]/30d:F3},{t.Gap(s.p):F3}");
        return new(turn,speed,path,t.split[0],positions);
    }
    static void CurtainTrials() {
        using var csv=new StreamWriter("curtains.csv");
        csv.WriteLine("hull,curtain,state,loss,hit_fr,installer,work_fr,robot_fr,sealed_fr,rig,turn_deg,sixth_mps,first6_m,q1_fr,lap_fr,lap_s,closure_m");
        foreach(int d in Hulls) foreach(var zone in new[]{Area.ForeSail,Area.AftSail}) {
            var clean=TraverseSail(csv,d,zone,"intact"); var torn=TraverseSail(csv,d,zone,"held");
            Need(torn.turn<clean.turn && torn.speed<clean.speed && torn.path<clean.path && torn.quarter>clean.quarter &&
                 torn.positions.Count>clean.positions.Count,"tear failed to change actual traversal");
            foreach(string method in new[]{"patch","watch"}) {
                var fixedRig=TraverseSail(csv,d,zone,method);
                Need(fixedRig.turn==clean.turn && fixedRig.speed==clean.speed && fixedRig.quarter==clean.quarter &&
                     clean.positions.SequenceEqual(fixedRig.positions),"repair did not retrace clean track");
            }
        }
    }
}
