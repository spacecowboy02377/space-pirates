using System;
using System.Linq;
using Solar;

sealed partial class Trial {
    // A changing velocity alone is not evidence of tracking: wind also bends every round.
    // Compare a live tick with wind-only and target-seeking velocities, using the new pose.
    void Guidance(Bolt missile,bool hostile) {
        Until(()=>missile.life<4.35f,20,"missile did not enter guidance window");
        Need(W.shots.Contains(missile) && missile.kind==1,"missile not in flight");
        var target=W.Find(missile.target);var owner=W.Find(missile.owner);
        Need(World.Enemy(owner,target)==hostile,"wrong allegiance at guidance sample");
        var p=missile.p;var v=missile.v;var (speed,bend)=World.RoundData(1);
        Tick();
        var wind=Orbit.Wind(p,W.Time());
        V Bend(V vector)=>vector+wind.Plane(vector.Unit())*(World.Dt*bend);
        var seek=(World.Aim(target,missile.area)-p).Unit()*speed;
        float driftError=V.Distance(missile.v,Bend(v));
        float seekError=V.Distance(missile.v,Bend(v+(seek-v)*(.83f*World.Dt)));
        Note("guidance m/s",new {missile.id,missile.owner,missile.target,hostile,driftError,seekError,missile.life});
        Need(Math.Max(driftError,seekError)>.001f,"indistinguishable trajectories");
        Expect((hostile?seekError:driftError)<.0001f,hostile?"hold disabled legitimate missile guidance":target.Lost()?"missile steered at wreck":"missile steered at ally");
    }
    void LostGuidance() {
        var gunners=new[]{W.Enlist(204,"North",flag.id),W.Enlist(206,"South",flag.id)};
        F("Order volley"); Tick(30);
        var missile=launches.Single(b=>b.kind==1);
        Need(rival.hull==76,"first cannon did not hit");
        ui.Press("primary");
        foreach(var h in gunners) {
            Act(h,"room",(int)Room.Gun,h.id-200);
            Act(h,"fire",rival.id,(int)Area.Hull,3);
        }
        Until(()=>rival.Lost(),11,"lance and lasers did not destroy target");
        Note("lost with missile in flight",new {rival.id,rival.hull,missile=missile.id});
        Guidance(missile,false); Tick(150);
        Need(flag.focus==0 && launches.Count==2 && !W.shots.Contains(missile),"expired missile or focus");
    }
    enum Fate { Accept, Bounty, EarlyBreak, LateBreak, Reciprocal, Switch }
    void Capture(Fate fate) {
        bool bounty=fate==Fate.Bounty, wait=fate==Fate.LateBreak, reciprocal=fate==Fate.Reciprocal;
        var former=Rival;
        var other=fate==Fate.Switch?W.Launch(101,"Spare",flag.design,4):null;
        if(reciprocal) Act(former,"focus",flag.id,(int)Area.Hull);
        F("Order volley"); Tick(24);
        Row("area:4");ui.Press("primary",-.065f,-.02f);
        if(other!=null) {
            Tick(6);ui.Press("next");Row("area:5");F("Switch target");
            Need(flag.focus==other.id,"switch missed");ui.Press("next");
        }
        Until(()=>rival.mode==Mode.Drifting,12,"lance did not disable rival");
        var missile=launches.Single(b=>b.kind==1);
        Need(W.shots.Contains(missile) && missile.area==(int)Area.Hull && missile.target==rival.id,"missing original crew missile");
        Need(W.Loss(rival,Area.Drive)==42 && W.CanBoard(flag,rival),"boarding setup");
        F("Board"); Need(host.Self.aboard==rival.id,"did not board");
        Act(former,"yield");F("Crew");Row(bounty?"execute":"accept");
        var prize=Show("prize");
        Need(rival.mode==Mode.Prize && prize.friendly && prize.secondary=="Crew" && flag.claims==1,"prize capture");
        Need(!host.Input(new Order {op="focus",n=rival.id,m=1}),"authority accepted allied lock");
        if(other!=null) {
            Need(flag.focus==other.id && flag.aim==(int)Area.ForeSail,"capture canceled an unrelated order");
            Until(()=>launches.Count==3,45,"no shot at remaining hostile");
            Need(launches.Last().target==other.id && launches.Last().area==(int)Area.ForeSail,"wrong remaining order");
            ui.Press("next"); F("Hold fire"); Tick(150);
            Need(flag.focus==0 && launches.Count==3 && rival.hull==76,"unexpected extra shot or prize damage");
            return;
        }
        if(!wait)Expect(flag.focus==0,"capture retained focus");
        var officer=bounty?W.people.First(h=>h.ship==flag.id && h.bot && h.hp>0):former;
        Row("pick:"+officer.id);Row("appoint:"+officer.id+":"+rival.id);
        var ally=Show("commissioned");
        Need(ally.friendly && ally.secondary=="Next rival" && W.Captain(rival.id)==officer,"ally offered attack");
        if(fate==Fate.EarlyBreak || wait) {
            // Exact same inputs; only the timing of desertion changes.
            if(wait) Tick(6);
            Act(officer,"break");Need(World.Enemy(flag,rival),"did not break away");
            var again=Show("deserted");
            Expect(again.secondary=="Order volley","deserter kept pre-capture order");
            Tick(90);
            Expect(launches.Count==2,"new volley after capture without fresh F");
            Note("after break",new {rival.hull,rival.lastHit,flag.focus,flag.ammo,shots=launches.Count});
            return;
        }
        float hull=rival.hull,ours=flag.hull;
        var sample=reciprocal?W.shots.Single(b=>b.kind==1 && b.owner==rival.id && b.target==flag.id):missile;
        Need(W.Player(sample.gunner)?.bot==true,"human projectile instead of crew");
        Guidance(sample,false);
        Until(()=>!W.shots.Contains(missile) && !W.shots.Contains(sample),155,"missile never expired");
        Note("expired",new {sample.id,rival.hull,rival.lastHit,flag.focus,flag.ammo,shots=launches.Count});
        Need(launches.Count==2 && flag.focus==0 && flag.ammo==68 && rival.hull==hull && flag.hull==ours && rival.lastHit==0,"ally damaged or new volley");
    }
}
