using System;
using System.Diagnostics;
using System.Linq;
using Solar;
using static Program;

sealed class Turnover
{
    readonly Loopback net;
    readonly Sailing sailing;
    readonly World world;
    readonly int rival;
    readonly Samples reconnectMs = new();
    internal int Rejections, HelmDenials, Handovers, Resumes, FullChecks;

    internal Turnover(Loopback net, Sailing sailing, int rival)
    {
        this.net = net;
        this.sailing = sailing;
        this.rival = rival;
        world = net.Host.State;
    }

    internal void Full()
    {
        int flag = net.Host.Self.ship;
        int humans = world.people.Count(p => !p.bot && p.ship == flag);
        Need(humans == 12, $"Expected 12 human berths, observed {humans} (bots do not count)");
        Need(world.people.Count(p => !p.bot && p.ship == rival) == 4 && rival != flag, "Missing rival humans");
        Need(net.Host.Connections == 15 && world.ships.Count == 2 && world.people.Count == 16, "Wrong number of seats");
        Need(world.people.Select(h => h.id).Distinct().Count() == 16 && world.people.All(h => h.id > 0 && !h.bot), "Duplicate or bot identity");
        Need(net.Guests.Select(g => g.Game.Id).Distinct().Count() == 15 && net.Guests.Select(g => g.Socket.PeerId).Distinct().Count() == 15,
            "Missing independent TCP players");
        foreach (var s in world.ships)
        {
            var crew = world.people.Where(h => h.ship == s.id).ToArray();
            Need(!s.ai && !s.caretaker && crew.Count(h => h.rank == 2) == 1 && crew.Count(h => h.rank == 1) <= 2,
                "Unexpected command hierarchy");
        }
        foreach (var g in net.Guests)
            Need(g.Game.Self?.name == g.Name && world.Player(g.Game.Id)?.name == g.Name && g.Game.State.people.Count == 16,
                "Roster mismatch for " + g.Name);
        FullChecks++;
    }

    internal void RejectExtra()
    {
        int before = net.Host.Connections;
        var late = net.Open(new Passage { name = "Overflow", join = -1 });
        net.Await(() => late.Game.NoticeId != 0 || late.Game.Id != 0, "overflow rejection");
        Need(late.Game.Notice.Contains("No open berth") && late.Game.Id == 0 && late.Game.State == null && late.Game.Resume.Length == 0,
            "13th hand must see explicit berth rejection over TCP");
        Need(net.Host.Connections == before && world.Count(net.Host.Vessel.id) == 12, "Rejection changed a live seat");
        net.Close(late); // a denial is not a transport disconnect; the guest leaves its lobby
        Rejections++;
    }

    internal void Cycle(Guest outgoing, int round)
    {
        var session = outgoing.Game;
        int id = session.Id, ship = session.Self.ship, wire = outgoing.Socket.PeerId;
        bool captain = session.Self.rank == 2;
        var hand = world.Player(id);
        int wallet = hand.credits;
        net.Close(outgoing);
        Need(net.Host.Connections == 14 && world.Player(id) == null && hand.bot && hand.reservedUntil > world.frame,
             "Expected a temporarily reserved watch, not a human or free berth");
        net.Sync();
        int successor = world.Captain(ship).id;
        if (captain)
        {
            Need(ship == rival && successor != id && successor > 0 && !world.Find(ship).ai &&
                net.Guests.All(g => g.Game.State.Captain(ship)?.id == successor), "Officer handoff did not replicate");
            var next = net.Guests.Single(g => g.Game.Id == successor).Game;
            Need(next.Self.room == Room.Helm && next.Self.rank == 2, "Successor not at helm");
            bool hold = next.Vessel.hold;
            next.Input(new Order { op = "assist" });
            net.Await(() => world.Find(ship).hold != hold, "successor exercise of captain-only order");
            net.Sync();
            Need(net.Guests.All(g => g.Game.State.Find(ship).hold != hold), "Successor orders did not replicate");
            Handovers++;
        }
        else RejectExtra(); // the watch is reserved, not an available hired hand

        sailing.Run((captain ? "officer in command " : "reserved hand ") + round, 1);
        long start = Stopwatch.GetTimestamp();
        var back = net.Join(outgoing.Name, ship, session.Resume);
        reconnectMs.Add(Traffic.Ms(start));
        Need(back.Game.Id == id && back.Game.Resume != session.Resume && back.Socket.PeerId != wire && back.Game.Self.ship == ship
            && back.Game.Self.credits == wallet && ReferenceEquals(world.Player(id), hand) && !hand.bot && hand.reservedUntil == 0,
            "Rejoin did not return the original human hand on a new TCP session");
        Need(world.Captain(ship).id == successor && back.Game.Self.rank == (captain ? 1 : session.Self.rank), "Rank stolen or lost on rejoin");
        if (captain)
        {
            back.Game.Input(new Order { op = "room", n = (int)Room.Helm });
            net.Await(() => back.Game.NoticeId > 0, "refuse second helm");
            Need(back.Game.Notice.Contains("Only the captain") && hand.room != Room.Helm, "Old captain stole the helm");
            HelmDenials++;
        }
        net.Sync();
        Need(net.Guests.All(g => g.Game.State.Captain(ship)?.id == successor && g.Game.State.Player(id)?.bot == false),
             "Reclaimed identity or authority diverged");
        Resumes++;
        Full();
    }

    internal object Report() => new { fullRosters = FullChecks, crewDenials = Rejections,
        handovers = Handovers, resumes = Resumes, oldHelmDenials = HelmDenials, connectToFirstSnapshotMs = reconnectMs.Stats() };
}
