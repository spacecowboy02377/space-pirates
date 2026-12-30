using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Solar;

static class VersionGate
{
    static void Need(bool pass, string why)
    {
        if (!pass) throw new InvalidOperationException(why);
    }

    static GameSession Host()
    {
        var host = new GameSession();
        host.Begin(new Passage { name = "Host", design = 2, crew = 4 });
        return host;
    }

    // Build actual legacy bodies, not a Passage whose default could hide a missing version.
    static byte[] Hello(int join, string ticket, string version)
    {
        var body = JsonSerializer.Serialize(new { name = "Mate", design = 24, crew = 3, join, resume = ticket });
        if (version != null) body = body[..^1] + ",\"protocol\":" + version + "}";
        return Encoding.UTF8.GetBytes((char)Codec.Hello + body);
    }

    static GameSession Join(GameSession host, int peer, int join, string resume = null)
    {
        var client = new GameSession();
        host.Send = (to, packet) => { Need(to == peer, "wrong destination"); client.Receive(0, packet); };
        client.Send = (_, packet) => host.Receive(peer, packet);
        client.Request(new Passage { name = "Mate", design = 24, crew = 3, join = join, resume = resume });
        Need(client.Self != null && client.Id > 1 && !string.IsNullOrEmpty(client.Resume), "current admission");
        return client;
    }

    static void Reject(GameSession host, int join, string resume, string version)
    {
        var before = Codec.Print(host.State);
        var replies = new List<byte[]>();
        host.Send = (peer, packet) => { Need(peer == 27, "denial recipient"); replies.Add(packet); };
        host.Receive(27, Hello(join, resume, version));
        string label = $"version={version ?? "absent"} join={join} resume={resume != null}";
        Need(host.Connections == 0 && before == Codec.Print(host.State), label + ": changed roster or world");
        Need(replies.Count == 1 && replies[0][0] == Codec.Denied, label + ": expected only Denied");
        var client = new GameSession();
        client.Receive(0, replies.Single());
        Need(client.Notice.Contains("version") && client.Notice.Contains("same build") && client.Id == 0 &&
             client.Resume == "" && client.State == null, label + ": missing build advice or leaked state");
        host.Disconnect(27);
        Need(before == Codec.Print(host.State), label + ": disconnect left a reservation or AI hull");
    }

    static void MissingOrMalformed()
    {
        var host = Host();
        int heard = 0;
        host.GotVoice = (_, _, _, _) => heard++;
        host.ValidVoice = _ => true;
        var replies = new List<byte[]>();
        host.Send = (_, packet) => replies.Add(packet);
        var before = Codec.Print(host.State);
        host.Receive(7, null);
        host.Receive(7, Array.Empty<byte>());
        host.Receive(7, Codec.Pack(Codec.Run, new Order { op = "dock" }));
        host.Receive(7, new byte[] { Codec.Voice, 1 });
        Need(host.Connections == 0 && Codec.Print(host.State) == before && heard == 0 && replies.Count == 0,
             "pre-Hello guest could send orders or speech");
        foreach (var packet in new[] { new byte[] { Codec.Hello }, new byte[] { Codec.Hello, 123 },
                     Hello(-1, null, "null"), Hello(0, null, "\"4\""), Hello(-1, null, "4.5"),
                     Hello(0, null, "2147483648"), Hello(-1, null, new string(' ', 1024) + "4") })
        {
            replies.Clear();
            host.Receive(7, packet);
            Need(host.Connections == 0 && Codec.Print(host.State) == before && replies.Count == 1 &&
                 replies[0][0] == Codec.Denied, "malformed Hello must be denied, length " + packet.Length);
        }
        var guest = Join(host, 7, -1);
        int notices = guest.NoticeId;
        var ticket = guest.Resume;
        host.Receive(7, Hello(0, null, "3"));
        host.Receive(7, Hello(0, null, "4"));
        Need(guest.Id == 2 && guest.NoticeId == notices && guest.Resume == ticket && host.Connections == 1 &&
             host.State.ships.Count == 1, "duplicate Hello changed admission");
        Console.WriteLine("PASS no orders/voice without Hello; malformed Hello denied; retry admitted once; duplicates ignored");
    }

    static void ClientBoundary()
    {
        var guest = new GameSession();
        int heard = 0;
        guest.GotVoice = (_, _, _, _) => heard++;
        guest.ValidVoice = _ => true;
        guest.Receive(0, Codec.Pack(Codec.Accepted, new Welcome { id = 2, key = "unusable", protocol = 3 }));
        var host = Host();
        Join(host, 1, -1);
        guest.Receive(0, Codec.Snapshot(host.State));
        guest.Receive(0, new byte[] { Codec.Heard, 1, 0, 0, 0, 255, 128, Codec.Voice, 1 });
        Need(guest.Id == 0 && guest.State == null && guest.Resume == "" && guest.Notice.Contains("same build") &&
             guest.Notice.Contains("may already"), "legacy host must warn of possible allocation without importing state");
        Need(heard == 0, "speech accepted from incompatible host");
        foreach (var packet in new[] { new byte[] { Codec.Accepted },
                 Codec.Pack(Codec.Accepted, new Welcome { id = 1, protocol = 4 }) })
        {
            var bad = new GameSession();
            bad.Receive(0, packet);
            Need(bad.Id == 0 && bad.State == null && bad.Notice.Contains("Invalid") && !bad.Notice.Contains("Incompatible"),
                 "malformed Welcome must not be silent or blame a version mismatch");
        }
        byte[] request = null;
        var options = new Passage { join = -1, name = "Crew", protocol = 3 };
        guest.Send = (_, packet) => request = packet;
        guest.Request(options);
        Need(request[0] == Codec.Hello && Codec.Unpack<Passage>(request).protocol == 4 && options.protocol == 3,
             "outbound protocol must not depend on or alter caller options");
        Console.WriteLine("PASS old Welcome warns, no snapshot, speech or ticket; outbound v4 stamps a copy");
    }

    static void Main()
    {
        Need(Codec.Protocol == 4, "expected protocol 4");
        ClientBoundary();
        MissingOrMalformed();
        foreach (int join in new[] { -1, 0 })
        {
            var host = Host();
            string[] versions = { null, "0", "3", "5", "-1" };
            foreach (var version in versions) Reject(host, join, null, version);
            var guest = Join(host, 1, join);
            Need(guest.Id == 2 && (guest.Self.ship == host.Self.ship) == (join == -1), "bad identity or vessel");
            var hand = host.State.Player(guest.Id);
            host.Disconnect(1);
            int until = hand.reservedUntil;
            Need(hand.bot && hand.relief && until > 0, "missing reservation");
            foreach (var version in versions) Reject(host, join, guest.Resume, version);
            Need(hand.bot && hand.relief && hand.reservedUntil == until, "resume hold changed");
            var back = Join(host, 2, join, guest.Resume);
            Need(back.Id == guest.Id && back.Self.ship == guest.Self.ship && back.Resume != guest.Resume &&
                 host.State.Player(back.Id) == hand && !hand.bot && !hand.relief, "resume ticket lost or not rotated");
            Console.WriteLine($"PASS join={join}: absent, zero, v3, future and negative denied before allocation and resume; v4 reclaims same hand and ship, rotates ticket");
        }
    }
}
