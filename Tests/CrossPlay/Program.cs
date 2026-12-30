extern alias Flight03;
using Old = Flight03::Solar;
using Solar;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using static Check;

static class Check
{
    internal static void Need(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    // Only inspect the local serializer: never deliver a Run packet to a peer.
    internal static int[] Move(bool old, dynamic game)
    {
        byte[] packet = null;
        var send = game.Send;
        game.Send = new Action<int, byte[]>((_, bytes) => packet = bytes);
        try
        {
            if (old) game.Input(new Old.Order { op = "move", z = 1 });
            else game.Input(new Order { op = "move", z = 1 });
        }
        finally { game.Send = send; }
        Need(packet?[0] == Codec.Run, "missing local move");
        var a = Old.Codec.Unpack<Old.Order>(packet);
        var b = Codec.Unpack<Order>(packet);
        Need(a.op == "move" && b.op == "move" && a.z == 1 && b.z == 1 &&
             (a.n, a.m, a.k) == (b.n, b.m, b.k), "order schema mismatch");
        int[] stamp = [b.n, b.m, b.k];
        int[] expected = old ? [0, 0, 0] : [game.Self.ship, game.Self.aboard,
            (game.Self.rank << 1) | ((int)game.Self.room == (int)Room.Helm ? 1 : 0)];
        Need(stamp.SequenceEqual(expected), "unexpected relative move stamp");
        return stamp;
    }

    // A nonzero marker on an offline copy of the first snapshot, not on the live host.
    static object Cooldown(byte[] frame)
    {
        World copy = Codec.Decode(frame);
        Need(copy.ships.Single().postReady is { Length: 12 }, "missing fresh post clocks");
        copy.ships[0].postReady[0] = copy.frame + 30;
        byte[] sample = Codec.Snapshot(copy);
        var old = Old.Codec.Decode(sample);
        bool retained = JsonSerializer.Deserialize<JsonElement>(Old.Codec.Print(old.ships[0])).TryGetProperty("postReady", out _);
        var back = Codec.Decode(Old.Codec.Snapshot(old));
        var same = Codec.Decode(sample);
        float current = same.PostDelay(same.ships[0], Room.Gun, 0);
        float legacy = back.PostDelay(back.ships[0], Room.Gun, 0);
        Need(!retained && Math.Abs(current - 1) < .001 && legacy == 0 && back.ships[0].postReady.All(x => x == 0),
            "mount clock compatibility changed");
        return new { currentSeconds = current, retainedBy03 = retained, after03Seconds = legacy };
    }

    static bool? HasClocks(byte[] frame, bool host03)
    {
        if (frame == null) return null; // An early version denial must not allocate a berth or send a snapshot.
        using var compressed = new MemoryStream(frame, 1, frame.Length - 1);
        using var deflate = new DeflateStream(compressed, CompressionMode.Decompress);
        using var first = JsonDocument.Parse(deflate);
        bool clocks = first.RootElement.GetProperty("ships")[0].TryGetProperty("postReady", out var posts);
        Need(clocks == !host03 && (!clocks || posts.GetArrayLength() == 12), "unexpected mount snapshot fields");
        return clocks;
    }

    static object Launch(bool host03, bool guest03, bool matching)
    {
        using var host = new Captain(host03);
        var joined = host.TryJoin(guest03, join: 0);
        int hullsAfterClose = host.Hulls;
        bool aiAfterClose = host.ExtraAI;
        bool resumed = false;
        if (matching)
        {
            Need(joined.Id > 1 && joined.Ship > 0 && joined.Ticket.Length > 0 && joined.Notice == "", "own ship join");
            var next = host.TryJoin(guest03, join: 0, resume: joined.Ticket);
            resumed = next.Id == joined.Id && next.Ship == joined.Ship && next.Ticket.Length > 0 &&
                      next.Ticket != joined.Ticket && host.Hulls == 2;
            Need(resumed, "captain did not recover the same ship");
        }
        else Need(joined.Id == 0 && joined.Notice.Contains("version", StringComparison.OrdinalIgnoreCase), "own ship mismatch");
        return new { accepted = joined.Id > 1, joined.Notice, joined.Seats, joined.Stamp, hullsAfterClose, aiAfterClose,
            welcomeSent = host.Advertised != null, snapshotSent = host.FirstFrame != null, resumed };
    }

    static object Pair(bool host03, bool guest03)
    {
        using var host = new Captain(host03);
        int hostProtocol = host03 ? Old.Codec.Protocol : Codec.Protocol;
        int guestProtocol = guest03 ? Old.Codec.Protocol : Codec.Protocol;
        var wrong = host.TryJoin(guest03, wrongCode: true);
        Need(wrong.Error.StartsWith("Join failed") && wrong.Id == 0 && host.Hellos == 0 && host.Seats == 0,
            "code mismatch not isolated");
        var unavailable = host.TryJoin(guest03, join: 2);
        bool matching = hostProtocol == guestProtocol;
        Need((unavailable.Notice.Contains("No open berth") || !matching && unavailable.Notice.Contains("version", StringComparison.OrdinalIgnoreCase))
             && unavailable.Id == 0 && unavailable.Seats == 0 && host.Hellos == 1,
            "unavailable vessel not rejected");
        var joined = host.TryJoin(guest03);
        Need(joined.Seats == 0 ? host.FirstFrame == null && host.Advertised == null :
             host.Advertised == hostProtocol && host.FirstFrame != null, "unexpected version negotiation");
        bool resumed = false;
        int? reserved = host.Reserved;
        int? holdTicks = host.HoldTicks;
        bool? clocks = HasClocks(host.FirstFrame, host03);
        if (matching)
        {
            Need(joined.Id > 1 && joined.Notice == "" && joined.Seats == 1 && joined.Ticket.Length > 0, "admission failed");
            var next = host.TryJoin(guest03, resume: joined.Ticket);
            resumed = next.Id == joined.Id && next.Ship == joined.Ship && next.Ticket.Length != 0 &&
                      next.Ticket != joined.Ticket && next.Seats == 1;
            Need(resumed, "identity or ticket rotation on reconnect");
        }
        else
        {
            Need(joined.Id == 0 && joined.Ticket.Length == 0 && joined.Notice.Contains("version", StringComparison.OrdinalIgnoreCase),
                "client did not refuse a differing protocol");
        }
        return new { host = host03 ? "03" : "04", guest = guest03 ? "03" : "04", hostProtocol, guestProtocol,
            wrongCode = wrong.Error, badBerth = unavailable.Notice, host.HelloVersion, host.HelloProtocol, host.Advertised,
            accepted = joined.Id > 1, joined.Notice, joined.Seats, seatsAfterClose = host.Seats,
            reservedAfterFirstClose = reserved, holdTicks, resumedWithRotatedKey = resumed, joined.Stamp,
            snapshotHasPostReady = clocks,
            ownShip = Launch(host03, guest03, matching),
            offlineCooldown = !host03 && !guest03 ? Cooldown(host.FirstFrame) : null };
    }

    static void Main(string[] args)
    {
        Need(args.Length == 2 && args[0] == "--saves" && Directory.Exists(args[1]) &&
            !Directory.EnumerateFileSystemEntries(args[1]).Any(), "disposable empty --saves required");
        var rows = new List<object>();
        foreach (bool host03 in new[] { true, false })
            foreach (bool guest03 in new[] { true, false }) rows.Add(Pair(host03, guest03));
        Console.WriteLine(JsonSerializer.Serialize(rows));
    }
}

record Attempt(int Id, int Ship, string Ticket, string Notice, string Error, int Seats, int[] Stamp);

sealed class Captain : IDisposable
{
    readonly dynamic game, wire;
    readonly bool old;
    readonly int port;
    readonly string code = Guid.NewGuid().ToString("N");
    int left;
    internal int Seats => game.Connections;
    internal int Hulls => game.State.ships.Count;
    internal bool ExtraAI => Hulls == 2 && game.State.ships[1].ai;
    internal int? Reserved => old ? null : ((GameSession)game).State.people.Count(h => h.relief);
    internal int? HoldTicks => old ? null : ((GameSession)game).State.people.Where(h => h.relief)
        .Select(h => h.reservedUntil - ((GameSession)game).State.frame).DefaultIfEmpty().Max();
    internal int Hellos;
    internal int? Advertised;
    internal int? HelloProtocol;
    internal bool HelloVersion => HelloProtocol.HasValue;
    internal byte[] FirstFrame;

    internal Captain(bool legacy)
    {
        old = legacy;
        game = old ? (object)new Old.GameSession() : new GameSession();
        wire = old ? (object)new Old.Wire() : new Wire();
        if (old) game.Begin(new Old.Passage { design = 2, crew = 4, name = "Host" });
        else game.Begin(new Passage { design = 2, crew = 4, name = "Host" });
        port = BindLocal(wire, code);
        wire.Left += new Action<int>(peer => { game.Disconnect(peer); left++; });
        wire.Message += new Action<int, byte[]>((peer, bytes) => {
            Need(bytes[0] == Codec.Hello, "non-handshake traffic");
            Hellos++;
            var hello = JsonSerializer.Deserialize<JsonElement>(bytes.AsSpan(1));
            HelloProtocol = hello.TryGetProperty("protocol", out var version) ? version.GetInt32() : null;
            game.Receive(peer, bytes);
        });
        game.Send = new Action<int, byte[]>((peer, bytes) => {
            if (bytes[0] == Codec.Accepted) Advertised = Codec.Unpack<Welcome>(bytes).protocol;
            if (bytes[0] == Codec.Frame) FirstFrame ??= bytes;
            wire.Send(peer, bytes);
        });
    }

    // Same loopback-only listener seam as Tests/Flotilla. Neither version's wildcard Listen is ever called.
    static int BindLocal(object server, string code)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var begin = server.GetType().GetMethod("Begin", flags);
        var field = server.GetType().GetField("listener", flags);
        Need(begin != null && field?.FieldType == typeof(Socket), "no loopback seam; refusing wildcard listen");
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
        try
        {
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            var bound = (IPEndPoint)socket.LocalEndPoint;
            Need(bound.Address.Equals(IPAddress.Loopback) && bound.Port >= 1024 &&
                 (bool)begin.Invoke(server, [bound.Port, code]), "loopback initialization");
            socket.Listen(4);
            field.SetValue(server, socket);
            return bound.Port;
        }
        catch { socket.Dispose(); throw; }
    }

    void Until(Func<bool> done, Action client = null, string label = "local join/close")
    {
        var watch = Stopwatch.StartNew();
        while (!done())
        {
            wire.Poll(); client?.Invoke();
            Need(wire.Error == null, "host transport failure: " + wire.Error);
            if (watch.Elapsed.TotalSeconds > 7) throw new TimeoutException(label);
            if (!done()) Thread.Yield();
        }
    }

    internal Attempt TryJoin(bool guest03, int join = -1, string resume = null, bool wrongCode = false)
    {
        int before = left;
        string crewCode = wrongCode ? Guid.NewGuid().ToString("N") : code;
        dynamic guest = guest03 ? (object)new Old.GameSession() : new GameSession();
        // A crew join deliberately selects different valid design, crew size and raid options from the host.
        dynamic link = guest03 ? (object)new Old.Direct(guest, new Old.Passage { name = "Mate", design = 24, crew = 3,
            raid = true, join = join, resume = resume }, "127.0.0.1", port, crewCode)
            : new Direct(guest, new Passage { name = "Mate", design = 24, crew = 3, raid = true,
                join = join, resume = resume }, "127.0.0.1", port, crewCode);
        try
        {
            Until(() => guest.Self != null || guest.NoticeId > 0 || link.Error != "", () => link.Poll());
            if (!wrongCode)
                Need(guest03 ? !HelloVersion : HelloProtocol == Codec.Protocol, "incorrect Hello version on the wire");
            if (guest.Id > 0)
            {
                Need(guest.Self != null && !guest.State.raiders && guest.Self.ship == game.State.Player(guest.Id).ship,
                     "host settings or initial snapshot mismatch");
                if (join == 0)
                    Need(guest.Self.ship != game.Self.ship && guest.Vessel.design == 24 && guest.State.people.Count == 7 &&
                         guest.State.ships.Count == 2 && guest.Self.rank == 2, "own ship settings");
                else Need(guest.Self.ship == game.Self.ship && guest.Vessel.design == 2 &&
                     guest.State.people.Count == 4 && guest.State.ships.Count == 1, "crew settings");
            }
            else Need(guest.State == null && string.IsNullOrEmpty(guest.Resume), "denied guest received state/ticket");
            var result = new Attempt(guest.Id, guest.Self?.ship ?? 0, guest.Resume, guest.Notice, link.Error, Seats,
                guest.Id == 0 ? null : Move(guest03, guest));
            if (old && !guest03 && Advertised.HasValue && Advertised != Codec.Protocol)
            {
                // No lobby action or explicit disposal should be needed to release an obsolete host.
                Until(() => left > before && Seats == 0, () => link.Poll(), "guest retained incompatible host connection");
                Need(guest.Notice == result.Notice && result.Notice.Contains("may already"), "legacy host warning lost");
            }
            return result;
        }
        finally
        {
            link.Dispose();
            if (!wrongCode) Until(() => left > before && Seats == 0);
        }
    }

    public void Dispose() => wire.Dispose();
}
