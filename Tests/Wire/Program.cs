using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Solar;

internal static partial class Program
{
    private const string Code = "salt / étoile ⭐";
    private static int owner;
    private static bool polling;

    public static int Main(string[] args)
    {
        owner = Environment.CurrentManagedThreadId;
        Action[] tests =
        {
            TwoClients, Snapshot, FrameBoundaries, SendQueue, VoiceCodec, CapturePacing, VoiceRouting, Reconnect, ReentrantDrop, Pressure,
            BadFrames, BadWelcome, BadSettings, IdleAndHandshakeTimeouts
        };
        int passed = 0;
        foreach (Action test in tests)
        {
            if (args.Length > 0 && !args.Contains(test.Method.Name)) continue;
            var elapsed = Stopwatch.StartNew();
            try { test(); }
            catch (Exception failure)
            {
                Console.Error.WriteLine($"FAIL {test.Method.Name}: {failure}");
                return 1;
            }
            Console.WriteLine($"PASS {test.Method.Name} ({elapsed.ElapsedMilliseconds} ms)");
            passed++;
        }
        Console.WriteLine($"Passed {passed} test(s).");
        return passed > 0 ? 0 : 2;
    }

    private static void Check(bool condition, string why)
    {
        if (!condition) throw new InvalidOperationException(why);
    }

    private static void Caller()
    {
        Check(polling && owner == Environment.CurrentManagedThreadId, "Events must come only from Poll on its caller");
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static void Tick(params Wire[] wires)
    {
        foreach (Wire wire in wires)
        {
            polling = true;
            try { wire.Poll(); }
            finally { polling = false; }
        }
    }

    private static void Await(Func<bool> done, params Wire[] wires) => AwaitFor(3000, done, wires);

    private static void AwaitFor(int ms, Func<bool> done, params Wire[] wires)
    {
        var timer = Stopwatch.StartNew();
        while (!done())
        {
            if (timer.ElapsedMilliseconds >= ms)
                throw new TimeoutException(string.Join("; ", wires.Select(w => $"peer={w.PeerId}, error={w.Error}")));
            Tick(wires);
            Thread.Sleep(1);
        }
    }

    private static void TwoClients()
    {
        using var host = new Wire();
        using var a = new Wire();
        using var b = new Wire();
        Wire[] all = { host, a, b };
        var ids = new List<int>();
        var input = new List<(int sender, byte[] data)>();
        var replies = new List<byte[]>();
        int joined = 0, stray = 0;
        host.Joined += id => { Caller(); ids.Add(id); };
        host.Message += (id, data) => { Caller(); input.Add((id, data)); };
        foreach (Wire client in new[] { a, b })
            client.Joined += id => { Caller(); Check(id == 0 && client.PeerId > 0, "Joined before welcome"); joined++; };
        a.Message += (id, data) => { Caller(); Check(id == 0, "Not from server"); replies.Add(data); };
        b.Message += (_, __) => { Caller(); stray++; };
        int port = FreePort();
        host.Listen(port, Code);
        a.Connect("127.0.0.1", port, Code);
        b.Connect("localhost", port, Code);
        Check(all.All(w => w.PeerId == 0 && string.IsNullOrEmpty(w.Error)), "Initial state");
        Await(() => joined == 2 && ids.Count == 2, all);
        Check(a.PeerId != b.PeerId && ids.Contains(a.PeerId) && ids.Contains(b.PeerId) && host.PeerId == 0, "Peer identity");
        var data = Enumerable.Range(0, 256).Select(n => (byte)n).ToArray();
        byte[] copy = (byte[])data.Clone();
        a.Send(0, data);
        data[17] = 0;
        b.Send(0, Array.Empty<byte>());
        a.Send(b.PeerId, new byte[] { 42 });
        Await(() => input.Count >= 2, all);
        Check(input.Single(x => x.sender == a.PeerId).data.SequenceEqual(copy), "Caller buffer not snapshotted");
        Check(input.Single(x => x.sender == b.PeerId).data.Length == 0, "Empty message");
        Check(replies.Count == 0 && stray == 0, "Unexpected relay");
        host.Send(a.PeerId, copy);
        Await(() => replies.Count != 0, all);
        Check(replies.Single().SequenceEqual(copy) && stray == 0 && input.Count == 2, "Misrouted reply");
    }
}
