using System;
using Solar;

// The payout frame itself, not the next pilot tick or the next snapshot.
static class ClaimFix {
    static void Check(bool ok,string why) {
        if(!ok)throw new InvalidOperationException(why);
    }
    static void Tick(World w,int count) { for(int i=0;i<count;i++)w.Step(); }
    static void Do(World w,int id,string op,int n,int m=0) {
        Check(w.Act(id,new Order{op=op,n=n,m=m}),$"f{w.frame} {id}: {op}({n},{m}) rejected");
    }
    static bool Stopping(Ship s)=>s.nav==0 && s.order==0 && s.throttle==0;
    static string Pilot(Ship s)=>$"nav={s.nav} order={s.order} throttle={s.throttle:F2}";

    static void Payout() {
        var w=new World(); var winner=w.Launch(1,"Winner",2); var late=w.Launch(2,"Late",5);
        var escort=w.Launch(3,"Escort",10); var other=w.Launch(4,"Other",24);
        w.SeedBelt(); var n=w.nodes[0]; var next=w.nodes[1];
        // Inside the tether, but outside the pilot berth. Even the winning crew can
        // have a course to the rock still active when their cutter finishes.
        winner.p=n.p-winner.f*50; escort.leader=winner.id;
        Do(w,1,"mine",n.id); Tick(w,n.duration*30-16);
        Do(w,2,"course",n.id); Do(w,1,"command",escort.id,n.id); Do(w,4,"course",next.id);
        Tick(w,15);
        Check(late.nav==n.id && late.throttle>0 && escort.order==n.id && escort.nav==n.id && escort.throttle>0,
              "live claim must remain approachable");
        Do(w,1,"course",n.id); w.Step();
        Check(n.cool>0 && n.owner==0 && n.progress==0 && w.Player(1).mine==0 && winner.cargo==n.worth
              && late.cargo+escort.cargo==0,"incorrect settlement");
        Console.WriteLine($"f{w.frame} winner {Pilot(winner)}, runner-up {Pilot(late)}, escort {Pilot(escort)}, other {Pilot(other)}");
        Check(Stopping(winner) && Stopping(late) && Stopping(escort),"payout published a spent course or powered throttle");
        Check(escort.leader==winner.id && other.nav==next.id && other.throttle>0,"unrelated orders or allegiance lost");
        Check(late.v.Length()>1,"braking must not teleport velocity to zero");
        Do(w,2,"course",0); // cancellation in flight from an older view
        Tick(w,90);
        Check(Stopping(late) && Stopping(escort) && late.v.Length()<.2f && escort.v.Length()<.2f,"stale cancel or escort order defeated braking");
        Do(w,2,"course",next.id); w.Step();
        Check(late.nav==next.id,"pilot could not replot");
        Do(w,2,"course",0);
        Check(late.nav==0 && late.throttle>0,"ordinary manual handoff must preserve thrust");
    }
    // A released claim is not a spent deposit. No replot or cooldown is required.
    static void Release() {
        var w=new World(); var first=w.Launch(1,"First",2); var late=w.Launch(2,"Late",5);
        w.SeedBelt(); var n=w.nodes[0];
        Do(w,1,"course",n.id); Tick(w,180); Do(w,1,"mine",n.id);
        Tick(w,n.duration*30-16); Do(w,2,"course",n.id); Tick(w,15);
        Check(n.owner==first.id && n.progress>0 && late.nav==n.id && late.throttle>0,"missing contested approach");
        Do(w,1,"mine",-1); w.Step(); // stop after selecting Anchorage, one tick before payout
        Check(n.owner==0 && n.progress==0 && n.cool==0 && late.nav==n.id && late.throttle>0,"cancelled cut retired a live destination");
        Tick(w,180); Do(w,2,"mine",n.id); w.Step();
        Check(n.owner==late.id && n.progress==World.Dt && first.cargo+late.cargo==0,"takeover inherited credit");
        Tick(w,n.duration*30-1);
        Check(n.cool>0 && first.cargo==0 && late.cargo==n.worth,"runner-up could not finish a new cut");
    }
    static int Main() {
        try {
            Payout(); Console.WriteLine("PASS atomic depletion, scoped braking and handoff");
            Release(); Console.WriteLine("PASS last-tick stop preserves approach and a fresh takeover");
            return 0;
        } catch(Exception e) { Console.Error.WriteLine("FAIL "+e.Message); return 1; }
    }
}
