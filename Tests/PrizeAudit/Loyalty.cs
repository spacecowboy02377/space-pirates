using System;
using Solar;

static partial class Audit {
    static void Loyalty() {
        Test("prize-live-order",()=>{
            var (w,a,b)=Squadron(); w.Populate(false); int goal=w.nodes[9].id;
            Do(w,1,"command",b.id,goal);
            Check(!w.Act(3,new Order {op="move",x=1,z=1}) && !Try(w,3,"brake") && !Try(w,3,"course",-1),"captain bypassed live order at helm");
            Ticks(w,30); Check(b.leader==a.id && b.order==goal && b.nav==goal,"pilot abandoned standing order");
            Do(w,3,"break"); Do(w,3,"course",-1);
            Check(b.leader==0 && b.order==0 && b.deserter && Math.Abs(b.Power()-.8f)<.001f,"break did not cost 20%");
            var c=Nearby(w,b,4); w.Hit(c,Area.Hull,125,b.id);
            Check(!b.deserter && b.Power()==1 && b.claims==1,"rival defeat did not clear penalty");
        });
        Test("prize-boarding-order",()=>{
            var (w,a,b)=Squadron(); var c=Nearby(w,b,4); w.SeedBelt(); Disable(w,c,b);
            int goal=w.nodes[9].id; Do(w,1,"command",b.id,goal);
            if(Try(w,3,"board",c.id)) Do(w,3,"return");
            Ticks(w,60);
            int nav=b.nav;
            bool restart=Try(w,3,"course",goal);
            Check(b.order==goal && nav==goal,$"prize board/return: order={b.order} nav={nav} leader={b.leader}, captain can restart course={restart}");
        });
        Test("prize-undock-order",()=>{
            var (w,a,b)=Squadron(); w.Populate(false); Ticks(w,33*30);
            Setup(b.combat==0 && V.Distance(b.p,Orbit.Port())<99,"prize in docking range");
            int goal=w.nodes[9].id; Do(w,1,"command",b.id,goal);
            if(Try(w,3,"dock")) Do(w,3,"dock");
            Ticks(w,60);
            int nav=b.nav;
            bool blocked=!Try(w,3,"course",goal);
            Check(b.order==goal && nav==goal,$"after service: order={b.order} nav={nav}, helm blocked={blocked}");
        });
        Test("prize-repair-order",()=>{
            var (w,a,b)=Squadron(); var c=Nearby(w,b,4); w.Populate(false);
            int goal=w.nodes[9].id; Do(w,1,"command",b.id,goal); Disable(w,b,c); Ticks(w,28*30);
            Setup(b.mode==Mode.Sailing && w.Loss(b,Area.Drive)==0,"watch failed to repair drive");
            bool independent=Try(w,3,"course",-1);
            Check(!independent && b.leader==a.id && b.order==goal && b.nav==goal,$"repair erased order {goal}: leader={b.leader} order={b.order} independent helm={independent} power={b.Power():F1}");
        });
        Test("deserter-relaunch",()=>{
            var (w,a,b)=Squadron(); Do(w,3,"break"); Setup(b.deserter && b.Power()<1,"penalty never applied");
            w.Hit(b,Area.Hull,150,a.id); Ticks(w,6*30); Do(w,3,"relaunch");
            var next=w.Find(w.Player(3).ship);
            Check(next.deserter && Math.Abs(next.Power()-.8f)<.001f,$"defeated without a victory, power {b.Power():F1}->{next.Power():F1}, claims={next.claims}");
            Ticks(w,13*30); w.Hit(a,Area.Hull,150,next.id);
            Check(!next.deserter && next.Power()==1,"new life did not clear penalty on victory");
        });
        Test("nested-prize-allegiance",()=>{
            var (w,a,b)=Squadron(); var c=Nearby(w,b,4);
            Surrender(w,b,c); Do(w,3,"accept",c.id);
            Setup(c.mode==Mode.Prize && c.leader!=0,"second capture");
            bool hostile=World.Enemy(a,c) || World.Enemy(b,c);
            bool fired=Try(w,3,"special",c.id,(int)Area.Hull);
            Check(!hostile && !fired,$"new prize faction={c.Faction()}, fleet={a.Faction()}, own captor can shoot it={fired}");
        });
        Test("bot-prize-takeover",()=>{
            var (w,a,b)=Squadron(); w.Populate(false); var goal=w.nodes[9];
            Do(w,1,"command",b.id,goal.id); float before=V.Distance(goal.p,b.p);
            w.Leave(3); Ticks(w,15*30);
            Check(b.ai && w.Captain(b.id).bot && b.leader==a.id && b.nav==goal.id && V.Distance(goal.p,b.p)<before,"replacement bot did not follow the flagship");
        });
    }
}
