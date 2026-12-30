using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

internal static partial class Program
{
    private static void FrameBoundaries()
    {
        // Exercise the exact incremental codec used by Wire before involving a socket.
        var input = new Wire.FrameReader();
        var random = new Random(2026);
        foreach (int size in new[] { 0, 1, 255, 256, 65535, 65536, 131071, 131072, 0 })
        {
            byte[] original = new byte[size];
            random.NextBytes(original);
            byte[] encoded = Wire.EncodeFrame(Wire.Kind.Data, original);
            Check(encoded.SequenceEqual(Frame(4, original)), "Unexpected wire representation");
            byte[] decoded = null;
            for (int cursor = 0; cursor < encoded.Length;)
            {
                var segment = input.Pending;
                int length = Math.Min(segment.Count, cursor < 5 ? 1 : random.Next(1, 2000));
                Buffer.BlockCopy(encoded, cursor, segment.Array, segment.Offset, length);
                Check(input.Commit(length, Wire.Phase.Ready, out var kind, out decoded), "Refused valid header");
                cursor += length;
                Check((decoded != null) == (cursor == encoded.Length), "Early or late frame emission");
                if (decoded != null) Check(kind == Wire.Kind.Data, "Wrong frame type");
            }
            Check(decoded.SequenceEqual(original), "Payload changed during fragmentation");
        }
        foreach (int size in new[] { -1, int.MinValue, 131073, int.MaxValue })
        {
            var bad = new Wire.FrameReader();
            Header(4, size).CopyTo(bad.Pending.Array, 0);
            Check(!bad.Commit(5, Wire.Phase.Ready, out _, out _), "Accepted bad size " + size);
        }
        foreach (var phase in new[] { Wire.Phase.AwaitChallenge, Wire.Phase.AwaitProof, Wire.Phase.AwaitWelcome })
        {
            var early = new Wire.FrameReader();
            Header(4, 131072).CopyTo(early.Pending.Array, 0);
            Check(!early.Commit(5, phase, out _, out _), "Accepted data before validation");
        }
        using var wire = new Wire();
        bool rejected = false;
        try { wire.Send(0, new byte[131073]); }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "Caller payload bound");
    }

    private static void SendQueue()
    {
        var queue = new Wire.Outbox();
        var bulk = new byte[131072];
        new Random(65536).NextBytes(bulk);
        var frame = Frame(4, bulk);
        for (int i = 0; i < 7; i++) Check(queue.TryEnqueue(Wire.Kind.Data, bulk), "Premature byte limit");
        Check(!queue.TryEnqueue(Wire.Kind.Data, bulk), "Byte limit exceeded");
        Array.Clear(bulk);
        for (int i = 0; i < 7; i++)
        {
            int offset = 0;
            while (offset != frame.Length)
            {
                var pending = queue.Pending;
                int bytes = Math.Min(701, pending.Count);
                Check(bytes > 0 && pending.AsSpan(0, bytes).SequenceEqual(frame.AsSpan(offset, bytes)), "Corrupt partial write");
                queue.Advance(bytes);
                offset += bytes;
            }
        }
        Check(queue.Count == 0, "Queue failed to drain");
        for (int i = 0; i < 256; i++) Check(queue.TryEnqueue(Wire.Kind.Data, new byte[] { (byte)i }), "Premature count limit");
        Check(!queue.TryEnqueue(Wire.Kind.Data, Array.Empty<byte>()), "Frame count limit exceeded");
        for (int i = 0; i < 256; i++)
        {
            Check(queue.Pending.Array[5] == i, "Outbound ordering");
            queue.Advance(6);
        }
        Check(queue.Count == 0 && queue.TryEnqueue(Wire.Kind.Data, bulk), "Queue did not regain capacity");
    }

    private static void Snapshot()
    {
        using var host = new Wire();
        using var client = new Wire();
        int port = FreePort();
        host.Listen(port, Code);
        client.Connect("127.0.0.1", port, Code);
        Await(() => client.PeerId != 0, host, client);
        var received = new List<byte[]>();
        host.Message += (peer, message) => { Caller(); host.Send(peer, message); };
        client.Message += (_, message) => { Caller(); received.Add(message); };
        const int limit = 128 * 1024;
        var source = new byte[limit];
        new Random(2026).NextBytes(source);
        source[0] = 250; // A leading application type is never interpreted by Wire.
        var messages = new[] { new byte[] { 4 }, source, source.Take(limit - 1).ToArray(), Array.Empty<byte>() };
        foreach (byte[] payload in messages) client.Send(0, payload);
        Await(() => received.Count == messages.Length, host, client);
        for (int i = 0; i < messages.Length; i++) Check(received[i].SequenceEqual(messages[i]), "Corrupt or reordered snapshot");
        bool rejected = false;
        try { client.Send(0, new byte[limit + 1]); }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected && client.PeerId > 0, "Oversized send must fail locally");
    }
}
