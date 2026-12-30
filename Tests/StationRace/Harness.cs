using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Race
{
    // A transport-free copy of the session boundary: only actual codec bytes cross it.
    // Hold orders (never snapshots) until the scenario chooses the host receive order.
    sealed class Table
    {
        public readonly GameSession Host = new();
        public readonly Instruments Bridge;
        public World W => Host.State;
        public int Frame => W.frame;
        readonly Dictionary<int, Sailor> peers = new();
        int serial;

        public Table(int design = 2, int crew = 6)
        {
            Host.Send = (id, packet) => peers[id].Game.Receive(0, packet);
            Host.Begin(new Passage { name = "North", design = design, crew = crew, raid = false });
            Bridge = new Instruments(Host);
        }

        public Sailor Join(string name, int ship = -1, int crew = 3, string ticket = "", int design = 5)
        {
            var sailor = new Sailor(this, ++serial);
            peers.Add(serial, sailor);
            sailor.Game.Request(new Passage { name = name, join = ship, resume = ticket, design = design, crew = crew });
            Check(sailor.Game.Self?.name == name && sailor.Game.Resume.Length > 0 && sailor.H.id > 1,
                  $"{name}: join failed {sailor.Game.Notice}");
            return sailor;
        }

        public void Leave(Sailor sailor)
        {
            Host.Disconnect(sailor.Peer);
            peers.Remove(sailor.Peer);
            Check(W.Player(sailor.Id) == null, "old identity still commands the ship");
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) Host.Tick();
        }

        public void Sync()
        {
            Step(3 - Frame % 3);
            foreach (var p in peers.Values)
                Check(p.Game.State.frame == Frame && p.Game.Self.id == p.Id && !ReferenceEquals(p.Game.State, W),
                      $"{p.Id}: no authoritative frame {Frame}");
        }

        public void Until(Func<bool> done, int budget, string goal)
        {
            for (int i = 0; !done() && i < budget; i++) Step(1);
            Check(done(), $"f{Frame}: timed out waiting for {goal}");
        }

        public void CheckViews(int ship, bool full = false)
        {
            var bySeat = Occupancy(W, ship, full);
            foreach (var p in peers.Values.Where(p => p.H.ship == ship))
            {
                Check(p.Game.State.frame == Frame, "reading stale view as current");
                var snapshot = Occupancy(p.Game.State, ship, full);
                var view = p.Panel(2);
                Check(view.rank == p.H.rank && view.room == (int)p.H.room && view.ship == ship,
                      "personal station or rank disagrees with host");
                Check(view.items.Count(x => x.key == "helm") == (p.H.rank == 2 ? 1 : 0), "wrong helm grant");
                foreach (var post in Posts)
                {
                    var row = view.items.Single(x => x.text == post.Label);
                    bySeat.TryGetValue(post, out var who);
                    snapshot.TryGetValue(post, out var replica);
                    var badge = who == null ? "Free" : who.id == p.Id ? "YOU" : Callsigns.Pirate(who, 13);
                    Check(who?.id == replica?.id && who?.bot == replica?.bot && row.sub == badge &&
                          (row.tone == 1) == (who?.id == p.Id), $"{p.Id}: {post.Key} shows {row.sub}, expected {badge}");
                    if (who == null || who.bot || who.id == p.Id)
                        Check(row.key == post.Key, $"{post.Key} missing exact selector");
                    if (who?.id == p.Id) CheckMount(view, p.Game.Self, p.Game.Vessel, post);
                }
            }
        }
    }

    sealed class Sailor
    {
        public readonly GameSession Game = new();
        public readonly Instruments Keys;
        public readonly int Peer;
        public int Id => Game.Id;
        public Hand H => table.W.Player(Id);
        public Ship S => table.W.Find(H.ship);
        readonly Table table;
        readonly List<byte[]> pending = new();

        public Sailor(Table table, int peer)
        {
            this.table = table;
            Peer = peer;
            Keys = new Instruments(Game);
            Game.Send = (_, bytes) => {
                if (bytes[0] == Codec.Hello) table.Host.Receive(Peer, bytes);
                else {
                    Check(bytes[0] == Codec.Run, "unexpected simulated packet");
                    pending.Add(bytes);
                }
            };
        }

        public Readout Panel(int tab)
        {
            if (Keys.Tab != tab) Keys.Press("tab:" + tab);
            return Keys.View();
        }

        public void Target(int id)
        {
            Keys.Press("target:" + id);
            Check(Keys.View().locked == id, "lock not presented");
        }

        public int Queued => pending.Count;
        public byte[][] Queue(string key)
        {
            Check(pending.Count == 0, "unexpected unsent order");
            Keys.Press(key);
            return Drain(key);
        }

        public byte[][] Queue(Order order)
        {
            Check(pending.Count == 0 && Game.Input(order), $"{order.op} not submitted");
            return Drain(order.op);
        }

        byte[][] Drain(string key)
        {
            var result = pending.ToArray();
            pending.Clear();
            Check(result.Length > 0, $"{Id}: {key} sent nothing: {Game.Notice}");
            return result;
        }

        public void Deliver(byte[][] batch, string denied = null)
        {
            var before = Game.NoticeId;
            foreach (var packet in batch) table.Host.Receive(Peer, packet);
            var count = Game.NoticeId - before;
            Check(denied == null ? count == 0 : count == 1 && Game.Notice.Contains(denied, StringComparison.OrdinalIgnoreCase),
                  $"f{table.Frame}: {Id} {Codec.Unpack<Order>(batch.Last()).op} expected {denied ?? "accept"}, " +
                  $"refusals={count} {(count == 0 ? "" : Game.Notice)}");
        }

        public void Press(string key, string denied = null) => Deliver(Queue(key), denied);
        public void Input(Order order, string denied = null) => Deliver(Queue(order), denied);
    }

    readonly record struct Post(Room Room, int Index)
    {
        public bool Gun => Room == Room.Gun;
        public string Key => (Gun ? "gun:" : "look:") + Index;
        public string Label => Gun ? (Index % 2 == 0 ? "Port " : "Starboard ") + (Index / 2 + 1) : Watches[Index];
        public Room Floor => Gun ? Room.Cabin : Room.Deck;
        public Touch Touch => Gun ? Touch.Battery : Touch.Watch;
        public bool Has(Hand person) => person.room == Room && person.slot == Index;
        public Order Request() => new() { op = "room", n = (int)Room, m = Index };
        public V Mount(Ship s) => Gun ? World.Muzzle(s.design, Index) : World.Seat(Room, Index);
    }

    static readonly string[] Watches = { "Bow", "Stern", "Starboard", "Windscreen" };
    static readonly Post[] Posts = Enumerable.Range(0, 8).Select(i => new Post(Room.Gun, i))
        .Concat(Enumerable.Range(0, 4).Select(i => new Post(Room.Lookout, i))).ToArray();

    static Dictionary<Post, Hand> Occupancy(World w, int ship, bool full = false)
    {
        var crew = w.people.Where(h => h.ship == ship && !h.exiled).ToArray();
        Check(crew.Count(h => h.rank == 2) == 1 && crew.Length <= 12 && crew.Select(h => h.id).Distinct().Count() == crew.Length,
              $"f{w.frame} invalid crew or captain count");
        var map = new Dictionary<Post, Hand>();
        foreach (var h in crew.Where(h => h.hp > 0 && (h.room == Room.Gun || h.room == Room.Lookout)))
        {
            var post = new Post(h.room, h.slot);
            var loc = World.Seat(h.room, h.slot);
            Check(Posts.Contains(post) && map.TryAdd(post, h) && h.aboard == 0 && h.walk == 0 && h.job == 0,
                  $"f{w.frame} duplicate/incompatible {post.Key} {h.name}");
            Check(Math.Abs(h.x - loc.x) < .001 && Math.Abs(h.z - loc.z) < .001, $"{post.Key} stale coordinates");
        }
        if (full) Check(map.Count == 12 && map.Values.All(h => !h.bot) &&
                        map.Values.Select(w.Position).Distinct().Count() == 12, "not twelve distinct manned physical posts");
        foreach (var b in w.holes.Where(b => b.ship == ship))
        {
            var hands = crew.Where(h => h.job == b.id).ToArray();
            Check(b.worker == 0 ? hands.Length == 0 : hands.Length == 1 && hands[0].id == b.worker && b.done == 0,
                  $"{b.id}: stale or duplicate tool operator");
        }
        foreach (var h in crew.Where(h => h.job != 0))
            Check(w.holes.Any(b => b.id == h.job && b.worker == h.id && b.ship == ship), "orphaned repair job");
        return map;
    }

    static void CheckMount(Readout view, Hand h, Ship s, Post post)
    {
        Check(post.Has(h) && view.roomName == post.Label + (post.Gun ? "" : " watch") &&
              V.Distance(view.mount, post.Mount(s)) < .001f && view.useLabel == "Leave station",
              $"{post.Key}: wrong station, origin or exit prompt for {h.name}: {view.roomName} / {view.useLabel} / {view.tip}");
    }
}
