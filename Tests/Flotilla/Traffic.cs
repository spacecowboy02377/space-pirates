using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Solar;
using static Program;

// Fixed-duration trials; refuse to retain an unbounded trace even if the driver changes.
sealed class Samples
{
    readonly List<double> data = new List<double>();
    internal int Count => data.Count;
    internal double Total { get; private set; }
    internal void Add(double value)
    {
        Need(Count < 65536 && double.IsFinite(value), "Invalid or overflowing sample series");
        data.Add(value);
        Total += value;
    }
    internal object Stats()
    {
        if (Count == 0) return new { n = 0 };
        data.Sort();
        double Q(double p) => Math.Round(data[(int)Math.Ceiling(p * Count) - 1], 3);
        return new { n = Count, min = Math.Round(data[0], 3), mean = Math.Round(Total / Count, 3),
                     p50 = Q(.5), p95 = Q(.95), p99 = Q(.99), max = Q(1) };
    }
}

sealed class Traffic
{
    readonly Loopback net;
    readonly Dictionary<int, Guest> links = new Dictionary<int, Guest>();
    readonly Dictionary<int, Queue<(int frame, byte[] packet, long time)>> pending = new();
    readonly Dictionary<int, Queue<(byte[] packet, long time)>> upstream = new();
    readonly Dictionary<int, Queue<(int id, byte[] packet, long time)>> audible = new();
    readonly Dictionary<int, (int frame, long time)> previous = new();
    readonly Dictionary<int, int> moves = new();
    internal readonly Samples Snapshot = new(), Command = new(), Voice = new(), Relay = new();
    internal readonly Samples SnapshotGap = new(), Delivery = new(), FrameAge = new();
    internal readonly Samples UplinkMs = new(), VoiceMs = new();
    internal int ExpectedVoices, Voices, CrossShip, FarPairs, LocalVoices, ShotsSeen, MaxPending;
    internal int SentCommands, SentVoice, ExpectedSnapshots, SnapshotChecks;
    internal readonly HashSet<int> Speakers = new(), SawProjectile = new();
    internal Traffic(Loopback net) => this.net = net;
    internal static double Ms(long since) => Stopwatch.GetElapsedTime(since).TotalMilliseconds;

    internal void Start()
    {
        links.Clear(); pending.Clear(); upstream.Clear(); audible.Clear(); previous.Clear(); moves.Clear();
        audible.Add(net.Host.Id, new());
        foreach (var g in net.Guests)
        {
            int peer = g.Socket.PeerId;
            links.Add(peer, g);
            pending.Add(peer, new());
            upstream.Add(peer, new());
            previous.Add(peer, (g.Game.State.frame, 0));
            audible.Add(g.Game.Id, new());
            moves.Add(peer, 0);
        }
        net.Watch = this;
    }

    internal void Submitted(Guest g, byte[] body)
    {
        var queue = upstream[g.Socket.PeerId];
        Need(queue.Count < 128, "Client uplink behind by 128 messages");
        queue.Enqueue((body, Stopwatch.GetTimestamp()));
    }

    // Observe the bytes entering the real host and the independent eligibility
    // oracle at dispatch time, not a stale client position at send time.
    internal void Received(int peer, byte[] body)
    {
        var sent = upstream[peer].Dequeue();
        Need(body.AsSpan().SequenceEqual(sent.packet), "Corrupt or reordered client command/voice");
        if (body[0] == Codec.Run)
        {
            UplinkMs.Add(Ms(sent.time));
            Command.Add(body.Length);
            moves[peer]++;
            return;
        }
        Need(body[0] == Codec.Voice && VoicePacket.Valid(body), "Unexpected uplink or invalid ADPCM block");
        Voice.Add(body.Length);
        int id = links[peer].Game.Id;
        Speakers.Add(id);
        var w = net.Host.State;
        var talker = w.Player(id);
        Need(!talker.bot && talker.hp > 0, "Unexpected bot or dead talker");
        var origin = w.Position(talker);
        foreach (var entry in audible)
        {
            if (entry.Key == id) continue;
            var h = w.Player(entry.Key);
            Need(!h.bot && h.hp > 0 && h.room != Room.Market, "Unexpected listener state");
            if (V.Distance(origin, w.Position(h)) > 54) { FarPairs++; continue; }
            Need(entry.Value.Count < 128, "Voice behind by 128 blocks");
            entry.Value.Enqueue((id, body, sent.time));
            ExpectedVoices++;
        }
    }

    internal void Heard(int listener, int speaker, byte[] data, float gain, float pan)
    {
        var queue = audible[listener];
        Need(listener != speaker && queue.Count != 0, "Self echo or unexpected out-of-range voice");
        var expect = queue.Dequeue();
        VoiceMs.Add(Ms(expect.time));
        Need(speaker == expect.id && data.AsSpan().SequenceEqual(expect.packet), "Wrong voice, speaker or order");
        Need(gain > 0 && gain <= 1 && pan >= -1 && pan <= 1 && VoicePacket.Decode(data)?.Length == VoicePacket.SamplesPerPacket,
             "Invalid voice spatialization or decode");
        Voices++;
        var w = net.Host.State;
        if (listener == net.Host.Id) LocalVoices++;
        if (w.Player(speaker).ship != w.Player(listener).ship) CrossShip++;
    }

    internal void Sent(int peer, byte[] body)
    {
        if (body[0] != Codec.Frame) return;
        var queue = pending[peer];
        Need(queue.Count < 16 && body.Length <= Wire.MaxPayload, "Excess snapshot size or backlog");
        queue.Enqueue((net.Host.State.frame, body, Stopwatch.GetTimestamp()));
        MaxPending = Math.Max(MaxPending, queue.Count);
    }

    internal void Applied(Guest guest, byte[] body)
    {
        if (body[0] == Codec.Heard) { Relay.Add(body.Length); return; }
        if (body[0] != Codec.Frame) throw new InvalidOperationException(guest.Name + ": unexpected response " + guest.Game.Notice);
        int peer = guest.Socket.PeerId;
        var expected = pending[peer].Dequeue();
        var last = previous[peer];
        var state = guest.Game.State;
        Need(body.AsSpan().SequenceEqual(expected.packet), "Snapshot payload mismatch");
        Need(guest.Game.Self != null && state.frame == expected.frame && state.frame == last.frame + 3,
            "Missing, rejected, duplicate or regressing snapshot");
        Snapshot.Add(body.Length);
        if (last.time != 0) SnapshotGap.Add(Ms(last.time));
        Delivery.Add(Ms(expected.time));
        FrameAge.Add(net.Host.State.frame - state.frame);
        previous[peer] = (state.frame, Stopwatch.GetTimestamp());
        if (state.shots.Count > 0) { ShotsSeen++; SawProjectile.Add(guest.Game.Id); }
    }

    internal void Finish(int seconds)
    {
        ExpectedSnapshots += seconds * 10 * links.Count;
        net.Await(() => Snapshot.Count >= ExpectedSnapshots && Voice.Count >= SentVoice && Command.Count >= SentCommands
            && Voices >= ExpectedVoices, "drain commands, PTT and frames");
        net.Watch = null;
        Need(Snapshot.Count == ExpectedSnapshots && Voice.Count == SentVoice && Command.Count == SentCommands
            && Voices == ExpectedVoices && Relay.Count + LocalVoices == Voices, "Delivery counts diverged");
        Need(upstream.Values.All(q => q.Count == 0) && pending.Values.All(q => q.Count == 0) && audible.Values.All(q => q.Count == 0),
            "Traffic still awaiting delivery at a window boundary");
        Need(moves.Values.All(n => n >= seconds * 10), "Inactive remote input stream");
        Need(net.Host.State.people.Where(h => !h.bot).All(h => h.until > net.Host.State.frame && h.axes.Length() > 0),
            "Not every active hand applied its final movement command");
        var truth = Codec.Print(net.Host.State);
        foreach (var g in links.Values)
        {
            Need(Codec.Print(g.Game.State) == truth, "World diverged on " + g.Name);
            SnapshotChecks++;
        }
    }
}
