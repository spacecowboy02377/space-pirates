using System.Linq;
using Solar;

sealed partial class Audit {
    // The ship starts drifting before the first order; changing orders must not require a working drive.
    void NewOrdersWhileDrifting(bool human) {
        var captain=Commission(human);
        CrewPanel(); Panel("release:"+rival.id);
        Until(()=>Now>=660,660,"prize cooldown");
        var hostile=W.Launch(100,"Copper",S.design,4);
        Act(W.Captain(hostile.id),"special",rival.id,(int)Area.Drive);
        Until(()=>rival.mode==Mode.Drifting,40,"lance missed prize drive");
        Need(W.Loss(rival,Area.Drive)==42 && rival.focus==0,"not a neutral drifting prize");
        int ammo=rival.ammo;
        ui.Press("target:"+hostile.id); ui.Press("area:"+(int)Area.ForeSail); ui.Press("volley");
        Need(S.focus==hostile.id && S.aim==(int)Area.ForeSail,"flag did not order sail fire");
        if (human) Act(captain,"focus",hostile.id,(int)Area.Drive);
        Step(NextDecision());
        void CheckBolt(Area area) {
            var b=W.shots.SingleOrDefault(x=>x.owner==rival.id);
            Mark("drifting shot",new { rival.focus,rival.aim,rival.ammo,target=b?.target,zone=b?.area });
            Expect(rival.mode==Mode.Drifting && rival.focus==hostile.id && rival.aim==(int)area &&
                   b?.target==hostile.id && b.area==(int)area,"wrong drift focus or bolt");
        }
        CheckBolt(human?Area.Drive:Area.ForeSail);
        ui.Press("volley"); Step(Watch);
        Need(S.focus==0,"flag still firing");
        if (human) {
            Need(rival.focus==hostile.id && rival.aim==(int)Area.Drive,"flag overrode human skipper");
            Act(captain,"focus",hostile.id,(int)Area.Drive);
        }
        Step(165);
        Mark("hold",new { rival.focus,rival.ammo });
        Expect(rival.ammo==ammo-1 && rival.focus==0,"disabled escort ignored cease-fire or missed initial salvo");
        if (human) return;
        ui.Press("area:"+(int)Area.AftSail); ui.Press("volley");
        Need(S.focus==hostile.id && S.aim==(int)Area.AftSail,"flag did not change zone");
        Step(NextDecision()); CheckBolt(Area.AftSail);
        ui.Press("volley"); Step(Watch);
        Expect(rival.focus==0 && rival.ammo==ammo-2,"disabled escort did not resume then hold");
    }

    // The original Battery scenario requires a second operator to fire the cannon
    // 36 ticks into a 108-tick reload. Keep every takeover assertion AND test the lock.
    void HotBattery() {
        var mate=W.Enlist(2,"Helmsmate",S.id);
        Need(mate!=null && !mate.bot,"mate berth");
        Need(!W.Act(mate.id,new Order {op="assist"}) && !W.Act(mate.id,new Order {op="focus",n=rival.id}),"officer commanded watch");
        Volley(Area.Hull,true); Step(Watch);
        var gunner=Fired(Area.Hull); int port=gunner.slot;
        Need(W.shots.Single(b=>b.owner==S.id).kind==0,"expected cannon");
        int ready=Now+108;
        Act(mate,"room",(int)Room.Gun,port);
        Need(gunner.room==Room.Cabin && mate.slot==port,"human failed to take a bot station");
        Need(!game.Input(new Order {op="room",n=(int)Room.Gun,m=port}),"human bumped another human");
        Step(36);
        Need(Crew.Single(h=>h.room==Room.Gun && h.slot==port)==mate && mate.delay==0,"AI reclaimed or fired the human seat");
        Volley(Area.Hull,false); int before=S.ammo;
        var fire=new Order {op="fire",n=rival.id,m=(int)Area.Hull,k=3};
        Need(!W.Act(mate.id,fire) && S.ammo==before,"switch bypassed hot cannon");
        Mark("held hot seat",new { mate.id,port,ready,before });
        Step(ready-Now-1);
        Need(!W.Act(mate.id,fire) && S.ammo==before,"fired before deadline or AI ignored hold");
        Step(); Act(mate,"fire",rival.id,(int)Area.Hull,3);
        Need(W.shots.Any(b=>b.owner==S.id && b.kind==3 && b.target==rival.id),"human bolt missing");
        Mark("human shot",new { mate.id,port,S.ammo });
        Step(120);
        Need(S.ammo==before-1 && mate.room==Room.Gun && mate.slot==port && rival.lastHit==S.id,"human shot/AI hold failed");
    }
}
