using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Solar;

internal static partial class Program
{
    // Independent encoder/reader to exercise fragmentation, invalid sizes and protocol states.
    private static byte[] Header(byte kind, int length)
    {
        var header = new byte[5];
        header[0] = kind;
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(1), length);
        return header;
    }

    private static byte[] Frame(byte kind, byte[] body) => Header(kind, body.Length).Concat(body).ToArray();

    private static byte[] ReadFrame(TcpClient raw, byte kind, int size, params Wire[] other)
    {
        Await(() => raw.Available >= size + 5, other);
        var bytes = new byte[size + 5];
        raw.GetStream().ReadExactly(bytes);
        Check(bytes.Take(5).SequenceEqual(Header(kind, size)), "Unexpected control frame");
        return bytes.Skip(5).ToArray();
    }

    private static TcpClient Open(int port)
    {
        var raw = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true, SendTimeout = 2000, ReceiveTimeout = 2000 };
        raw.Connect(IPAddress.Loopback, port);
        return raw;
    }

    private static bool Closed(TcpClient raw)
    {
        if (!raw.Client.Poll(0, SelectMode.SelectRead)) return false;
        var pending = new byte[256];
        try { return raw.Client.Receive(pending) == 0; }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset) { return true; }
    }

    private static int Authenticate(TcpClient raw, Wire host)
    {
        byte[] challenge = ReadFrame(raw, 1, 32, host);
        byte[] proof = HMACSHA256.HashData(Encoding.UTF8.GetBytes(Code), challenge);
        raw.GetStream().Write(Frame(2, proof));
        return BinaryPrimitives.ReadInt32BigEndian(ReadFrame(raw, 3, 4, host));
    }

    private static void BadFrames()
    {
        using var host = new Wire();
        int port = FreePort(), joins = 0, leaves = 0, messages = 0, lastId = 0;
        host.Joined += id => { Caller(); joins++; lastId = id; };
        host.Left += id => { Caller(); leaves++; Check(id == lastId, "Mismatched departure"); };
        host.Message += (id, data) =>
        {
            Caller();
            Check(id == lastId && data.SequenceEqual(new byte[] { 0, 250, 0, 255 }), "Fragmentation corrupted message");
            messages++;
        };
        host.Listen(port, Code);
        foreach (byte[] bad in new[] { Header(4, 0), Header(2, -1), Header(2, int.MaxValue), Header(77, 0), Frame(2, new byte[32]) })
        {
            using var raw = Open(port);
            ReadFrame(raw, 1, 32, host);
            raw.GetStream().Write(bad);
            Await(() => Closed(raw), host);
        }
        Check(joins + leaves + messages == 0, "Pre-authentication application traffic");
        foreach (byte[] bad in new[] { Header(4, 131073), Header(4, -1), Header(4, int.MaxValue), Header(2, 32),
            Header(3, 4), Header(5, 1), Header(0, 0), Header(255, 0) })
        {
            using var raw = Open(port);
            int id = Authenticate(raw, host);
            Check(id > 0 && id == lastId, "Assigned ID");
            raw.GetStream().Write(bad);
            Await(() => joins == leaves, host);
        }
        using (var raw = Open(port))
        {
            Authenticate(raw, host);
            foreach (byte b in Frame(4, new byte[] { 0, 250, 0, 255 }))
            {
                raw.GetStream().WriteByte(b);
                Tick(host);
            }
            Await(() => messages == 1, host);
            raw.GetStream().Write(Header(4, 131072));
            raw.GetStream().WriteByte(1); // EOF mid-body must not become a Message.
        }
        Await(() => leaves == joins, host);
        Check(messages == 1 && string.IsNullOrEmpty(host.Error), "Malformed peer disrupted listener");
    }

    private static void BadWelcome()
    {
        using var fake = new TcpListener(IPAddress.Loopback, 0);
        fake.Start();
        using var client = new Wire();
        int events = 0;
        client.Joined += _ => events++;
        client.Message += (_, __) => events++;
        client.Left += _ => events++;
        foreach (var bad in new[] { Header(4, 0), Header(3, 0), Frame(3, new byte[4]), Frame(3, BitConverter.GetBytes(-1)) })
        {
            client.Connect("127.0.0.1", ((IPEndPoint)fake.LocalEndpoint).Port, Code);
            Await(fake.Pending, client);
            using var raw = fake.AcceptTcpClient();
            raw.GetStream().Write(Frame(1, new byte[32]));
            ReadFrame(raw, 2, 32, client);
            raw.GetStream().Write(bad);
            Await(() => !string.IsNullOrEmpty(client.Error), client);
            Check(events == 0 && client.PeerId == 0, "Invalid host accepted");
        }
    }

    private static void IdleAndHandshakeTimeouts()
    {
        using var host = new Wire();
        using var active = new Wire();
        int port = FreePort(), departed = 0;
        host.Listen(port, Code);
        host.Left += id => { Caller(); departed = id; };
        active.Connect("127.0.0.1", port, Code);
        Await(() => active.PeerId > 0, host, active);
        using var partial = Open(port);
        using var silent = Open(port);
        ReadFrame(partial, 1, 32, host);
        partial.GetStream().WriteByte(2);
        int id = Authenticate(silent, host);
        silent.GetStream().Write(Header(4, 131072));
        silent.GetStream().WriteByte(42);
        var timer = Stopwatch.StartNew();
        AwaitFor(7500, () => Closed(partial), host, active);
        Check(timer.ElapsedMilliseconds >= 4000 && departed == 0, "Premature handshake timeout or spurious Left");
        AwaitFor(10000, () => departed != 0, host, active);
        Check(departed == id && timer.ElapsedMilliseconds >= 11000 && active.PeerId > 0 &&
              string.IsNullOrEmpty(active.Error), "Silence timeout or heartbeat failure");
        int reply = 0;
        active.Message += (_, bytes) => reply = bytes.Single();
        host.Send(active.PeerId, new byte[] { 99 });
        Await(() => reply == 99, host, active);
    }
}
