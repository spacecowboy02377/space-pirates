using System.Text.Json;

// Compile alongside the unchanged Armada sources; its Fleet is the loopback-only TCP fixture.
sealed class CrewRange(Fleet net, int design, int size, string control)
{
    const int First = 12; // Armada slots 0..2: host + two Direct officers. 12..23: the test ship.
    Seat Captain => net.Slots[First];
    World W => net.World;
    Ship Hull => W.Find(Captain.Game.Self.ship);
    Seat[] Crew => net.Slots.Skip(First).Take(12).Where(s => s != null).ToArray();
    Hand Actor(Seat seat) => W.Player(seat.Id);

    void Fill(int count)
    {
        var slots = Enumerable.Range(Crew.Length, count - Crew.Length);
        foreach (int i in control == "rank" ? slots.Reverse() : slots)
            net.WaitJoin(net.Open(First + i, $"B{i}", Hull.id));
        net.Sync(); net.MatchWorld();
    }

    void Roster(int n)
    {
        var ship = Hull;
        var crew = Crew;
        Need(crew.Length == n && W.Count(ship.id) == n && W.people.All(h => !h.bot && !h.relief && !h.exiled && h.id > 0),
            "requested crew not fully seated");
        Need(W.ships.Count == 2 && ship.id != net.Host.Vessel.id && ship.design == design && !ship.ai &&
             W.Count(net.Host.Vessel.id) == 3 && W.people.Count == n + 3 && net.Host.Connections == n + 2 &&
             net.Remotes.All(s => s.Peer > 0 && !s.Game.Hosting) && net.Remotes.Select(s => s.Peer).Distinct().Count() == n + 2 &&
             net.Players.Select(s => s.Id).Distinct().Count() == n + 3, "distinct ships / sessions");
        foreach (var s in net.Players)
        {
            var h = Actor(s);
            bool test = s.Slot >= First;
            int slot = test ? s.Slot - First : s.Slot;
            int rank = slot == 0 ? 2 : slot <= 2 ? 1 : 0;
            int hp = rank == 2 ? 240 : rank == 1 ? 160 : 120;
            var skipper = test ? Captain : net.Slots[0];
            var home = test ? ship : net.Host.Vessel;
            Need(s.Game.Id == h.id && h.name == s.Name && h.ship == home.id && h.aboard == 0 && s.Game.Vessel.id == home.id &&
                 s.Game.State.Captain(home.id)?.id == skipper.Id && W.Captain(home.id)?.id == skipper.Id, "captain/crew association");
            Need(h.rank == rank && h.hp == hp && h.MaxHealth() == hp && s.Game.Self.hp == hp && s.Game.Self.rank == rank &&
                 (rank != 1 || 2 * Actor(skipper).hp == 3 * h.hp) && (rank != 0 || Actor(skipper).hp == 2 * h.hp), "rank or HP " + s.Name);
            // The target captain still occupies the post when 10+ repeaters disable the support ship.
            bool disabled = !test && net.Shots.Count > 0 && home.hull is > 0 and < 18;
            Need(home.mode == (disabled ? Mode.Drifting : Mode.Sailing) && World.Helm(h, home) == (s == skipper && !disabled) &&
                 (h.room == Room.Helm) == (s == skipper),
                 $"helm ownership: {s.Name} #{home.id} {home.mode} hull={home.hull} room={h.room} rank={h.rank} frame={W.frame}");
        }
    }

    // A send is not acceptance. Drain both directions before ticking to the next replicated state.
    void Sync() { net.Drain(); net.Sync(); net.MatchWorld(); }

    void Post(Seat s, Room room, int slot = 0)
    {
        var h = s.Game.Self;
        var at = new StationCheck { ship = h.ship, aboard = h.aboard, room = h.room, slot = h.slot,
            docked = s.Game.Vessel.docked, revision = h.stationRevision, frame = s.Game.State.frame };
        net.Order(s, new Order { op = "room", n = (int)room, m = slot, at = at });
    }

    object Helm()
    {
        // Vacate the helm first: occupancy alone should not explain the denials.
        Post(Captain, Room.Cabin); Sync();
        Need(Actor(Captain).room == Room.Cabin && !World.Helm(Actor(Captain), Hull), "captain did not step off");
        var guests = Crew.Skip(1).ToArray();
        foreach (var g in guests) Post(g, control == "helm" ? Room.Deck : Room.Helm);
        net.Drain();
        Need(guests.All(s => s.RefusedAt == W.frame && s.Game.NoticeId == 1 && s.Game.Notice == "Only the captain steers" &&
             Actor(s).room == Room.Cabin && Actor(s).stationRevision == s.Game.Self.stationRevision) &&
             Crew.All(s => !World.Helm(Actor(s), Hull)), "missing helm denial or unauthorized takeover");
        var reason = guests[0].Game.Notice;
        Post(Captain, Room.Helm); Sync(); Roster(size);
        net.Order(Captain, new Order { op = "move", x = .25f, z = .5f }); Sync();
        float throttle = Hull.throttle, yaw = Hull.yaw;
        var other = guests[^1];
        net.Order(other, new Order { op = "brake" }); net.Drain();
        Need(throttle > 0 && yaw > 0 && net.Host.Vessel.throttle == 0 && Hull.throttle == throttle &&
             other.RefusedAt == W.frame && other.Game.NoticeId == 2 && other.Game.Notice == "Only the captain can set a course or brake",
             "steering or non-captain brake");
        net.Order(Captain, new Order { op = "brake" }); Sync();
        Need(Hull.throttle == 0 && Captain.Game.NoticeId == 0, "captain did not regain control");
        return new { id = W.Captain(Hull.id).id, denied = guests.Select(s => s.Id).ToArray(), reason, throttle, yaw,
                     unauthorizedBrake = other.Game.Notice, stopped = Hull.throttle };
    }

    void Close(Seat s)
    {
        net.Close(s);
        net.Until(() => s.End > 0); // server Wire.Left -> GameSession.Disconnect
    }

    string Refused(int ship, string expected, string ticket = null)
    {
        int before = net.Host.Connections;
        string state = Codec.Print(W);
        var s = net.Open(24, "Standby", ship, ticket);
        net.Until(() => s.Game.NoticeId > 0 || s.Game.Id != 0);
        net.Drain();
        Need(s.Peer > 0 && s.RefusedAt == W.frame && s.Game.NoticeId == 1 && s.Game.Notice == expected &&
             s.Game.Id == 0 && s.Game.State == null && s.Game.Resume == "" && !s.Initial && !s.Game.Input(new Order { op = "move", z = 1 }) &&
             net.Host.Connections == before && Codec.Print(W) == state, $"expected refusal, got id={s.Game.Id} notice={s.Game.Notice}");
        Close(s);
        return s.Game.Notice;
    }

    object Reconnect()
    {
        var old = Crew[1];
        Post(old, Room.Gun, 1); Sync();
        var hand = Actor(old);
        Need(hand.room == Room.Gun && hand.slot == 1, "missing original battery");
        Close(old); net.Sync(); net.MatchWorld();
        int relief = hand.id, deadline = hand.reservedUntil;
        Need(W.Player(old.Id) == null && relief < 0 && hand.bot && hand.relief && hand.ship == Hull.id && W.Count(Hull.id) == size &&
             net.Host.Connections == size + 1 && deadline == old.End + 2701 && Captain.Game.State.Player(relief)?.relief == true,
             "missing reserved hand");
        string held = size == 12 ? Refused(Hull.id, $"No open berth #{Hull.id} • 1 held for reconnect. Try later.") : null;
        var back = net.Open(old.Slot, old.Name, Hull.id, control == "noticket" ? null : old.Game.Resume);
        net.WaitJoin(back); net.Sync(); net.MatchWorld();
        bool rotated = back.Game.Resume != old.Game.Resume;
        Need(back.Id == old.Id && back.Peer != old.Peer && rotated && ReferenceEquals(hand, Actor(back)) && hand.rank == 1 &&
             hand.room == Room.Cabin && !hand.bot && !hand.relief && hand.reservedUntil == 0, "unrestored berth");
        Roster(size);
        // Attempt the consumed ticket against the OTHER ship, which still has open berths.
        string stale = Refused(net.Host.Vessel.id, "Hand already resumed • use that session or wait for its hold to expire", old.Game.Resume);
        return new { id = back.Id, from = old.Peer, to = back.Peer, ship = hand.ship, hand.rank, hand.hp, relief,
                     left = old.End, deadline, returned = back.Start, rotated, held, stale };
    }

    int[][] Guns()
    {
        var fired = new List<int[]>();
        int magazine = Hull.ammo, target = net.Host.Vessel.id;
        // Use all four target-facing batteries, then rotate through the rest of the crew after reload.
        foreach (var wave in Crew.Skip(1).Chunk(4))
        {
            int Slot(int i) => 2 * i + (control == "wrongside" ? 0 : 1);
            for (int i = 0; i < wave.Length; i++) Post(wave[i], Room.Gun, Slot(i));
            Sync();
            for (int i = 0; i < wave.Length; i++)
            {
                var s = wave[i];
                Need(Actor(s).room == Room.Gun && Actor(s).slot == Slot(i) && W.PostDelay(Hull, Actor(s)) == 0,
                     "battery unavailable " + s.Name);
                net.Order(s, new Order { op = "fire", n = target, m = (int)Area.Hull, k = 2 });
            }
            net.Drain();
            foreach (var s in wave)
            {
                var shot = W.shots.Single(b => b.gunner == s.Id);
                Need(shot.kind == 2 && shot.owner == Hull.id && shot.target == target && !Actor(s).bot && Actor(s).delay > 0,
                     "gunner attribution");
                fired.Add(new[] { s.Id, Actor(s).slot, shot.id });
            }
            Sync();
            Need(magazine - Hull.ammo == fired.Count && fired.TakeLast(wave.Length).All(r =>
                 W.shots.Any(b => b.id == r[2]) && W.events.Any(e => e.kind == "bullet" && e.who == r[0] && e.ship == Hull.id)),
                 "missing replicated shot or debit");
            if (fired.Count == size - 1) break;
            foreach (var s in wave) Post(s, Room.Cabin);
            net.Drain();
            for (int i = 0; i < 10; i++) net.Sync();
        }
        Need(net.Shots.Count == size - 1 && fired.Select(r => r[2]).Distinct().Count() == size - 1, "guest shot count");
        return fired.ToArray();
    }

    object Run()
    {
        for (int i = 1; i <= 2; i++) net.WaitJoin(net.Open(i, $"A{i}", -1));
        net.WaitJoin(net.Open(First, "B0", 0, crew: size, design: design));
        Need(Hull.design == design && W.Count(Hull.id) == size && W.people.Count(h => h.bot && h.ship == Hull.id) == size - 1,
             "wrong launch size or design");
        Fill(control == "short" ? size - 1 : size);
        Roster(size);
        var seated = Crew.Select(s => new[] { s.Id, s.Peer, Actor(s).rank, (int)Actor(s).hp }).ToArray();
        var support = net.Slots.Take(3).Select(s => s.Id).ToArray();
        int remotes = net.Host.Connections;
        var helm = Helm();
        var reconnect = Reconnect();
        var guns = Guns(); Roster(size);
        // The launch size is not a cap: only hand 13 is over the ship limit.
        Fill(control == "spare" ? 11 : 12);
        string over = Refused(Hull.id, $"No open berth #{Hull.id} • full (12/12). Ask for another #.");
        Roster(12); net.MatchWorld();
        var target = net.Host.Vessel;
        Need(target.lastHit == Hull.id && target.hull < 100 && target.hull > 0 && Hull.hull == 100, "target damage");
        Need(net.Commands == net.Submitted && net.All.All(s => s.Drained && s.Heard == 0 && s.Talk == 0), "command drain");
        return new { design = design.ToString("00"), size, bind = net.Endpoint, ship = Hull.id, host = target.id,
                     runtime = Environment.Version.ToString(), protocol = Codec.Protocol,
                     targetHP = target.hull, targetMode = target.mode.ToString(),
                     support, remotes, seated, helm, reconnect, guns, ammo = Hull.ammo, full = Crew.Length, over,
                     commands = net.Commands, frame = W.frame };
    }

    static int Main(string[] args)
    {
        string control = args.SingleOrDefault() ?? "";
        foreach (int design in new[] { 2, 5, 10, 24 })
        foreach (int size in Enumerable.Range(3, 10))
        {
            if (control != "" && (design != 2 || size != 4)) continue;
            try
            {
                using var fleet = new Fleet(false, 3);
                Console.WriteLine(JsonSerializer.Serialize(new CrewRange(fleet, design, size, control).Run()));
            }
            catch (Exception e) { Console.Error.WriteLine($"{design:00}/{size}: {e}"); return 1; }
        }
        return 0;
    }
}
