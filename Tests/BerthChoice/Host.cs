using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using Solar;

// Private test captain. Only the guest under test uses TCP. Real local sessions fill the
// other seats; do not manufacture a roster, change any admission rule, or patch the UI.
sealed class Match : IDisposable
{
    const int FirstLocal = 100000;
    readonly Wire wire = new();
    readonly GameSession host = new();
    readonly Dictionary<int, GameSession> locals = new();
    readonly List<object> choices = new();
    readonly int port;
    readonly int captain, ash, surrendered, busy, dead, prize;
    int otherWren, replacement;
    World Sea => host.State;

    static void Require(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    // Wire.Listen binds a wildcard. Substitute only listener creation (the Armada seam).
    // Authentication, traffic, gameplay, refusal and departure are all Stage-M's.
    int Bind(string code)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var init = typeof(Wire).GetMethod("Begin", flags);
        var field = typeof(Wire).GetField("listener", flags);
        Require(init != null && field?.FieldType == typeof(Socket), "No loopback-only seam");
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
        try
        {
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            var ep = (IPEndPoint)socket.LocalEndPoint;
            Require(ep.Address.Equals(IPAddress.Loopback) && ep.Port >= 1024, "Expected ephemeral loopback");
            Require((bool)init.Invoke(wire, new object[] { ep.Port, code }), "Wire did not start");
            socket.Listen(8);
            field.SetValue(wire, socket);
            return ep.Port;
        }
        catch { socket.Dispose(); throw; }
    }

    int Seat(string name, int ship, int design = 2)
    {
        var local = new GameSession();
        int peer = FirstLocal + locals.Count;
        locals.Add(peer, local);
        local.Send = (_, packet) => host.Receive(peer, packet);
        local.Request(new Passage { name = name, design = design, crew = 3, join = ship });
        Require(local.Id > 1 && local.Self?.name == name, "Could not stage seat: " + name);
        return local.Id;
    }

    public Match(string code)
    {
        host.Begin(new Passage { name = "Fallow", design = 2, crew = 4, raid = false });
        host.Send = (peer, packet) => {
            if (peer < FirstLocal) wire.Send(peer, packet);
            // The in-memory seats need their admission frame, not a renderer or 10 Hz world copies.
            else if (locals[peer].Self == null || packet[0] != Codec.Frame) locals[peer].Receive(0, packet);
        };
        wire.Left += host.Disconnect;
        wire.Message += (peer, packet) => {
            Require(peer < FirstLocal, "Peer namespace exhausted");
            if (packet[0] == Codec.Hello)
            {
                var p = Codec.Unpack<Passage>(packet);
                choices.Add(new { frame = Sea.frame, p.join, p.name }); // Never persist ticket or code.
            }
            host.Receive(peer, packet);
        };
        captain = Seat("Quarry", 0, 10);
        ash = Seat("Ash", 0, 5);
        surrendered = Seat("Nacre", 0, 24);
        busy = Sea.Player(captain).ship;
        dead = Sea.Player(ash).ship;
        prize = Sea.Player(surrendered).ship;
        for (int i = 0; i < 10; i++) Seat("Crew" + i, busy);
        Advance(190); // The new rivals' protection expires before the two damage fixtures.
        Sea.Hit(Sea.Find(dead), Area.Hull, 100);
        Advance(155); // Lost, not removed. The human captain now has the option to relaunch.
        Require(Sea.Find(dead).Lost() && Sea.Count(busy) == 11 && Sea.Find(24) == null, "Initial roster");
        port = Bind(code);
    }

    void Advance(int frames) { for (int i = 0; i < frames; i++) host.Tick(); }
    void Order(int who, string op, int n = 0, int m = 0) =>
        Require(Sea.Act(who, new Order { op = op, n = n, m = m }), $"Rejected fixture command {who} {op}");

    void Change(string command)
    {
        switch (command)
        {
            case "state": break;
            case "capture":
                // These two naturally spawn within boarding range. The last opening disappears
                // AFTER the guest has typed the number: a captured captain takes the 12th berth.
                Sea.Hit(Sea.Find(prize), Area.Drive, 40, busy);
                Order(captain, "board", prize);
                Order(surrendered, "yield");
                Order(captain, "accept", prize);
                Require(Sea.Find(prize).mode == Mode.Prize && Sea.Player(surrendered).ship == busy &&
                    Sea.people.Count(h => h.ship == busy && !h.bot) == 12, "Expected 12 humans and an empty prize");
                break;
            case "appoint":
                Order(captain, "appoint", prize, surrendered);
                Order(captain, "command", prize, 0); // Release helm; keep the alliance.
                foreach (int skipper in new[] { captain, surrendered })
                    Require(Sea.Act(skipper, new Order { op = "move", z = 1 }), "Could not get under way");
                otherWren = Seat("Wren", prize);
                Order(otherWren, "room", (int)Room.Gun, 0);
                Require(Sea.Count(busy) == 11 && Sea.Captain(prize)?.id == surrendered && Sea.Player(otherWren).rank == 1,
                    "Appointment did not reopen the 12th berth");
                break;
            case "relaunch":
                Order(ash, "relaunch");
                replacement = Sea.Player(ash).ship;
                Require(replacement != dead && Sea.Find(dead) == null, "Relaunch must retire the old number");
                break;
            default: throw new ArgumentException("Unknown test phase");
        }
    }

    void Reply(string command)
    {
        Change(command);
        var ships = Sea.ships.Select(s => new { s.id, s.design, s.name, mode = s.mode.ToString(), s.leader, s.ai, speed = s.v.Length(),
            captain = Sea.Captain(s.id)?.id, hands = Sea.Count(s.id), humans = Sea.people.Count(p => !p.bot && p.ship == s.id) });
        var hands = Sea.people.Select(h => new { h.id, h.name, h.ship, h.aboard, h.rank, room = (int)h.room,
            h.slot, h.hp, h.bot, h.relief, h.x, h.z });
        Console.WriteLine(JsonSerializer.Serialize(new { command, port, frame = Sea.frame, local = locals.Count,
            remote = host.Connections - locals.Count, flagship = host.Self.ship, busy, dead, prize, replacement,
            captain, ash, surrendered, otherWren, ships, hands, choices }));
    }

    public void Run()
    {
        var timer = Stopwatch.StartNew();
        int elapsed = 0;
        Reply("state");
        var line = Task.Run(Console.ReadLine);
        while (timer.Elapsed.TotalMinutes < 8)
        {
            wire.Poll();
            Require(string.IsNullOrEmpty(wire.Error), wire.Error);
            int due = (int)(timer.Elapsed.TotalSeconds * 30);
            Advance(due - elapsed);
            elapsed = due;
            if (line.IsCompleted)
            {
                var command = line.Result;
                if (command is null or "quit") return;
                Reply(command);
                line = Task.Run(Console.ReadLine);
            }
            Thread.Sleep(5);
        }
        throw new TimeoutException("Unattended fixture");
    }
    public void Dispose() => wire.Dispose();

    static void Main()
    {
        var code = Console.ReadLine();
        Require(code?.Length == 32, "Run through berth-choice.mjs");
        using var match = new Match(code);
        match.Run();
    }
}
