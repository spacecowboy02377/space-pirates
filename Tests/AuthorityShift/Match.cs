using System;
using System.Collections.Generic;
using Solar;
using static AuthorityShift;

// The only artificial delay is on serialized packets, not simulation time or roles.
sealed class Match {
    internal readonly GameSession Host = new GameSession();
    internal World World => Host.State;
    readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
    int next;

    internal Match() {
        Host.Begin(new Passage { name = "Flag", design = 2, crew = 3 });
        Host.Send = (peer, bytes) => peers[peer].Game.Receive(0, bytes);
    }
    internal Peer Join(int ship, string resume = null) {
        var p = new Peer(this, ++next);
        peers.Add(next, p);
        p.Game.Request(new Passage { name = "Hand" + next, join = ship, crew = 3, design = 10, resume = resume });
        Need(p.Game.Self != null && p.Game.Id > 1 && !p.Game.Hosting && p.Game.Resume.Length > 0, "admission: " + p.Game.Notice);
        return p;
    }
    internal void Drop(Peer p) {
        Host.Disconnect(p.Link);
        peers.Remove(p.Link);
        Need(p.Hand == null && Host.Connections == peers.Count, "old seat still present");
    }
    internal void Act(string op, int n = 0, int m = 0) =>
        Need(Host.Input(new Order { op = op, n = n, m = m }), op + ": " + Host.Notice);
    internal void Step(int frames) { while (frames-- > 0) Host.Tick(); }
    internal void Sync() {
        Step(3 - World.frame % 3);
        string truth = Codec.Print(World);
        foreach (var p in peers.Values)
            Need(p.Game.State != World && Codec.Print(p.Game.State) == truth, "snapshot divergence");
    }
}

sealed class Peer {
    internal readonly GameSession Game = new GameSession();
    internal readonly int Link;
    readonly Match match;
    readonly Queue<byte[]> up = new Queue<byte[]>();
    internal Hand Hand => match.World.Player(Game.Id);
    internal Ship Ship => match.World.Find(Hand.ship);

    internal Peer(Match match, int link) {
        this.match = match;
        Link = link;
        Game.Send = (id, bytes) => {
            Need(id == 0, "bad destination");
            if (bytes[0] == Codec.Hello) match.Host.Receive(Link, bytes);
            else { Need(bytes[0] == Codec.Run, "not a command"); up.Enqueue(bytes); }
        };
    }
    internal void Queue(Order o) => Need(Game.Input(o), "cannot submit " + o.op);
    internal void Deliver(bool denied = false) {
        int notices = Game.NoticeId;
        match.Host.Receive(Link, up.Dequeue());
        Need(Game.NoticeId == notices + (denied ? 1 : 0), "unexpected refusal outcome: " + Game.Notice);
    }
    internal void Send(Order o, bool denied = false) {
        Need(up.Count == 0, "pending command");
        Queue(o); Deliver(denied);
    }
    internal void Act(string op, int n = 0, int m = 0) => Send(new Order { op = op, n = n, m = m });
    internal void RoomAt(Room room, int slot = 0) => Act("room", (int)room, slot);
}
