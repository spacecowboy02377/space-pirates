using System;
using System.Linq;
using Solar;

static partial class Checks {
    static void Gold() {
        var v = new Voyage(5, design: 5); v.Sign(2); var b = v.Host;
        b.Press("tab:1", "ore"); var mismatch = b.See("gold job, N selected nearest iron");
        var gold = v.W.nodes.Where(x => x.gold).MinBy(x => V.Distance(x.p, v.S.p));
        Check(mismatch.Mentor == "" && mismatch.Ore(gold) && mismatch.Listed, "gold job not replaced by iron tutorial");
        v.Sail(gold); var arrived = b.See("gold in range"); v.Extract(gold);
        Check(arrived.Offers("Mine now") && v.S.gold == gold.worth && v.S.cargo == 0, "explicit gold lock and successful harvest");
        b.Press("home"); v.Until(() => v.S.nav == 0); var home = b.See("gold return"); b.Press("dock");
        Check(home.Offers("Dock now") && v.H.contract == 0 && v.H.credits == 250 + 175 + gold.worth, "gold delivery paid in full");
    }
    static void Reopen() {
        var v = new Voyage(3, design: 5); v.Sign(); var b = v.Host;
        var n = v.First; b.Select(n.id);
        // Stage a synchronized shortage, then let Extract and pilot own every transition.
        foreach (var ore in v.W.nodes.Where(x => !x.gold)) ore.cool = ore == n ? 1 : 90;
        var none = b.See("fixture: all iron cooling");
        Check(none.Mentor.Contains("No free iron") && none.Pilot == "" && !v.W.Destination(v.S, n.id, out _, out _), "neither adviser sends the player to a depleted rock");
        b.Press("ore"); var gold = v.W.nodes.Single(x => x.id == b.Ui.Target);
        Need(gold.gold, "N selected available gold"); v.Until(() => n.cool == 0);
        var open = b.See("first iron reopens under a gold lock");
        Check(open.Mentor.StartsWith("N ") && open.Ore(n), "both recognize the reopened iron");
        b.Press("ore"); Need(b.Ui.Target == n.id, "N selected reopened iron");
        v.Sail(n); v.Extract(n);
        var home = b.See("real 90s cooldown after cut"); b.Press("home"); v.Until(() => v.S.nav == 0); b.Press("dock");
        Check(home.Mentor.StartsWith("P ") && home.Pilot.StartsWith("Anchorage") && v.S.docked && v.H.contract == 0, "reopened iron can be cut and paid");
    }
    static void Suit() {
        var v = new Voyage(4, design: 24); v.Sign(); var b = v.Host; v.Sail(v.First);
        b.Press("deck", "tab:1"); v.Until(() => v.H.tank < .3f);
        var low = b.See("deck, nearly empty suit");
        Need(low.R.warning.Contains("EVA") && low.Mentor == "", "mentor leaves refill warning unobstructed");
        b.Press("mine"); v.Until(() => v.H.mine == 0);
        b.See("waited for the recommended cut");
        Console.WriteLine($"  hp={v.H.hp:F1}, contract progress={v.H.progress}");
        Check(!low.Offers("Mine now") || (v.H.hp > 0 && v.H.progress > 0), "do not start a cut the suit cannot survive");
        v.Until(() => v.H.hp > 0); b.Press("helm");
        var restored = b.See("back at the helm");
        Check(restored.Mentor.StartsWith("M ") && restored.Pilot.Contains("Mine now"), "ready again after medbay");
    }
    static Voyage LowAir() {
        var v = new Voyage(4, design: 10); v.Sign(); var b = v.Host; v.Sail(v.First);
        v.Until(() => v.S.protection == 0); b.Press("assist");
        Need(v.S.hold && v.W.Hit(v.S, Area.Hull, 5) != null, "unattended breach");
        v.Until(() => v.S.air < 7, 4000); b.Press("tab:6");
        return v;
    }
    static void AirBudget() {
        var v = LowAir(); var b = v.Host; var control = LowAir();
        Need(Codec.Print(v.W) == Codec.Print(control.W), "same air, position, time and crew before comparison");
        var danger = b.See("reserve " + v.S.air.ToString("F1") + ", 10s cut");
        Check(danger.Mentor == "" && danger.Pilot.Contains("air risk") && danger.R.leaks == 1, "air warning anticipates depletion during the cut");
        b.Press("mine"); v.Until(() => v.S.Lost() || v.H.progress > 0); b.See("cut outcome");
        Check(!danger.Offers("Mine now") || !v.S.Lost(), "replace a fatal Mine now imperative with the air warning");
        control.Host.Press("home"); control.Until(() => V.Distance(control.S.p, Orbit.Port()) <= 99 || control.S.Lost());
        control.Host.See($"control: home instead; reserve {control.S.air:F2}");
        if (!control.S.Lost()) control.Host.Press("dock");
        Check(control.S.docked && control.S.air == 100 && control.H.contract == 1, "identical starting point, P then O saves the ship and keeps the pending job");
    }
}
