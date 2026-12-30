using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Solar;

sealed partial class Boarding {
    static int Main(string[] args) {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        bool strict = args.Contains("--strict");
        args = args.Where(a => a != "--strict").ToArray();
        var trials = new Dictionary<string, Func<string>> {
            ["weapons"] = Weapons,
            ["solo-first"] = () => new Boarding().Clash(Band.Captain, true, first: true),
            ["solo-second"] = () => new Boarding().Clash(Band.Captain, false),
            ["officer-alone"] = () => new Boarding().Clash(Band.Officer, false, fit: true),
            ["pair-staggered"] = () => new Boarding().Clash(Band.Pair, false, fit: true, plan: Plan.Relay),
            ["pair-stock"] = () => new Boarding().Clash(Band.Pair, true),
            ["pair-equipped"] = () => new Boarding().Clash(Band.Pair, true, fit: true),
            ["guard-solo"] = () => new Boarding().Clash(Band.Captain, false, guards: 1),
            ["guard-pair"] = () => new Boarding().Clash(Band.Pair, false, guards: 1, fit: true),
            ["guard-trio"] = () => new Boarding().Clash(Band.Trio, true, guards: 1, fit: true),
            ["guard-split"] = () => new Boarding().Clash(Band.Trio, false, guards: 1, fit: true, plan: Plan.Split),
            ["helm-pair"] = () => new Boarding().Clash(Band.Pair, true, fit: true, helm: true),
            ["helm-guard-solo"] = () => new Boarding().Clash(Band.Captain, false, guards: 1, fit: true, helm: true),
            ["helm-guard-pair"] = () => new Boarding().Clash(Band.Pair, false, guards: 1, fit: true, helm: true),
            ["helm-trio"] = () => new Boarding().Clash(Band.Trio, true, guards: 1, fit: true, helm: true),
            ["helm-command-stock"] = () => new Boarding().Clash(Band.Command, true, guards: 1, helm: true),
            ["helm-command"] = () => new Boarding().Clash(Band.Command, true, guards: 1, fit: true, helm: true),
            ["reach"] = () => new Boarding().Reach(),
            ["terms"] = () => new Boarding(peer: true).Terms(strict),
            ["watch-hold"] = () => new Boarding(botDesign: 10).Watch(false),
            ["watch-yield"] = () => new Boarding(botDesign: 5).Watch(true),
            ["watch-hand"] = () => new Boarding(botDesign: 5).Watch(true, hand: true),
            ["battery-lock"] = () => new Boarding(gunners: true).BatteryLock(),
            ["breach-cabin"] = () => new Boarding(gunners: true).EmptyCabin(),
            ["breach-steel"] = () => new Boarding(gunners: true).LastBreath(855, true),
            ["breach-vacuum"] = () => new Boarding(gunners: true).LastBreath(880, false),
            ["late-solo"] = () => Late(Band.Captain, false),
            ["late-pair"] = () => Late(Band.Pair, false),
            ["late-trio"] = () => Late(Band.Trio, true),
            ["late-command-stock"] = () => Late(Band.Command, true, fit: false),
            ["late-command"] = () => Late(Band.Command, true),
        };
        if (args.Except(trials.Keys).Any()) {
            Console.Error.WriteLine("Available trials: " + string.Join(" ", trials.Keys));
            return 2;
        }
        int count = 0, failed = 0;
        foreach (var trial in trials.Where(t => args.Length == 0 || args.Contains(t.Key))) {
            count++;
            try { Console.WriteLine($"PASS {trial.Key}: {trial.Value()}"); }
            catch (Exception e) { failed++; Console.WriteLine($"FAIL {trial.Key}: {e.Message}"); }
        }
        Console.WriteLine($"{count-failed}/{count} passed");
        return failed == 0 ? 0 : 1;
    }

    static string Weapons() {
        var m = new Boarding();
        m.Disable();
        var a = m.A; var b = m.B;
        m.Board(a[0]); m.Board(a[1]); m.Board(a[3]);
        m.Near(m.Range(a[0], b[0]), 14, "boarding point to helm");
        m.No(a[0], "strike", b[0].id);
        m.No(a[3], "strike", b[0].id, k: 1);
        m.No(a[0], "strike", b[1].id, k: 1);
        m.Hit(a[0], b[0], true, 49.6f);
        m.Hit(a[1], b[0], true, 32);
        m.Post(b[0], Room.Deck);
        m.Near(m.Range(a[0], b[0]), 4, "boarding point to weather deck centre");
        m.Hit(a[3], b[0], false, 43);
        m.Tick(20);
        m.No(a[0], "strike", b[0].id);
        m.Tick(1);
        m.Hit(a[0], b[0], false, 66.65f);
        m.Hit(a[1], b[0], false, 43);
        m.Tick(3);
        m.No(a[3], "strike", b[0].id);
        m.Tick(1);
        m.Hit(a[3], b[0], false, 43);
        m.Check(m.Target.mode == Mode.Surrendered && a[3].kills == 1, "deckhand finisher not counted");
        return $"ships={V.Distance(m.Home.p,m.Target.p):F2}m; 14m helm, 4m deck. Captain 49.60/66.65, officer 32/43, hand -/43 (pistol/blade); recovery 21/25 ticks";
    }
}
