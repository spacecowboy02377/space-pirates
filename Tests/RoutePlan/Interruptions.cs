using System;
using System.Linq;
using Solar;

static partial class Checks {
    static void Repair() {
        var v = new Voyage(8); var b = v.Host; v.Sign(); v.Sail(v.First);
        v.Until(() => v.S.protection <= 0); b.Press("assist");
        Need(v.S.hold && v.W.Hit(v.S, Area.Hull, 8) != null, "manual repair scenario");
        b.Press("tab:1", "repair"); Need(v.H.walk != 0, "routing to real breach");
        var walk = b.See("auto-walk to breach");
        b.Press("mine"); Need(v.H.mine == v.First.id, "M starts before deployment");
        v.Until(() => v.H.job != 0); var working = b.See("deployment cancelled M");
        Check(walk.Mentor == "" && (!walk.Offers("Mine now") || v.H.mine != 0), "no mine order that auto-walk will immediately undo");
        Check(working.Mentor == "" && working.Pilot == "" && v.H.mine == 0, "deployment pre-empts ore");
        v.Until(() => v.W.Leaks(v.S) == 0);
        var fixedUp = b.See("sealed in cabin");
        Check(fixedUp.Mentor.StartsWith("1 ") && v.H.room == Room.Cabin && v.S.air < 100, "breach sealed, take helm");
        b.Press("gun:1"); var gun = b.See("battery"); b.Press("deck"); var eva = b.See("EVA");
        Check(gun.Mentor.StartsWith("1 ") && eva.Mentor == "" && eva.R.warning.Contains("EVA"), "station and EVA precedence");
        b.Press("helm"); v.Extract(v.First); b.Press("home"); v.Until(() => v.S.nav == 0);
        var damage = v.W.Hit(v.S, Area.Drive, 42);
        Need(v.S.mode == Mode.Drifting && damage != null, "drive disabled");
        var disabled = b.See("disabled at port");
        Check(disabled.Mentor == "" && disabled.Pilot == "", "no docking while disabled");
        b.Press("repair:" + damage.id); v.Until(() => v.S.mode == Mode.Sailing);
        var repaired = b.See("drive online, captain outside");
        b.Press("cabin", "helm"); var locked = b.See("port combat timer");
        Check(repaired.Mentor == "" && !repaired.Pilot.Contains("Dock now") && repaired.R.warning.Contains("EVA") &&
            locked.R.warning == "Port closed until combat ends" && locked.R.advice.Contains("combat") &&
            locked.Mentor == "" && locked.Pilot.Contains("locked"),
            "repaired host still respects suit and combat lock");
        v.Until(() => v.S.combat <= 0); var dock = b.See("lock ended"); b.Press("dock");
        Check(dock.Pilot.Contains("Dock now") && dock.Mentor.StartsWith("O ") && v.H.contract == 0 && v.S.air == 100, "successful serviced delivery after repairs");
    }
    static void RaidOre() {
        var v = new Voyage(9, raid: true); var b = v.Host; v.Sign(); b.Press("tab:1", "ore");
        var launch = b.See("signed Iron run during raid");
        Check(!launch.R.advice.StartsWith("T ") || !launch.Listed, "an explicit ore lock and active contract do not trigger a competing boarding order");
        v.Sail(v.First); v.Until(() => v.S.protection <= 0);
        var contested = b.See("AI competing during post-port grace, owner=" + v.First.owner);
        Check(v.First.owner == 0 || (!contested.Ore(v.First) && !contested.Mentor.StartsWith("M ")), "AI-owned iron not recommended for cutting");

        // With a pre-existing job there is no post-port grace. The raider sees
        // the player and stays on watch rather than getting a head start on ore.
        v = new Voyage(9, raid: true, existing: 1); b = v.Host; b.Press("tab:1", "ore");
        v.Sail(v.First);
        var arrival = b.See("raid, at iron");
        Check(!arrival.R.advice.StartsWith("T ") || !arrival.Offers("Mine now"), "do not simultaneously order targeting a rival and mining");
        v.Extract(v.First); var full = b.See("raid with earned delivery");
        b.Press("home"); var home = b.See("raid, home course active");
        Check(!full.R.advice.StartsWith("T ") && !home.R.advice.StartsWith("T "), "do not push a fresh fight over an earned delivery");
        v.Until(() => v.S.nav == 0); var atPort = b.See("can collect now");
        if (v.S.combat == 0) {
            b.Press("dock");
            Check(!atPort.R.advice.StartsWith("T ") && v.H.contract == 0, "dock when eligible instead of targeting a rival");
        } else Check(!atPort.Pilot.Contains("Dock now"), "no docking while combat locked");
    }
    static void RaidPrize() {
        var v = new Voyage(10, raid: true, existing: 3); var b = v.Host;
        var t = v.W.Find(b.Ui.View().locked);
        b.Press("area:4"); var aim = b.See("prize contract"); b.Press("primary");
        v.Until(() => t.mode == Mode.Drifting, 90); var close = b.See("lance disabled hostile");
        b.Press("course"); v.Until(() => v.W.CanBoard(v.S, t), 480);
        var board = b.See("boarding window"); b.Press("board"); var aboard = b.See("aboard");
        Check(aim.Mentor.StartsWith("Space ") && close.Mentor.StartsWith("Enter ") && board.Mentor.StartsWith("B ") &&
              aboard.Mentor.StartsWith("F ") && new[] {aim,close,board,aboard}.All(a => a.Pilot == ""), "prize raid: no ore distraction during disable, approach or boarding");
        for (int i = 0; i < 210 && t.mode != Mode.Surrendered; i++) {
            if (v.H.delay <= 0) b.Press("sidearm");
            v.Tick();
        }
        Need(t.mode == Mode.Surrendered && b.See().Mentor == "", "surrender");
        b.Press("accept"); var captured = b.See("prize accepted"); b.Press("appoint", "tab:6");
        var assigned = b.See("prize assigned");
        Check(v.H.progress > 0 && captured.Mentor == "" && assigned.Mentor == "" && assigned.Offers("Anchorage /") && t.leader == v.S.id,
              "after successful prize the mentor stands down and navigator requests collection");
    }
    // Fault injection only: the production belt does not normally seed these anomalies.
    static void DeadRock() {
        var v = new Voyage(11); v.Sign(); var b = v.Host; var n = v.First;
        n.worth = 0; b.Press("tab:1"); b.Select(n.id); var empty = b.See("fixture: zero worth");
        v.Sail(n); var at = b.See("zero-value rock in reach"); v.Extract(n);
        Console.WriteLine($"  zero-value cut: cargo={v.S.cargo}, contract progress={v.H.progress}");
        Check(!empty.Mentor.StartsWith("Enter") && !at.Mentor.StartsWith("M ") && !empty.Ore(n) && !at.Ore(n), "do not point at a worthless rock");
        var f = new Voyage(); f.Sign(); var rock = f.First;
        rock.p = rock.p.Unit() * (Orbit.Floor - 120); f.Host.Press("tab:1"); f.Host.Select(rock.id);
        var bad = f.Host.See("fixture: below flight floor"); f.Host.Press("course"); f.Tick(1800);
        var stalled = f.Host.See("after 60s at minimum altitude");
        Console.WriteLine($"  radius={f.S.p.Length():F1}, floor={Orbit.Floor}, height gap={stalled.R.height:F1}");
        Check(!bad.Mentor.StartsWith("Enter") && !stalled.Mentor.Contains("pilot") && !bad.Ore(rock), "mentor excludes out-of-shell deposits that the navigator rejects");
    }
}
