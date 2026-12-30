using System.Text.Json;

// Three humans. One move from a cabin or the bridge, same D+W axes, same master clock.
// Use a real leave, no state edits or packet replay. Release input on the next snapshot.
static class WalkToHelm
{
    enum Timing { Before, InFlight, NotNotified, After }
    sealed record Observation(string timing, string bind, int senderFrame, string senderRoom, int rank,
        int disconnectFrame, int atMove, int lease, double throttle, double turnDegrees,
        double afterNeutralThrottle, double travelMetres, List<object> changes);

    static Observation Trial(Timing timing)
    {
        using var net = new Fleet(false, 3);
        var captain = net.Open(12, "Skipper", 0, crew: 3);
        net.WaitJoin(captain);
        var mate = net.Open(13, "Mate", captain.Game.Self.ship);
        net.WaitJoin(mate); net.Sync();
        var ship = net.World.Find(mate.Game.Self.ship);
        var start = ship.p;
        var forward = ship.f;
        Need(mate.Game.Self.room == Room.Cabin && mate.Game.Self.rank == 1 && ship.throttle == 0, "bad isolated setup");
        int frame = -1, rank = -1;
        string room = "";
        void Submit()
        {
            frame = mate.Game.State.frame; room = mate.Game.Self.room.ToString(); rank = mate.Game.Self.rank;
            net.Order(mate, new Order { op = "move", x = 1, z = 1 });
        }
        if (timing is Timing.Before or Timing.InFlight) Submit();
        if (timing == Timing.Before) net.Until(() => mate.Orders.Count == 0);
        net.Close(captain); net.Until(() => captain.End > 0);
        Need(net.World.Captain(ship.id).id == mate.Id && mate.Game.Self.rank == 1, "missing pre-notification window");
        if (timing == Timing.After) net.Sync();
        if (timing is Timing.NotNotified or Timing.After) Submit();
        net.Until(() => mate.Orders.Count == 0);
        int atMove = net.World.frame, lease = net.World.Player(mate.Id).until - atMove;
        net.Sync();
        Need(mate.Game.Self.room == Room.Helm && mate.Game.Self.rank == 2, "mate did not receive promotion");
        double throttle = ship.throttle;
        var prior = forward.Plane(ship.Up()).Unit();
        double turn = Math.Acos(Math.Clamp(V.Dot(prior, ship.f), -1, 1)) * 180 / Math.PI;
        net.Order(mate, new Order { op = "move" });
        net.Until(() => mate.Orders.Count == 0);
        for (int i = 0; i < 10; i++) net.Sync();
        net.MatchWorld();
        return new Observation(timing.ToString(), net.Endpoint, frame, room, rank, captain.End, atMove,
            Math.Max(0,lease), Round(throttle), Round(turn), Round(ship.throttle),
            Round(V.Distance(start, ship.p)), net.RoleChanges);
    }
    internal static int Run()
    {
        var rows = new List<Observation>();
        for (int i = 0; i < 3; i++) foreach (var t in Enum.GetValues<Timing>()) rows.Add(Trial(t));
        Need(rows.Where(r => r.timing == "Before").All(r => r.throttle == 0 && r.turnDegrees < .1 && r.travelMetres < .05),
            "negative control: input applied before handover should be cleared");
        Need(rows.Where(r => r.timing == "After").All(r => r.throttle > .05 && r.turnDegrees > 4 && r.rank == 2),
            "positive control: genuine new helm input lost");
        int stale = rows.Count(r => r.rank == 1 && r.senderRoom == "Cabin" && r.afterNeutralThrottle > .01);
        Console.WriteLine(JsonSerializer.Serialize(new { status = stale > 0 ? "OPEN" : "PASS",
            summary = new { staleWalkAccelerations = stale, transitions = rows.Count(r => r.timing is "InFlight" or "NotNotified"),
                controls = rows.Count(r => r.timing is "Before" or "After") }, rows }));
        return stale > 0 ? 2 : 0;
    }
}
