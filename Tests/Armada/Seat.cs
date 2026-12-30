sealed class Seat(int slot, string name)
{
    internal readonly int Slot = slot;
    internal readonly string Name = name;
    internal readonly GameSession Game = new();
    internal Direct Link;
    internal int Peer, Id, Start, End, RefusedAt, Moves, StaleIgnored, Talk, Heard, Frames, Pending;
    internal bool Closing, Initial, Walked;
    internal readonly Queue<(byte[] body, long sent)> Out = new();
    internal readonly Queue<(byte[] body, long sent, int frame, bool welcome)> In = new();
    internal readonly Queue<(Order order, Room room, int rank, int frame)> Orders = new();
    internal readonly Queue<(int speaker, byte[] packet, long at, float gain, float pan)> Audio = new();
    internal bool Drained => In.Count == 0 && Out.Count == 0 && Orders.Count == 0 && Audio.Count == 0 && Pending == 0;
    internal readonly List<double> Gaps = new(), Delivery = new(), Uplink = new();
    internal readonly List<(int frame, long time, int age)> Applied = new();
    internal readonly HashSet<int> Seen = new(), FiredBy = new(), Damaged = new();
    int last;
    Hand previous;
    V bow;

    internal void Frame(int frame, long sent, bool welcome, bool measured, int hostFrame)
    {
        long now = Stopwatch.GetTimestamp();
        var w = Game.State;
        var h = Game.Self;
        Need(h != null && h.id == Id && !h.bot && w.frame == frame, $"ignored snapshot at {frame} on {Name}");
        if (welcome) Start = frame;
        else Need(frame == (last/3 + 1)*3, $"snapshot gap or regression on {Name}: {last} -> {frame}");
        last = frame;
        if (previous != null && previous.room == h.room)
        {
            if (h.room == Room.Cabin && (previous.x != h.x || previous.z != h.z)) Walked = true;
            if (h.room == Room.Helm && V.Distance(bow, Game.Vessel.f) > .0001f) Walked = true;
        }
        previous = h; bow = Game.Vessel.f;
        if (!measured || welcome) return;
        if (Frames++ > 0) Gaps.Add(Stopwatch.GetElapsedTime(Applied[^1].time, now).TotalMilliseconds);
        Delivery.Add(Stopwatch.GetElapsedTime(sent, now).TotalMilliseconds);
        Applied.Add((frame, now, hostFrame - frame));
        Pending--;
        foreach (var shot in w.shots) Seen.Add(shot.id);
        foreach (var signal in w.events) if (signal.kind == "bullet") FiredBy.Add(signal.who);
        foreach (var hole in w.holes) Damaged.Add(hole.ship);
    }

    public object Report() => new { peer = Peer, name = Name, id = Id, slot = Slot, start = Start, end = End,
        moves = Moves, staleWalksIgnored = StaleIgnored, walked = Walked, snapshots = Frames, shots = Seen.Count, damagedShips = Damaged.Order(),
        talk = Talk, heard = Heard, gapMs = Bounds(Gaps), enqueueToAppliedMs = Bounds(Delivery), orderToHostMs = Bounds(Uplink) };
}
