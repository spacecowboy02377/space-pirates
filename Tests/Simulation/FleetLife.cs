using System;
using System.Linq;
using Solar;
using static Solar.Area;
using static Solar.Room;
static partial class Checks {
    static void FleetLife(){
        Test("Prize captains obey a live flagship course until they desert",()=>{
            var w=new World();var s=w.Launch(1,"A",2);var a=w.Launch(2,"B",24);var p=w.Enlist(3,"C",s.id);w.Populate(false);
            a.p=s.p+s.Right()*40;w.Hit(a,Drive,47,s.id);w.Act(1,new Order{op="board",n=a.id});w.Act(2,new Order{op="yield"});
            True(w.Act(1,new Order{op="accept",n=a.id}));True(w.Act(1,new Order{op="appoint",n=a.id,m=p.id}));
            int node=w.nodes[3].id;True(w.Act(1,new Order{op="command",n=a.id,m=node}));
            w.Act(3,new Order{op="move",x=1,z=1});w.Act(3,new Order{op="brake"});w.Act(3,new Order{op="course",n=-1});For(w,.3f);
            True(a.nav==node,"ignore order without breaking command");True(w.Act(3,new Order{op="break"}));True(w.Act(3,new Order{op="course",n=-1}));True(a.deserter&&a.nav==-1);
        });
        Test("A bounty removes defenders but they relaunch as one party, without an extra prize",()=>{
            var w=new World();var s=w.Launch(1,"A",2);var a=w.Launch(2,"B",24);var c=w.Enlist(3,"C",a.id);w.Populate(false);
            a.p=s.p+s.Right()*40;w.Hit(a,Drive,45,s.id);w.Act(1,new Order{op="board",n=a.id});w.Act(2,new Order{op="yield"});
            True(w.Act(1,new Order{op="execute",n=a.id}));True(s.claims==1&&w.Player(2).hp==0&&c.exiled&&a.mode==Mode.Prize);
            For(w,8.6f);True(!c.exiled&&w.Player(2).ship==c.ship&&w.Player(2).hp>0&&c.hp>0&&c.ship!=a.id);True(w.ships.Count==3);
            True(w.Captain(c.ship).id==2&&w.Count(c.ship)>=3);
        });
        Test("Disconnect releases tools, passes captaincy to a human and preserves combat lockout",()=>{
            var w=new World();var s=w.Launch(1,"A",2);var t=w.Launch(2,"B",24);w.Populate(false);var crew=w.Enlist(3,"R",t.id);
            w.Hit(t,Hull,19,s.id);var b=w.holes[0];True(w.Patch(crew,b.id));w.Leave(3);True(b.worker==0);
            var officer=w.Enlist(4,"Mate",t.id);w.Leave(2);True(w.Captain(t.id).id==officer.id&&officer.room==Helm&&!t.ai);
            True(w.Act(4,new Order{op="room",n=(int)Deck}));True(!w.Act(4,new Order{op="dock"}));
        });
        Test("Open leak drops cabin pressure, interior sealing repressurises without creating new air",()=>{
            var w=new World();var s=w.Launch(1,"X",10);var p=w.Player(1);p.room=Cabin;var b=w.Hit(s,Hull,14);For(w,9);
            True(s.pressure<94&&s.air<94);True(w.Patch(p,b.id));For(w,18);float reserve=s.air;float low=s.pressure;For(w,12);
            Near(s.air,reserve);True(s.pressure>low&&s.pressure<=100&&s.hull==86);
        });
    }
}
