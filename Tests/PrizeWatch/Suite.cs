using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Solar;

sealed partial class Watch {
    GameSession HostGame => host;
    Seat HostSeat => seats[0];
    static readonly List<(string name, Action run)> Cases = new List<(string, Action)>();
    static void Case(string name, Action run) => Cases.Add((name, run));

    internal static int Runs(string[] args) {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Suite();
        var picked = args.Length == 0 ? Cases.ToArray() : Cases.Where(c => args.Contains(c.name)).ToArray();
        if (picked.Length == 0) { Console.Error.WriteLine("Choose: " + string.Join(" ", Cases.Select(c => c.name))); return 2; }
        int failed = 0;
        foreach (var (name, run) in picked) {
            Console.WriteLine("\n=== " + name);
            try { run(); Console.WriteLine("PASS " + name); }
            catch (Exception e) {
                failed++;
                Console.WriteLine("FAIL " + name + ": " + e.Message);
                var trace = e.StackTrace ?? "";
        foreach (var l in trace.Split((char)10)) if (l.Contains("Watch")) { Console.WriteLine("  " + l.Trim()); break; }
            }
        }
        Console.WriteLine("\n" + picked.Length + " cases: " + (picked.Length - failed) + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    struct Fleet {
        public Watch m;
        public Seat Birch, Cedar, Dune;
        public Ship Home, Target;
    }

    // Host plus (humans-1) guest sailors on a twelve-berth hull, and a rival human captain.
    // "Roster" counts human berths, as the crew panel does; hired hands fill the watch.
    static Fleet Open(int humans, int rivalCrew = 3) {
        var m = new Watch(Math.Max(12, humans), 2, "humans " + humans);
        var f = new Fleet { m = m, Home = m.Home };
        f.Birch = m.Join("Birch", m.Home.id);
        f.Cedar = m.Join("Cedar", m.Home.id);
        for (int i = 3; i < humans; i++) m.Join("Guest" + i, m.Home.id);
        f.Dune = m.Join("Dune", 0, rivalCrew, 10);
        f.Target = m.State.Find(f.Dune.S.id);
        Require(m.W.people.Count(p => p.ship == m.Home.id && !p.bot) == humans, "flagship holds " + m.W.people.Count(p => p.ship == m.Home.id && !p.bot) + " human berths not " + humans);
        Require(m.Count(m.Home.id) == Math.Max(12, humans), "flagship crew " + m.Count(m.Home.id));
        Require(m.State.Captain(m.Home.id) == m.Cap, "host is not the flagship captain");
        Require(f.Birch.H.rank == 1 && f.Cedar.H.rank == 1, "two human officers required");
        Require(m.W.people.Count(p => p.ship == m.Home.id && p.rank == 1) == 2, "flagship should hold exactly two officers");
        Require(f.Dune.H != null && !f.Dune.H.bot && f.Dune.H.rank == 2, "rival captain is not a human-backed guest");
        return f;
    }

    static Ship AiRival(Watch w) {
        var rival = w.State.Launch(-900, "Ember", 10, 3, true);
        Require(rival != null && rival.ai && w.State.Captain(rival.id).bot, "AI rival missing");
        return rival;
    }

    static void Cripple(Watch w, Ship rival, int hull) {
        w.Until(() => World.Enemy(w.Home, rival), 12, "spawn immunity");
        w.Do(w.HostGame, "course", rival.id);
        w.Do(w.HostGame, "special", rival.id, (int)Area.Drive);
        w.Until(() => w.State.Loss(rival, Area.Drive) >= 38, 14, "drive disable");
        Require(rival.mode == Mode.Drifting, "rival " + rival.mode + " after drive hit");
        w.State.Hit(rival, Area.Hull, hull, w.Home.id);
        w.Until(() => w.State.CanBoard(w.Home, rival), 30, "boarding range");
        w.Do(w.HostGame, "board", rival.id);
    }

    // A human rival strikes her own colours; an AI skipper needs a badly damaged hull first.
    static void Surrender(Watch w, Ship rival, Seat rivalSeat) {
        if (rivalSeat != null) {
            w.Do(rivalSeat.game, "yield");
            w.Until(() => rival.mode == Mode.Surrendered, 6, "captain surrender");
        } else {
            w.Until(() => rival.mode == Mode.Surrendered, 150, "AI surrender");
        }
        Require(rival.mode == Mode.Surrendered, "#" + rival.id + " did not surrender");
        Note("#" + rival.id + " surrendered at frame " + w.Frame + " (hull " + rival.hull.ToString("F0") + ", air " + rival.air.ToString("F0") + ")");
    }

    static void Capture(Watch w, Ship rival, Seat rivalSeat) {
        Cripple(w, rival, 60);
        Surrender(w, rival, rivalSeat);
    }

    static void Accept(Watch w, Ship prize) {
        w.HostSeat.Lock(prize.id);
        w.HostSeat.Click(5, "accept");
        w.Sync();
        Require(prize.mode == Mode.Prize, "#" + prize.id + " is " + prize.mode + " after accept");
        Require(prize.grantor == w.Home.id && prize.leader == w.Home.id, "prize not granted to the flagship");
        Require(prize.claimUntil > w.Frame, "capture did not open a claim window");
        Require(prize.air >= 38 && prize.hull >= 40, "prize left at hull " + prize.hull.ToString("F0") + " air " + prize.air.ToString("F0"));
        Note("accepted prize #" + prize.id + " grantor=" + prize.grantor + " crew=" + w.Count(prize.id));
    }

    static void Bounty(Watch w, Ship prize) {
        w.HostSeat.Lock(prize.id);
        w.Denied(w.HostGame, "accept", prize.id);
        w.HostSeat.Click(5, "execute");
        w.Sync();
        Require(prize.mode == Mode.Prize, "#" + prize.id + " is " + prize.mode + " after a bounty");
        Require(prize.grantor == w.Home.id, "bounty hull not granted to the flagship");
        Note("claimed bounty on #" + prize.id + ": rescueHull=" + prize.rescueHull + " crew=" + w.Count(prize.id));
    }

    static void Appoint(Watch w, Ship prize, Seat pick) {
        w.HostSeat.Lock(prize.id);
        var panel = w.HostSeat.Panel(5);
        Require(panel.items.Any(r => r.key.StartsWith("appoint:")), "J offered no appointment: " + string.Join(" / ", panel.items.Select(r => r.text)));
        w.HostSeat.Click(5, "pick:" + pick.H.id);
        w.HostSeat.Click(5, "appoint:" + pick.H.id + ":" + prize.id);
        w.Sync();
        Require(pick.H.ship == prize.id && pick.H.rank == 2 && pick.H.aboard == 0, pick.H.name + " not captain of #" + prize.id);
        Require(prize.mode == Mode.Sailing && prize.leader == w.Home.id && prize.grantor == 0, "prize did not sail under the flagship");
        Require(prize.order == w.Home.id && prize.nav == w.Home.id, "prize not initially following the flagship");
        Require(w.State.Captain(prize.id).id == pick.H.id, "wrong prize captain");
        Note("appointed " + pick.H.name + " to #" + prize.id + ": order=" + prize.order + " leader=" + prize.leader + " crew=" + w.Count(prize.id));
    }

    // Guide: only the captain at the helm can steer; an active directive blocks steering.
    static void OrderedHelm(Watch w, Seat captain, Ship ship) {
        int order = ship.order, nav = ship.nav;
        float speed = ship.v.Length();
        w.Denied(captain.game, "brake");
        w.Denied(captain.game, "course", -1);
        captain.game.Input(new Order { op = "move", x = 1, z = 1 });
        w.Tick(12);
        w.Sync();
        Require(ship.order == order && ship.nav == nav, "order changed to " + ship.order + "/" + ship.nav);
        Require(w.State.Player(captain.game.Id).axes.Length() == 0, "steering input survived a standing order");
        captain.game.Input(new Order { op = "move", x = 0, z = 0 });
        w.Sync();
        Note("#" + ship.id + " held order " + order + " at " + speed.ToString("F1") + " m/s despite helm input");
    }

    static void Roster(Watch w, Ship ship) {
        var crew = w.W.people.Where(h => h.ship == ship.id && !h.exiled).ToArray();
        Require(crew.Count(h => h.rank == 2) == 1, "#" + ship.id + " has " + crew.Count(h => h.rank == 2) + " captains");
        Require(crew.Count(h => h.rank == 1) <= 2, "#" + ship.id + " has " + crew.Count(h => h.rank == 1) + " officers");
        Require(crew.Length <= 12, "#" + ship.id + " has " + crew.Length + " berths");
        Require(crew.All(h => h.hp > 0 && h.hp <= h.MaxHealth()), "#" + ship.id + " health bounds");
        foreach (var h in crew)
            Require(h.MaxHealth() == (h.rank == 2 ? 240 : h.rank == 1 ? 160 : 120), "#" + h.id + " rank " + h.rank + " max hp " + h.MaxHealth());
        Require(w.State.Find(ship.id) != null, "#" + ship.id + " missing from the world");
    }

    static void Suite() {
        Case("capture-appoint-break", () => Flow(3));
        Case("capture-appoint-break-full", () => Flow(12));
        Case("accept-at-full-roster", AcceptFull);
        Case("capture-matrix", Matrix);
        Case("vessel-limit", Limit);
        Case("flagship-loss", Loss);
        Case("guest-authority", GuestRules);
        Case("docked-appointment", Docked);
    }
}
