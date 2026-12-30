using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Solar;

static partial class Succession {
    sealed class Regression : Exception {
        public Regression(string why) : base(why) { }
    }
    static void Check(bool ok, string why) { if (!ok) throw new Regression(why); }
    static void Near(float actual, float expected, string field) => Check(MathF.Abs(actual - expected) < .002f, $"{field} expected={expected} got={actual}");
    static int Main(string[] args) {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var cases = new Dictionary<string, Func<string>> {
            ["loyal-control"] = () => Rejoin(false),
            ["hostile-resume"] = () => Rejoin(true),
            ["selected-deck"] = AimAcrossHatch,
            ["armed-demotion"] = () => Armoury(false),
            ["lookout-hud"] = () => Armoury(true),
            ["officer-aboard"] = () => Obedience(false),
            ["ordered-aboard"] = () => Obedience(true),
            ["loss-rescue"] = () => LossAndRecovery(true),
            ["loss-relaunch"] = () => LossAndRecovery(false),
            ["two-captives"] = TwoCaptives,
            ["coup-ordered"] = () => PrizeCoup(false),
            ["coup-deserter"] = () => PrizeCoup(true),
            ["victory-boarding"] = BoardingVictory,
            ["victory-fresh"] = () => GunneryVictory(false),
            ["victory-recrewed"] = () => GunneryVictory(true)
        };
        foreach (int size in Enumerable.Range(3, 10)) {
            cases.Add($"hold-{size}", () => HomeFight(size, true));
            cases.Add($"coup-{size}", () => HomeFight(size, false));
        }
        if (args.Except(cases.Keys).Any()) {
            Console.Error.WriteLine("Available: " + string.Join(" ", cases.Keys));
            return 2;
        }
        int passed = 0, failed = 0, errors = 0;
        foreach (var entry in cases.Where(c => args.Length == 0 || args.Contains(c.Key))) {
            try {
                var detail = entry.Value();
                Console.WriteLine($"PASS {entry.Key}: {detail}");
                passed++;
            } catch (Regression e) {
                Console.WriteLine($"FAIL {entry.Key}: {e.Message}");
                failed++;
            } catch (Exception e) {
                Console.WriteLine($"ERROR {entry.Key}: {e}");
                errors++;
            }
        }
        Console.WriteLine($"{passed + failed + errors} scenarios: {passed} passed, {failed} failed, {errors} errors.");
        return errors > 0 ? 2 : failed > 0 ? 1 : 0;
    }
}
