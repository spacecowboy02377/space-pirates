using System;
using System.Linq;
using Solar;

sealed partial class Chain {
    // A defending captain is NOT a failed raider. No settlement, capture or change of command.
    void Defence(bool stay) {
        var mate = Crew[1];
        Ranks(3);
        Drive(foe, Home);
        var drive = W.holes.Single(b => b.ship == Home.id);
        Station(mate, Room.Deck); Order(mate, "patch", drive.id);
        Wait(() => drive.worker == mate.id, 100, "officer at drive patch");
        Order(foe, "board", Home.id);
        for (int volley=0; volley<5; volley++) {
            if (volley > 0) Tick(24);
            Hit(foe, Cap);
            if (volley < 2) Hit(Cap, foe);
        }
        int down = W.frame;
        Require(Cap.hp == 0 && Home.mode == Mode.Surrendered && Home.termsUntil == down + 900 &&
                foe.kills == 1 && drive.done > down, "expected five hits and an active officer robot before terms");
        Station(mate, Room.Cabin);
        Station(foe, Room.Cabin); // stay alive on the occupied ship, not on EVA
        Ranks(3);
        foreach (var h in Crew) NoCommand(h);
        Order(mate, "strike", foe.id, k:1, allow:false);
        int hiddenTicks=0;
        string sample="";
        if (!stay) { Tick(60); Order(foe, "return"); }
        while (Home.mode == Mode.Surrendered && W.frame-down < 905) {
            if (Cap.respawn <= 0 && Cap.hp == 0) {
                var r = ui.View();
                Require(r.recovering && !r.canPilot, "struck colours offered command");
                var label = r.warning + " | " + r.tip + " | " + r.advice;
                Require(label.Contains(((Home.termsUntil-W.frame+29)/30)+" s") && !label.Contains("Medbay · 0 s"),"terms deadline missing");
                if (!label.Contains("terms", StringComparison.OrdinalIgnoreCase) && !label.Contains("surrender", StringComparison.OrdinalIgnoreCase) &&
                    !label.Contains("colours", StringComparison.OrdinalIgnoreCase) && !label.Contains("boarder", StringComparison.OrdinalIgnoreCase)) {
                    if (hiddenTicks++ == 0) sample = $"first at +{W.frame-down}t, {Home.termsUntil-W.frame}t to terms expiry: '{label}'";
                }
            }
            Tick(1);
        }
        Require(Home.termsUntil == 0 && foe.aboard == 0 && foe.room == Room.Helm && Home.mode != Mode.Surrendered &&
                W.Captain(Home.id) == Cap && rival.claims == 0, "terms or boarding captain did not release");
        int elapsed = W.frame-down;
        Require(stay ? elapsed == 900 : elapsed < 66, "terms lapsed at unexpected time");
        Wait(() => Cap.hp > 0, 340, "captain recovery after withdrawal");
        int revived = W.frame-down;
        Require(Cap.hp == 240 && Cap.room == Room.Helm, "missing recovered captain");
        if (Home.mode == Mode.Drifting) Order(Cap,"course",-1,allow:false);
        Wait(() => Home.mode == Mode.Sailing, 570, "officer drive repair");
        Require(!W.holes.Contains(drive) && W.Loss(Home,Area.Drive)==0, "repair dropped with surrender");
        Ranks(3); Regroup();
        Note($"terms cleared +{elapsed}t; captain restored +{revived}t; repaired, steered and braked; unexplained wait after medbay={hiddenTicks}t ({hiddenTicks*World.Dt:F2}s)");
        Require(hiddenTicks == 0, "fallen defender not told terms are blocking recovery; " + sample);
    }
}
