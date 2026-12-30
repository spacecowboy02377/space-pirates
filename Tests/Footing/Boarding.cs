using System;
using System.Linq;
using Solar;
using static Solar.Room;

static partial class Footing {
    static void Insurrection() {
        var w=new World(); var crew=Crew(w,size:4); var s=w.Find(crew[0].ship);
        var gale=crew[0]; var rook=crew[1]; var vale=crew[2]; var pip=crew[3];
        Probe("grating/enlist",w,crew.Skip(1).ToArray(),trace:true);
        Do(w,rook,"mutiny"); Need(!Act(w,rook,"strike",gale.id,k:1),"shot through deck");
        Do(w,vale,"mutiny"); Post(w,rook,Deck); Tick(w);
        Probe("grating/Pip-Vale",w,new[]{pip,vale},trace:true);
        Do(w,pip,"strike",vale.id); Do(w,gale,"strike",rook.id,k:1);
        for(int i=0;i<8;i++){if(i>0)Tick(w,21); Do(w,rook,"strike",gale.id,k:1);}
        Need(gale.hp==0 && rook.rank==2 && !Act(w,gale,"mutiny"),"failed takeover or medbay acted");
        Tick(w,332);
        Need(gale.hp==120 && gale.rank==0 && !Act(w,gale,"room",(int)Helm),"Gale recovery");
        Probe("grating/defence",w,crew.Where(h=>h.room==Cabin).ToArray(),trace:true);
        Do(w,vale,"mutiny"); Do(w,vale,"strike",gale.id,k:1);
        Need(!Act(w,gale,"strike",vale.id,k:1),"demoted pistol");
        Do(w,gale,"strike",vale.id); Do(w,pip,"strike",vale.id); Tick(w,25); Do(w,gale,"strike",vale.id);
        Need(vale.hp==0 && !Act(w,vale,"move",z:1),"suppression");
        Tick(w,332); Need(vale.hp==160 && w.Captain(s.id)==rook,"officer recovery");
        Probe("grating/recovered",w,crew.Where(h=>h.room==Cabin).ToArray());
    }
    static void Hatches(int d) {
        var w=new World(); var crew=Crew(w,design:d,berths:d==5?12:3);
        Probe($"{d:00} sign-on",w,crew.Skip(1).ToArray());
        Need(w.Enlist(50,"Extra",crew[0].ship)==null,"thirteenth");
        Post(w,crew[0],Cabin); Tick(w);
        Probe($"{d:00} below",w,crew,trace:d==2);
        for(int pass=1;pass<=3;pass++) {
            foreach(var p in crew) Use(w,p,Touch.Up); Tick(w,3);
            Probe($"{d:00} E up {pass}",w,crew);
            var points=crew.Select(Feet).ToArray(); Tick(w,12);
            Need(points.SequenceEqual(crew.Select(Feet)),"idle jitter");
            foreach(var p in crew.Reverse()) Use(w,p,Touch.Down); Tick(w,3);
            Probe($"{d:00} E down {pass}",w,crew);
        }
        Everybody(w,crew,Underbelly); Probe($"{d:00} keel",w,crew);
        Everybody(w,crew,Cabin); Probe($"{d:00} refill",w,crew);
        // A simultaneous watch loss uses the real suit & respawn clocks, not HP changes.
        Everybody(w,crew,Deck); Tick(w,1200);
        Need(crew.All(h=>h.hp==0),"not all below for treatment");
        Tick(w,335); Need(crew.All(h=>h.hp==h.MaxHealth()),"medbay recovery failed");
        Probe($"{d:00} medbay",w,crew.Skip(1).ToArray());
    }
    static void Party(int n) {
        var (w,a,b)=Disable(); var team=a.Take(n).ToArray(); var both=b.Concat(team).ToArray();
        Everybody(w,b,Deck);
        foreach(var p in team) Do(w,p,"board",b[0].ship);
        Need(team.All(p=>p.aboard==b[0].ship && p.room==Boarding),"wrong target");
        Tick(w); Probe($"{n:00} board + 12",w,both,trace:n==12);
        int reachable=team.Sum(h=>b.Count(q=>Gap(h,q)<=4.8f));
        Need(team.All(h=>b.Any(q=>Gap(h,q)<=4.8f)),"boarder stranded outside blade reach");
        if(n==12) Need(b.All(q=>team.Any(h=>Gap(h,q)<=4.8f)),"defender stranded outside blade reach");
        Console.WriteLine($"BLADES {n:00}: {reachable}/{n*b.Length} pairings inside 4.8m; every boarder has a target");
        Need(!Act(w,a[0],"room",(int)Gun),"enemy post");
        Do(w,b[0],"strike",a[0].id,k:1);
        Need(Math.Abs(a[0].hp-190.4f)<.002f,"captain shot");
        Everybody(w,b,Cabin);
        Need(!Act(w,a[0],"strike",b[0].id,k:1),"bulkhead");
        foreach(var h in team) Post(w,h,Cabin); Tick(w);
        Need(team.All(p=>p.aboard==b[0].ship && p.room==Cabin),"lost boarding ownership");
        Probe($"{n:00} lower + 12",w,both);
        Do(w,a[0],"strike",b[0].id,k:1);
        Need(Math.Abs(b[0].hp-190.4f)<.002f,"rival shot");
        // Boarders land at z=4 even on a deck switch. Walk to E, not through a remote post.
        if(n==12) {
            var h=team[0]; WalkTo(w,h,default,both); Use(w,h,Touch.Up); Tick(w);
            Need(h.room==Boarding && h.aboard==b[0].ship,"boarder E up");
            WalkTo(w,h,default,both); Use(w,h,Touch.Down); Tick(w);
            Need(h.room==Cabin && h.aboard==b[0].ship,"boarder E down");
            Probe("12 return through hatch",w,both);
        }
        foreach(var h in team) Do(w,h,"return"); Tick(w);
        Need(team.All(p=>p.aboard==0) && team[0].room==Helm,"failed return");
        Probe($"{n:00} withdraw",w,a.Skip(1).ToArray());
        Everybody(w,b,Deck);
        foreach(var p in team.Reverse()) Do(w,p,"board",b[0].ship);
        Tick(w,3); Probe($"{n:00} reboard + 12",w,both);
        var fresh=team[^1];var nearest=b.OrderBy(q=>Gap(fresh,q)).First();
        var prior=nearest.hp; var where=w.Position(nearest);
        Do(w,fresh,"strike",nearest.id);
        Need(nearest.hp==prior-43 && w.events[^1].victim==nearest.id && V.Distance(where,w.events[^1].at)<.001f,"wrong cutlass impact");
        Need(!Act(w,fresh,"strike",nearest.id),"no blade cooldown");
    }
    static void GuardedLanding() {
        var (w,a,b)=Disable(); var everyone=b.Concat(a).ToArray();
        Everybody(w,b,Deck);
        WalkTo(w,b[0],new V(0,0,4),b);
        var guard=Feet(b[0]);
        // A player at the grapple point is not an empty slot, even though they are a defender.
        foreach(var h in a) { Do(w,h,"board",b[0].ship); Tick(w); }
        Need(Feet(b[0]).Equals(guard),"staggered arrivals displaced defender");
        Probe("guarded landing, staggered",w,everyone,trace:true);
        Need(a.All(h=>Gap(h,b[0])<=4.8f),"blade cannot reach defender guarding entry");
        foreach(var h in a)Do(w,h,"return");Tick(w);
        var defenders=b.Select(Feet).ToArray();
        // Moving in teams into the same blade lane is legal, not a solid-body blockade.
        foreach(var h in a)Do(w,h,"board",b[0].ship);
        foreach(var h in a)Move(w,h,0,-1);
        var origins=a.Select(Feet).ToArray();
        for(int i=0;i<8;i++){
            Tick(w); Probe("shared walk",w,a,moving:true);
            for(int j=0;j<a.Length;j++) Need(V.Distance(Feet(a[j]),origins[j]+new V(0,0,-.2f*(i+1)))<.0001f,"shared lane changed");
        }
        var onRelease=a.Select(Feet).ToArray();
        foreach(var h in a)Move(w,h); Tick(w);
        float largest=a.Select((h,i)=>V.Distance(Feet(h),onRelease[i])).Max();
        Console.WriteLine($"RELEASE guarded walk: largest offset {largest:F4}m");
        Probe("stopped party after 8t",w,everyone,trace:true);
        Need(b.Select(Feet).SequenceEqual(defenders),"arriving party pushed a planted defender");
        Need(largest<=2,"party snapped across the entire hatch");
        Need(a.All(h=>h.aboard==b[0].ship && h.room==Boarding),"wrong hull after movement");
    }
    // Deliberate oversubscription: sacrificing the E prompt to manufacture room is not a pass.
    static void SaturateHatch() {
        var (w,a,b)=Disable();var all=b.Concat(a).ToArray(); Everybody(w,b,Deck);
        var planted=b.Select(Feet).ToArray();
        foreach(var h in a)Do(w,h,"board",b[0].ship);Tick(w);
        foreach(var h in a) WalkTo(w,h,default,all,"overload");
        var stopped=all.Select(Feet).ToArray();Tick(w,10);
        Need(all.Select(Feet).SequenceEqual(stopped),"overload slots oscillate");
        Need(b.Select(Feet).SequenceEqual(planted),"full hatch pushed a defender");
        Need(all.All(h=>h.hp>0 && InBounds(h) && w.Nearby(h,w.Find(h.ship)).type==Touch.Down),"lost E under overload");
        var pairs=all.SelectMany((h,i)=>all.Take(i).Select(q=>Gap(h,q))).ToArray();
        overloadGap=pairs.Min();
        Console.WriteLine($"LIMIT forced hatch 24: coincident={pairs.Count(x=>x<.001f)} under90cm={pairs.Count(x=>x<Clearance)} gap={overloadGap:F4}m; E down available to all");
        Trace("forced hatch 24",all);
        foreach(var h in all)Use(w,h,Touch.Down);Tick(w);
        Probe("after forced E down",w,all);
    }
}
