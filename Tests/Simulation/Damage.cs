using System;
using System.Linq;
using Solar;
using static Solar.Area;
using static Solar.Room;
static partial class Checks {
    static void Damage(){
        Test("Breach leaks for 18s; three-second placement then robot independent of position",()=>{
            var w=new World();var s=w.Launch(1,"Anon",5);var p=w.Player(1);p.room=Cabin;
            var h=w.Hit(s,Hull,20);True(h.open && h.skin && s.hull==80);
            True(w.Patch(p,h.id));For(w,2.9f);True(h.worker==1 && h.done==0);For(w,.1f);True(h.done>0 && p.job==0);p.room=Deck;
            For(w,14.9f);True(h.open);For(w,.1f);True(!h.open && h.skin && s.hull==80 && s.air<90);
            float saved=s.air;For(w,2);Near(s.air,saved);True(w.Patch(p,h.id));For(w,18);True(!w.holes.Any());Near(s.hull,100);
        });
        Test("Keel needs crawl access inside, exposed vents need suit, interruptions release patch",()=>{
            var w=new World();var s=w.Launch(7,"A",2);var p=w.Player(7);var h=w.Hit(s,Keel,10);p.room=Cabin;True(!w.Patch(p,h.id));
            s.crawl=true;True(w.Patch(p,h.id));For(w,2);p.room=Deck;For(w,2);True(h.done==0 && h.worker==0);
            p.room=Underbelly;True(w.Patch(p,h.id));For(w,18);True(w.holes.Count==0);
            p.room=Cabin;var tear=w.Hit(s,ForeSail,50);True(!w.Patch(p,tear.id));Near(s.hull,100);p.room=Deck;True(w.Patch(p,tear.id));
        });
        Test("Suit lasts 30s, cabin refills, one leak is eventually fatal, structural split is immediate",()=>{
            var w=new World();var s=w.Launch(1,"A",10);var p=w.Player(1);p.room=Deck;For(w,29);Near(p.tank,1,.01f);p.room=Cabin;For(w,4);Near(p.tank,30);
            w.Hit(s,Hull,10);For(w,140);True(s.mode==Mode.Suffocated);
            var b=w.Launch(2,"B",2);w.Hit(b,Hull,100);True(b.mode==Mode.Split);
        });
    }
}
