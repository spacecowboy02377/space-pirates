using System;
using Solar;

// Run under the bundled Mono runtime; no Unity native calls or synthetic GPU results.
static class ProbeContract
{
    static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    public static void Main()
    {
        var normal = System.Reflection.Assembly.LoadFrom("Assembly-CSharp.dll");
        Check(normal.GetType("Solar.FrameProbe") == null, "test entrypoint in production");
        Check(typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(typeof(FrameProbe)), "probe is not attachable");
        var samples = new ProbeSamples();
        Check(!samples.Add(default), "zero timing accepted");
        var timing = new UnityEngine.FrameTiming { frameStartTimestamp = 10, cpuFrameTime = 1, gpuFrameTime = 2 };
        Check(samples.Add(timing) && !samples.Add(timing), "repeated GPU sample");
        timing.frameStartTimestamp++;
        timing.gpuFrameTime = double.NaN;
        Check(!samples.Add(timing) && samples.gpuMs.Count == 1 && samples.cpuMs.Count == 1, "non-finite GPU sample");
        const string flag = "--solar-player-smoke";
        Check(!ProbeSequence.Requested(new[] { "Game.exe" }), "implicit activation");
        Check(!ProbeSequence.Requested(new[] { "Game.exe", flag + "=true" }), "prefix activation");
        Check(!ProbeSequence.Requested(new[] { "Game.exe", flag, flag }), "duplicate switch");
        Check(ProbeSequence.Requested(new[] { "Game.exe", flag, "-logFile", "log.txt" }), "missing opt-in");
        foreach (int design in new[] { 2, 5, 10, 24 })
        {
            var trip = new ProbeSequence(design);
            var session = trip.Session;
            Check(session.Vessel.design == design && session.Connections == 0 && session.Send == null, "not local");
            Check(session.Self.room == Room.Helm && !session.Vessel.docked, "not at the helm");
            for (int i = 0; i < ProbeSequence.Warmup; i++) trip.Advance();
            var start = session.Vessel.p;
            for (int i = 0; i < ProbeSequence.Settle + ProbeSequence.Samples; i++) trip.Advance();
            float metres = V.Distance(start, session.Vessel.p);
            Check(metres > 30 && session.Vessel.p.Finite() && session.Vessel.design == design, "stationary / wrong hull");
            Check(session.State.frame == ProbeSequence.Warmup + ProbeSequence.Settle + ProbeSequence.Samples, "bad tick count");
            Console.WriteLine($"  Simulation only: {design:00} {session.State.frame} ticks, {metres:F1} m between capture ticks");
        }
    }
}
