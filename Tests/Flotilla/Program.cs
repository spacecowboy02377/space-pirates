using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Solar;

static class Program
{
    internal static void Need(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    static int Main(string[] args)
    {
        try
        {
            if (args.SequenceEqual(new[] { "--resume-steering" }))
            {
                ResumeSteering.Run();
                Console.WriteLine("PASS manual helm has neutral steering on resume");
                return 0;
            }
            Need(args.Length == 0, "Usage: Flotilla [--resume-steering]");
            Console.WriteLine(JsonSerializer.Serialize(Swarm(), new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("FAIL " + e.Message);
            return 1;
        }
    }

    static object Swarm()
    {
        var idleTickSpacingMs = Sailing.IdleSpacing();
        var clock = Stopwatch.StartNew();
        long allocated = GC.GetTotalAllocatedBytes();
        using var fleet = new Loopback();
        var host = fleet.Host;
        for (int i = 1; i <= 11; ++i) fleet.Join("Gold" + i, -1);
        var enemy = fleet.Join("Red", 0);
        int rival = enemy.Game.Vessel.id;
        for (int i = 1; i <= 3; ++i) fleet.Join("Red" + i, rival);
        fleet.Sync();
        var world = host.State;
        var sail = new Sailing(fleet);
        var log = sail.Log;
        var turnover = new Turnover(fleet, sail, rival);
        turnover.Full();
        turnover.RejectExtra();
        int start = world.frame;
        var first = fleet.Guests[0].Game;
        sail.Run("launch", 2);
        Need(world.frame - start == 60 && fleet.Guests.All(g => g.Game.State.frame == world.frame), "No 30 Hz sailing with live TCP snapshots");
        Need(first.Self.z != 0 && host.Vessel.p.z > 0 && first.State.Find(rival).p.z < 0, "Movement never reached both vessels and a remote hand");
        Need(log.LocalVoices >= 100 && log.CrossShip > 0 && log.FarPairs > 0, "Did not cross the voice threshold while sailing");
        sail.Run("broadside", 6);
        Need(log.SawProjectile.Count == host.Connections && fleet.Guests.All(g => g.Game.State.holes.Any(h => h.ship == rival)),
             "No replicated player-fired projectile and rival breach");
        for (int round = 1; round <= 3; ++round)
        {
            turnover.Cycle(fleet.Guests.Single(g => g.Name == "Gold" + round), round);
            var skipper = fleet.Guests.Single(g => g.Game.Id == world.Captain(rival).id);
            turnover.Cycle(skipper, round);
            Need(world.Captain(rival).id != skipper.Game.Id && world.Player(skipper.Game.Id)?.rank == 1,
                 "Rival officer must succeed the captain and the old captain must resume as officer");
            sail.Run("restored " + round, 2);
        }
        Need(turnover.Resumes == 6 && turnover.Handovers == 3 && turnover.Rejections == 4 && turnover.HelmDenials == 3,
             "Turnover coverage incomplete");
        turnover.Full();
        Need(fleet.Left == fleet.IntentionalLeaves && fleet.Joined - fleet.Left == host.Connections,
             "Unexpected drop or dangling authenticated connection");
        Need(fleet.Denied == turnover.Rejections + turnover.HelmDenials, "Unexpected denial");
        using var process = Process.GetCurrentProcess();
        return new {
            status = "PASS", runtime = RuntimeInformation.FrameworkDescription,
            environment = RuntimeInformation.OSDescription, transport = "IPv4 loopback TCP, ephemeral listener, one owner thread",
            scenarioWallMs = Math.Round(clock.Elapsed.TotalMilliseconds, 2), finalFrame = world.frame, idleTickSpacingMs,
            roster = new { flagHumans = world.Count(host.Vessel.id), rivalHumans = world.Count(rival),
                remoteHumans = host.Connections, botHands = world.people.Count(p => p.bot), wireJoins = fleet.Joined, plannedLeaves = fleet.IntentionalLeaves },
            turnover = turnover.Report(), timed = sail.Report(),
            badOutcomes = new { unexpectedLeaves = fleet.Left - fleet.IntentionalLeaves,
                unexpectedDenials = fleet.Denied - turnover.Rejections - turnover.HelmDenials,
                missingSnapshots = log.ExpectedSnapshots - log.Snapshot.Count, missingCommands = log.SentCommands - log.Command.Count,
                missingVoiceUplinks = log.SentVoice - log.Voice.Count, undeliveredEligibleVoice = log.ExpectedVoices - log.Voices },
            memory = new { peakProcessWorkingSetBytes = process.PeakWorkingSet64, managedAllocatedBytes = GC.GetTotalAllocatedBytes() - allocated,
                endManagedHeapBytes = GC.GetTotalMemory(false) }
        };
    }
}
