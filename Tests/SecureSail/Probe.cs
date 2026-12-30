using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Solar;
using static Baseline;

internal static class Probe
{
    const string Address = "127.0.0.1";
    static readonly string Code = Guid.NewGuid().ToString("N");
    static readonly int Owner = Environment.CurrentManagedThreadId;
    static readonly WireTls Client = WireTls.Client("localhost");
    static readonly List<Socket> Listeners = new List<Socket>();
    static bool polling;
    static int pumps, callbacks, unobserved;
    static double peak;

    static void Caller()
    {
        if (!polling || Environment.CurrentManagedThreadId != Owner) throw new Exception("event outside owner Poll");
        ++callbacks;
    }

    static void Until(string stage, Func<bool> ok, Action poll, int ms = 7000)
    {
        var clock = Stopwatch.StartNew();
        do
        {
            var at = clock.Elapsed;
            polling = true;
            try { poll(); }
            finally { polling = false; }
            peak = Math.Max(peak, (clock.Elapsed - at).TotalMilliseconds);
            ++pumps;
            if (ok()) return;
            Thread.Sleep(2);
        } while (clock.ElapsedMilliseconds < ms);
        throw new Exception("deadline: " + stage);
    }

    static void Track(Wire server)
    {
        var field = typeof(Wire).GetField("listener", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var socket = (Socket)field.GetValue(server);
        var address = (IPEndPoint)socket.LocalEndPoint;
        if (!address.Address.Equals(IPAddress.Loopback)) throw new Exception("non-loopback endpoint");
        Listeners.Add(socket);
    }

    static void Track(Direct server)
    {
        var field = typeof(Direct).GetField("socket", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Track((Wire)field.GetValue(server));
    }

    static void Game(Fixture fixture, bool relay, bool require12 = false)
    {
        var captain = new GameSession();
        var ship = new Passage { design = 2, crew = 4, name = "Harbour" };
        captain.Begin(ship);
        var port = FreePort();
        using var server = new Direct(captain, ship, Address, port, Code, WireTls.Server(fixture.Server));
        Track(server);
        using var bridge = relay ? new Relay(fixture, port, require12) : null;
        var target = bridge?.Port ?? port;
        var crew = new GameSession();
        var entry = new Passage { join = -1, name = "Mate" };
        using var client = new Direct(crew, entry, Address, target, Code, Client);
        var live = new List<Direct> { server, client };
        var clock = Stopwatch.StartNew();
        double next = 0;
        void Pump()
        {
            foreach (var d in live) d.Poll();
            for (int i=0; i<8 && clock.Elapsed.TotalSeconds >= next; ++i) { captain.Tick(); next += 1.0/30; }
        }
        Until("game admission", () => crew.Self != null || client.Error != "", Pump);
        if (client.Error != "")
        {
            Check(crew.Id == 0 && crew.State == null && captain.Connections == 0 && string.IsNullOrEmpty(crew.Resume),
                "failed TLS setup leaves no guest seat, ticket or snapshot");
            throw new Exception("game admission: " + client.Error);
        }
        Check(crew.Id > 1 && crew.Self.rank < 2 && crew.Vessel.id == captain.Vessel.id && captain.Connections == 1,
            $"Direct encrypted join: protocol {Codec.Protocol}, authoritative berth + world");
        int frame = crew.State.frame;
        crew.Tick();
        Check(crew.State.frame == frame, "guest cannot advance the authoritative clock");
        using (var older = new Wire(Client))
        {
            bool refused = false;
            older.Joined += _ => {
                Caller();
                older.Send(0, Codec.Pack(Codec.Hello, new Passage { name="Older", join=-1, protocol=Codec.Protocol-1 }));
            };
            older.Message += (_, packet) => { Caller(); refused = packet[0] == Codec.Denied; };
            older.Connect(Address, target, Code);
            Until("version gate", () => refused, () => { Pump(); older.Poll(); });
            Check(captain.Connections == 1 && crew.Id > 1, "older game protocol refused without consuming a berth");
        }
        crew.Input(new Order { op = "room", n = (int)Room.Helm });
        Until("helm refusal", () => crew.NoticeId > 0, Pump);
        Check(crew.Notice == "Only the captain steers" && captain.State.Player(crew.Id).room != Room.Helm &&
            captain.Self.room == Room.Helm, "host denies crew helm; notice returns to guest");
        crew.Input(new Order { op = "room", n = (int)Room.Gun, m = 0 });
        Until("station", () => crew.Self?.room == Room.Gun && crew.State.frame > frame, Pump);
        Check(captain.State.Player(crew.Id).room == Room.Gun && crew.State.frame <= captain.State.frame,
            "authorized gun station replicated by compressed snapshot");
        var packet = VoicePacket.Encode(new short[VoicePacket.SamplesPerPacket]);
        bool up = false, down = false;
        captain.GotVoice = (who, bytes, gain, pan) => { Caller(); up = who == crew.Id && bytes.SequenceEqual(packet); };
        crew.GotVoice = (who, bytes, gain, pan) => { Caller(); down = who == captain.Id && bytes.SequenceEqual(packet); };
        crew.Talk(packet); captain.Talk(packet);
        Until("synthetic voice", () => up && down, Pump);
        Check(up && down, "synthetic proximity voice both ways on Poll owner");
        string ticket = crew.Resume;
        int hand = crew.Id;
        live.Remove(client); client.Dispose();
        Until("disconnect", () => captain.Connections == 0, Pump);
        var back = new GameSession();
        var retry = new Passage { join = -1, name = "Returned", resume = ticket };
        using var after = new Direct(back, retry, Address, target, Code, Client);
        live.Add(after);
        Until("reclaim", () => back.Self != null && back.State.frame >= frame + 12, Pump);
        Check(back.Id == hand && !string.IsNullOrEmpty(ticket) && back.Resume != ticket && captain.Connections == 1,
            "disconnect + reclaim same hand with rotated ticket");
        Console.WriteLine($"game frames={captain.State.frame} snapshotBytes={captain.BytesSent} guestFrame={back.State.frame}");
    }

    static void WireChecks(Fixture fixture)
    {
        int port = FreePort();
        using var server = new Wire(WireTls.Server(fixture.Server));
        server.Listen(port, Code, IPAddress.Loopback);
        Track(server);
        using var bridge = new Relay(fixture, port);
        int joins = 0, leaves = 0;
        server.Joined += _ => { Caller(); ++joins; };
        server.Left += _ => { Caller(); ++leaves; };
        server.Message += (peer, body) => { Caller(); server.Poll(); server.Send(peer, body); };
        void Reject(int endpoint, string name, string code, bool tls, string label)
        {
            using var guest = new Wire(WireTls.Client(name));
            bool joined = false;
            guest.Joined += _ => joined = true;
            guest.Connect(Address, endpoint, code);
            Until(label, () => guest.Error != null, () => { server.Poll(); guest.Poll(); });
            Check(!joined && guest.PeerId == 0 && joins == 0 && leaves == 0 && server.Error == null &&
                (tls ? guest.Error == "TLS authentication failed." : guest.Error.StartsWith("Join failed.")), label);
        }
        Reject(bridge.Port, "different.invalid", Code, true, "TLS name mismatch rejected before admission");
        using (var other = new Fixture())
        using (var untrusted = new Relay(other, port))
            Reject(untrusted.Port, "localhost", Code, true, "untrusted fixture rejected before admission");
        void InvalidLeaf(Fixture invalid, string label)
        {
            using (invalid)
            using (var wrong = new Relay(invalid, port))
            {
                Relay.Trusted = invalid;
                try { Reject(wrong.Port, "localhost", Code, true, label); }
                finally { Relay.Trusted = fixture; }
            }
        }
        InvalidLeaf(new Fixture(expired:true), "expired fixture rejected even with matching identity and trust anchor");
        InvalidLeaf(new Fixture(clientOnly:true), "client-only EKU rejected for TLS server");
        Reject(bridge.Port, "localhost", Guid.NewGuid().ToString("N"), false, "correct TLS but wrong invite refused");

        using var peer = new Wire(Client);
        var echoed = new List<byte[]>();
        int peerLeft = 0;
        peer.Left += i => { Caller(); ++peerLeft; };
        peer.Joined += i => { Caller(); if (i != 0) throw new Exception("wrong guest direction"); };
        peer.Message += (_, body) => { Caller(); echoed.Add(body); };
        void Pump() { server.Poll(); peer.Poll(); }
        peer.Connect(Address, bridge.Port, Code);
        Until("wire join", () => peer.PeerId != 0, Pump);
        var large = new byte[Wire.MaxPayload]; new Random(144).NextBytes(large);
        var messages = new [] { Array.Empty<byte>(), large, new byte[] {250,2}, large.Take(large.Length-1).ToArray() };
        foreach (var body in messages) peer.Send(0, body.ToArray());
        Until("TLS payloads", () => echoed.Count == messages.Length, Pump);
        Check(joins == 1 && leaves == 0 && messages.Zip(echoed).All(p => p.First.SequenceEqual(p.Second)),
            "empty, max 128 KiB, small and fragmented frames echoed in FIFO order; nested Poll ignored");
        for (int i=0; i<257; ++i) peer.Send(0, Array.Empty<byte>());
        Check(peer.Error == "Outgoing queue full." && peer.PeerId == 0 && peerLeft == 0, "256-frame backpressure closes without inline callback");
        Until("poll close", () => leaves == 1 && peerLeft == 1, Pump);
        peer.Connect(Address, bridge.Port, Code);
        Until("wire replace", () => peer.PeerId != 0, Pump);
        for (int i=0; i<8; ++i) peer.Send(0, large);
        Until("byte cap", () => leaves == 2 && peerLeft == 2, Pump);
        Check(peer.Error == "Outgoing queue full." && joins == 2 && server.Error == null, "1 MiB cap, reconnect, one Left per admitted link");
        using var healthy = new Wire(Client);
        healthy.Connect(Address, bridge.Port, Code);
        peer.Connect(Address, bridge.Port, Code);
        Until("idle pair", () => healthy.PeerId > 0 && peer.PeerId > 0, () => { Pump(); healthy.Poll(); });
        var timer = Stopwatch.StartNew();
        Until("idle timeout", () => leaves == 3, () => { server.Poll(); healthy.Poll(); }, 14500);
        Check(timer.ElapsedMilliseconds >= 11000 && healthy.PeerId > 0 && peerLeft == 2 && peer.PeerId > 0,
            $"idle link alone evicted after {timer.ElapsedMilliseconds} ms; healthy heartbeat retained; unpolled guest untouched");
        // The peer's last complete frame can be newer than the host's last read.
        // Its first Poll may still consume a buffered heartbeat before seeing EOF.
        Until("peer observes host close", () => peer.PeerId == 0, peer.Poll, 2000);
        bool received = false;
        healthy.Message += (_, b) => { Caller(); received = b.Length == 1 && b[0] == 9; };
        healthy.Send(0, new byte[] { 9 });
        Until("healthy after timeout", () => received, () => { server.Poll(); healthy.Poll(); });
        Check(peer.PeerId == 0 && peerLeft == 3 && healthy.Error == null, "owner Poll observes disconnect; healthy peer still exchanges data");
    }

    static int Main(string[] args)
    {
        try
        {
            TaskScheduler.UnobservedTaskException += (s, e) => { Interlocked.Increment(ref unobserved); e.SetObserved(); };
            using var fixture = new Fixture();
            Relay.Trusted = fixture;
            Relay.ReverseAcceptedSocket = args.SequenceEqual(new [] { "fixture" });
            Console.WriteLine($".NET {Environment.Version} mode={(Relay.ReverseAcceptedSocket ? "test-only dual TLS fixture" : "direct SslStream server")} owner={Owner}");
            Game(fixture, Relay.ReverseAcceptedSocket);
            if (Relay.ReverseAcceptedSocket)
            {
                Console.WriteLine("second .NET 8 game with TLS 1.2-only fixture (not Unity runtime)");
                Game(fixture, true, true);
                WireChecks(fixture);
            }
            Check(Listeners.All(s => s.SafeHandle.IsClosed), $"all {Listeners.Count} game listener handles closed");
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Check(unobserved == 0, "no unobserved Task faults at collection");
            Console.WriteLine($"pumps={pumps} callbacksChecked={callbacks} peakPumpMs={peak:F3} (includes first-use game JIT)");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine($"FAIL {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
            Console.WriteLine($"listener handles closed={Listeners.Count(s => s.SafeHandle.IsClosed)}/{Listeners.Count}");
            return 1;
        }
    }
}
