sealed class Battle(Fleet net, Turnover swap)
{
    const int Seconds = 26;
    static readonly int[] Salvos = { 63, 84, 118, 140, 186, 228, 250 };
    readonly List<double> pumps = new(), ticks = new(), lateness = new(), costs = new(), scripts = new();
    readonly List<int> live = new();
    readonly List<double> cpu = new();
    float afterPromotion;
    long zero;
    int voiceStep;

    // Keep the clock running through both refusals, departures, and admissions. The
    // 100 ms transmit guards let each departing client finish its queued PTT first.
    void Drive(int step)
    {
        switch (step)
        {
            case 390: swap.Overflow(); break;
            case 534: swap.CloseOverflow(); break;
            case 599: swap.ReleaseCaptain(); break;
            case 630: swap.CheckPromotion(); break;
            case 660: swap.Replace(); break;
            case 690: swap.CheckFresh(); break;
            case 804: swap.ResumeAtCap(); break;
            case 864: swap.CloseBlocked(); break;
            case 1019: swap.ReleaseFresh(); break;
            case 1080: swap.Resume(); break;
            case 1140: swap.CheckReturn(); break;
        }
        if (step % 6 == 0)
        {
            int turn = step / 6;
            for (int j = 0; j < 32; j++)
            {
                int cursor = (turn + j) % 32;
                var s = net.Slots[net.Mirror ? 31 - cursor : cursor];
                if (s?.Game.Self == null) continue;
                Move(s, turn);
            }
            if (turn == 56 || turn == 115 || Salvos.Contains(turn) || turn == 61 || turn == 180) Gunnery(turn);
        }
        if ((step + 1)*50/60 == step*50/60) return;
        int group = voiceStep++ / 10 % 8;
        if (step is >= 594 and <= 599 or >= 1014 and <= 1019) return;
        for (int j = 0; j < 4; j++)
        {
            var s = net.Slots[group + 8*j];
            if (s?.Game.Self != null) net.Voice.Send(s);
        }
    }
    void Move(Seat s, int turn)
    {
        bool captain = s.Game.Self.rank == 2;
        float sign = (turn/9 + s.Slot) % 2 == 0 ? 1 : -1;
        // Differentiate even consecutive movement packets; a stale order must not satisfy Confirm.
        float x = sign * ((captain ? .018f : .26f) + .001f * (turn % 9));
        float thrust = turn < 9 ? s.Slot == 0 ? .6f : -.18f : 0;
        net.Order(s, new Order { op = "move", x = x, z = captain ? thrust : sign * .65f });
        if (captain && turn == 23) net.Order(s, new Order { op = "brake" });
    }
    void Gunnery(int turn)
    {
        for (int group = 0; group < 3; group++)
        {
            int first = group * 12, target = net.Ships[(group + 1) % 3];
            var gun = net.Slots[first + 3];
            var lookout = net.Slots[first + 4];
            if (turn == 56)
            {
                net.Order(gun, new Order { op = "room", n = (int)Room.Gun, m = group == 1 ? 1 : 0 });
                net.Order(lookout, new Order { op = "room", n = (int)Room.Lookout });
            }
            else if (turn == 115)
            {
                if (group == 2) net.Order(net.Slots[24], new Order { op = "room", n = (int)Room.Gun, m = 2 });
            }
            else if (turn is 61 or 180) net.Order(lookout, new Order { op = "spot", n = target });
            else
            {
                if (turn == 118 && group == 2) gun = net.Slots[24];
                net.Order(gun, new Order { op = "fire", n = target, m = (int)Area.Hull, k = 2 });
            }
        }
    }

    internal Dictionary<string,object> Run()
    {
        using var self = Process.GetCurrentProcess();
        using var pacer = new Pacer();
        var idle = pacer.Baseline(self);
        var w = net.World;
        var first = w.frame;
        var bytes = net.Host.BytesSent;
        var gc = Enumerable.Range(0, 3).Select(GC.CollectionCount).ToArray();
        long allocated = GC.GetTotalAllocatedBytes(true);
        var cpuStart = self.TotalProcessorTime;
        zero = Stopwatch.GetTimestamp();
        for (int step = 0; step < 60*Seconds; step++)
        {
            pacer.Wait(zero, step + 1);
            long now = Stopwatch.GetTimestamp();
            Drive(step);
            scripts.Add(Ms(now));
            net.Poll(true);
            if (step % 2 == 1)
            {
                double start = Ms(zero);
                ticks.Add(start);
                lateness.Add(start - (step + 1) * 1000d/60);
                long before = Stopwatch.GetTimestamp();
                net.Host.Tick();
                costs.Add(Ms(before));
                if (step == 605) afterPromotion = w.Find(net.Ships[2]).throttle;
                Need(net.Host.Connections is 30 or 31 && w.frame == first + ticks.Count, "seat drop or wrong simulation time");
                live.Add(net.Host.Connections);
            }
            pumps.Add(Ms(now));
            if ((step + 1) % 60 == 0) cpu.Add((self.TotalProcessorTime - cpuStart).TotalMilliseconds);
        }
        double wall = Ms(zero);
        long allocatedBytes = GC.GetTotalAllocatedBytes(true) - allocated;
        var collections = Enumerable.Range(0, 3).Select(i => GC.CollectionCount(i) - gc[i]).ToArray();
        // Give the last scheduled snapshot its normal next poll, rather than an early drain.
        pacer.Wait(zero, 60*Seconds + 1);
        net.Drain();
        double drainMs = Ms(zero) - wall;
        net.Full(1); net.MatchWorld();
        var clients = net.All.Where(s => s.Id > 0).ToArray();
        foreach (var s in clients)
        {
            if (!s.Closing) s.End = w.frame;
            Need(s.Frames == s.End / 3 - s.Start / 3 && s.Seen.Count > 0 && s.FiredBy.Count >= 3 && s.Damaged.Count == 3 && s.Walked,
                 $"{s.Name} peer {s.Peer} coverage: {s.Frames} frames {s.Start}..{s.End}, saw {s.Seen.Count} shots from {s.FiredBy.Count}, {s.Damaged.Count} damaged ships; moved {s.Walked}");
            if (s.Start == first && s.End == w.frame) Need(s.Moves + s.StaleIgnored == Seconds*10, "starved client " + s.Name);
        }
        int snapshots = clients.Sum(s => s.Frames);
        Need(clients.Length == 33 && clients.Count(s => s.Frames == Seconds*10) == 30 &&
            snapshots == live.Where((_, i) => i % 3 == 2).Sum() && net.Host.BytesSent - bytes == net.SnapshotBytes &&
            net.Slots[0].Moves == Seconds*10 && w.frame == first + Seconds*30, "snapshot, tick or movement accounting");
        var damaged = w.holes.Select(h => h.ship).Distinct().Order().ToArray();
        Need(net.Shots.Count == 21 && net.Ships.All(ship => net.Shots.Count(b => b.origin == ship) == 7) && damaged.Length == 3 &&
            w.ships.All(s => s.mode == Mode.Sailing && s.hull < 100 && s.air > 0 && s.ammo == 63 && s.combat > 0) &&
            net.Shots.Any(b => b.who == clients.Single(s => s.Name == "Relief").Id), "insufficient replicated combat / no fresh gunner");
        var gaps = clients.SelectMany(s => s.Gaps).ToArray();
        var interval = ticks.Skip(1).Zip(ticks, (a,b) => a-b).ToArray();
        var summary = new { wallMs = Round(wall), cpuMs = Round(cpu[^1]), oneCorePct = Round(100 * cpu[^1]/wall),
            hostHz = Round(ticks.Count * 1000/wall), snapshots, gapMs = Bounds(gaps), appliedMoves = net.Slots[0].Moves + clients.Sum(s => s.Moves),
            transportCommands = net.CommandMs.Count, startsOverOneTickLate = lateness.Count(v => v > 1000d/30) };
        return new() {
            ["summary"] = summary, ["mirror"] = net.Mirror, ["idle"] = idle, ["drainMs"] = Round(drainMs),
            ["walkToHelm"] = new { packets = net.RoleChanges, throttleAt306 = afterPromotion },
            ["distribution"] = "min mean p50 p95 p99 max (nearest rank); durations in milliseconds",
            ["pacing"] = new { ticks = ticks.Count, targetHz = 30, first, final = w.frame, hostTickMs = Bounds(costs),
                spacingMs = Bounds(interval), lateMs = Bounds(lateness), serverPollMs = Bounds(net.ServerMs),
                allClientsPollMs = Bounds(net.ClientsMs), scriptsMs = Bounds(scripts), wholePumpMs = Bounds(pumps),
                pumpOverBudget = pumps.Count(v => v > 1000d/60), tickOverBudget = costs.Count(v => v > 1000d/30),
                orderedMs = Bounds(net.CommandMs), snapshotAgeFrames = Bounds(clients.SelectMany(s => s.Applied.Select(a => (double)a.age))),
                snapshotDeliveryMs = Bounds(clients.SelectMany(s => s.Delivery)), gapsOver150ms = gaps.Count(v => v > 150),
                gapsOver200ms = gaps.Count(v => v > 200), peakPending = net.MaxPending, maxPayload = net.PeakPayload,
                regularPayloadBytes = net.SnapshotBytes, allocatedBytes, collections },
            ["commands"] = new { submitted = net.Submitted, received = net.Commands, remote = net.CommandMs.Count,
                hostMoves = net.Slots[0].Moves, remoteMoves = clients.Sum(s => s.Moves) },
            ["shots"] = new { fired = net.Shots.Count, damagedShips = damaged,
                firedBy = net.Shots.Select(b => new { b.frame, b.origin, b.target, b.who, b.id }),
                final = w.ships.Select(s => new { s.id, s.hull, s.air, s.ammo, breaches = w.holes.Count(h => h.ship == s.id) }) },
            ["voice"] = net.Voice.Report(), ["clients"] = clients.Select(s => s.Report()),
            ["trace"] = new { ticks = ticks.Select(Round), pumps = pumps.Select(Round), hostCosts = costs.Select(Round),
                cpuCumulativeMs = cpu.Select(Round), live, applied = clients.ToDictionary(s => s.Peer,
                    s => s.Applied.Select(a => new[] { a.frame, Round(Stopwatch.GetElapsedTime(zero,a.time).TotalMilliseconds), a.age })) }
        };
    }
}
