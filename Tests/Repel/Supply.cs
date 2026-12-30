using System;
using System.Linq;
using Solar;

sealed partial class Battle {
    string Crippled(bool lowAir) {
        int shots=lowAir?1:3;
        // Isolate gas loss from structural morale with an actual standby order.
        if (lowAir) Do(Cap,"assist");
        for (int i=0;i<shots;i++) {
            Do(ours[i+1],"room",(int)Room.Gun,i*2);
            Do(ours[i+1],"fire",rival.id,(int)Area.Hull,1);
        }
        Need(Home.ammo==70-shots && W.shots.Count==shots,"salvo");
        Tick(20);
        Need(W.Leaks(rival)==shots && rival.hull==100-31*shots,"missile hull/leaks");
        if (lowAir) {
            while (rival.air>=49 && W.frame<1950) Tick();
            Need(rival.air<49 && rival.hull>55 && rival.mode==Mode.Sailing,"reserve setup");
            W.Leave(Cap.id);
            Need(rival.ai && rival.caretaker && Cap.bot,"no caretaker");
            Do(ours[0],"special",rival.id,(int)Area.Drive); Tick(15);
            Near(W.Loss(rival,Area.Drive),42,"disable after leak");
        }
        Need(rival.mode==Mode.Drifting && W.CanBoard(Home,rival),"cannot board critical ship");
        Board(ours[0]);
        while (rival.mode==Mode.Drifting && Age<105) Tick();
        Need(Cap.hp==240 && rival.mode==Mode.Surrendered && Age>=85 && Age<=90 && ours[0].hp>0,"critical terms");
        Expect(CaptainHits>0,"no defence before crisis terms");
        string report=$"missiles={shots}, hull={rival.hull:F0} reserve={rival.air:F2}, {Summary()} | {Hits()}";
        Do(ours[0],"accept",rival.id);
        Need(rival.mode==Mode.Prize && W.Leaks(rival)==0 && Home.cargo==105,"failed stabilisation");
        return report;
    }
    string EmptyMagazine() {
        // An outgoing captain can spend the ship's supply. Give the caretaker a real
        // empty magazine without forging AI state, damage, jobs or cooldowns.
        Do(Cap,"room",(int)Room.Gun,1);
        bool Fire() => W.Act(Cap.id,new Order{op="fire",n=Home.id,m=(int)Area.ForeSail,k=2,y=1});
        for (int round=0;round<70;round++) {
            Need(Fire(),$"round {round+1}");
            while (Cap.delay>0 && W.frame<2590) Tick();
        }
        Need(Cap.delay==0 && rival.ammo==0 && !Fire() && Home.mode==Mode.Sailing,"empty magazine");
        while (W.shots.Count>0 && W.frame<2660) Tick();
        Need(W.shots.Count==0 && Home.hull==100,"trimmed volley did not clear");
        // Disable before the handover: a dry AI already turns for port while the lance is in flight.
        Disable();
        W.Leave(Cap.id);
        Need(rival.ai && Cap.bot && rival.caretaker && rival.ammo==0,"takeover supplied free ammunition");
        var h=ours[0]; Board(h);
        for (int i=0;i<5;i++) { Move(h,0,1); Tick(12); }
        Tick(24);
        Need(rival.ammo==0 && h.hp>0 && GuardHits>0 && !W.shots.Any(b=>b.owner==rival.id),"battery dry, personal defence or supply invalid");
        Expect(hits.Any(e=>e.who==Cap && e.weapon=="bullet" && e.range>4.8f),"empty magazine silenced skipper");
        string report=$"70 repeaters, dry; {Summary()} | {Hits()}";
        Do(h,"return");
        int sailing=0;
        while (rival.ammo==0 && Age<1550) {
            Tick();
            if (rival.mode==Mode.Sailing && sailing==0) sailing=Age;
        }
        Need(sailing!=0 && rival.ammo==70 && rival.flares==6 && rival.protection>0 && !rival.docked &&
             V.Distance(rival.p,Orbit.Port())<=99 && W.events.Any(e=>e.ship==rival.id && e.kind=="dock" && e.text.Contains("repairs and supplies")),
             $"no real resupply: {rival.mode}, ammo={rival.ammo}, port={V.Distance(rival.p,Orbit.Port()):F1}m");
        return report+$"; repaired +{sailing}t, Anchorage +{Age}t, ammo={rival.ammo} flares={rival.flares}";
    }
}
