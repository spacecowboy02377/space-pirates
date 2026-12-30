using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Text;

static partial class Race
{
    static readonly List<string> failures = new();
    static int assertions;
    static void Check(bool ok, string reason)
    {
        assertions++;
        if (!ok) throw new InvalidOperationException(reason);
    }
    static void Trace(string detail) => Console.WriteLine("  " + detail);

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
            return Replay(args, (ulong)Process.GetCurrentProcess().ProcessorAffinity.ToInt64());
        throw new PlatformNotSupportedException();
    }

    static int Replay(string[] args, ulong affinity)
    {
        Console.WriteLine($"Runtime {Environment.Version}; logical CPUs {Environment.ProcessorCount}; affinity 0x{affinity:x}");
        Check(Environment.Version.Major == 8 && Environment.ProcessorCount == 1 && BitOperations.PopCount(affinity) == 1,
              "use python -B run.py to pin the replay");
        var cases = new Dictionary<string, Action> {
            ["mixed-fight"] = MixedFight,
            ["full-watch"] = FullWatch,
            ["quick-entry"] = QuickEntry,
            ["same-frame"] = SameFrame,
            ["three-way"] = ThreeWay,
            ["release-order"] = ReleaseOrder,
            ["late-repair"] = LateRepair,
            ["overlap"] = OverlappingPads,
            ["occupied-E"] = OccupiedE,
            ["occupied-panel"] = OccupiedPanel,
            ["cycle"] = Cycle,
            ["stale-exit"] = StaleExit,
        };
        var selected = cases.Where(x => args.Length == 0 || args.Contains(x.Key)).ToArray();
        if (selected.Length == 0) { Console.Error.WriteLine("Unknown scenario"); return 2; }
        foreach (var (name, run) in selected)
        {
            try { run(); Console.WriteLine("PASS " + name); }
            catch (Exception error)
            {
                failures.Add(name);
                Console.WriteLine($"FAIL {name}: {error.Message}");
                Trace(error.StackTrace?.Split('\n').FirstOrDefault(line => !line.Contains("Race.Check("))?.Trim());
            }
        }
        Console.WriteLine($"{selected.Length - failures.Count}/{selected.Length} passed; {assertions} checks; " +
                          (failures.Count == 0 ? "no failures" : "failed: " + string.Join(", ", failures)));
        return failures.Count == 0 ? 0 : 1;
    }
}
