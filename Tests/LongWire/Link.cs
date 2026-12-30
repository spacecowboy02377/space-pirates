using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static Check;

static class Check
{
    public static void That(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
    public static double Ms(int units) => Math.Round(units / 3d, 3);
    public static double Metres(float distance) => Math.Round(distance, 3);
    public static double P95(IEnumerable<double> values)
    {
        var ordered = values.Order().ToArray();
        return ordered[(int)Math.Ceiling(.95 * ordered.Length) - 1];
    }
}

// One unit = 1/3000 s: no cumulative rounding of 30 Hz, 60 Hz or whole milliseconds.
record Profile(int Rtt, int Seed, int GapMs = -1)
{
    public int Spread => Rtt switch { 0 => 0, 60 => 12, 140 => 24, 300 => 50, _ => throw new ArgumentException() };
    public int Open => (GapMs + 1000) * 3;
    public bool Held(int t) => GapMs >= 0 && t >= GapMs * 3 && t < Open;
}

// No protocol substitute: only delays and ordering live here. The origin's public
// state is frozen at Send, not inferred by decoding the packet being checked.
sealed class Link
{
    record Packet(int Due, byte[] Bytes, string Origin, int Sent);
    sealed class Lane(Random random)
    {
        readonly Queue<Packet> pending = new();
        int last;
        public int Next => pending.TryPeek(out var p) ? p.Due : int.MaxValue;
        public int Paused, Clamped;
        public List<double> Delay = new();
        public void Add(Profile p, int now, byte[] bytes, string origin)
        {
            int half = p.Spread / 2;
            int jitter = random.Next(-half, half + 1) + random.Next(-half, half + 1);
            int due = now + 3 * (p.Rtt / 2 + jitter);
            if (due < last) ++Clamped;
            last = Math.Max(last, due);
            if (p.Held(last)) ++Paused;
            else Delay.Add(Ms(last - now));
            pending.Enqueue(new Packet(p.Held(last) ? p.Open : last, bytes, origin, now));
        }
        public Packet Take() => pending.Dequeue();
    }

    const int Seat = 7;
    public readonly GameSession Host = new(), Peer = new();
    public readonly Instruments Captain, Ui;
    readonly Lane up, down;
    readonly Profile p;
    int sent, delivered, previous = -1;
    public int Now { get; private set; }
    public int Frames, Denials, MaxGap, Join = -1, LastFrame = -1;
    public event Action<Order> Acted;
    public event Action<World> Arrived;
    public object Stats => new {
        frames = Frames, denials = Denials, joinMs = Ms(Join), maxFrameGapMs = Ms(MaxGap), gapStartMs = p.GapMs,
        heldUp = up.Paused, heldDown = down.Paused, clamped = up.Clamped + down.Clamped,
        upP95Ms = P95(up.Delay), downP95Ms = P95(down.Delay), packets = delivered
    };

    public Link(Profile profile, bool crew)
    {
        p = profile;
        up = new Lane(new Random(2 * p.Seed));
        down = new Lane(new Random(2 * p.Seed + 1));
        Host.Begin(new Passage { design = 5, crew = 4, name = "Helm" });
        Captain = new Instruments(Host);
        Ui = new Instruments(Peer);
        Host.Send = (seat, bytes) => {
            That(seat == Seat, "host sent to the wrong berth");
            down.Add(p, Now, bytes, bytes[0] == Codec.Frame ? Codec.Print(Host.State) : null);
            ++sent;
        };
        Peer.Send = (seat, bytes) => {
            That(seat == 0, "order not sent to captain");
            up.Add(p, Now, bytes, null);
            ++sent;
        };
        Peer.Request(new Passage { design = 2, crew = 4, name = "Watch", join = crew ? -1 : 0 });
    }

    void Pump(int limit)
    {
        while (Math.Min(up.Next, down.Next) <= limit)
        {
            bool command = up.Next <= down.Next;
            var packet = command ? up.Take() : down.Take();
            That(packet.Due >= Now && packet.Due >= packet.Sent && !p.Held(packet.Due), "invalid delivery clock");
            Now = packet.Due;
            ++delivered;
            if (command)
            {
                Host.Receive(Seat, packet.Bytes);
                if (packet.Bytes[0] == Codec.Run) Acted?.Invoke(Codec.Unpack<Order>(packet.Bytes));
                continue;
            }
            Peer.Receive(0, packet.Bytes);
            if (packet.Bytes[0] == Codec.Denied) ++Denials;
            if (packet.Origin == null) continue;
            var state = Peer.State;
            That(state != null && state.frame >= previous && state.frame <= Host.State.frame, "frame rollback or future snapshot");
            That(Codec.Print(state) == packet.Origin, $"snapshot differs from send-time authority at {state.frame}");
            That(!ReferenceEquals(state, Host.State) && !Peer.Hosting && Peer.Id > 1 && Peer.Self != null,
                 "peer must hold a distinct, assigned copy");
            That(state.people.All(h => h.axes.Length() == 0 && h.until == 0), "non-wire input leaked");
            if (Join < 0) Join = Now;
            else MaxGap = Math.Max(MaxGap, Now - LastFrame);
            previous = state.frame;
            LastFrame = Now;
            ++Frames;
            Arrived?.Invoke(state);
        }
        Now = limit;
    }

    public void Run(int seconds, Action<int> keys, Action<int> sample)
    {
        for (int i = 0; i <= seconds * 60; ++i)
        {
            Pump(i * 50);
            if (i > 0 && i % 2 == 0) Host.Tick();
            Pump(Now);
            keys(i);
            Pump(Now);
            if (Peer.Self != null) sample(i);
        }
        // End on a snapshot tick. Only drain packets here; visible metrics stop above.
        Pump(Now + 3000);
        That(delivered == sent && Host.Connections == 1 && Peer.Id == Host.State.Player(Peer.Id).id,
             "undelivered packets or lost seat");
        That(Codec.Print(Peer.State) == Codec.Print(Host.State), "terminal world disagreement");
        That(p.GapMs < 0 ? down.Paused == 0 : down.Paused > 0 && MaxGap >= 3000, "gap not exercised");
    }
}
