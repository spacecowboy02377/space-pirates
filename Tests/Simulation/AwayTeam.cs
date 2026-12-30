using Solar;
using System;
using System.Linq;
using static Solar.Room;
static partial class Checks {
    static void AwayTeam(){
        Test("Bulkheads block strikes; boarders can take a hatch, not an enemy station or remote repair",()=>{
            var w=new World();var a=w.Launch(1,"Port",24);var b=w.Launch(2,"Starboard",10);b.p=a.p+a.Right()*42;
            w.Hit(b,Area.Drive,48,a.id);True(w.Act(1,new Order{op="board",n=b.id}));var invader=w.Player(1);var victim=w.Player(2);
            w.Station(victim,b,(int)Cabin,0);var shoot=new Order{op="strike",n=2,k=1};
            True(!w.Act(1,shoot),"cannot fire through pressure doors");
            True(w.Act(1,new Order{op="room",n=(int)Cabin}));True(invader.aboard==b.id&&invader.room==Cabin);
            True(!w.Act(1,new Order{op="room",n=(int)Gun}));True(!w.Act(1,new Order{op="room",n=(int)Helm}));
            True(!w.Act(1,new Order{op="mine",n=0}));True(w.Act(1,shoot));True(victim.hp<victim.MaxHealth());
            True(w.Act(1,new Order{op="room",n=(int)Deck}));True(invader.aboard==b.id&&invader.Outside());
            True(w.Act(1,new Order{op="return"}));True(invader.room==Helm&&invader.aboard==0);
        });
        Test("Ship's watch leaves hidden gun stations to fight a boarding party and returns once safe",()=>{
            var w=new World();var a=w.Launch(1,"Rook",24);var b=w.Launch(2,"Rival",2,5);w.Populate(false);b.hold=true;
            b.p=a.p+a.Right()*42;w.Hit(b,Area.Drive,44,a.id);True(w.Act(1,new Order{op="board",n=b.id}));
            For(w,1);True(w.people.Count(p=>p.ship==b.id&&p.room==Deck&&p.bot)>=2,"crew must be visible on actual deck");
            True(w.Player(1).hp==240,"arrival interval");For(w,2);True(w.Player(1).hp>0&&w.Player(1).hp<240,"defenders should fight");
            w.Act(1,new Order{op="return"});For(w,.5f);True(!w.people.Any(p=>p.ship==b.id&&p.bot&&p.Outside()));
        });
        Test("Boarding does not allow a hand to halt their own captain's helm or interfere with another raider's yields",()=>{
            var w=new World();var a=w.Launch(1,"Leader",10);var hand=w.Enlist(2,"Bishop",a.id);var b=w.Launch(3,"Rival",5);b.p=a.p+a.Right()*49;
            w.Hit(b,Area.Drive,40,a.id);a.throttle=.55f;True(w.Act(2,new Order{op="board",n=b.id}));Near(a.throttle,.55f);
            True(!w.Act(2,new Order{op="yield"}));True(!w.Act(2,new Order{op="execute",n=b.id}));
        });
    }
}
