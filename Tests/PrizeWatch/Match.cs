using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Solar;

// Real shared sessions over an in-memory transport: host GameSession.Receive(peer,packet)
// is the same entry point Session/Direct feeds from its Message handler. No sockets,
// saves, files, editor or live game.
sealed partial class Watch {
    internal sealed class Seat {
        public readonly GameSession game;
        public readonly Instruments ui;
        public readonly int peer;
        public Seat(int peer, GameSession game) { this.game = game; this.peer = peer; ui = new Instruments(game); }
        public Hand H => game.Self;
        public Ship S => game.Vessel;
        public Readout View => ui.View();
        public Readout Panel(int tab) {
            ui.View();
            if (ui.Tab != tab) ui.Press("tab:" + tab);
            var v = ui.View();
            Require(v.tab == tab, $"{H?.name} cannot open {Instruments.Tabs[tab]}: {v.warning}");
            return v;
        }
        public void Click(int tab, string key) {
            var panel = Panel(tab);
            var row = panel.items.FirstOrDefault(x => x.key == key || x.key.StartsWith(key + ":", StringComparison.Ordinal));
            Require(row != null, $"{H.name} missing {key} in {panel.heading}: " + string.Join(" / ", panel.items.Select(r => r.text + " " + r.sub)));
            Press(row.key);
        }
        public void Press(string key) {
            int old = game.NoticeId;
            ui.Press(key);
            Require(old == game.NoticeId || string.IsNullOrEmpty(game.Notice), $"{H.name} {key} denied: {game.Notice}");
        }
        public string Denied(string key) {
            int old = game.NoticeId;
            ui.Press(key);
            Require(old != game.NoticeId && !string.IsNullOrWhiteSpace(game.Notice), $"{H.name} {key} expected a refusal");
            return game.Notice;
        }
        public void Lock(int id) { Click(1, "target:" + id); Require(View.locked == id, $"{H.name} wrong chart lock"); }
        public override string ToString() => H == null ? "seat?" : $"#{H.id} {H.name}";
    }

    readonly List<Seat> seats = new List<Seat>();
    readonly GameSession host = new GameSession();
    int nextPeer, denials;
    static readonly List<string> Trace = new List<string>();

    World W => host.State;
    internal World State => W;
    Seat A => seats[0];
    Hand Cap => host.Self;
    Ship Home => host.Vessel;
    int Frame => W.frame;

    Watch(int crew, int design = 2, string name = "") {
        host.Send = (to, packet) => {
            if (packet[0] == Codec.Denied) denials++;
            var seat = seats.FirstOrDefault(x => x.peer == to);
            Require(seat != null, "snapshot for unknown peer " + to);
            seat.game.Receive(0, packet);
        };
        A0 = new Seat(0, host);
        seats.Add(A0);
        host.Begin(new Passage { name = "Ash", design = design, crew = crew, raid = false });
        Note($"--- {name}: host {Cap.name} on #{Home.id} {Home.name}, crew {Count(Home.id)}, humans {W.people.Count(p => !p.bot)}");
    }
    readonly Seat A0;

    Seat Join(string name, int ship, int crew = 3, int design = 10) {
        int peer = ++nextPeer;
        var seat = new Seat(peer, new GameSession());
        seats.Add(seat);
        seat.game.Send = (_, packet) => host.Receive(peer, packet);
        seat.game.Request(new Passage { name = name, design = design, crew = crew, join = ship });
        Require(seat.H != null && !seat.H.bot, $"join {name} #{ship}: {seat.game.Notice}");
        Require(ship <= 0 || seat.H.ship == ship, $"{name} joined #{seat.H.ship} not #{ship}");
        Note($"join {name} -> hand #{seat.H.id} ship #{seat.H.ship} rank {seat.H.rank} hp {seat.H.hp:F0}");
        return seat;
    }

    // A refused join must leave no hand, no hull and a stated reason.
    string Refuse(string name, int ship, int design = 2) {
        int peer = ++nextPeer;
        var seat = new Seat(peer, new GameSession());
        seats.Add(seat);
        int ships = W.ships.Count, hands = W.people.Count;
        seat.game.Send = (_, packet) => host.Receive(peer, packet);
        seat.game.Request(new Passage { name = name, design = design, crew = 3, join = ship });
        Require(seat.H == null, $"{name} was given a berth on #{seat.H?.ship}");
        Require(!string.IsNullOrWhiteSpace(seat.game.Notice), $"{name} refused without a reason");
        Require(W.ships.Count == ships && W.people.Count == hands, $"{name} refusal changed the world");
        Note($"refused {name}: {seat.game.Notice}");
        return seat.game.Notice;
    }

    int Count(int ship) => W.Count(ship);
    void Tick(int frames = 3) { for (int i = 0; i < frames; i++) host.Tick(); }

    void Until(Func<bool> done, int seconds, string stage) {
        int end = Frame + seconds * 30;
        while (!done() && Frame < end) Tick(1);
        Require(done(), $"{stage} timed out at frame {Frame}");
    }

    // Host input is authoritative; a guest's Input only means 'sent'. Refusals arrive as
    // a Denied packet on this synchronous wire, which changes NoticeId.
    bool Do(GameSession p, string op, int n = 0, int m = 0, int k = 0, float x = 0, float y = 0) {
        int before = p.NoticeId;
        bool sent = p.Input(new Order { op = op, n = n, m = m, k = k, x = x, y = y });
        Require(sent, $"#{p.Id} {op}({n},{m},{k}) not sent: {p.Notice}");
        if (!p.Hosting) Require(p.NoticeId == before, $"#{p.Id} {op}({n},{m},{k}) refused: {p.Notice}");
        return true;
    }

    bool Denied(GameSession p, string op, int n = 0, int m = 0, int k = 0) {
        int before = p.NoticeId;
        bool sent = p.Input(new Order { op = op, n = n, m = m, k = k });
        Require(!sent || p.NoticeId > before, $"#{p.Id} {op}({n},{m},{k}) was not refused");
        Require(!string.IsNullOrWhiteSpace(p.Notice), $"#{p.Id} {op} refused without a reason");
        Note($"refused #{p.Id} {op}({n},{m},{k}): {p.Notice}");
        return true;
    }

    void Sync() {
        Tick(3 - Frame % 3);
        string wire = Codec.Print(W);
        foreach (var seat in seats.Skip(1).Where(x => x.game.State != null))
            Require(seat.game.State != W && seat.game.State.frame == Frame && Codec.Print(seat.game.State) == wire,
                $"snapshot mismatch peer {seat.game.Id} at {Frame}");
    }

    static void Require(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    static void Note(string text) { Trace.Add(text); Console.WriteLine("  " + text); }

    void Dump(string why) {
        Note($"-- {why} (frame {Frame})");
        foreach (var s in W.ships)
            Note($"  ship #{s.id} {s.name,-14} {s.mode,-10} F{s.Faction(),-3} leader={s.leader,-3} grantor={s.grantor,-3} order={s.order,-4} nav={s.nav,-4} air={s.air:F1} hull={s.hull:F1} crew={Count(s.id),2} pwr={s.Power():F2} deserter={s.deserter} rescue={s.rescueHull}");
        foreach (var h in W.people)
            Note($"  hand #{h.id,-4} {h.name,-12} ship={h.ship,-3} r{h.rank} aboard={h.aboard,-3} {h.room,-9} hp={h.hp:F0} exiled={h.exiled} rebel={h.rebel} relief={h.relief} bot={h.bot}");
    }
}
