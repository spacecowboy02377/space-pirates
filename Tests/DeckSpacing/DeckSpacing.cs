using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Solar;
using static Solar.Room;

static class DeckSpacing {
    static int Main() => Footing.Exercise();
}

// Real orders and clocks throughout. Check the physical coordinates, including those on
// welcome packets, not a nameplate count, a screen offset or a prediction on the sender.
static partial class Footing {
    static int scans, crowded, pairs, overlaps;
    static float minimum = float.MaxValue;
    static void Scan(string name, World w) {
        var alive = w.people.Where(h => h.hp>0 && !h.exiled).ToArray();
        int near = 0, n = 0; float min = float.MaxValue;
        for(int i=0;i<alive.Length;i++) {
            var h=alive[i]; Need(InBounds(h),$"{name} #{h.id} outside {h.room}: {h.x}/{h.z}");
            for(int j=0;j<i;j++) {
                var other=alive[j]; if(!SameFloor(h,other)) continue;
                float distance=Gap(h,other);
                Need(MathF.Abs(distance - V.Distance(w.Position(h),w.Position(other)))<.002f, "physical transform mismatch");
                min=MathF.Min(min,distance); if(distance<Clearance) near++; n++;
            }
        }
        scans++; pairs+=n; overlaps+=near; if(near!=0) crowded++;
        minimum=MathF.Min(minimum,min);
        Console.WriteLine($"SCAN {name} frame={w.frame} live={alive.Length} pairs={n} crowded={near} gap={(n>0?min:-1):F4}");
        if(near>0) Console.WriteLine("  "+string.Join(" ",alive.Select(p=>$"{p.id}:{p.room}@{World.On(p)}={p.x:R},{p.z:R}")));
    }
    static void Muster(int n) {
        var host=new GameSession(); host.Begin(new Passage { name="Keel",design=2,crew=n });
        var w=host.State; var s=host.Vessel;
        var guests=new Dictionary<int,GameSession>();
        host.Send=(peer,data)=>guests[peer].Receive(0,data);
        GameSession Join(int i,string ticket=null) {
            var g=guests[i]=new GameSession(); g.Send=(_,data)=>host.Receive(i,data);
            g.Request(new Passage { name="Crew"+i, join=s.id, resume=ticket });return g;
        }
        for(int i=1;i<n;i++) {
            var g=Join(i); Need(g.Self!=null && g.Self.rank==(i<3?1:0) && g.Self.room==Cabin && g.Self.hp==g.Self.MaxHealth(),"sign-on");
            Need(g.State.frame==0 && g.State.people.Select(Feet).SequenceEqual(w.people.Select(Feet)),"join snapshot");
            Scan($"crew{n}/welcome-{i}",g.State);
        }
        var hands=w.people.Skip(1).ToArray();
        Need(hands.All(h=>!h.bot && w.Nearby(h,s).type==Touch.Up) && Feet(hands[0]).Equals(default(V)),"first berth or hatch lost");
        Do(w,host.Self,"course",w.nodes[0].id); Do(w,hands[0],"mutiny");
        for(int i=0;i<3;i++)host.Tick();
        Post(w,hands[1],Underbelly);Post(w,hands[1],Cabin);
        foreach(var h in hands)Move(w,h,1,1);
        var origins=hands.Select(Feet).ToArray();
        for(int i=0;i<3;i++)host.Tick();
        float advance=.6f/MathF.Sqrt(2);
        foreach(var (h,i) in hands.Select((p,i)=>(p,i)))
            Need(V.Distance(Feet(h),origins[i]+new V(advance,0,advance))<.0001f,"co-steer step or snap");
        Console.WriteLine($"PILOT crew{n} nav={s.nav} throttle={s.throttle:F3} minimumX={hands.Min(h=>h.x):F4}");
        Need(s.nav==w.nodes[0].id && s.throttle>0 && hands.All(h=>h.x>0),"diagonal crew input did not emerge starboard");
        Scan($"crew{n}/diagonal",w);
        foreach(var h in hands)Move(w,h);host.Tick();
        var old=guests[1];var hand=hands[0]; int id=hand.id;var rank=hand.rank;
        host.Disconnect(1);host.Tick();
        Need(hand.bot && hand.relief && hand.rebel && hand.HoldsBerth(),"lost returning berth");
        if(n==12) Need(Join(100).Self==null && w.Count(s.id)==12,"stolen or overbooked berth");
        var back=Join(101,old.Resume);
        Need(back.Id==id && w.Player(id)==hand && hand.rebel && !hand.bot && !hand.relief && hand.rank==rank &&
             hand.axes.Equals(default(V)) && hand.until==0 && hand.decision==0 && hand.walk==0,"rejoin mutated identity or retained input");
        Scan($"crew{n}/resumed",back.State);
        Need(!Codec.Print(hand).Contains("footing",StringComparison.OrdinalIgnoreCase),"private marker leaked");
    }
    static void Relief() {
        var host=new GameSession();host.Begin(new Passage{name="Main",design=24,crew=4});
        var w=host.State;var crew=new Dictionary<int,GameSession>();
        host.Send=(id,data)=>crew[id].Receive(0,data);
        GameSession Join(int id,string ticket=null) {
            var g=crew[id]=new GameSession();g.Send=(_,bytes)=>host.Receive(id,bytes);
            g.Request(new Passage{name="Peer",join=-1,resume=ticket});return g;
        }
        var keeper=Join(1);var a=Join(2);var b=Join(3);var fixedPoint=Feet(w.Player(keeper.Id));
        var last=w.Player(b.Id);var first=w.Player(a.Id);
        host.Disconnect(2);host.Disconnect(3);host.Tick();
        Need(first.relief && last.relief && first.bot && last.bot,"missing relief");
        Scan("two-reliefs",w);
        Need(Feet(w.Player(keeper.Id)).Equals(fixedPoint),"relief pushed the incumbent");
        var back=Join(4,b.Resume);var next=Join(5,a.Resume);
        Need(back.Id==b.Id && next.Id==a.Id && w.Player(next.Id)==first && w.Player(back.Id)==last,"ticket switched berths");
        Scan("two-resumes",next.State);
    }
    static void Shore() {
        var w=new World();var c=Crew(w);Do(w,c[0],"dock");
        foreach(var p in c) { Post(w,p,Market);Move(w,p,z:1); }
        Tick(w,12);
        Need(c.All(p=>World.Vendor(p)==1),"crew failed the direct armourer walk");
        for(int leg=0;leg<3;leg++){foreach(var p in c)Move(w,p,x:1);Tick(w,12);}
        foreach(var p in c) { Do(w,p,"quest",1);Move(w,p,x:-1); }
        Tick(w,3);Do(w,c[0],"dock");Tick(w,6);
        Scan("forced-cast-off",w);
        var feet=c.Select(Feet).ToArray();Tick(w,12);
        Need(feet.SequenceEqual(c.Select(Feet)) && c[0].room==Helm && c.All(p=>p.contract==1 && p.axes.Equals(default(V))) &&
             c.Skip(1).All(p=>p.room==Cabin && w.Nearby(p,w.Find(p.ship)).type==Touch.Up),"drift, equipment or exit on forced recall");
    }
    static void Survival(int n) {
        var w=new World();var crew=Crew(w,size:n,berths:n);
        Everybody(w,crew,Deck);Scan($"crew{n}/outside",w);Tick(w,899);
        Need(crew.All(h=>h.tank==0 && h.hp==h.MaxHealth()),"last suit tick");
        Tick(w,300);Need(crew.All(h=>h.hp==0 && h.respawn>0 && !Act(w,h,"move",z:1)),"medbay ordered or missed");
        Tick(w,335);Need(crew.All(h=>h.hp==h.MaxHealth() && h.tank==h.TankSize() && h.room==(h.rank==2?Helm:Cabin)),"wrong recovery");
        Scan($"crew{n}/revived",w);
    }
    static void Coup(int n) {
        var w=new World();var c=Crew(w,size:n,berths:n);var old=c[0];var next=c[^1];
        Everybody(w,c,Cabin);Scan($"crew{n}/below",w);
        Do(w,next,"mutiny");Need(w.Opposed(old,next),"not hostile");
        Do(w,old,"strike",next.id);float fraction=next.hp/next.MaxHealth();
        for(int i=0;i<6;i++) {
            if(i>0)Tick(w,25);
            var pos=w.Position(old);Do(w,next,"strike",old.id);
            Need(MathF.Abs(old.hp-MathF.Max(0,240-43*(i+1)))<.001f && V.Distance(w.events.Last(e=>e.victim==old.id).at,pos)<.001f,"melee or impact changed");
            Need(!Act(w,next,"strike",old.id),"no cooldown");
        }
        Need(w.Captain(old.ship)==next && next.room==Helm && next.kills==1 && old.hp==0 && old.rank==0 && c.All(h=>!h.rebel) &&
             MathF.Abs(next.hp-fraction*240)<.001f && !Act(w,old,"brake"),"bad succession");
        Do(w,next,"brake"); Tick(w,332);
        Need(old.hp==120 && old.room==Cabin && !Act(w,old,"room",(int)Helm),"bad demotion");
        Scan($"crew{n}/recovered-coup",w);
    }
    static void Prize(int n) {
        var w=new World();var a=Crew(w,size:n,berths:n);var b=Crew(w,101,10,n,n);
        var home=w.Find(a[0].ship);var target=w.Find(b[0].ship);
        Need(!Act(w,a[0],"board",target.id),"premature boarding");
        Do(w,a[0],"special",target.id,(int)Area.Drive);Tick(w,15);
        Everybody(w,b,Deck);var defenders=b.Select(Feet).ToArray();
        foreach(var p in a) {
            Do(w,p,"board",target.id);Need(p.aboard==target.id && p.room==Boarding && p.x==0 && p.z==4,"boarding order anchor");
        }
        Tick(w);Scan($"crew{n}/landing",w);
        int inRange=a.Sum(h=>b.Count(q=>Gap(h,q)<=4.8f));
        Console.WriteLine($"BLADES {n}v{n} {inRange}/{n*n}");
        Need(b.Select(Feet).SequenceEqual(defenders) && a.All(h=>b.Any(q=>Gap(h,q)<=4.8f)) && b.All(h=>a.Any(q=>Gap(h,q)<=4.8f)),"guard pushed or unable to fight");
        Need(n>4 || inRange==n*n,"small party lost an opening melee pairing");
        Need(a.All(h=>Gap(h,b[0])<=4.8f),"a landing put the central defending captain outside blade reach");
        Do(w,a[0],"strike",b[0].id);Need(MathF.Abs(b[0].hp-173.35f)<.001f,"captain damage");
        foreach(var p in a)Post(w,p,Cabin);Tick(w);
        Need(!Act(w,b[0],"strike",a[0].id,k:1),"cross-deck hit");
        Do(w,b[0],"yield");foreach(var p in a.Reverse())Do(w,p,"return");Tick(w);
        Need(target.mode==Mode.Drifting && target.termsUntil==0 && a.All(h=>h.aboard==0 && h.room==(h.rank==2?Helm:Cabin)),"withdrawal did not clear terms");
        Scan($"crew{n}/withdraw",w);
        foreach(var p in a.Reverse())Do(w,p,"board",target.id);Tick(w);Do(w,b[0],"yield");
        if(n==12) {
            Need(!Act(w,a[0],"accept",target.id) && home.claims==0 && w.RequiredBerths(home,target)==24,"over-cap acceptance");
            Do(w,a[0],"execute",target.id);Need(b.All(p=>p.hp==0 && p.exiled),"crew stolen");
            Tick(w,245);Need(b.All(p=>p.ship==b[0].ship && p.ship!=target.id && !p.exiled && p.hp==p.MaxHealth()),"rescue");
        } else {
            Do(w,a[0],"accept",target.id);Tick(w);
            Need(b.All(p=>p.ship==home.id && p.rank==0 && p.hp==120 && p.aboard==0),"prize transfer");
        }
        Need(target.mode==Mode.Prize && home.claims==1,"capture");Scan($"crew{n}/settled",w);
        Do(w,a[0],"appoint",target.id,a[1].id);Tick(w);
        Need(w.Captain(target.id)==a[1] && target.leader==home.id && !Act(w,a[1],"brake"),"appointment or command");
        Do(w,a[0],"command",target.id,0);Do(w,a[1],"brake");Scan($"crew{n}/appointed-and-refilled",w);
    }
    static void RoutedWatch() {
        var w=new World();var a=Crew(w,size:3,berths:3);var target=w.Launch(101,"Mast",10,3);
        var guard=w.Player(101);Do(w,guard,"assist");Post(w,guard,Deck);
        Do(w,a[0],"special",target.id,(int)Area.Drive);Tick(w,15);
        var breach=w.holes.Single();var end=breach.outlet;end.y=0;
        WalkTo(w,guard,end*.5f,new[]{guard});var point=Feet(guard);
        Do(w,guard,"assist");
        for(int i=0;i<80 && breach.worker==0;i++) {
            Tick(w);Need(Feet(guard).Equals(point),"a crossing watch route pushed a stationary human");
        }
        Need(breach.worker!=0 && w.Player(breach.worker).bot && breach.install==w.frame+90,"watch did not claim drive");
        Scan("watch-crossing",w);
    }
    static void WoundedEnlist() {
        var w=new World();var s=w.Launch(1,"Keel",2,3);var hire=w.people[1];
        Post(w,hire,Deck);Tick(w,1090);
        Need(hire.hp==0 && hire.respawn>0 && hire.room==Cabin,"not a downed hire");
        var living=w.Enlist(2,"Val",s.id);var down=w.Enlist(3,"Pip",s.id);
        Need(living.hp>0 && down.hp==0 && down.respawn==hire.respawn && down.delay==hire.delay && Feet(down).Equals(Feet(hire)) &&
             !Act(w,down,"room",(int)Deck),"downed berth moved or recovered on enlist");
        Tick(w,335);Need(down.hp==down.MaxHealth() && down.room==Cabin && Feet(living).Equals(default(V)),"medbay moved incumbent");
        Scan("medbay-enlist",w);
    }
    static void HiredWatch() {
        var w=new World();var a=Crew(w,size:3,berths:3);var home=w.Find(a[0].ship);
        var target=w.Launch(101,"Minnow",10,9);var rival=w.Player(101);
        var hires=w.people.Where(p=>p.bot).ToArray();
        Need(hires.Length==8 && hires[0].room==Gun && hires[0].slot==0 && hires.Skip(1).All(h=>MathF.Abs(h.x)==2),"initial hires moved");
        Do(w,rival,"assist");Do(w,a[0],"special",target.id,(int)Area.Drive);Tick(w,15);
        foreach(var h in a)Do(w,h,"board",target.id);
        Do(w,rival,"yield");Do(w,a[0],"accept",target.id);Tick(w);
        Need(w.Count(home.id)==12 && hires.All(h=>h.ship==home.id && h.rank==0 && h.hp==120 && h.bot && !h.relief && h.room==Cabin),"hired watch was evicted or promoted");
        Scan("hired-watch/transfer",w);
        Tick(w,18);Scan("hired-watch/idle",w);
        var join=w.Enlist(202,"Crow",home.id);
        Need(join!=null && !join.bot && w.Count(home.id)==12 && w.people.Count(p=>p.bot)==7,"replacement failed");
        Scan("hired-watch/enlist",w);
    }
    static void Triple() {
        var w=new World();var b=Crew(w,1,10,8,8);var c=Crew(w,201,5,12,12);var a=Crew(w,101,2,12,12);
        var target=b[0].ship;Do(w,a[0],"special",target,(int)Area.Drive);Tick(w,15);
        Everybody(w,b,Deck);
        foreach(var room in new[]{Deck,Cabin}) {
            foreach(var h in a.Concat(c)) {if(room==Deck)Do(w,h,"board",target);else Post(w,h,Cabin);}
            if(room==Cabin)foreach(var h in b)Post(w,h,Cabin);
            Tick(w);Scan($"three-crews/{room}",w);
            var poses=w.people.Select(Feet).ToArray();Tick(w,6);
            Need(poses.SequenceEqual(w.people.Select(Feet)),"three-crew jitter");
        }
        foreach(var p in c.Concat(a)) Do(w,p,"return");Tick(w);Scan("three-crews/home",w);
    }
    static void SignOnBeforeTick() {
        var w=new World();var s=w.Launch(1,"Spar",2,3);w.Populate(false);var cap=w.Player(1);
        Post(w,cap,Cabin);var before=Feet(cap);
        var hand=w.Enlist(2,"Keel",s.id);Need(hand!=null && Feet(cap).Equals(before),"enlist pushed captain");
        Scan("pending-room/join",w);
    }
    public static int Exercise() {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        foreach(int n in new[]{3,4,12}) {
            Run("muster "+n,()=>Muster(n));Run("survival "+n,()=>Survival(n));
            Run("mutiny "+n,()=>Coup(n));Run("prize "+n,()=>Prize(n));
        }
        Run("watch route",RoutedWatch); Run("downed recruit",WoundedEnlist);
        Run("triple",Triple); Run("hired",HiredWatch); Run("pending-room",SignOnBeforeTick); Run("relief",Relief); Run("shore",Shore);
        Console.WriteLine($"CHECKS {scans} samples, {pairs} pairs, {crowded} crowded samples, {overlaps} under90cm, minimum={minimum:F4}m, rule failures={checksFailed}");
        return checksFailed>0?2:crowded>0?1:0;
    }
}
