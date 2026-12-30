using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Solar;
using static Program;

// One owner thread as required by Wire. 60 Hz polling, 30 Hz host, 10 Hz input
// per hand and two overlapping 50 Hz PTT streams. Only the host advances time.
sealed class Sailing
{
    readonly Loopback net;
    readonly GameSession host;
    internal readonly Traffic Log;
    readonly short[] pcm = new short[VoicePacket.SamplesPerPacket];
    readonly Samples stepMs = new(), intervalMs = new(), latenessMs = new(), pollMs = new();
    readonly List<object> windows = new();
    int played, late, longSteps, sequence;
    double elapsedMs;

    internal Sailing(Loopback net)
    {
        this.net = net;
        host = net.Host;
        Log = new Traffic(net);
    }

    void Order(GameSession player, Order command)
    {
        Need(player.Input(command), "Unable to submit " + command.op);
        if (!player.Hosting) Log.SentCommands++;
    }

    void Move(GameSession player, int index)
    {
        var h = player.Self;
        if (h.name == "Gold1" || h.name == "Gold2") Battle(player, index);
        bool captain = h.rank == 2;
        float sign = ((index / 13 + h.id) % 2 == 0) ? 1 : -1;
        float thrust = index < 10 ? (player.Hosting ? .45f : -.15f) : 0;
        var move = new Order { op = "move", x = sign * (captain ? .06f : .4f), z = captain ? thrust : sign * .75f };
        Order(player, move);
        if (captain && index == 30) Order(player, new Order { op = "brake" });
    }

    // Protection runs out at six seconds. The lookout marks the rival
    // and a different client fires from a port battery, then both dismount.
    void Battle(GameSession player, int index)
    {
        bool gunner = player.Self.name == "Gold1";
        if (index == 60)
            Order(player, new Order { op = "room", n = (int)(gunner ? Room.Gun : Room.Lookout) });
        if (index == (gunner ? 63 : 62))
        {
            int target = player.State.ships.Single(s => s.id != player.Vessel.id).id;
            Order(player, new Order { op = gunner ? "fire" : "spot", n = target, m = (int)Area.Hull });
        }
        if (index == 74) Order(player, new Order { op = "room", n = (int)Room.Cabin });
    }

    void Talk(Guest g)
    {
        // Generated nonmusical test pattern. The first sample is literal in ADPCM
        // and distinguishes successive blocks; no capture device or playback.
        pcm[0] = (short)++sequence;
        for (int i = 1; i < pcm.Length; ++i) pcm[i] = (short)(((17*i + g.Game.Id*13 + sequence) % 83 - 41) * 63);
        g.Game.Talk(VoicePacket.Encode(pcm));
        Log.SentVoice++;
    }

    static void Pace(Stopwatch clock, int step)
    {
        double target = (step + 1) * 1000.0 / 60;
        while (true)
        {
            double left = target - clock.Elapsed.TotalMilliseconds;
            if (left <= 0) return;
            if (left > 1.1) Thread.Sleep(Math.Max(1, (int)left - 1));
            else Thread.SpinWait(64);
        }
    }

    // Same 60 Hz scheduler, no socket work or simulation. The OS may wake a
    // millisecond sleep much later; don't attribute that quantization to TCP.
    internal static object IdleSpacing()
    {
        var samples = new Samples();
        var clock = Stopwatch.StartNew();
        double last = 0;
        for (int step = 0; step < 180; ++step)
        {
            Pace(clock, step);
            if ((step & 1) == 0) continue;
            double now = clock.Elapsed.TotalMilliseconds;
            if (last != 0) samples.Add(now - last);
            last = now;
        }
        return samples.Stats();
    }

    internal void Run(string label, int seconds)
    {
        Need(played + seconds <= 40 && seconds > 0, "Invalid window length");
        var gold = net.Guests.Where(g => g.Game.Self.ship == host.Vessel.id).ToArray();
        var red = net.Guests.Where(g => g.Game.Self.ship != host.Vessel.id && g.Game.Self.rank != 2).ToArray();
        int at = host.State.frame, count = Log.Snapshot.Count, commands = Log.Command.Count;
        long bytes = host.BytesSent, delivered = (long)Log.Snapshot.Total;
        Need(at % 3 == 0 && gold.Length > 0 && red.Length > 0, "Not ready for sailing");
        Log.Start();
        var clock = Stopwatch.StartNew();
        double previous = 0;
        for (int step = 0; step < seconds * 60; ++step)
        {
            Pace(clock, step);
            int second = played + step / 60;
            if (step % 6 == 0)
            {
                int index = played * 10 + step / 6;
                Move(host, index);
                foreach (var g in net.Guests) Move(g.Game, index);
            }
            if ((step + 1) * 50 / 60 != step * 50 / 60)
            {
                Talk(gold[second % gold.Length]);
                Talk(red[second % red.Length]);
            }
            long begin = Stopwatch.GetTimestamp();
            net.Poll();
            pollMs.Add(Traffic.Ms(begin));
            if ((step & 1) == 0) continue;
            double now = clock.Elapsed.TotalMilliseconds;
            double behind = now - (step + 1) * 1000.0 / 60;
            if (previous != 0) intervalMs.Add(now - previous);
            previous = now;
            latenessMs.Add(behind);
            if (behind > 1000.0 / 30) late++;
            begin = Stopwatch.GetTimestamp();
            host.Tick();
            double cost = Traffic.Ms(begin);
            stepMs.Add(cost);
            if (cost > 1000.0 / 30) longSteps++;
        }
        double duration = clock.Elapsed.TotalMilliseconds;
        Log.Finish(seconds);
        Need(host.State.frame == at + seconds * 30, "Host clock skipped ticks");
        Need(host.BytesSent - bytes == (long)Log.Snapshot.Total - delivered, "Snapshot byte count mismatch");
        windows.Add(new { label, humans = net.Guests.Count + 1, start = at, end = host.State.frame,
            wallMs = Math.Round(duration, 2), commands = Log.Command.Count - commands,
            deliveredFrames = Log.Snapshot.Count - count, snapshotBytes = host.BytesSent - bytes });
        played += seconds;
        elapsedMs += duration;
    }

    internal object Report() => new {
        windows, ticks = stepMs.Count, wallMs = Math.Round(elapsedMs, 2), hz = Math.Round(stepMs.Count * 1000 / elapsedMs, 3),
        hostTickMs = stepMs.Stats(), tickSpacingMs = intervalMs.Stats(), startLatenessMs = latenessMs.Stats(),
        allPeersPollMs = pollMs.Stats(), startsOverOneTickLate = late, ticksOverBudget = longSteps,
        snapshotIntervalMs = Log.SnapshotGap.Stats(), enqueueToAppliedMs = Log.Delivery.Stats(),
        commandToHostMs = Log.UplinkMs.Stats(), voiceToListenerMs = Log.VoiceMs.Stats(),
        frameAgeAtApply = Log.FrameAge.Stats(), maxPendingFrames = Log.MaxPending,
        receivedPayloadBytes = new { snapshots = Log.Snapshot.Stats(), orders = Log.Command.Stats(),
            voice = Log.Voice.Stats(), heard = Log.Relay.Stats(), snapshotTotal = (long)Log.Snapshot.Total },
        snapshots = new { expected = Log.ExpectedSnapshots, applied = Log.Snapshot.Count, fullWorldComparisons = Log.SnapshotChecks,
            withProjectile = Log.ShotsSeen, observersOfShot = Log.SawProjectile.Count },
        commands = new { submitted = Log.SentCommands, received = Log.Command.Count },
        voice = new { speakers = Log.Speakers.Count, uplink = Log.SentVoice, eligible = Log.ExpectedVoices,
            heard = Log.Voices, atHost = Log.LocalVoices, crossShip = Log.CrossShip, beyondRangeExcluded = Log.FarPairs }
    };
}
