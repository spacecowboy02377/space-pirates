using System;
using System.Linq;
using Solar;
static partial class Checks {
    static void LaunchClearance(){
        Test("Cannon operators face the breech, never stand inside it",()=>{
            var w=new World();var s=w.Launch(1,"Pilot",2);var p=w.Player(1);
            for(int i=0;i<8;i++){
                True(w.Act(1,new Order{op="room",n=(int)Room.Gun,m=i}));
                True(Math.Abs(p.x)<=2.7f&&Math.Sign(p.x)==(i%2==0?-1:1));
                Near(p.z,10-6*(i/2));
            }
        });
        Test("Market remains in docking range but clears the launch plane and inbound pilot",()=>{
            var w=new World();var s=w.Launch(1,"Pilot",2);var p=w.Player(1);
            True(V.Distance(Orbit.Port(),s.p)<99 && Orbit.Port().Length()-s.p.Length()>52,"overhead berth");
            w.SeedBelt();s.p=w.nodes.First().p;True(w.Act(1,new Order{op="course",n=-1}));For(w,24);
            float range=V.Distance(s.p,Orbit.Port());True(range>=73 && range<=96,"pilot inside station at "+range);
            True(w.Act(1,new Order{op="dock"}));
        });
        Test("The Moon goes around Earth's centre at constant radius rather than tracing a polar small circle",()=>{
            var a=Orbit.Moon(0);var b=Orbit.Moon(MathF.PI/.012f);Near(a.Length(),2850,.02f);Near(b.Length(),2850,.02f);
            True((a+b).Length()<.15f);
        });
    }
}
