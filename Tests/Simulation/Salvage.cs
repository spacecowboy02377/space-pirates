using System;
using System.Linq;
using Solar;
using static Solar.Area;
using static Solar.Room;
static partial class Checks {
    static void Salvage(){
        Test("Combat docking denial, walk to proper vendor & spend only owned credits",()=>{
            var w=new World();var s=w.Launch(1,"K",24);var h=w.Player(1);s.combat=10;
            True(!w.Act(1,new Order{op="dock"}));For(w,10.1f);True(w.Act(1,new Order{op="dock"}));True(w.Act(1,new Order{op="room",n=(int)Market}));
            var buy=new Order{op="buy",n=0};True(!w.Act(1,buy));h.x=-7;h.z=4;True(w.Act(1,buy));True(s.crawl&&h.credits<250);True(!w.Act(1,buy));
            h.x=7;True(w.Act(1,new Order{op="quest",n=1}));True(w.Act(1,new Order{op="dock"}));True(!s.docked&&h.room==Helm);
        });
        Test("Surveyable gold deposits take real extraction time, pay at dock not in flight, then refresh",()=>{
            var w=new World();var s=w.Launch(1,"K",2);var h=w.Player(1);h.contract=1;w.SeedBelt();True(w.nodes.Count>=12&&w.nodes.All(n=>n.duration>=10&&n.duration<=60));
            var n=w.nodes.First();True(!w.Act(1,new Order{op="mine",n=n.id}));s.p=n.p;True(w.Act(1,new Order{op="mine",n=n.id}));
            For(w,n.duration-1);True(s.cargo+s.gold==0);For(w,1.1f);True(s.cargo+s.gold>0&&n.cool>0);True(h.credits==250);s.p=Orbit.Port();True(w.Act(1,new Order{op="dock"}));True(h.credits>250&&s.cargo+s.gold==0);For(w,120);True(n.cool==0);
        });
        Test("Navigator crosses horizon, stops inside mining reach and returns to port",()=>{
            var w=new World();var s=w.Launch(1,"Pilot",2);w.SeedBelt();var n=w.nodes[10];True(w.Act(1,new Order{op="course",n=n.id}));For(w,180);True(V.Distance(s.p,n.p)<50);
            True(w.Act(1,new Order{op="course",n=-1}));For(w,180);True(V.Distance(s.p,Orbit.Port())<95);
        });
    }
}
