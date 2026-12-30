using System;
using System.Linq;
using Solar;

static partial class Checks {
    static Ship RivalAt(Voyage v, Bridge rival, Deposit n) {
        var target = v.W.Find(rival.S.id);
        rival.Select(n.id); rival.Press("course");
        Need(target.nav == n.id, "rival course");
        v.Until(() => target.nav == 0 && target.v.Length() <= 8, 5400);
        v.Tick(6);
        Need(V.Distance(n.p, target.p) <= 54, "rival at ore");
        return target;
    }
    static void Contested() {
        var v = new Voyage(6, shared: true); var b = v.Host; v.Sign(); var n = v.First;
        var rival = v.Join(rival: true);
        var ship = RivalAt(v, rival, n);
        b.Talk(); Check(rival.Heard == 0, "out-of-range host not heard");
        b.Press("tab:1"); b.Select(n.id); b.Press("course"); v.Tick(3);
        rival.Press("mine"); v.Tick(3);
        Need(n.owner == ship.id, "actual rival claim");
        var claimed = b.See("rival claimed the plotted rock");
        Check(claimed.Mentor == "" && !claimed.Ore(n), "shared mentor quiet and navigator skips occupied node");
        v.Until(() => v.S.nav == 0 && v.S.v.Length() <= 8); v.Tick(6);
        var close = b.See("pilot stopped at occupied rock");
        b.Talk(); rival.Talk();
        Console.WriteLine($"  separation={V.Distance(v.W.Position(v.H),v.W.Position(v.W.Player(rival.H.id))):F1}m; host heard={b.Heard}; rival heard={rival.Heard}");
        Check(rival.Speaker == v.H.id && b.Speaker == rival.H.id && b.See().Pilot == close.Pilot,
            "real VoicePacket relay both ways while in range does not change advice");
        b.Press("ore");
        int automatic = b.Ui.Target;
        Check(automatic != n.id && v.W.nodes.Any(x => x.id == automatic && x.cool <= 0 && !x.ClaimedByOther(v.S)),
            "N skips the claimed rock and selects a free one");
        // Deliberately restore the original plotted lock: the next assertions concern its claim and depletion.
        b.Select(n.id); int before = b.Game.NoticeId; b.Ui.Press("mine");
        Need(n.owner == ship.id && b.Game.NoticeId > before && v.H.mine == 0, "competing cut refused");
        Console.WriteLine($"  N locked #{automatic}, deliberate M at #{b.Ui.Target}: {b.Game.Notice}");
        Check(claimed.R.details.Contains("claim", StringComparison.OrdinalIgnoreCase) ||
              claimed.R.warning.Contains("claim", StringComparison.OrdinalIgnoreCase) || claimed.Pilot.Contains("claim", StringComparison.OrdinalIgnoreCase),
            "pilot or chart flags a contested course before sailing to an unusable lock");
        v.Until(() => n.cool > 0); v.Tick(3);
        var empty = b.See("rival emptied lock; " + b.Ui.View().details);
        Check(!empty.Ore(n) && empty.Mentor == "" && !v.W.Destination(v.S, n.id, out _, out _), "cooldown excluded by both navigator and course");
        Check(empty.R.spent && !empty.R.items.Any(row => row.key == "target:" + n.id || row.key.StartsWith("course:")), "spent deposit and stale course disappear from chart");
        v.Leave(rival); v.Tick(3); var solo = b.See("last rival left, caretaker armed");
        Check(!solo.Mentor.StartsWith("Enter") && !solo.Mentor.StartsWith("M ") && !solo.Ore(n), "no new direct order for the depleted lock after departure");
        b.Select(v.Second.id); var advice = b.See("new destination in hostile coverage");
        Check(advice.Risk && !advice.ShowsLesson, "private host does not surface the raw solo prompt after a guest leaves");
        v.Until(() => v.W.shots.Any(shot => shot.owner == ship.id && shot.target == v.S.id), 1200);
        var underFire = b.See("caretaker actually fired");
        Check(underFire.Offers("risk") && !underFire.ShowsLesson, "incoming fire risk visible instead of raw solo hint");
    }
    static void Protected() {
        var v = new Voyage(5, shared: true); var b = v.Host; v.Sign(); v.Until(() => v.S.protection <= 0);
        var rival = v.Join(rival: true); var enemy = v.W.Find(rival.S.id);
        Need(enemy.protection > 0 && rival.Ui.View().locked == v.S.id, "protected rival has clear host lock");
        b.Press("tab:1"); var exposed = b.See("rival has " + enemy.protection.ToString("F1") + "s spawn grace");
        rival.Press("primary");
        Need(v.W.shots.Any(x => x.kind == 4 && x.owner == enemy.id && x.target == v.S.id), "real hostile lance launched");
        v.Until(() => v.W.shots.Count == 0, 90);
        Console.WriteLine($"  rival fired from grace; host hull={v.S.hull:F0}, latest hit={v.S.lastHit}; attacker grace={enemy.protection}");
        Check(exposed.Offers("risk"), "a protected opponent who can immediately fire must count as a threat");
        Need(v.S.mode == Mode.Sailing && v.S.lastHit == enemy.id, "host actually hit");
        Check(b.See("after incoming lance").Risk, "hostile coverage reported after shot breaks grace");
        Need(v.W.Hit(enemy, Area.Drive, 42, v.S.id) != null && enemy.mode == Mode.Drifting, "drifting rival"); v.Tick(3);
        rival.Press("gun:1"); v.Tick(3);
        var drifting = b.See("drifting rival at starboard battery");
        rival.Press("primary");
        Need(v.W.shots.Any(x => x.owner == enemy.id && x.target == v.S.id && x.kind == 0), "drifter fired a cannon");
        Check(drifting.Offers("risk"), "disabled engines do not disable hostile batteries");
        v.Until(() => enemy.mode == Mode.Sailing, 1200);
        Check(b.See("rival drive repaired").Risk, "repaired rival still tracked");
        v.Until(() => v.W.Leaks(v.S) == 0); rival.Press("helm"); v.Tick(3);
        var restored = b.See("bot-sealed host"); b.Talk();
        Check(rival.Speaker == b.H.id && b.See().R.advice == restored.R.advice && restored.Risk,
            "repaired host can still be overheard without losing the threat warning");
    }
    static void GraceWindow() {
        var v = new Voyage(3, shared: true); var b = v.Host; var rival = v.Join(rival: true);
        var enemy = v.W.Find(rival.S.id); v.Until(() => enemy.protection == 0);
        v.Sign(); v.Sail(v.First); b.Press("tab:1");
        Need(v.S.protection > 0 && v.S.protection < v.First.duration, "grace ends during cut");
        var start = b.See($"{v.S.protection:F1}s immunity left before {v.First.duration}s cut");
        b.Press("mine"); v.Until(() => v.S.protection == 0); v.Tick(3);
        var later = b.See("grace expired during cut"); rival.Select(v.S.id); rival.Press("primary");
        Need(v.H.mine != 0 && v.W.shots.Any(x => x.owner == enemy.id && x.target == v.S.id), "live fire during cut");
        Check(start.Offers("risk") && later.Offers("risk"), "warn before a stationary cut outlasts own protection, not just after expiry");
    }
    static void RouteRisk() {
        var v = new Voyage(7, shared: true); v.Sign(); var b = v.Host; var rival = v.Join(rival: true);
        var n = v.Second; var enemy = RivalAt(v, rival, n);
        b.Select(n.id); b.Press("course");
        var a = b.See("enemy at #" + n.id + ", now plotted");
        Console.WriteLine($"  rival distances: host={V.Distance(v.S.p, enemy.p):F1}m, first iron={V.Distance(v.First.p, enemy.p):F1}m, plotted iron={V.Distance(n.p, enemy.p):F1}m");
        Need(v.S.nav == n.id && V.Distance(v.S.p, enemy.p) > 510 && enemy.protection == 0, "risk is ahead, not here");
        v.Until(() => V.Distance(v.S.p, enemy.p) < 400);
        var after = b.See("already inside range");
        rival.Select(v.S.id); rival.Press("primary");
        Need(v.W.shots.Any(x => x.owner == enemy.id && x.target == v.S.id), "plotted course entered a real firing solution");
        Check(a.Offers("risk"), "navigator evaluates hostile at actual destination before entering gun range");
        Check(after.Risk, "navigator detects current exposure");
    }
}
