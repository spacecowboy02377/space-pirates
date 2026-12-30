using System;
using System.Linq;
using Solar;

sealed partial class Audit {
    void DriveRelief() {
        var gun=W.Enlist(101,"Red Gun",rival.id);
        Fire(gun,Area.Bow,3); Fire(Enemy,Area.Bow);
        Until(()=>Ours.Count()==2,20,"skin impacts");
        var plates=Ours.ToArray();
        Until(()=>S.combat==0,980,"combat lock");
        Step(72);
        Need(plates.All(b=>!b.open && b.skin && b.worker<0),"two optional placements");
        Fire(Enemy,Area.Drive,7); Fire(gun,Area.Drive,5,0);
        Until(()=>S.mode==Mode.Drifting,30,"drive loss");
        int hit=Now;
        var engines=Ours.Where(b=>b.zone==Area.Drive).ToArray();
        Need(S.hull==66 && engines.Length==2 && W.Loss(S,Area.Drive)==41,"not an isolated drive failure");
        Mark("disabled",new { S.hull,drive=W.Loss(S,Area.Drive),S.air });
        Until(()=>engines.Any(b=>Assigned(b)!=null),200,"no engine dispatch");
        int wait=Now-hit;
        Mark("dispatch",new { wait,plates=plates.Count(b=>Assigned(b)!=null),robots=plates.Count(b=>b.done>0) });
        Expect(wait<=Watch,"optional plating delayed disabled drive");
        Expect(plates.Count(b=>Assigned(b)!=null || b.done>0)>=1,"more plating interrupted than necessary");
        Until(()=>S.mode==Mode.Sailing,800,"still disabled");
        Mark("restart",new { S.hull,drive=W.Loss(S,Area.Drive),S.air });
        Until(()=>!Ours.Any(),1800,"post-restart queue");
        Need(S.hull==100 && W.Loss(S,Area.Drive)==0,"incomplete repair");
    }

    // Five real bow hits consume reserve without leaving a fragile hull. Two
    // simultaneous patch crews are outside when the final beam opens the hull.
    void Pressure(bool control, int gap) {
        var second=W.Enlist(101,"Red gun",rival.id);
        for (int i=0;i<3;i++) {
            var old=Impact(Area.Bow);
            Until(()=>!old.open,700,"prelude seal");
            float gas=S.air;
            Mark("bow sealed",new { S.air,S.pressure });
            Until(()=>!Ours.Any(),1200,"prelude skin");
            Need(S.hull==100 && S.air==gas && S.pressure==100,"plating refilled gas or failed");
        }
        Fire(Enemy,Area.Bow); Fire(second,Area.Bow,3);
        Until(()=>Ours.Count()==2,30,"pair of impacts");
        var oldSkins=Ours.ToArray();
        Need(oldSkins.All(b=>b.zone==Area.Bow && b.open),"non-bow pair");
        Until(()=>oldSkins.All(b=>b.done>0),230,"parallel launch");
        if (control) Assist(true); // prevent plating only; let the existing robots seal
        int last=oldSkins.Max(b=>b.done);
        Step(last-Now);
        Need(W.Leaks(S)==0 && !S.Lost() && S.combat>0 && S.hull==66,"pair did not seal during combat");
        Mark("pair sealed",new { S.air,S.pressure,S.hull });
        Until(()=>S.combat==0,480,"combat lock never expired");
        Need(oldSkins.All(Free),"safe skin not deferred during combat");
        Step(gap);
        var leak=Impact(Area.Hull);
        if (control) Assist(false);
        int hit=Now, ticks=Triage.ReserveTicks(W,S);
        int[] skinOwners=oldSkins.Select(b=>Assigned(b)?.id??0).ToArray();
        Need(skinOwners.All(id=>control?id==0:id<0) && S.hull>=20 && leak.open,"missing optional skin competition");
        if (!control) Need(oldSkins.All(b=>gap==24 ? Assigned(b).walk==b.id : b.worker!=0),"unexpected skin phase");
        Mark("new leak",new { S.hull,S.air,S.pressure,skinOwners,install=oldSkins.Select(b=>b.install).ToArray(),ticks,lossAt=Now+ticks });
        Until(()=>Assigned(leak)!=null || S.Lost(),240,"unserviced leak");
        int wait=Now-hit;
        int retained=oldSkins.Count(b=>Assigned(b)!=null || b.done!=0);
        Mark("dispatch",new { wait,retained,worker=Assigned(leak)?.id });
        Expect(wait<=Watch,"spare or optional skin hand did not take the new leak on the next watch");
        if (skinOwners.Length<Crew.Count(h=>h.bot) && !control) Expect(retained==2,"unnecessarily interrupted plating with a spare hand");
        if (skinOwners.Length==Crew.Count(h=>h.bot) && !control) Expect(retained==1,"expected exactly one optional hand diverted");
        Until(()=>leak.done>0 || S.Lost(),210,"no robot launched");
        Mark("launch",new { leak.done,S.air,S.pressure,forecast=Triage.ReserveTicks(W,S) });
        Until(()=>!leak.open || S.Lost(),Fill,"no resolution");
        Mark("outcome",new { mode=S.mode.ToString(),S.air,S.pressure,S.hull });
        Expect(!S.Lost(),"preventable suffocation during optional plating");
        if (S.Lost()) {
            Need(S.mode==Mode.Suffocated && Now==hit+ticks && W.holes.All(b=>b.ship!=S.id),"not a reserve-clock loss");
            return;
        }
        float left=S.air;
        Until(()=>!Ours.Any(),1600,"post-emergency plating starved");
        Need(S.hull==100 && S.air==left && S.pressure==Math.Min(100,left*5) && Crew.All(h=>h.hp==h.MaxHealth()),"reserve/crew recovery");
        Mark("plated",new { S.air,S.pressure,S.hull });
    }
}
