using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Solar;

internal static partial class Program
{
    private static void Reconnect()
    {
        using var host = new Wire();
        using var client = new Wire();
        int port = FreePort(), joins = 0, leaves = 0, clientLeaves = 0;
        host.Joined += _ => { Caller(); joins++; };
        host.Left += _ => { Caller(); leaves++; };
        client.Left += id => { Caller(); Check(id == 0 && client.PeerId == 0, "Client disconnect identity"); clientLeaves++; };
        host.Listen(port, Code);
        client.Connect("127.0.0.1", port, Code + " ");
        Await(() => !string.IsNullOrEmpty(client.Error), host, client);
        Check(joins == 0 && client.PeerId == 0 && leaves + clientLeaves == 0, "Bad code produced an event");
        client.Connect("127.0.0.1", port, Code);
        Await(() => client.PeerId > 0, host, client);
        int first = client.PeerId;
        host.Drop(first);
        host.Drop(first);
        Check(leaves == 0, "Drop called a handler outside Poll");
        Await(() => clientLeaves == 1 && leaves == 1, host, client);
        client.Connect("127.0.0.1", port, Code);
        Check(client.PeerId == 0 && string.IsNullOrEmpty(client.Error), "Stale client state");
        Await(() => client.PeerId > first, host, client);
        // Replace a live connection without delivering callbacks from the old generation.
        int old = client.PeerId;
        client.Connect("127.0.0.1", port, Code);
        Await(() => client.PeerId > old && leaves == 2, host, client);
        client.Drop(0);
        Check(client.PeerId == 0 && clientLeaves == 1, "Local Drop should defer Left");
        Await(() => clientLeaves == 2 && leaves == 3, host, client);
        Check(joins == 3 && string.IsNullOrEmpty(host.Error), "Wrong lifecycle counts");
        client.Dispose();
        client.Dispose();
        Tick(client);
        host.Dispose();
        using var replacement = new Wire();
        replacement.Listen(port, Code);
        Check(string.IsNullOrEmpty(replacement.Error), "Port not reusable: " + replacement.Error);
    }

    private static void ReentrantDrop()
    {
        using var host = new Wire();
        using var client = new Wire();
        int port = FreePort();
        host.Listen(port, Code);
        client.Connect("127.0.0.1", port, Code);
        Await(() => client.PeerId > 0, host, client);
        var calls = new List<int>();
        host.Message += (id, bytes) => { Caller(); calls.Add(bytes[0]); host.Drop(id); host.Poll(); };
        host.Left += _ => { Caller(); calls.Add(-1); };
        client.Send(0, new byte[] { 1 });
        client.Send(0, new byte[] { 2 });
        Await(() => client.PeerId == 0, host, client);
        Check(calls.SequenceEqual(new[] { 1, -1 }), "Delivery after Drop");
        host.Joined += _ => host.Dispose();
        client.Connect("localhost", port, Code);
        Await(() => !string.IsNullOrEmpty(client.Error), host, client);
        Check(calls.Count == 2, "Stale callbacks after disposal");
    }

    private static void Pressure()
    {
        using var host = new Wire();
        using var fast = new Wire();
        using var slow = new Wire();
        int port = FreePort(), left = 0, reply = 0;
        host.Listen(port, Code);
        fast.Connect("127.0.0.1", port, Code);
        slow.Connect("127.0.0.1", port, Code);
        Await(() => fast.PeerId != 0 && slow.PeerId != 0, host, fast, slow);
        int stuck = slow.PeerId;
        host.Left += id => { Caller(); Check(id == stuck, "Dropped wrong client"); left++; };
        fast.Message += (_, data) => { Caller(); reply = data.Single(); };
        var bulk = new byte[128 * 1024];
        for (int i = 0; i < 40 && left == 0; i++)
        {
            host.Send(stuck, bulk);
            Tick(host, fast); // Slow client never drains its socket.
        }
        Check(left == 1, "Backlog should close the slow link");
        host.Send(fast.PeerId, new byte[] { 9 });
        Await(() => reply == 9, host, fast);
        Check(string.IsNullOrEmpty(host.Error), "Peer overflow must not poison listener");
        for (int i = 0; i < 257; i++) fast.Send(0, Array.Empty<byte>());
        Check(fast.PeerId == 0 && !string.IsNullOrEmpty(fast.Error), "Tiny frames must also hit a bound");
    }

    private static void BadSettings()
    {
        using var first = new Wire();
        using var other = new Wire();
        int port = FreePort();
        first.Listen(port, Code);
        other.Listen(port, Code);
        Check(!string.IsNullOrEmpty(other.Error), "Duplicate bind");
        foreach (var item in new[] { ("127.0.0.1", -1, Code), ("::1", 65536, Code),
            ("not an IP", port, Code), ("localhost", port, " "), ("localhost", port, new string('é', 65)) })
        {
            other.Connect(item.Item1, item.Item2, item.Item3);
            Check(!string.IsNullOrEmpty(other.Error) && other.PeerId == 0, "Bad configuration");
        }
        other.Connect("127.0.0.1", FreePort(), Code);
        Await(() => !string.IsNullOrEmpty(other.Error), other);
        other.Connect(Socket.OSSupportsIPv6 ? IPAddress.IPv6Loopback.ToString() : "localhost", port, Code);
        Await(() => other.PeerId > 0, first, other);
    }
}
