using System;
using System.Linq;
using Solar;
using static Solar.Area;
using static Solar.Room;
static partial class Checks {
    static void Boarding(){
        Test("Board, accept, demote rival then appoint officer and break fealty with morale loss",()=>{
            var w=new World();var a=w.Launch(1,"Ana",5);var b=w.Launch(2,"Bo",2);b.p=a.p+a.Right()*37;var officer=w.Enlist(3,"Kay",a.id);
            var raid=new Order{op="board",n=b.id};True(!w.Act(1,raid));w.Hit(b,Drive,45,a.id);True(w.Act(1,raid));
            True(w.Player(1).aboard==b.id);True(w.Act(2,new Order{op="yield"}));b.gold=80;True(w.Act(1,new Order{op="accept",n=b.id}));
            True(w.Player(2).rank==0 && w.Player(2).ship==a.id && b.mode==Mode.Prize && a.gold==80);True(w.Count(a.id)<=12);
            True(w.Act(1,new Order{op="appoint",n=b.id,m=3}));True(officer.ship==b.id && officer.rank==2 && b.leader==a.id);True(w.Count(b.id)>=3&&w.Count(a.id)>=3);
            True(w.Act(3,new Order{op="break"}));True(b.leader==0&&b.deserter);Near(b.Power(),.8f);
            var c=w.Launch(4,"Hull",10);w.Hit(c,Hull,170,b.id);True(!b.deserter&&b.Power()==1);
        });
        Test("Mutiny requires explicit hostile choice; promotion by captain kill, no third officer",()=>{
            var w=new World();var a=w.Launch(1,"A",5);var o=w.Enlist(2,"O",a.id);var cap=w.Player(1);w.Station(cap,a,0,0);o.x=o.z=0;
            var swing=new Order{op="strike",n=1};True(!w.Act(2,swing));True(w.Act(2,new Order{op="mutiny"}));
            for(int i=0;i<12 && o.rank!=2;i++){w.Act(2,swing);For(w,1);}
            True(o.rank==2&&cap.rank==0);For(w,13);True(cap.hp>0&&w.people.Count(h=>h.rank==2)==1&&w.people.Count(h=>h.rank==1)<=2);
        });
        Test("Scuttle yields less, lookout can repel a boarder, sword not available from another ship",()=>{
            var w=new World();var a=w.Launch(1,"A",5);var b=w.Launch(2,"B",24);b.p=a.p+a.Right()*34;var p=w.Player(1);
            True(!w.Act(1,new Order{op="strike",n=2,k=1}));w.Hit(b,Drive,49,a.id);True(w.Act(1,new Order{op="board",n=b.id}));
            True(w.Act(2,new Order{op="room",n=4,m=0}));True(w.Act(2,new Order{op="strike",n=1,k=1}));True(p.hp<p.MaxHealth());
            b.cargo=180;w.Hit(b,Hull,120,a.id);True(b.mode==Mode.Split&&a.cargo>0&&a.cargo<180&&p.aboard==0);
        });
    }
}
