using System;
using System.Linq;
using Solar;
using static Solar.V;
using static System.Math;

static partial class Trial {
    static void Toggle(Run r) {
        bool before=r.ship.hold;
        r.ui.Press("tab:4");
        var button=r.ui.View().items.Single(i=>i.key=="assist" && i.text=="Repair watch");
        r.ui.Press(button.key); r.ui.Press("tab:4");
        Need(before!=r.ship.hold,"assist denied");
        r.Note(r.ship.hold?"H > Repair watch: standby":"H > Repair watch: auto");
    }
    static (double d,double a) Steering(Run r) {
        var s=r.ship;
        Need(s.v.Length()<.1,"not stationary");
        double Turn(int x) {
            var bow=s.f;var starboard=s.Right();
            r.Hold(Hz,x:x);
            double turn=Degrees*Atan2(Dot(s.f,starboard),Dot(s.f,bow));
            Need(turn*x>30 && turn*x<60, "wrong turn");
            return turn;
        }
        var pair=(Turn(1),Turn(-1));
        Need(Abs(pair.Item1+pair.Item2)<.05,"unbalanced steering");
        return pair;
    }
    static void Setback(int hull,int direction,string watch) {
        bool hit=watch!="brake";
        var r=new Run(hull,watch,direction);
        var w=r.world;var s=r.ship;
        var attacker=w.Launch(2,"Rival",2);
        Need(attacker!=null && World.Helm(w.Player(2),attacker),"second helm");
        if(watch=="standby"||watch=="resume")Toggle(r);
        r.TurnOut();
        if(hit) {
            // A second captain's K > Fore curtain > Space, without trim.
            r.Note("rival: K > Fore curtain > Space");
            Need(w.Act(2,new Order{op="special",n=s.id,m=(int)Area.ForeSail}),"lance refused");
        }
        r.Wait(Hz);
        if(hit)Need(r.struck!=0 && w.holes.Any(b=>b.ship==s.id && b.zone==Area.ForeSail),$"{r.key} missed {string.Join('/',w.holes.Select(b=>b.zone))}");
        var first=Steering(r);
        r.Power();r.Wait(8*Hz-42);
        if(watch=="resume")Toggle(r);
        r.Wait(27*Hz);
        bool damaged=watch=="standby";
        Need((r.fixedAt!=0)==(hit&&!damaged),$"{r.key} unexpected watch result");
        double before=s.v.Length();
        r.Note("C"); r.ui.Press("brake");var stop=s.p;r.Wait(3*Hz);
        Need(s.throttle==0 && s.nav==0,"no brake");
        double coast=Distance(stop,s.p);
        var second=Steering(r);
        Need(hit && !damaged ? second.d>first.d+5 : Abs(second.d-first.d)<.05,"repaired steering");
        r.Power();r.Finish();
        if(damaged)Need(r.fixedAt==0 && w.Rigging(s)<1,"standby repaired");
        damage.WriteLine($"{r.key},{r.struck/30d:F3},{r.fixedAt/30d:F3},{(r.fixedAt==0?0:(r.fixedAt-r.struck)/30d):F3},{first.d:F3},{first.a:F3},{before:F2},{coast:F2},{second.d:F3},{second.a:F3}");
    }
}
