using System;
using System.IO;
using System.Runtime.CompilerServices;
using Solar;

static partial class Reach {
    const int Hz = 30;

    // Earn the final upgrade instead of seeding a wallet, a save, or a tank.
    static void FitSuit(World w, Ship s, Hand h, int tier) {
        if (tier==0) return;
        if (h.credits<tier*World.Prices[4]) {
            var ore=w.nodes[0];
            Act(w,h,"course",ore.id);
            Until(w,()=>s.nav==0 && s.v.Length()<8,1200,"ore approach");
            Act(w,h,"mine",ore.id);
            Until(w,()=>s.cargo>0,600,"ore extraction");
            Act(w,h,"course",-1);
            Until(w,()=>s.nav==0,1200,"return to port");
        }
        Act(w,h,"dock"); RoomOrder(w,h,Room.Market);
        Act(w,h,"move",z:1); Step(w,12); Act(w,h,"move");
        for (int i=0;i<tier;i++) Act(w,h,"buy",4);
        Act(w,h,"dock");
        Until(w,()=>s.protection==0,190,"port grace");
        Need(h.kit==tier && h.tank==h.TankSize(),"suit fitting or charge");
    }

    static void SuitClock(bool report, [CallerFilePath] string source="") {
        string dir=Path.Combine(Path.GetDirectoryName(source),"../../Evidence/Reach");
        if (report) Directory.CreateDirectory(dir);
        using var trace=report ? new StreamWriter(Path.Combine(dir,"oxygen.csv")) : null;
        trace?.WriteLine("design,capacity_s,elapsed_ticks,world_frame,room,tank_s,hp,worker,install,done,open,reserve,pressure");
        bool exact=true;
        for (int tier=0;tier<=3;tier++) {
            var g=new GameSession(); g.Begin(new Passage {design=Designs[tier],crew=4});
            var w=g.State; var s=g.Vessel; var h=g.Self; FitSuit(w,s,h,tier);
            var b=w.Hit(s,Area.Hull,20);
            RoomOrder(w,h,Room.Deck);
            int deadline=(30+5*tier)*Hz, empty=0, hurt=0, start=0, release=0, seal=0;
            float last=0, zero=0, hp=0;
            int origin=w.frame;
            void Sample() {
                var copy=Codec.Decode(Codec.Snapshot(w)); var hand=copy.Player(h.id);
                var hole=copy.holes.Find(x=>x.id==b.id);
                Need(hole!=null && hand.tank==h.tank && hand.hp==h.hp && hole.worker==b.worker && hole.done==b.done &&
                    hole.open==b.open && hole.install==b.install,"snapshot changed oxygen or job state");
                trace?.WriteLine($"{s.design:00},{deadline/Hz},{w.frame-origin},{w.frame},{h.room},{h.tank:R},{h.hp:R},"+
                    $"{b.worker},{b.install},{b.done},{b.open},{s.air:R},{s.pressure:R}");
            }
            Sample();
            for (int t=1;t<=deadline+2;t++) {
                g.Tick();
                if (b.worker<0 && start==0) start=t;
                if (b.done!=0 && release==0) release=t;
                if (!b.open && seal==0) {
                    Need(b.inside && w.holes.Contains(b) && s.hull==80,"watch plated the hull during cabin seal");
                    seal=t;
                }
                if (h.tank==0 && empty==0) empty=t;
                if (h.hp<h.MaxHealth() && hurt==0) hurt=t;
                if (t==deadline-1) last=h.tank;
                if (t==deadline) { zero=h.tank; hp=h.hp; }
                if (t==1 || t==start || b.install==w.frame+1 || t==release || b.done==w.frame+1 ||
                    t==seal || t>=deadline-1) Sample();
            }
            Need(start>0 && release==start+Place && seal==release+Fill,"concurrent watch repair timing");
            float injured=h.hp;
            RoomOrder(w,h,Room.Cabin); Step(w,deadline/10-1); Sample();
            Need(h.tank<h.TankSize(),"suit filled early"); w.Step(); Sample();
            Console.WriteLine($"  {s.design:00} {deadline/Hz}s: watch {start}->{release}->{seal}; tank[-1,0]={last:F7},{zero:F7}, HP@0={hp:F3}, empty={empty}, hurt={hurt}, refill={h.tank:F7}");
            exact &= last==World.Dt && zero==0 && hp==h.MaxHealth() && empty==deadline && hurt==deadline+1
                && Math.Abs(injured-(hp-52*World.Dt))<.0001f && h.hp==injured && h.tank==h.TankSize();
        }
        Need(exact,"EVA: each full suit tick must protect HP; damage starts next tick, refill at 10x");
    }

    static void BoardingClock() {
        var w=new World(); var s=w.Launch(1,"Boarder",24,3); var h=w.Player(1);
        var target=w.Launch(2,"Disabled",2,3);
        // Enlist real defenders so the watch can't fix the drive or fight the timer probe.
        w.Enlist(3,"One",target.id); w.Enlist(4,"Two",target.id); w.Populate(false);
        w.Hit(target,Area.Drive,42,s.id);
        Act(w,h,"course",target.id); Until(w,()=>w.CanBoard(s,target),600,"boarding range");
        Act(w,h,"board",target.id); Need(h.room==Room.Boarding,"boarding hatch");
        Step(w,30*Hz);
        Need(h.tank==0 && h.hp==h.MaxHealth(),"boarder suit deadline");
        for (int i=0;i<12;i++) {
            RoomOrder(w,h,Room.Cabin); w.Step();
            Need(h.aboard==target.id && h.tank==10f/Hz,"one refill tick must buy ten exposure ticks");
            RoomOrder(w,h,Room.Deck); Step(w,10);
            Need(h.tank==0 && h.hp==h.MaxHealth(),"partial charge lost or gained a tick");
        }
        w.Step(); float hp=h.hp;
        Need(Math.Abs(hp-(h.MaxHealth()-26*World.Dt))<.0001f,"dry boarder damage");
        Act(w,h,"return"); Step(w,3*Hz);
        Need(h.aboard==0 && h.tank==h.TankSize() && h.hp==hp,"return failed to refill or healed damage");
        Console.WriteLine("PASS boarding 30s, 12 one-tick cabin refills, first dry tick, return home");
    }

    static void HandoffClock() {
        const int empty=30*Hz;
        foreach (int design in Designs) {
            var w=new World(); var s=w.Launch(1,"Keel",design,3); var h=w.Player(1);
            var mate=w.Enlist(2,"Relief",s.id); w.Populate(false); Act(w,h,"assist");
            int death=empty+(int)Math.Ceiling(h.MaxHealth()*Hz/26.0);
            foreach (int due in new[]{empty,death-1,death}) {
                RoomOrder(w,h,Room.Underbelly);
                Need(h.tank==h.TankSize(),"incomplete suit before keel deployment");
                int start=w.frame;
                Step(w,due-Place);
                var b=w.Hit(s,Area.Keel,11);
                Act(w,h,"use",(int)Touch.Patch,b.id);
                Need(b.worker==h.id && b.install==start+due,"keel placement clock");
                Step(w,Place-1);
                Need(h.hp>0 && h.job==b.id && b.done==0 && b.install==w.frame+1,"premature handoff or death");
                w.Step();
                if (due==death) {
                    Need(h.hp==0,"worker survived fatal tick"); Released(w,b);
                    RoomOrder(w,mate,Room.Underbelly); Act(w,mate,"patch",b.id);
                    Need(b.install==w.frame+Place && b.worker==mate.id,"relief did not start over");
                    Step(w,Place); RoomOrder(w,mate,Room.Cabin);
                }
                Need(h.job==0 && b.worker==0 && b.done==w.frame+Fill && b.install==w.frame,"robot handoff stamp");
                if (due==empty) {
                    Need(h.hp==h.MaxHealth() && h.tank==0,"last covered placement tick hurt worker");
                    RoomOrder(w,h,Room.Cabin);
                } else if (due==death-1) {
                    w.Step(); Need(h.hp==0 && b.done==w.frame+Fill-1,"death recalled autonomous robot");
                }
                Step(w,b.done-w.frame-1); Need(b.open && b.done==w.frame+1,"early robot seal");
                w.Step(); Need(w.holes.Count==0 && s.hull==100 && h.hp==h.MaxHealth(),"keel or worker not restored");
            }
        }
        Console.WriteLine("PASS all hulls: keel robot launches on last suit tick and just before death; fatal tick cancels and relief restarts");
    }
}
