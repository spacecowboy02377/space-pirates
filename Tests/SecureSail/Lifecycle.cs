using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Solar;
using static Baseline;

// This executable links the candidate verbatim. Inspect only our own in-memory task and socket lifetimes.
internal static class Lifecycle
{
    const string Local = "127.0.0.1";
    static readonly string Code = Guid.NewGuid().ToString("N");
    static readonly WireTls Client = WireTls.Client("localhost");
    static double peak;
    static int polls, events;
    static object Field(object o, string field) => o.GetType().GetField(field,
        BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
    static IList Links(Wire wire) => (IList)Field(wire, "links");

    static void Wait(string stage, Func<bool> done, Action action, int limit = 3000)
    {
        var watch = Stopwatch.StartNew();
        while (!done())
        {
            if (watch.ElapsedMilliseconds >= limit) throw new Exception("deadline: " + stage);
            var started = watch.Elapsed;
            action();
            peak = Math.Max(peak, (watch.Elapsed - started).TotalMilliseconds);
            ++polls;
            Thread.Sleep(2);
        }
    }

    static void Refused(Action ctor, string label)
    {
        try { ctor(); }
        catch (ArgumentException) { Check(true, label); return; }
        throw new Exception(label);
    }

    static Wire Monitor(Wire instance)
    {
        instance.Joined += _ => events++;
        instance.Left += _ => events++;
        instance.Message += (_, _) => events++;
        return instance;
    }

    static void Config(Fixture f)
    {
        Refused(() => new Wire(null), "null TLS configuration cannot select private TCP");
        Refused(() => WireTls.Server(f.Anchor), "host identity must have a private key");
        Refused(() => WireTls.Client(""), "empty target cannot skip name validation");
        Refused(() => WireTls.Client("localhost\0other"), "invalid target refused");
        using var a = new Wire(Client);
        using var b = new Wire(WireTls.Server(f.Server));
        int port = FreePort();
        a.Listen(port, Code, IPAddress.Loopback);
        b.Connect(Local, port, Code);
        Check(a.Error != null && b.Error != null && Links(a).Count == 0 && Links(b).Count == 0, "wrong role fails closed");
        var session = new GameSession(); session.BeginHarbour(false);
        Refused(() => new Direct(session, null, Local, port, Code.Substring(0,7), WireTls.Server(f.Server)), "Direct still refuses short invite");
        Refused(() => new Direct(session, null, Local, 0, Code, WireTls.Server(f.Server)), "Direct still refuses invalid port");
    }

    static void Stalled(string action)
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start(2);
        int port = ((IPEndPoint)silent.LocalEndpoint).Port;
        using var guest = Monitor(new Wire(Client));
        var clock = Stopwatch.StartNew();
        guest.Connect(Local, port, Code);
        Wait("accept", silent.Pending, guest.Poll);
        using var far = silent.AcceptSocket();
        Wait("TLS started", () => far.Available > 0, guest.Poll);
        var link = Links(guest)[0];
        var socket = (Socket)Field(link, "Socket");
        var handshake = (Task)Field(Field(link, "Secure"), "handshake");
        if (handshake.IsCompleted || guest.PeerId != 0) throw new Exception("stall was not pending");
        var cancel = Stopwatch.StartNew();
        switch (action)
        {
            case "drop": guest.Drop(0); break;
            case "dispose": guest.Dispose(); guest.Dispose(); break;
            case "replace": guest.Connect(Local, port, Code); break;
            case "deadline": Wait("handshake timeout", () => guest.Error != null, guest.Poll, 6500); break;
            default: throw new Exception("invalid case");
        }
        double blocked = cancel.Elapsed.TotalMilliseconds;
        Wait("retire handshake", () => handshake.IsCompleted && socket.SafeHandle.IsClosed, guest.Poll, 1500);
        guest.Poll();
        bool withinBound = action == "deadline" ? clock.ElapsedMilliseconds >= 4700 && clock.ElapsedMilliseconds < 6600 : blocked < 500;
        Check(guest.PeerId == 0 && events == 0 && !handshake.IsCompletedSuccessfully && withinBound &&
            (action == "deadline" ? guest.Error != null : guest.Error == null),
            $"stalled TLS {action} at 127.0.0.1:{port}: {clock.ElapsedMilliseconds} ms total; original task retired, socket closed, no events");
    }

    static void MixedMode()
    {
        using var legacy = Monitor(new Wire());
        using var secure = Monitor(new Wire(Client));
        int port = FreePort();
        legacy.Listen(port, Code, IPAddress.Loopback);
        secure.Connect(Local, port, Code);
        Wait("private TCP mismatch", () => secure.Error != null, () => { legacy.Poll(); secure.Poll(); });
        Check(events == 0 && secure.PeerId == 0 && secure.Error == "TLS authentication failed." && legacy.Error == null,
            "TLS guest never retries a private TCP host in plaintext");
    }

    static void PendingCap(Fixture f)
    {
        int port = FreePort();
        using var server = Monitor(new Wire(WireTls.Server(f.Server)));
        server.Listen(port, Code, IPAddress.Loopback);
        var listener = (Socket)Field(server,"listener");
        var sockets = Enumerable.Range(0, 33).Select(_ => new TcpClient(AddressFamily.InterNetwork)).ToArray();
        try
        {
            for (int i=0; i<32; ++i)
            {
                sockets[i].ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
                if ((i+1)%16 != 0) continue;
                server.Poll();
                if (Links(server).Count != i+1-8) throw new Exception("accepts per Poll");
                server.Poll();
                if (Links(server).Count != i+1) throw new Exception("pending budget");
            }
            sockets[32].ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
            Wait("excess socket closed", () => sockets[32].Client.Poll(0, SelectMode.SelectRead), server.Poll);
            var links = Links(server).Cast<object>().ToArray();
            var tasks = links.Select(l => (Task)Field(Field(l,"Secure"),"handshake")).ToArray();
            Check(links.Length == 32 && events == 0 && server.Error == null && sockets.All(s => s.Available == 0),
                "8 accepts per Poll; 32 pending limit; excess peer closed; no challenge before TLS");
            server.Dispose();
            Wait("server cancellation", () => tasks.All(t => t.IsCompleted), server.Poll, 2000);
            Check(listener.SafeHandle.IsClosed && links.All(l => ((Socket)Field(l,"Socket")).SafeHandle.IsClosed) &&
                tasks.All(t => !t.IsCompletedSuccessfully) && events == 0, "pending server batch cancelled and listener released");
        }
        finally { foreach (var socket in sockets) socket.Dispose(); }
    }

    public static int Main()
    {
        try
        {
            Console.WriteLine($".NET {Environment.Version} exact patch, no TLS test substitutions");
            using var fixture = new Fixture();
            Config(fixture);
            Stalled("drop"); Stalled("dispose"); Stalled("replace"); Stalled("deadline");
            MixedMode(); PendingCap(fixture);
            Check(peak < 500 && polls > 50, $"responsive while stalled: {polls} polls, peak {peak:F3} ms");
            return 0;
        }
        catch (Exception ex) { Console.WriteLine($"FAIL {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}"); return 1; }
    }
}
