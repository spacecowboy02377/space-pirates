using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using Solar;

// Direct's Host button binds Any. Use the same loopback listener seam as Tests/Flotilla
// instead. The host is idle on its own ship. Every order and seat on the tested ship
// comes through the candidate's Wire and GameSession from a real Flight browser.
static class Match
{
    static readonly GameSession host = new();
    static readonly Dictionary<int, int> seats = new();
    static readonly List<object> orders = new();
    static readonly List<object> admissions = new();
    static int drops;
    const int Port = 39520;

    static void Bind(Wire wire, Socket socket, string code)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var begin = typeof(Wire).GetMethod("Begin", flags);
        var listener = typeof(Wire).GetField("listener", flags);
        if (begin == null || listener?.FieldType != typeof(Socket))
            throw new InvalidOperationException("No loopback seam; refusing wildcard bind");
        var endpoint = new IPEndPoint(IPAddress.Loopback, Port);
        socket.Bind(endpoint);
        if (!endpoint.Equals(socket.LocalEndPoint) || !(bool)begin.Invoke(wire, new object[] { Port, code }))
            throw new InvalidOperationException("Private match socket unavailable");
        socket.Listen(8);
        listener.SetValue(wire, socket);
    }

    static object HandView(Hand h) => new { h.id, h.name, h.ship, h.rank, room = h.room.ToString(),
        h.hp, h.bot, h.relief, h.rebel, h.aboard, h.kills, h.respawn, h.x, h.z };

    static void Receive(int peer, byte[] packet)
    {
        if (packet[0] != Codec.Run) { host.Receive(peer, packet); return; }
        var o = Codec.Unpack<Order>(packet);
        if (o.op == "move" && o.x == 0 && o.y == 0 && o.z == 0) { host.Receive(peer, packet); return; }
        var w = host.State;
        var actor = w.Player(seats[peer]);
        var target = o.op == "strike" ? w.Player(o.n) : null;
        var ship = w.Find(actor.ship);
        var before = target?.hp;
        var room = actor.room.ToString();
        var rank = actor.rank;
        var opposed = target != null && w.Opposed(actor, target);
        int navBefore = ship.nav;
        host.Receive(peer, packet);
        orders.Add(new { w.frame, peer, actor.id, room, rank, o.op, o.n, o.k, o.x, o.z, opposed,
            before, after = target?.hp, navBefore, navAfter = ship.nav });
    }

    // Report actual state, never accept an order, arbitrary frame count or player ID on stdin.
    static void Report(Socket socket)
    {
        var w = host.State;
        var guests = w.people.Where(h => h.ship != host.Self.ship).Select(HandView);
        var vessels = w.ships.Where(s => s.id != host.Self.ship).Select(s => new {
            s.id, s.design, s.nav, s.throttle, speed = s.v.Length(), captain = w.Captain(s.id)?.id });
        Console.WriteLine(JsonSerializer.Serialize(new { endpoint = socket.LocalEndPoint.ToString(),
            w.frame, connections = host.Connections, drops, admissions, guests, vessels, orders }));
        orders.Clear();
    }

    static void Main()
    {
        string code = Console.ReadLine();
        if (!Guid.TryParseExact(code, "D", out _)) throw new ArgumentException("Use insurrection.mjs");
        using var wire = new Wire();
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
            { Blocking = false, ExclusiveAddressUse = true };
        Bind(wire, socket, code);
        host.Begin(new Passage { name = "Harbour", design = 5, crew = 3, raid = false });
        host.Send = (peer, packet) => {
            if (packet[0] == Codec.Accepted) {
                int id = Codec.Unpack<Welcome>(packet).id;
                seats.Add(peer, id);
                admissions.Add(new { peer, hand = HandView(host.State.Player(id)) });
            }
            wire.Send(peer, packet);
        };
        wire.Message += Receive;
        wire.Left += peer => { drops++; host.Disconnect(peer); };
        Report(socket);
        var watch = Stopwatch.StartNew();
        var line = Task.Run(Console.ReadLine);
        while (watch.Elapsed.TotalMinutes < 8) {
            wire.Poll();
            if (!string.IsNullOrEmpty(wire.Error)) throw new IOException(wire.Error);
            int due = (int)(watch.Elapsed.TotalSeconds * 30);
            while (host.State.frame < due) host.Tick();
            if (line.IsCompleted) {
                if (line.Result is null or "quit") return;
                if (line.Result != "state") throw new ArgumentException("Expected state or quit");
                Report(socket);
                line = Task.Run(Console.ReadLine);
            }
            Thread.Sleep(3);
        }
        throw new TimeoutException("Unattended test");
    }
}
