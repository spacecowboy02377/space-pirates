using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static ClearSignal;

// Real commands, 30 Hz host, 10 Hz compressed copies, no transport or save path.
sealed class Seat {
    public readonly GameSession G = new GameSession();
    public readonly Instruments Ui;
    public Seat() { Ui = new Instruments(G); }
    public Hand H => G.Self;
    public Ship S => G.Vessel;
    public int Id => G.Id;
    public string Notice => G.Notice;
    public void Press(string key) => Ui.Press(key);
    public Readout Read() => Ui.View();
    public string[] Log() {
        Read(); // Apply the first authoritative docking transition before choosing a panel.
        if (Ui.Tab != 8) Press("tab:8");
        var page = Read();
        Need(page.tab == 8, "Voyage log is not open");
        return page.items.Where(r => r.key == "").Select(r => r.text).ToArray();
    }
    public Signal[] Events(string kind) => G.State.events.Where(e => e.ship == S.id && e.kind == kind).ToArray();
    public void Offered(string key) {
        Need(Read().items.Any(r => r.key == key), "no offer " + key);
        Press(key);
    }
}

sealed class Match {
    public readonly Seat Host = new Seat();
    readonly Dictionary<int,Seat> peers = new Dictionary<int,Seat>();
    int lastLink;
    public World W => Host.G.State;
    public Match() {
        Host.G.Begin(new Passage { name = "Gale", design = 2, crew = 3 });
        Host.G.Send = (link, bytes) => peers[link].G.Receive(0, bytes);
        Host.Read();
    }
    public Seat Join(string name, int ship = -1) {
        int link = ++lastLink;
        var p = peers[link] = new Seat();
        p.G.Send = (_, bytes) => Host.G.Receive(link, bytes);
        p.G.Request(new Passage { name = name, join = ship, design = 10, crew = 4 });
        Need(p.H != null && p.G.State != W, "admission: " + p.Notice);
        p.Read();
        return p;
    }
    public void Leave(Seat s) {
        int link = peers.Single(kv => kv.Value == s).Key;
        Host.G.Disconnect(link);
        peers.Remove(link);
    }
    public void Step(int ticks = 3) { while (ticks-- > 0) Host.G.Tick(); }
    public void Until(Func<bool> done) {
        for (int i = 0; i < 600 && !done(); i++) Step();
        Need(done(), "condition not met by frame " + W.frame);
    }
    public void Visit(Seat p, int stall) {
        p.Press("market"); Step();
        Need(p.H.room == Room.Market && World.Vendor(p.H) < 0, "market entrance: " + p.Notice);
        for (int k = 0; k < 3; k++) {
            p.G.Input(new Order { op = "move", x = stall - 1, z = 1 }); Step(12);
        }
        p.G.Input(new Order { op = "move" });
        p.Press("use");
        Need(World.Vendor(p.H) == stall && p.Read().tab == 6, "walk to stall " + stall);
    }
    public void Replay(Seat p) {
        var packet = Codec.Snapshot(W);
        var log = p.Log(); int notice = p.G.NoticeId;
        for (int i = 0; i < 3; ++i) {
            p.G.Receive(0, packet);
            Need(p.Log().SequenceEqual(log) && p.G.NoticeId == notice, "replayed receipt or notice");
        }
    }
}
