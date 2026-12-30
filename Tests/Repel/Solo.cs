using System;
using System.Linq;
using Solar;

sealed partial class Battle {
    // Approach from a normal Raid start. The pilot's stop for a powered rival is
    // 100 m; come off the pilot and use short throttle orders for the final leg.
    string Solo(bool close, int reaction, int cadence, bool bounty, bool sample=false, bool toBow=false) {
        var ui = new Instruments(game, true);
        float Distance() => V.Distance(Home.p, rival.p);
        Need(ui.View().locked == rival.id && Home.focus == 0 && W.raiders, "nearest raider");
        if (close) {
            ui.Press("course");
            while (Distance() > 103 && W.frame < 300) Tick();
            ui.Press("brake");
            Tick(45);
            Need(Distance()>73 && Distance()<104, $"pilot stop {Distance():F2}");
            Move(ours[0],0,.5f);
            while (Distance() > 72 && W.frame < 460) Tick();
            ui.Press("brake");
            Tick(45);
            Move(ours[0],0,.13f);
            while (Distance() > 65.04f && W.frame < 580) Tick();
            ui.Press("brake");
            Need(MathF.Abs(Distance()-65)<.06f, $"65 m shot, got {Distance():F3} at {W.frame}");
        }
        float range = Distance();
        // On this approach the untrimmed 10->24 lance hits Stern, not the recessed drive.
        // Use the same small manual down-trim on all four close shots. Spawn shots are neutral.
        ui.Press("area:4"); ui.Press("primary",0,close?-.08f:0);
        Need(W.shots.Any(s => s.kind==4 && s.owner==Home.id && s.target==rival.id && s.area==4), "lance missing");
        int fired = W.frame;
        while (rival.mode==Mode.Sailing && W.frame-fired<39) Tick();
        Need(rival.mode==Mode.Drifting && W.Loss(rival,Area.Drive)==42 && rival.hull==100,
             $"missed {range:F3}m shot/{rival.design} ({string.Join(',',W.holes.Select(b=>b.zone))})");
        float outOfReach = Distance();
        ui.Press("board");
        Need(outOfReach>=64 && ours[0].aboard==0, $"boarded at {outOfReach:F3}m");
        ui.Press("course");
        while (Distance()>=62 && W.frame-fired<480) Tick();
        float boarding = Distance();
        ui.Press("board"); landed = W.frame;
        var h = ours[0];
        Need(h.aboard==rival.id && h.room==Room.Boarding && ui.View().foe==Cap.id && boarding<64, "failed to close/board/lock");
        int shots=0;
        while (rival.mode==Mode.Drifting && h.hp>0 && Age<210) {
            if (toBow && Age<60 && Age%12==0) Move(h,0,1);
            if (toBow && Age==60) Near(h.z,15.4f,"bow not reached");
            if (Age>=reaction && (Age-reaction)%cadence==0) {
                float hp = Cap.hp;
                ui.Press("sidearm");
                Near(Cap.hp, MathF.Max(0,hp-49.6f), "personal shot");
                shots++;
            }
            if (rival.mode==Mode.Drifting) Tick();
        }
        string report = $"{Home.design:00}->{rival.design:00} fire={range:F3}m no-board={outOfReach:F3}m land={boarding:F2}m f{landed}, F {reaction}+n*{cadence} x{shots}; {Summary()}";
        if (sample && h.hp==0) {
            Need(h.aboard==0 && Home.claims==0 && rival.mode==Mode.Drifting && Cap.hp>0,"invalid repulse");
            return report;
        }
        Need(rival.mode==Mode.Surrendered && h.hp>0 && Home.ammo==70 && Home.claims==0, report);
        ui.Press("primary");
        Need(ui.View().items.Any(i=>i.key=="accept") && ui.View().items.Any(i=>i.key=="execute"), "missing decision");
        ui.Press(bounty?"execute":"accept");
        Need(Home.claims==1 && Home.cargo==(bounty?205:160) && h.aboard==0 && rival.mode==Mode.Prize, "prize/hold");
        ui.Press("appoint");
        Need(rival.mode==Mode.Sailing && rival.leader==Home.id && W.Captain(rival.id).bot && W.Count(rival.id)>=3, "appointment");
        return report + $"; appointed +{Home.cargo}";
    }
    // A sensitivity grid, not a win-rate estimate. Every entry starts a fresh Raid.
    string Tempo() {
        string report="first F +0/15/30/45/60, prize(P) or repelled(R)";
        foreach (int cadence in new[]{22,25,30}) {
            string outcomes="";
            for (int delay=0;delay<=60;delay+=15) {
                var raid=new Battle(Home.design,solo:true);
                raid.Solo(false,delay,cadence,false,sample:true);
                outcomes+=raid.Home.claims==1?"P":"R";
            }
            report+=$"; {cadence}t={outcomes}";
            if (cadence<30) Need(outcomes[0]=='P' && (cadence!=22 || outcomes[1]=='P'),"fast solo route lost: "+report);
        }
        var slower=new Battle(Home.design,solo:true);
        string slow=slower.Solo(false,0,30,false,sample:true,toBow:true);
        Expect(slower.Home.claims==1,"no win even with deliberate (1 Hz) fire: "+slow);
        return report+$"; move to bow at 1 Hz: {slow}";
    }
}
