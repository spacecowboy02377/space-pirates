using System.Net;
using System.Net.Sockets;
using System.Reflection;

sealed class Fleet : IDisposable
{
    readonly Wire server = new();
    readonly string code = Guid.NewGuid().ToString("N");
    readonly IPEndPoint bound;
    readonly List<Seat> live = new();
    readonly Dictionary<int, Seat> byWire = new();
    readonly HashSet<int> authenticated = new();
    readonly List<object> rosters = new();
    int rotation, joined, left, peakLinks, peakSeats;
    bool measured;
    internal readonly List<Seat> All = new();
    internal readonly Seat[] Slots = new Seat[32];
    internal readonly int[] Ships = new int[3];
    internal readonly bool Mirror;
    internal readonly VoiceProbe Voice;
    internal readonly List<double> ServerMs = new(), ClientsMs = new(), CommandMs = new();
    internal readonly List<(int frame, int origin, int target, int who, int id)> Shots = new();
    internal readonly List<object> RoleChanges = new();
    internal string Endpoint => bound.ToString();
    internal int MaxPending, PeakPayload, Commands, Submitted;
    internal long SnapshotBytes;
    internal GameSession Host => Slots[0].Game;
    internal World World => Host.State;
    internal IEnumerable<Seat> Remotes => live.Where(s => s.Id != 0);
    internal IEnumerable<Seat> Players => Slots.Where(s => s?.Id > 0);

    internal Fleet(bool mirror, int crew = 12)
    {
        Mirror = mirror;
        Slots[0] = new Seat(0, "A0") { Id = 1 };
        Host.Begin(new Passage { name = "A0", design = 2, crew = crew });
        Voice = new VoiceProbe(this);
        Host.ValidVoice = VoicePacket.Valid;
        Host.GotVoice = (speaker, body, gain, pan) => Voice.Heard(Slots[0], speaker, body, gain, pan);
        Host.Send = Down;
        server.Message += Up;
        server.Joined += peer => {
            Need(authenticated.Add(peer), "duplicate authenticated link"); joined++;
            peakLinks = Math.Max(peakLinks, authenticated.Count);
        };
        server.Left += peer => {
            var s = byWire[peer];
            Need(s.Closing && authenticated.Remove(peer), $"unexpected TCP leave at {World.frame}: {s.Name}");
            Host.Disconnect(peer);
            s.End = World.frame; left++; byWire.Remove(peer);
        };
        bound = Bind();
    }

    // Same seam as Flotilla: Direct's hosting constructor invokes wildcard Wire.Listen.
    // Never call either on the host. Only substitute creation/binding of its listener.
    IPEndPoint Bind()
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var begin = typeof(Wire).GetMethod("Begin", flags);
        var field = typeof(Wire).GetField("listener", flags);
        Need(begin != null && field?.FieldType == typeof(Socket), "No private loopback seam; abort");
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
        try
        {
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            var ep = (IPEndPoint)socket.LocalEndPoint;
            Need(ep.Address.Equals(IPAddress.Loopback) && ep.Port >= 1024, "not a private ephemeral endpoint");
            Need((bool)begin.Invoke(server, new object[] { ep.Port, code }), "Wire initialization");
            socket.Listen(32);
            field.SetValue(server, socket);
            return ep;
        }
        catch { socket.Dispose(); server.Dispose(); throw; }
    }

    internal Seat Open(int slot, string name, int ship, string resume = null, int crew = 8, int design = 24)
    {
        var s = new Seat(slot, name);
        var request = new Passage { name = name, join = ship, resume = resume, crew = crew, design = design };
        Need(!s.Game.Hosting, "refusing host Direct");
        s.Link = new Direct(s.Game, request, IPAddress.Loopback.ToString(), bound.Port, code);
        live.Add(s); All.Add(s);
        if (slot >= 0) { Need(Slots[slot] == null, "slot still occupied"); Slots[slot] = s; }
        var wire = (Wire)s.Game.Send.Target;
        wire.Joined += _ => { s.Peer = wire.PeerId; byWire.Add(s.Peer, s); };
        s.Game.Send = (peer, body) => {
            Need(peer == 0 && s.Out.Count < 128, "invalid uplink destination or backlog");
            s.Out.Enqueue((body, Stopwatch.GetTimestamp())); wire.Send(peer, body);
        };
        s.Game.GotVoice = (speaker, body, gain, pan) => Voice.Heard(s, speaker, body, gain, pan);
        // Direct registered Receive first: this event sees the applied, not just transmitted, world.
        wire.Message += (_, body) => {
            var expected = s.In.Dequeue();
            Need(body.AsSpan().SequenceEqual(expected.body), "corrupt or reordered downlink");
            if (body[0] == Codec.Frame) s.Frame(expected.frame, expected.sent, expected.welcome, measured, World.frame);
            if (body[0] == Codec.Denied) s.RefusedAt = World.frame;
        };
        return s;
    }

    void Down(int peer, byte[] body)
    {
        var s = byWire[peer];
        if (body[0] == Codec.Accepted)
        {
            Need(s.Id == 0 && s.Slot >= 0, "overflow was admitted");
            s.Id = Codec.Unpack<Welcome>(body).id;
            peakSeats = Math.Max(peakSeats, Host.Connections);
        }
        bool welcome = body[0] == Codec.Frame && !s.Initial;
        if (body[0] == Codec.Frame)
        {
            if (welcome) s.Initial = true;
            else if (measured)
            {
                SnapshotBytes += body.Length; PeakPayload = Math.Max(PeakPayload, body.Length);
                MaxPending = Math.Max(MaxPending, ++s.Pending);
            }
        }
        Need(s.In.Count < 256, "downlink backlog");
        s.In.Enqueue((body, Stopwatch.GetTimestamp(), World.frame, welcome));
        server.Send(peer, body);
    }

    void Up(int peer, byte[] body)
    {
        var s = byWire[peer];
        var submitted = s.Out.Dequeue();
        Need(body.AsSpan().SequenceEqual(submitted.body), "corrupt or reordered uplink");
        int before = World.shots.Count;
        if (body[0] == Codec.Voice) Voice.Expect(s, body, submitted.sent);
        if (body[0] == Codec.Run) { CommandMs.Add(Ms(submitted.sent)); s.Uplink.Add(CommandMs[^1]); }
        Host.Receive(peer, body);
        if (body[0] != Codec.Run) return;
        var input = s.Orders.Dequeue();
        var h = World.Player(s.Id);
        if (input.order.op == "move" && input.rank != 2 && input.room == Room.Cabin && h.rank == 2 && h.room == Room.Helm)
        {
            bool armed = h.until == World.frame + 12 && h.axes.x == input.order.x && h.axes.z == input.order.z;
            RoleChanges.Add(new { id = h.id, clientFrame = input.frame, sentFrom = input.room.ToString(), input.rank,
                hostFrame = World.frame, appliedAt = h.room.ToString(), armed, input.order.x, input.order.z,
                ticksLeft = h.until - World.frame, throttleBefore = World.Find(h.ship).throttle });
            if (!armed) { s.StaleIgnored++; Commands++; return; } // a stale walk safely ignored by a future fix
        }
        Confirm(s, input.order, before);
    }

    internal void Order(Seat s, Order o)
    {
        int before = World.shots.Count;
        if (s.Slot != 0) s.Orders.Enqueue((o, s.Game.Self.room, s.Game.Self.rank, s.Game.State.frame));
        Need(s.Game.Input(o), $"{s.Name} cannot submit {o.op} at {World.frame}");
        Submitted++;
        if (s.Slot == 0) Confirm(s, o, before);
    }
    void Confirm(Seat s, Order o, int before)
    {
        var h = World.Player(s.Id);
        Need(h != null && !h.bot, "command detached from seat");
        Commands++;
        if (o.op == "move")
        {
            Need(h.until == World.frame + 12 && h.axes.x == o.x && h.axes.y == o.y && h.axes.z == o.z,
                $"missing authoritative movement {s.Name} at {World.frame}");
            s.Moves++;
        }
        if (o.op == "fire")
        {
            var b = World.shots.LastOrDefault();
            Need(World.shots.Count == before + 1 && b.owner == h.ship && b.target == o.n &&
                World.events[^1].who == h.id && h.delay > 0, $"{s.Name}: no authoritative shot at {World.frame}");
            Shots.Add((World.frame, b.owner, b.target, s.Id, b.id));
        }
    }

    internal void Close(Seat s)
    {
        Need(s.Drained && live.Remove(s), "in-flight or already closed " + s.Name);
        if (s.Slot >= 0) Slots[s.Slot] = null;
        s.Closing = true; s.Link.Dispose();
    }
    internal void Poll(bool timed = false)
    {
        long start = Stopwatch.GetTimestamp();
        server.Poll();
        if (timed) ServerMs.Add(Ms(start));
        if (server.Error != null) throw new InvalidOperationException(server.Error);
        start = Stopwatch.GetTimestamp();
        // Rotate first poll on each sweep. Reverse the sweep and admission order on the second run.
        for (int i = 0; i < live.Count; i++)
        {
            int index = (rotation + i) % live.Count;
            var s = live[Mirror ? live.Count - 1 - index : index];
            s.Link.Poll();
            if (s.Link.Error != "") throw new InvalidOperationException($"{s.Name}: {s.Link.Error} at {World.frame}");
        }
        rotation++;
        if (timed) ClientsMs.Add(Ms(start));
    }
    internal void Until(Func<bool> test)
    {
        long start = Stopwatch.GetTimestamp();
        while (!test())
        {
            Poll();
            if (Ms(start) > 5000) throw new TimeoutException($"pump at {World.frame}: {Host.Connections} seats");
            if (!test()) Thread.Sleep(1);
        }
    }
    internal void WaitJoin(Seat s)
    {
        Until(() => s.Game.Self != null || s.Game.NoticeId != 0);
        Need(s.Game.Self?.name == s.Name && s.Game.Resume.Length > 0, s.Name + ": " + s.Game.Notice);
    }
    internal void Sync()
    {
        do { Host.Tick(); } while (World.frame % 3 != 0);
        Drain();
    }
    internal void Drain() => Until(() => All.All(s => s.Drained) && Slots[0].Drained && Remotes.All(s => s.Game.State?.frame == World.frame));
    internal void Muster()
    {
        Ships[0] = Host.Vessel.id;
        void Fill(int team)
        {
            int first = team * 12, size = team == 2 ? 8 : 12;
            if (team > 0)
            {
                var captain = Open(first, team == 1 ? "B0" : "C0", 0, crew: size, design: team == 1 ? 24 : 5);
                WaitJoin(captain); Ships[team] = captain.Game.Vessel.id;
            }
            for (int j = 1; j < size; j++) WaitJoin(Open(first + j, "ABC"[team] + j.ToString(), Ships[team]));
        }
        if (Mirror) { Fill(1); Fill(2); Fill(0); } else { Fill(0); Fill(1); Fill(2); }
        Sync(); Full(0); MatchWorld();
        foreach (var s in Slots) s.Start = World.frame;
        measured = true;
    }
    internal void Full(int reserved)
    {
        var crew = World.people.Where(h => !h.bot).ToArray();
        var humans = Ships.Select(id => crew.Count(h => h.ship == id)).ToArray();
        Need(humans.SequenceEqual(new[] {12,12,8}) && World.ships.Count == 3 && World.people.Count == 32 + reserved &&
             World.people.Count(h => h.bot && h.relief) == reserved && crew.All(h => h.id > 0 && h.hp > 0) &&
             crew.Select(h => h.id).Distinct().Count() == 32 && Host.Connections == 31 &&
             Remotes.Select(s => s.Peer).Distinct().Count() == 31 && Slots.Select(s => s.Id).Distinct().Count() == 32,
             "incorrect humans / bots / peer counts");
        foreach (int ship in Ships)
            Need(crew.Count(h => h.ship == ship && h.rank == 2) == 1 && crew.Count(h => h.ship == ship && h.rank == 1) <= 2 &&
                 !World.Find(ship).ai && !World.Find(ship).Lost(), "lost vessel or invalid hierarchy");
        foreach (var s in Slots)
            Need(s.Game.Id == s.Id && s.Game.Self.name == s.Name && s.Game.Self.ship == Ships[s.Slot/12] &&
                 crew.All(h => s.Game.State.Player(h.id)?.name == h.name), "bad replicated roster " + s.Name);
        rosters.Add(new { at = World.frame, humans, remotes = Host.Connections, reserved,
            ships = Ships, captains = Ships.Select(id => World.Captain(id).id).ToArray() });
    }
    internal void MatchWorld()
    {
        string truth = Codec.Print(World);
        foreach (var s in Remotes) Need(Codec.Print(s.Game.State) == truth, "public state diverged: " + s.Name);
    }
    internal void Receipt(Dictionary<string,object> data)
    {
        Need(peakSeats == 31 && peakLinks == 32 && joined - left == 31 && left == 4 && All.All(s => s.Drained) &&
             Commands == Submitted && authenticated.SetEquals(Remotes.Select(s => s.Peer)), "traffic or connection accounting");
        data["bind"] = bound.ToString(); data["wireJoins"] = joined; data["wireLeaves"] = left;
        data["unexpectedLeaves"] = left - All.Count(s => s.Closing);
        data["peakWirePeers"] = peakLinks; data["peakRemoteSeats"] = peakSeats;
        data["rosters"] = rosters; data["status"] = "PASS";
        data["runtime"] = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
    }
    public void Dispose()
    {
        foreach (var s in live) s.Link.Dispose();
        server.Dispose();
    }
}
