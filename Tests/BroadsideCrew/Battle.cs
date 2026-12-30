using Solar;

static partial class Crew {
    // Each player on the measured ship is a remote peer, including its captain.
    sealed class Player(Battle game, GameSession session) {
        public readonly GameSession Peer = session;
        public readonly Instruments UI = new(session);
        public Hand Hand => game.W.Player(Peer.Id);
        public Ship Ship => game.W.Find(Hand.ship);
        public void Lock(Ship target) {
            UI.Press("target:" + target.id);
            Need(UI.Target == target.id, "wrong chart lock");
        }
        public void Station(Room room, int slot) {
            UI.Press((room == Room.Gun ? "gun:" : "look:") + slot);
            Need(Hand.room == room && Hand.slot == slot, $"{Hand.id} {room}/{slot}: {Peer.Notice}");
        }
        public void Screen() {
            int before = Ship.flares;
            UI.Press("flare");
            Need(Ship.shield > 0 && Ship.flares == before-1 && Ship.rearm > 0, "L did not protect this hull");
        }
        public Bolt Shoot(Ship target, int kind) {
            Lock(target);
            if (Hand.room == Room.Gun) UI.Press("kind:" + kind);
            int count = game.W.shots.Count, stock = Ship.ammo;
            Need(Peer.State.frame == game.W.frame && Peer.Self.room == Hand.room && Peer.Self.slot == Hand.slot,
                 "fire from unpublished frame or station");
            UI.Press("primary");
            Need(game.W.shots.Count == count+1, $"{Hand.id} {Hand.room}/{Hand.slot} refused at t{game.W.frame}: {Peer.Notice}");
            var b = game.W.shots.Last();
            var e = game.W.events.Last();
            Need(b.owner == Ship.id && b.gunner == Hand.id && e.who == Hand.id && b.kind == kind && b.target == target.id
                 && b.area == (int)Area.Hull && stock-Ship.ammo == (kind == 4 ? 0 : 1), "wrong actor, round, target or debit");
            var local = Hand.room == Room.Lookout ? World.Seat(Hand.room, Hand.slot) : World.Muzzle(Ship.design, kind == 4 ? -1 : Hand.slot);
            Need(V.Distance(Ship.At(local.x, local.y, local.z), b.p) < .001f && V.Distance(e.at, b.p) < .001f,
                 "shot did not originate at physical post");
            if (Hand.room == Room.Gun)
                Need(World.InBatteryArc(Ship, local, World.Aim(target, b.area)-b.p) && World.InBatteryArc(Ship, local, b.v), "invalid bore");
            return b;
        }
    }

    sealed class Battle {
        public readonly GameSession Host = new();
        public readonly List<Player> Team = new(), Raiders = new(), Guards = new();
        public readonly List<GameSession> Clients = new();
        public World W => Host.State;
        public Ship Home => Team[0].Ship;
        public Ship East => Host.Vessel;
        public Ship West { get; }
        public Ship Beam(int slot) => slot%2 == 0 ? West : East;
        public int Frames { get; private set; }
        public Battle(int design, int humans, bool crossfire = false, bool busy = false) {
            Host.Begin(new Passage { name = "East", design = 5, crew = 3 });
            Host.Send = (peer, bytes) => {
                var receiver = Clients[peer-1];
                receiver.Receive(0, bytes);
                if (bytes[0] == Codec.Frame) {
                    ++Frames;
                    Need(receiver.State?.frame == W.frame && receiver.State != W, "missing or stale frame");
                }
            };
            Team.Add(Join(0, design, Math.Max(3, humans)));
            // The launch order puts the second ship between the first and fourth.
            var outer = crossfire ? Join(0, 24) : null;
            West = crossfire ? Join(0, 5).Ship : null;
            Tick(183);
            for (int i = 1; i < humans; i++) Team.Add(Join(Home.id));
            if (crossfire) {
                foreach (var ship in new[] {West, East}) {
                    int side = V.Dot(Home.p - ship.p, ship.Right()) > 0 ? 1 : 0;
                    for (int i = 0; i < 4; i++) {
                        var gunner = Join(ship.id);
                        gunner.Station(Room.Gun, 2*i+side);
                        Raiders.Add(gunner);
                    }
                    if (busy) {
                        var defender = Join(ship.id);
                        defender.Station(Room.Lookout, 0);
                        Guards.Add(defender);
                        for (int i = 0; i < 3; i++) Join(ship.id);
                    }
                }
                if (busy) Join(outer.Ship.id);
            }
            Tick(3);
            Need(Team.All(p => !p.Hand.bot && p.Ship == Home) && W.Count(Home.id) == Math.Max(3, humans), "wrong team");
            Need(World.Enemy(Home, East) && (!crossfire || World.Enemy(Home, West)), "spawn protection");
            if (busy) Need(Host.Connections == 31 && W.people.Count(h => !h.bot) == 32, "not at session capacity");
        }
        Player Join(int ship, int design = 2, int crew = 3) {
            var g = new GameSession();
            Clients.Add(g);
            int peer = Clients.Count;
            g.Send = (_, bytes) => Host.Receive(peer, bytes);
            g.Request(new Passage { join = ship, name = "Sailor " + peer, crew = crew, design = design });
            Need(g.Self != null && (ship == 0 ? g.Self.rank == 2 : g.Self.ship == ship), "join: " + g.Notice);
            return new Player(this, g);
        }
        public readonly List<Signal> Receipts = new();
        public void Tick(int steps) {
            for (int i = 0; i < steps; i++) {
                Host.Tick();
                // The 24-message history can drop early interceptions before a volley ends.
                Receipts.AddRange(W.events.Where(e => e.frame == W.frame && e.who != 0 && e.kind is "flare" or "impact" or "miss"));
            }
        }
        public void CompareHull() {
            foreach (var peer in Clients) {
                Need(peer.State.frame == W.frame, "expected 10 Hz frame");
                foreach (var s in W.ships) {
                    var visible = peer.State.Find(s.id);
                    Need(visible.hull == s.hull && visible.ammo == s.ammo && visible.flares == s.flares
                         && visible.postReady.SequenceEqual(s.postReady), "inconsistent damage, magazine or clocks");
                }
            }
        }
    }
}
