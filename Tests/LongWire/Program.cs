using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Solar;
using static Check;

static class Program
{
    static void Trace(StringBuilder csv, int rtt, Motion.Sample[] samples)
    {
        for (int i = 1; i < samples.Length; ++i)
        {
            var row = samples[i];
            if (row.Time is < 17400 or > 24300) continue;
            var prior = samples[i - 1];
            double Error(V v) => Metres(V.Distance(row.Host, v));
            double Step(V a, V b) => Metres(V.Distance(a, b));
            csv.AppendLine(FormattableString.Invariant($"{rtt},{Ms(row.Time)},{row.Time / 100},{row.Frame},{Ms(row.Time - row.Frame * 100)},{Error(row.Raw)},{Error(row.Unity)},{Error(row.Flight)},{Step(prior.Unity, row.Unity)},{Step(prior.Flight, row.Flight)},{Step(prior.Limited, row.Limited)},{row.Snap}"));
        }
    }

    static int Reproduce()
    {
        var link = new Link(new Profile(0, 34), false);
        link.Run(2, f => {
            if (f == 6) { link.Ui.Press("gun"); link.Ui.Press("kind:2"); }
            if (f is 30 or 42) link.Ui.Press("primary");
        }, f => {
            if (f == 42) That(link.Peer.Notice == "Reloading" && link.Peer.Vessel.ammo == 69,
                              "expected one denial and one round spent");
        });
        var peer = link.Peer;
        That(peer.Self.delay == 0 && link.Denials == 1, "ready check not reached");
        Console.WriteLine($"frame={peer.State.frame} delay={peer.Self.delay} rounds={peer.Vessel.ammo} notice='{peer.Notice}'");
        return peer.Notice == "Reloading" ? 1 : 0;
    }

    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 2 && args[1] == "--repro") return Reproduce();
            That(args.Length == 1, "usage: python -B Tests/LongWire/run.py [--repro]");
            Motion.Sample[] zero = null;
            var rows = new List<object>();
            var csv = new StringBuilder("rtt_ms,time_ms,host_frame,peer_frame,age_ms,raw_error_m,unity_error_m,flight_error_m,unity_step_m,flight_step_m,candidate_step_m,unity_snap").AppendLine();
            foreach (int rtt in new[] { 0, 60, 140, 300 })
            foreach (int seed in new[] { 34, 73, 101, 127, 251, 503, 757, 997 })
            {
                if (rtt == 0 && seed != 34) continue;
                if (seed == 34) Console.WriteLine($"Testing RTT {rtt} ms");
                var p = new Profile(rtt, seed);
                var clean = Motion.Sail(p, out var sailing, zero);
                zero ??= clean;
                var held = Motion.Sail(p with { GapMs = 6000 }, out var recovery, clean);
                if (seed == 34) Trace(csv, rtt, held);
                var battle = Battle.Run(p);
                var salvo = Battle.Run(p with { GapMs = 6000 });
                var inFlight = Battle.Run(p with { GapMs = rtt == 300 ? 6600 : 6500 });
                var repair = Battle.Run(p with { GapMs = 17500 });
                rows.Add(new { rtt, seed, jitter = p.Spread, sailing, recovery, battle, salvo, inFlight, repair });
            }
            File.WriteAllText(Path.Combine(args[0], "recovery-seed34.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(args[0], "results.json"), JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 2; }
    }
}
