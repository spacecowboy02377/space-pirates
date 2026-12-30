using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Solar;
using static Checks;

// Two observers of the same Instruments snapshot. No simulated advice or pilot.
readonly record struct Advice(string Mentor, string Pilot, Readout R) {
    public bool Risk => Pilot.Contains("intercept risk") || Pilot.Contains("gun risk");
    public bool Ore(Deposit n) => Pilot.StartsWith((n.gold ? "Gold #" : "Iron #") + n.id + " ");
    public bool Listed {
        get {
            string line = R.route;
            return line != "" && R.items.Any(row => row.key == "" && row.text == line);
        }
    }
    public bool Offers(string text) => R.advice.Contains(text) || R.items.Any(row => row.text.Contains(text));
    public bool ShowsLesson => Mentor != "" && R.advice == Mentor;
}

sealed class Bridge {
    public readonly GameSession Game = new() { ValidVoice = VoicePacket.Valid };
    public readonly Instruments Ui;
    readonly FirstWatch mentor = new();
    public World W => Game.State;
    public Ship S => Game.Vessel;
    public Hand H => Game.Self;
    public int Heard, Speaker;
    public readonly bool Solo;
    public Bridge(bool solo = false) {
        Solo = solo;
        Ui = new Instruments(Game, solo);
        Game.GotVoice = (id, data, gain, pan) => {
            Need(VoicePacket.Decode(data)?.Length == VoicePacket.SamplesPerPacket && gain > 0 && Math.Abs(pan) <= 1, "voice decode");
            Heard++; Speaker = id;
        };
    }
    public Advice See(string label = null) {
        var r = Ui.View();
        var a = new Advice(mentor.Hint(W, S, H, r), PilotBook.Report(W, S, H), r);
        Need(a.Mentor.Length <= 68 && a.Pilot.Length <= 68, "overlong advice");
        if (label != null) {
            Console.WriteLine($"  f{W.frame} {label}: {(Solo ? "solo" : "shared")} {H.room} lock={r.locked} ({r.distance:F1}m) nav={S.nav} v={r.speed:F1} mine={H.mine}");
            Console.WriteLine($"    raw: {a.Mentor} | {a.Pilot}");
            Console.WriteLine($"    HUD: {r.advice} | {r.warning}" + (a.Listed ? $" | {r.heading}: {r.route}" : ""));
        }
        return a;
    }
    public void Press(params string[] keys) {
        foreach (var key in keys) {
            int before = Game.NoticeId;
            Ui.Press(key);
            Need(before == Game.NoticeId, key + " denied: " + Game.Notice);
        }
    }
    public void Select(int id) => Press("target:" + id);
    public void Talk() => Game.Talk(VoicePacket.Encode(new short[VoicePacket.SamplesPerPacket]));
}

sealed class Voyage {
    public readonly Bridge Host;
    public World W => Host.W;
    public Hand H => Host.H;
    public Ship S => Host.S;
    public Deposit First => W.nodes.First(n => !n.gold);
    public Deposit Second => W.nodes.Where(n => !n.gold).Skip(1).First();
    readonly Dictionary<int, Bridge> peers = new();
    int nextPeer;
    public Voyage(int crew = 4, bool raid = false, int design = 2, int existing = 0, bool shared = false) {
        Host = new Bridge(!shared);
        // In-memory initial condition only, never read or write a save.
        var pending = existing == 0 ? null : new Ledger { design = design, contract = existing, credits = 250 };
        Host.Game.Begin(new Passage { name = "Watch", design = design, crew = crew, raid = raid }, pending);
        Host.Game.Send = (peer, bytes) => peers[peer].Game.Receive(0, bytes);
        Need(W.Count(S.id) == crew && W.automated && W.raiders == raid, "venue start");
    }
    public Bridge Join(bool rival = false, string resume = null) {
        Need(!Host.Solo, "cannot join solo mode");
        int peer = ++nextPeer;
        var b = peers[peer] = new Bridge();
        b.Game.Send = (_, bytes) => Host.Game.Receive(peer, bytes);
        b.Game.Request(new Passage { name = "Peer" + peer, join = rival ? 0 : -1, design = 5, crew = 3, resume = resume });
        Need(b.H != null && b.W != W && b.W.frame == W.frame && W.Player(b.H.id) != null, "handshake: " + b.Game.Notice);
        return b;
    }
    public void Leave(Bridge b) {
        int id = peers.Single(p => p.Value == b).Key;
        Host.Game.Disconnect(id); peers.Remove(id); b.Game.Disconnect(0);
        Need(Host.Game.Connections == peers.Count && b.W == null, "disconnect");
    }
    public void Tick(int ticks = 1) { for (int i = 0; i < ticks; i++) Host.Game.Tick(); }
    public void Until(Func<bool> done, int limit = 1800) {
        while (!done() && limit-- > 0) Tick();
        if (!done()) { Host.See("TIMEOUT"); throw new InvalidOperationException("timed out waiting for voyage transition"); }
    }
    public void Sign(int contract = 1, Bridge also = null) {
        Host.Press("dock", "market");
        if (also != null) { Tick(3); also.Press("market"); }
        // The crew stands beside the captain. Walk to the centre of the booth, not its near edge.
        foreach (int x in new[] { 0, 1, 1, 1 }) {
            var move = new Order { op = "move", x = x, z = 1 - x };
            Need(Host.Game.Input(move) && (also == null || also.Game.Input(move)), "walk to factor");
            Tick(12);
        }
        Need(World.Vendor(H) == 2 && (also == null || World.Vendor(also.H) == 2 && World.Vendor(W.Player(also.H.id)) == 2), "factor for every signer");
        Host.Press("quest:" + contract);
        if (also != null) { also.Press("quest:" + contract); Need(W.Player(also.H.id).contract == contract, "crew contract"); }
        Host.Press("dock"); Tick(3);
        Need(H.contract == contract && !S.docked && World.Helm(H, S), "cast off");
    }
    public void Sail(Deposit n) {
        Host.Select(n.id); Host.Press("course");
        Need(S.nav == n.id, "course to " + n.id);
        Until(() => S.nav == 0 && S.v.Length() <= 8, 5400);
        Need(V.Distance(S.p, n.p) <= 54, "pilot arrived");
    }
    public void Extract(Deposit n) {
        Host.Press("mine"); Need(H.mine == n.id, "cut started");
        Until(() => H.mine == 0, 2000);
        Need(n.cool > 0 && H.progress > 0, "actual extraction");
    }
}

static partial class Checks {
    static int passed, failed, errors;
    public static void Need(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); }
    static void Check(bool ok, string reason) {
        Console.WriteLine((ok ? "  PASS " : "  FAIL ") + reason);
        if (ok) passed++; else failed++;
    }
    static int Main(string[] args) {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.WriteLine($".NET {Environment.Version}; GameSession.Tick dt={World.Dt:F6}s; raw: FirstWatch | PilotBook; HUD: advice | warning | optional panel row");
        int count = 0;
        foreach (var run in Cases) {
            string name = run.Method.Name;
            if (args.Length > 0 && !args.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
            Console.WriteLine("\n" + name); count++;
            try { run(); } catch (Exception ex) { Console.WriteLine("  ERROR " + ex); errors++; }
        }
        Console.WriteLine($"\nCases={count}, checks passed={passed}, failed={failed}, setup/errors={errors}");
        return errors > 0 || count == 0 ? 2 : failed > 0 ? 1 : 0;
    }
}
