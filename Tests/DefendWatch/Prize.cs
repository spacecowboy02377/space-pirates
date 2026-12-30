using System;
using System.Linq;
using Solar;

sealed partial class Boarding {
    // Playtest/qa/prize.mjs through the real shared presenter and pilot, not a running client.
    // JS rounds the HUD range; F is resolved to the current secondaryKey on dispatch.
    static string Prize(int design, int phase, int extraMs = 0) {
        var game = new GameSession();
        game.Begin(new Passage { name="Pilot", design=design, raid=true, crew=4 });
        var ui = new Instruments(game, true);
        var w = game.State; var ship = game.Vessel; var pilot = game.Self;
        var target = w.Find(ui.View().locked); var skipper = w.Captain(target.id);
        void Need(bool ok, string reason) {
            if (!ok) throw new InvalidOperationException($"frame {w.frame}: {reason}");
        }
        void Row(string key) {
            Need(ui.View().items.Any(row => row.key == key), "missing " + key);
            ui.Press(key);
        }
        Need(w.raiders && skipper.bot && target.ai && pilot.blade == 0 && pilot.gun == 0, "not a stock Raid");
        ui.Press("tab:3"); Row("area:4"); ui.Press("tab:3"); ui.Press("primary");
        while (target.mode == Mode.Sailing && w.frame < 40) game.Tick();
        Need(target.mode == Mode.Drifting && w.Loss(target,Area.Drive) == 42 && target.hull == 100, "drive not disabled");
        ui.Press("course");
        while (ui.View().distance >= 61.5f && w.frame < 480) game.Tick();
        for (int i = 0; i < phase; i++) game.Tick();
        float range = ui.View().distance;
        ui.Press("board");
        int landing = w.frame;
        Need(range < 61.5f && pilot.aboard == target.id && ui.View().foe == skipper.id, "B did not acquire captain");
        int shots = 0, counter = 0;
        while (ui.View().primary != "Review terms" && shots < 10) {
            int due = ((420 + extraMs + 745*shots)*30 + 500)/1000;
            while (w.frame-landing < due && target.mode == Mode.Drifting && pilot.hp > 0) {
                game.Tick();
                counter += w.events.Count(e => e.frame == w.frame && e.who == skipper.id && e.victim == pilot.id);
            }
            if (target.mode == Mode.Surrendered) break;
            var view = ui.View();
            Need(pilot.hp > 0 && view.foe == skipper.id && view.secondaryKey == "sidearm", "F unavailable or redirected");
            float before = skipper.hp;
            ui.Press(view.secondaryKey); shots++;
            Need(Math.Abs(skipper.hp - Math.Max(0,before-49.6f)) < .002f, "F missed the defending captain");
        }
        Need(target.mode == Mode.Surrendered && pilot.hp > 0 && ui.View().primary == "Review terms" &&
             ship.claims == 0 && ship.ammo == 70, "no usable truce or unexpected free prize");
        bool wounded = target.design == 5 || target.design == 24;
        Need(shots == (wounded ? 4 : 5) && pilot.kills == (wounded ? 0 : 1), "wrong surrender path");
        string result = $"{design:00}->{target.design:00} board f{landing} at {range:F2}m, {shots} F, terms +{w.frame-landing}t, skipper {skipper.hp:F2}, pilot {pilot.hp:F2}, counters {counter}";
        ui.Press("primary");
        Need(ui.View().items.Any(i => i.key == "accept") && ui.View().items.Any(i => i.key == "execute"), "terms choices");
        bool bounty = design == 2 || design == 10;
        Row(bounty ? "execute" : "accept");
        var prize = ui.View();
        Need(prize.primary == "Assign captain" && target.mode == Mode.Prize && pilot.aboard == 0 &&
             ship.cargo == (bounty ? 205 : 160) && ship.claims == 1, "prize or hold");
        int nominee = prize.pick;
        Row($"appoint:{nominee}:{target.id}");
        Need(target.mode == Mode.Sailing && target.leader == ship.id && w.Captain(target.id).id == nominee &&
             w.Captain(target.id).bot && pilot.room == Room.Helm, "bound appointment");
        Need(counter == 1, "missing skipper response: " + result);
        return result + $", appointed +{ship.cargo}";
    }
}
