using System;
using System.Linq;
using Solar;

static partial class AlarmWatch {
    // Only top-level, client-visible strings count. Entries in another panel,
    // cooldowns, old events and internal hints are not safety announcements.
    static string Alerts(Readout r) => r.warning + " | " + r.advice;
    static string Reserve(Voyage v) {
        int ticks = Triage.ReserveTicks(v.W, v.Ship);
        Need(ticks > 0, "reserve will run out");
        return "Reserve " + (ticks < 30 ? "<1" : (ticks / 30).ToString()) + "s";
    }
    static string Clock(Voyage v, Ship ship) => ((ship.termsUntil - v.W.frame + 29) / 30) + " s";
    static bool Deadline(Readout r, string time) =>
        (r.warning.Contains("surrendered", StringComparison.OrdinalIgnoreCase) ||
         r.warning.Contains("terms", StringComparison.OrdinalIgnoreCase)) && r.warning.EndsWith("• "+time, StringComparison.Ordinal);
    static bool Refill(Readout r) => (Alerts(r).Contains("2 refill") || Alerts(r).Contains("2 to refill")) &&
        (Alerts(r).Contains("EVA") || Alerts(r).Contains("Suit"));

    static void Emergency() {
        var v = new Voyage();
        var offer = v.Rival();
        var attacker = v.Rival(42,-118);
        var mate = v.W.Enlist(17, "Mate", v.Ship.id);
        var ore = v.W.nodes[0];
        ore.p = v.Ship.p + v.Ship.f * 44;
        v.W.Hit(v.Ship, Area.Hull, 9, attacker.id);
        v.Until(() => v.Ship.air < 40);
        v.Ui.Press("deck");
        v.Until(() => v.Me.hp < 45);
        v.Ui.Press("ore");
        v.Ui.Press("mine");
        v.Tick(3);
        v.Offer(offer, mate);
        v.Act(v.W.Captain(attacker.id), "special", v.Ship.id);
        Need(v.Ship.air < 10 && v.Me.tank == 0 && v.Me.hp > 0 && v.Me.mine == ore.id, "injured miner with fatal leak");
        Need(v.W.shots.Any(b=>b.target==v.Ship.id && b.owner==attacker.id), "incoming hostile lance");
        foreach (int panel in new[]{6,3,8,4,5}) {
            v.Ui.Press("round");
            v.Ui.Press("sector");
            v.Ui.Press("tab:" + panel);
            v.Tick();
            var r = v.See("mining");
            Need(v.W.shots.Count>0 && v.Me.hp>0 && v.Me.mine==ore.id, "simultaneous threat");
            Check(r.locked == ore.id && r.activity == "Extract iron" && r.fraction>0, "do not steal lock or cutter meter");
            Check(Deadline(r, Clock(v,offer)) && r.warning.Contains("J"), "off-target surrender deadline / Crew shortcut missing");
            Check(Alerts(r).Contains(Reserve(v)) && Refill(r), "both air clocks and suit escape must survive");
            Check(Alerts(r).Contains(Math.Ceiling(v.Me.hp) + " HP") && Alerts(r).Contains("Incoming"), "hurt and inbound shot are not represented");
        }
        var first = v.Ui.View().items.FirstOrDefault();
        Check(first?.key=="target:" + offer.id && first.sub.Contains(Clock(v,offer)), "Crew must lead with explicit review, not pay");
        if (first?.key=="target:"+offer.id) v.Ui.Press(first.key);
        else v.Ui.Press("target:" + offer.id); // Continue independent checks on unfixed sources.
        var review = v.See("selected");
        Check(Deadline(review,Clock(v,offer)) && review.primary=="Review terms" && review.secondaryKey=="terms", "selected terms action mismatch");
        Check(Refill(review) && Alerts(review).Contains(Reserve(v)) && Alerts(review).Contains("Incoming"), "terms hid a simultaneous fatal alarm");
        Check(review.items.Take(3).Select(x=>x.key).SequenceEqual(new[]{"","accept","execute"}), "review order");
        string before = Codec.Print(v.W);
        v.Ui.Press("primary");
        v.Ui.Press(review.secondaryKey);
        Check(Codec.Print(v.W)==before && v.Ui.View().tab==5, "review must not accept or execute under repeated input");
        Need(v.Game.Input(new Order {op="move",x=1}), "active movement");
        v.Tick();
        Check(v.Me.mine==0 && Deadline(v.Ui.View(),Clock(v,offer)), "moving cancels mining, not terms");
        v.Ui.Press("cabin");
        v.Ui.Press("accept");
        Check(offer.mode==Mode.Prize && v.Me.room==Room.Cabin && v.Ui.View().items.All(x=>x.key!="execute"), "explicit acceptance retires old decision");
        v.Until(() => v.W.shots.Count==0, 40);
        var after = v.See("shot resolved");
        Check(!Alerts(after).Contains("Incoming") && Alerts(after).Contains(Reserve(v)), "expired attack cue or missing reserve after capture");
    }

    static void Gunner() {
        var v = new Voyage();
        var ship = v.Rival(41, 135);
        v.Ui.Press("target:" + ship.id);
        v.Ui.Press("gun:1");
        v.Ui.Press("tab:3");
        var clear = v.See("clear shot");
        Need(clear.advice.Contains("Wind") && clear.advice.Contains("Lead"), "actual fire solution");
        v.Ui.Press("primary");
        Need(v.W.shots.Any(b=>b.owner==v.Ship.id), "outbound cannon");
        Check(!Alerts(v.Ui.View()).Contains("Incoming"), "outgoing fire is not an incoming threat");
        var ore = v.W.nodes[0];
        ore.p = v.Ship.p + v.Ship.f * 44;
        v.Ui.Press("ore");
        v.Ui.Press("mine");
        v.Ui.Press("target:" + ship.id);
        v.Act(v.W.Captain(ship.id), "special", v.Ship.id);
        v.Ui.Press("round");
        v.Ui.Press("sector");
        v.Tick(2);
        var shot = v.See("incoming");
        Need(shot.activity=="Extract iron", "live cutter on battery");
        Check(shot.warning.Contains("Incoming") && !shot.advice.Contains("Wind"), "gun solution or mining masks threat");
        v.Until(() => !v.W.shots.Any(b=>b.target==v.Ship.id), 50);
        var damage = v.See("impact");
        Need(v.Ship.lastHit==ship.id && damage.leaks>0, "lance penetrated hull");
        Check(!Alerts(damage).Contains("Incoming") && damage.advice.Contains(Reserve(v)), "hull alarm replaces spent shot");
    }
}
