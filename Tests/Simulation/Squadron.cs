using System;
using System.Linq;
using Solar;
using static Solar.Area;
using static Solar.Room;
static partial class Checks {
    static void Squadron(){
        Test("Raid spawns four hulls · crew hold, man separate ports and fire on order",()=>{
            var w=new World();var s=w.Launch(1,"Rook",2);w.Populate(true);
            True(w.ships.Select(t=>t.design).Distinct().Count()==4&&w.nodes.Count==32);
            var e=w.ships[1];For(w,1);True(w.shots.Count==0&&s.ammo==70);
            True(w.Act(1,new Order{op="focus",n=e.id,m=1}));For(w,3);
            var g=w.people.Where(p=>p.ship==s.id&&p.room==Gun).ToArray();
            True(g.Length>=2 && g.Select(x=>x.slot).Distinct().Count()==g.Length && s.ammo<=68);
            True(w.Act(1,new Order{op="focus",n=e.id}));int amount=s.ammo;For(w,6);True(s.ammo==amount);
        });
        Test("AI watch helps with real nanites and obeys captain standby",()=>{
            var w=new World();var s=w.Launch(1,"Rook",24);w.Populate(false);True(w.ships.Count==1);
            True(w.Act(1,new Order{op="assist"}));var hole=w.Hit(s,Hull,15);For(w,5);True(hole.worker==0&&hole.done==0);
            True(w.Act(1,new Order{op="assist"}));For(w,9);True(hole.done>w.frame&&hole.open);
            For(w,16);True(!hole.open && s.hull==85);For(w,35);Near(s.hull,100);
        });
        Test("AI opens fire after grace period; defeated human crew return together, retaining gear",()=>{
            var w=new World();var s=w.Launch(1,"Rook",5);w.Populate(true);w.Enlist(2,"Red",s.id);w.Player(2).kit=2;
            For(w,17);Near(s.hull,100);For(w,23);True(w.ships[1].ammo<70);
            w.Hit(s,Hull,300);For(w,6);True(w.Act(2,new Order{op="relaunch"}));
            True(!w.Find(w.Player(1).ship).Lost()&&w.Player(1).ship==w.Player(2).ship&&w.Player(2).kit==2&&w.Player(1).rank==2);
        });
        Test("Repeated defeats recycle fleet slots without duplicating crew",()=>{
            var w=new World();var s=w.Launch(1,"Rook",5);w.Populate(false);
            for(int j=0;j<18;j++){
                s.protection=0;w.Hit(s,Hull,300);For(w,5.1f);True(w.Act(1,new Order{op="relaunch"}));s=w.Find(w.Player(1).ship);True(!s.Lost());
            }
            True(w.ships.Count<=12 && w.people.Count==4 && w.Captain(s.id).id==1);
        });
    }
}
