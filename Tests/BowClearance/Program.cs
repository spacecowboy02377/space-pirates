using System;
using Solar;
using static System.MathF;

static class Clearance {
    // Maximum radius of any original vertex in metres (rounded up). A sphere
    // is conservative under yaw, propellant pitch, rock tumble and sail flex.
    static float Envelope(int id)=>id==2?30.05f:id==5?27.42f:id==10?37.88f:29.33f;
    static int failures,total,arrived,cuts,intrusions,missedRange;
    static int Main(){
        foreach(int d in new[]{2,5,10,24}){
            float worst=100,nearest=100,farthest=0;int clips=0;
            for(int j=0;j<32;j++)for(int path=0;path<9;path++){
                var w=new World();var s=w.Launch(1,"Grebe",d);w.SeedBelt();var n=w.nodes[j];
                switch(path){
                    case 0: break; // actual voyage start, all real deposits
                    case 1: s.f=s.f*-1;s.rig=3;break;
                    case 2: s.p=Orbit.Point(-1.42f,Orbit.Floor,-.6f);s.f=new V(1,0,0).Plane(s.Up()).Unit();s.deserter=true;break;
                    case 3: s.p=Orbit.Point(1.19f,Orbit.Ceiling,.7f);s.f=new V(-1,0,0).Plane(s.Up()).Unit();s.rig=2;break;
                    case 4: s.p=n.p*-1;s.f=new V(1,0,0).Plane(s.Up()).Unit();break;
                    case 5: s.f=n.p.Plane(s.Up()).Unit();s.rig=3;s.v=s.f*50;break;
                    case 6: s.p=n.p.Unit()*Orbit.Ceiling;s.f=new V(1,0,0).Plane(s.Up()).Unit();break;
                    case 7: s.p=(n.p+new V(0,0,22)).Unit()*Orbit.Floor;s.f=n.p.Plane(s.Up()).Unit();break;
                    case 8: s.p=(n.p+new V(4,0,30)).Unit()*Orbit.Ceiling;s.f=n.p.Plane(s.Up()).Unit()*-1;break;
                }
                w.frame=path*83;total++;
                if(!w.Act(1,new Order{op="course",n=n.id}))throw new Exception("Rejected course");
                float min=float.MaxValue;
                for(int i=0;i<7800;i++){
                    w.Step();float range=V.Distance(s.p,n.p);min=Min(min,range);
                    if(s.nav==0&&s.v.Length()<.02f)break;
                }
                float end=V.Distance(s.p,n.p), gap=min-Envelope(d)-(5+.15f*n.duration);
                bool stopped=s.nav==0&&s.v.Length()<=.02f;
                if(stopped)arrived++;
                if(gap<.5f){intrusions++;clips++;}
                if(end>54)missedRange++;
                bool acquired=stopped&&w.Act(1,new Order{op="mine",n=n.id});
                if(acquired){for(int i=0;i<30*n.duration;i++)w.Step();}
                bool success=acquired&&n.cool>0&&s.gold+s.cargo==n.worth;
                if(success)cuts++;
                worst=Min(worst,gap);nearest=Min(nearest,end);farthest=Max(farthest,end);
                if(!success||gap<.5f){failures++;if(failures<=6)Console.WriteLine($"FAIL {d:D2} deposit {j+1} ({n.duration}s) route {path} stop {end:F2}, margin {gap:F2}, paid to hold {success}");}
            }
            Console.WriteLine($"{d:D2} closest stop {nearest:F2}, farthest {farthest:F2} m, min margin {worst:F2} m, {clips} envelope violations");
        }
        Console.WriteLine($"{total} approaches, {arrived} arrived, {cuts} completed, {intrusions} inside safety envelope, {missedRange} beyond reach, {failures} failed");
        return failures==0?0:1;
    }
}
