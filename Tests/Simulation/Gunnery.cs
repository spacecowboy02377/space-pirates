using System;
using System.Linq;
using Solar;
using static Solar.Area;
using static Solar.Room;
static partial class Checks {
    static void Gunnery(){
        Test("Captain can fire one special but cannot operate remote cannons; aimed shots wound real sectors",()=>{
            var w=new World();var s=w.Launch(1,"A",2);var t=w.Launch(2,"B",24);var h=w.Player(1);
            t.p=s.p-s.Right()*65;t.f=s.f;
            var shot=new Order{op="fire",n=t.id,m=(int)ForeSail,k=0};
            True(!w.Act(1,shot));True(w.Act(1,new Order{op="special",n=t.id,m=(int)Drive}));True(!w.Act(1,new Order{op="special",n=t.id}));
            True(w.Act(1,new Order{op="room",n=(int)Gun,m=0}));True(w.Act(1,shot));True(!w.Act(1,shot));True(w.shots.Count==2);
            For(w,1);True(w.holes.Exists(b=>b.zone==ForeSail));True(w.holes.Exists(b=>b.zone==Drive));True(s.combat>0&&t.combat>0);
        });
        Test("All projectile types curve, lookout can mark and intercept but is supply limited",()=>{
            foreach(int k in new[]{0,1,2,3}){
                var w=new World();var s=w.Launch(1,"A",10);var t=w.Launch(2,"B",5);t.p=s.p-s.Right()*315;
                w.Station(w.Player(1),s,(int)Gun,0);True(w.Act(1,new Order{op="fire",n=t.id,k=k,m=1}));var a=w.shots[0];var v=a.v;w.Step();True(V.Distance(a.v,v)>.001f);
                True(w.Act(2,new Order{op="room",n=(int)Lookout,m=2}));True(w.Act(2,new Order{op="spot",n=s.id}));True(s.spot>0);
                True(w.Act(2,new Order{op="flare"}));True(!w.Act(2,new Order{op="flare"}));For(w,4);True(t.hull==100&&t.flares==5);
            }
        });
    }
}
