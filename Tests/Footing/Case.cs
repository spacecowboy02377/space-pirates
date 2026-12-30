using System;
using System.Globalization;
using System.Linq;
using Solar;
using static System.MathF;
using static Solar.Room;

// All people, damage, commands and clocks in this replay come from real game actions.
static partial class Footing {
    const float Clearance = .90f;
    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static V Feet(Hand p) => new V(p.x,0,p.z);
    static float Gap(Hand a, Hand b) => V.Distance(Feet(a), Feet(b));
    static void Tick(World w, int n=1) { for (int i=0; i<n; i++) w.Step(); }
    static bool Act(World w, Hand h, string op, int n=0, int m=0, int k=0, float x=0, float z=0) =>
        w.Act(h.id, new Order { op=op, n=n, m=m, k=k, x=x, z=z });
    static void Do(World w, Hand h, string op, int n=0, int m=0, int k=0, float x=0, float z=0) =>
        Need(Act(w,h,op,n,m,k,x,z), $"#{h.id} {op} {n}/{m}/{k} refused at {w.frame}, {h.room}");
    static void Move(World w, Hand h, float x=0, float z=0) => Do(w,h,"move",x:x,z:z);
    static void Post(World w, Hand h, Room room, int k=0) => Do(w,h,"room",(int)room,k);
    static void Use(World w, Hand h, Touch want) {
        var prompt = w.Nearby(h,w.Find(h.ship));
        Need(prompt.type==want,$"#{h.id} expected {want} got {prompt.type} at {h.x:F2},{h.z:F2}");
        Do(w,h,"use",(int)want,prompt.slot);
    }
    static Hand[] Crew(World w, int id=1, int design=2, int size=12, int berths=4) {
        var ship=w.Launch(id,id==1?"Gale":"Mast",design,berths);
        if (id==1) w.Populate(false);
        string[] names={"Gale","Rook","Vale","Pip"};
        var crew = new Hand[size]; crew[0]=w.Player(id);
        for(int j=1;j<size;j++) {
            crew[j]=w.Enlist(id+j,id==1&&j<4?names[j]:"Hand"+(id+j),ship.id);
            Need(crew[j]!=null && !crew[j].bot && crew[j].ship==ship.id,"enlist");
        }
        Need(w.Count(ship.id)==size,"crew size");
        return crew;
    }
    static void Everybody(World w, Hand[] crew, Room room){
        foreach(var h in crew) Post(w,h,room);
        Tick(w);
    }
    static (World w, Hand[] a, Hand[] b) Disable() {
        var w=new World(); var a=Crew(w); var b=Crew(w,101,10);
        Need(!Act(w,a[0],"board",b[0].ship),"boarded intact hull");
        Do(w,a[0],"special",b[0].ship,(int)Area.Drive); Tick(w,15);
        var t=w.Find(b[0].ship);
        Need(w.CanBoard(w.Find(a[0].ship),t) && t.mode==Mode.Drifting && w.Loss(t,Area.Drive)==42,"lance did not disable");
        return (w,a,b);
    }
    static bool SameFloor(Hand a, Hand b) => World.Layer(a)==World.Layer(b) && (a.room==Market||World.On(a)==World.On(b));
    static bool InBounds(Hand h) {
        float x=Abs(h.x),z=h.z;
        if(h.room==Helm || h.room==Gun || h.room==Lookout) return V.Distance(Feet(h),new V(World.Seat(h.room,h.slot).x,0,World.Seat(h.room,h.slot).z))<.0001f;
        if(h.room==Deck || h.room==Boarding) return z>=-9.2f && z<=15.4f && x<=3.3501f-Max(0,z-7)*.161f;
        return h.room==Market ? x<=10 && z>=-9 && z<=5 : x<=4 && Abs(z)<=16;
    }
    static int samples, bad, coLocated, close, checksFailed, movingTicks, movingExact, movingClose;
    static readonly System.Collections.Generic.Dictionary<string,(int ticks,int exact,int near)> travel = new();
    static float nearest=float.MaxValue, overloadGap;
    static void Trace(string label,Hand[] group) => Console.WriteLine("TRACE "+label+" | "+
        string.Join(" ",group.Where(h=>h.hp>0).Select(h=>$"{h.id}:{h.rank}:{h.aboard}:{h.x:R},{h.z:R}")));
    static void Probe(string label, World w, Hand[] group, bool moving=false, bool trace=false, Hand mover=null) {
        int n=0, exact=0, near=0; float min=1000;
        for(int i=0;i<group.Length;i++) {
            var a=group[i]; if(a.hp<=0 || a.exiled) continue;
            Need(!a.bot && InBounds(a),$"bad #{a.id} at {a.x:F3}/{a.z:F3} in {a.room}"); n++;
            for(int j=0;j<i;j++) {
                var b=group[j]; if(b.hp<=0 || b.exiled || !SameFloor(a,b)) continue;
                if(mover!=null && a!=mover && b!=mover) continue;
                float r=Gap(a,b); min=Min(min,r);
                if(r<.001f) exact++;
                if(r<Clearance) near++;
            }
        }
        if(moving) {
            travel.TryGetValue(label, out var step);
            travel[label]=(step.ticks+1,step.exact+exact,step.near+near);
            movingTicks++; movingExact+=exact; movingClose+=near; return;
        }
        samples++;coLocated+=exact;close+=near;nearest=Min(nearest,min);if(near>0)bad++;
        Console.WriteLine($"{label,-28} frame={w.frame,4} n={n,2} coincident={exact,3} under90cm={near,3} gap={min:F4}m");
        if(trace) Trace(label,group);
    }
    static void Run(string name, Action body) {
        try { body(); } catch(Exception e) { checksFailed++; Console.WriteLine($"ERROR {name}: {e.Message}\n{e.StackTrace}"); }
    }
    static int Main() {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Run("Insurrection", Insurrection);
        foreach(int design in new[]{2,5,10,24}) Run("hatches "+design,()=>Hatches(design));
        for(int n=2;n<=12;n++) Run("boarding "+n,()=>Party(n));
        Run("guard",GuardedLanding);
        Run("overload",SaturateHatch);
        Run("market",MarketDay);
        Run("movement",Lanes);
        Run("arrival",Arrival);
        Run("stations",Stations);
        Run("repairs",Repairs);
        Run("session",Session);
        foreach(var (label,step) in travel) Console.WriteLine($"TRAVEL {label}: {step.ticks} ticks; coincident={step.exact}, under90cm={step.near}");
        Console.WriteLine($"MOVEMENT {movingTicks} ticks sampled; coincident={movingExact}, under90cm={movingClose} pair-ticks (non-blocking travel, not stationary checks)");
        Console.WriteLine($"CHECKPOINTS {samples} stationary; {bad} crowded; coincident={coLocated} under90cm={close} pair-samples; minimum={nearest:F4}m; rule failures={checksFailed}");
        return checksFailed>0?2:bad>0||travel["shared walk"].near>0||overloadGap<.50f?1:0;
    }
}
