using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using Solar;
using static Program;

// Direct's server ignores the address; Wire.Listen always binds Any. Replace only
// listener creation, never call Listen even briefly. All accepts, handshake, I/O,
// framing and disconnects still run inside the linked, unmodified Wire.Poll.
sealed class Loopback : IDisposable
{
    internal readonly GameSession Host = new GameSession();
    internal readonly List<Guest> Guests = new List<Guest>();
    internal readonly Wire Server = new Wire();
    internal Traffic Watch;
    readonly string code = Guid.NewGuid().ToString("N");
    readonly int port;
    int lastLeft;
    internal int Joined, Left, Denied, IntentionalLeaves;

    internal Loopback()
    {
        Host.Begin(new Passage { name = "Flag", design = 2, crew = 12 });
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
        var begin = typeof(Wire).GetMethod("Begin", instance);
        var field = typeof(Wire).GetField("listener", instance);
        Need(begin != null && field?.FieldType == typeof(Socket), "Wire changed: no loopback seam; refusing wildcard bind");
        var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
        try
        {
            listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            var bound = (IPEndPoint)listener.LocalEndPoint;
            port = bound.Port;
            Need(bound.Address.Equals(IPAddress.Loopback) && port >= 1024, "Expected loopback and ephemeral port");
            Need((bool)begin.Invoke(Server, new object[] { port, code }), "Wire initialization failed");
            listener.Listen(32);
            field.SetValue(Server, listener); // Wire now owns the socket.
        }
        catch { listener.Dispose(); Server.Dispose(); throw; }
        Host.Send = (peer, body) => { Watch?.Sent(peer, body); Server.Send(peer, body); };
        Host.ValidVoice = VoicePacket.Valid;
        Host.GotVoice += (id, body, gain, pan) => Watch?.Heard(Host.Id, id, body, gain, pan);
        Server.Message += (peer, body) => Watch?.Received(peer, body);
        Server.Message += Host.Receive;
        Server.Left += Host.Disconnect;
        Server.Joined += _ => Joined++;
        Server.Left += peer => { Left++; lastLeft = peer; };
    }

    internal Guest Open(Passage passage)
    {
        var g = new Guest(passage, port, code);
        g.Game.Send = (peer, body) => { Watch?.Submitted(g, body); g.Socket.Send(peer, body); };
        // Direct subscribed GameSession.Receive first, so this observes applied state.
        g.Socket.Message += (_, body) => {
            if (body[0] == Codec.Denied) Denied++;
            Watch?.Applied(g, body);
        };
        g.Game.GotVoice += (id, body, gain, pan) => Watch?.Heard(g.Game.Id, id, body, gain, pan);
        Guests.Add(g);
        return g;
    }

    internal Guest Join(string name, int ship, string resume = null)
    {
        var g = Open(new Passage { name = name, join = ship, design = 24, crew = 3, resume = resume });
        Await(() => g.Game.Self != null || g.Game.NoticeId != 0, "admit " + name);
        Need(g.Game.Self != null && !g.Game.Self.bot && !string.IsNullOrEmpty(g.Game.Resume), name + ": " + g.Game.Notice);
        return g;
    }

    internal void Close(Guest g)
    {
        int expected = Host.Connections - (g.Game.Self == null ? 0 : 1);
        Need(Guests.Remove(g), "Guest already closed");
        int peer = g.Socket.PeerId;
        IntentionalLeaves++;
        g.Link.Dispose();
        Await(() => lastLeft == peer && Host.Connections == expected, "release " + g.Name);
    }

    internal void Poll()
    {
        Server.Poll();
        if (Server.Error != null) throw new InvalidOperationException(Server.Error);
        foreach (var g in Guests)
        {
            g.Link.Poll();
            if (g.Link.Error.Length > 0) throw new InvalidOperationException(g.Name + ": " + g.Link.Error);
        }
    }

    internal void Await(Func<bool> condition, string label)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            Poll();
            if (clock.Elapsed.TotalSeconds > 5)
                throw new TimeoutException($"{label}: frame {Host.State.frame}, {Host.Connections} seats");
            if (!condition()) Thread.Sleep(1);
        }
    }

    internal void Sync()
    {
        do { Host.Tick(); } while (Host.State.frame % 3 != 0);
        Await(() => Guests.All(g => g.Game.State?.frame == Host.State.frame), "replicate roster");
    }

    public void Dispose()
    {
        foreach (var g in Guests) g.Link.Dispose();
        Server.Dispose();
    }
}

sealed class Guest
{
    internal readonly string Name;
    internal readonly GameSession Game = new GameSession();
    internal readonly Direct Link;
    internal readonly Wire Socket;
    internal Guest(Passage passage, int port, string code)
    {
        Name = passage.name;
        Link = new Direct(Game, passage, IPAddress.Loopback.ToString(), port, code);
        Socket = (Wire)Game.Send.Target;
    }
}
