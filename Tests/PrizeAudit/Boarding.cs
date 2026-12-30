using System.Linq;
using Solar;

static partial class Audit {
    static void DefeatCaptain(World w,Ship a,Ship b) {
        Disable(w,b,a); Do(w,1,"board",b.id);
        for(int i=0;i<8 && w.Player(2).hp>0;i++) { Do(w,1,"strike",2,k:1); Ticks(w,22); }
    }
    static void Boarding() {
        Test("board-no-helm",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2); var b=Nearby(w,a,2);
            var mate=w.Enlist(3,"Mate",a.id); w.SeedBelt(); Disable(w,b,a);
            Do(w,1,"course",w.nodes[0].id); Ticks(w,6);
            int before=a.nav; float speed=a.throttle;
            Setup(before!=0 && speed>0 && !Try(w,mate.id,"brake"),"need live pilot and no officer helm access");
            Do(w,mate.id,"board",b.id);
            Check(a.nav==before && a.throttle==speed,$"officer boarding changed nav {before}->{a.nav}, throttle {speed:F2}->{a.throttle:F2}");
        });
        Test("yield-withdrawal",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2); var b=Nearby(w,a,2); w.Populate(false);
            Surrender(w,a,b); Do(w,1,"return"); Ticks(w,120*30);
            bool canSteer=Try(w,2,"course",-1);
            Check(b.mode!=Mode.Surrendered,$"120s with no boarders: {b.mode}, air={b.air:F0}, drive damage={w.Loss(b,Area.Drive)}, can steer={canSteer}");
        });
        Test("captain-down-abandoned",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2); var b=Nearby(w,a,2);
            DefeatCaptain(w,a,b);
            Setup(b.mode==Mode.Surrendered && w.Player(2).hp==0,"failed to defeat defending captain");
            w.Leave(1); w.Populate(false); Ticks(w,120*30);
            var p=w.Player(2);
            Check(p.hp>0 && b.mode!=Mode.Surrendered,$"120s after last invader leaves: {b.mode}, captain hp={p.hp}, respawn={p.respawn:F2}, boarders={w.people.Count(q=>q.aboard==b.id)}");
        });
        Test("return-while-home-docked",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2); var b=Nearby(w,a,2);
            w.Enlist(3,"Mate",a.id); Disable(w,b,a); Do(w,3,"board",b.id); Ticks(w,33*30);
            Setup(w.Player(3).hp>0 && a.combat==0 && V.Distance(a.p,Orbit.Port())<99,"crew member alive at port after lockout");
            bool docked=Try(w,1,"dock");
            if(docked && w.Player(3).aboard!=0) Try(w,3,"return");
            Check(!docked || w.Player(3).aboard==0,$"home docked, B return denied; living officer still aboard #{w.Player(3).aboard}");
        });
        Test("allied-boarders",()=>{
            var (w,a,b)=Squadron(); var c=Nearby(w,a,4); c.p=a.p+a.f*35;
            Disable(w,c,a); Do(w,1,"board",c.id); Do(w,3,"board",c.id);
            Setup(!World.Enemy(a,b) && !w.Player(3).rebel,"still allied");
            bool hit=Try(w,1,"strike",3,k:1);
            Check(!hit && w.Player(3).hp==w.Player(3).MaxHealth(),$"flagship shot loyal prize captain on same target; HP={w.Player(3).hp:F1}");
        });
        Test("captain-down-capture-once",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2); var b=Nearby(w,a,2);
            DefeatCaptain(w,a,b);
            Check(b.mode==Mode.Surrendered && w.Player(2).hp==0,"captain death did not end defence");
            Do(w,1,"accept",b.id); int cargo=a.cargo;
            Check(!Try(w,1,"accept",b.id) && !Try(w,1,"execute",b.id) && a.cargo==cargo && a.claims==1,"repeated settlement paid out");
            Check(w.Player(2).hp>0 && w.Player(2).rank==0 && w.Player(2).ship==a.id,"accepted captain unavailable");
        });
    }
}
