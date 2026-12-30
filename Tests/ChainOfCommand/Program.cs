using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Solar;

sealed partial class Chain {
    static int Main(string[] args) {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = new UTF8Encoding(false);
        var scenarios = new Dictionary<string, Action> {
            ["journey"] = () => new Chain(2).Journey(),
            ["officer-cut"] = () => new Chain(2).AtTheSeam(),
            ["withdraw"] = () => new Chain(10).Defence(false),
            ["held-colours"] = () => new Chain(10).Defence(true),
            ["wounded-watch"] = () => new Chain(10, 4, true).NewWatch(false),
            ["fallen-watch"] = () => new Chain(10, 4, true).NewWatch(true),
            ["ambushes"] = Mutiny.Ambushes,
            ["rematch"] = Mutiny.Rematch,
        };
        if (args.Except(scenarios.Keys).Any()) {
            Console.Error.WriteLine("Choose: " + string.Join(" ", scenarios.Keys));
            return 2;
        }
        int passed = 0, failed = 0, errors = 0;
        foreach (var (label, test) in scenarios.Where(x => args.Length == 0 || args.Contains(x.Key))) {
            Console.WriteLine("-- " + label);
            try { test(); Console.WriteLine("PASS " + label); passed++; }
            catch (Violation e) { Console.WriteLine($"FAIL {label}: {e.Message}"); failed++; }
            catch (Exception e) { Console.WriteLine($"ERROR {label}: {e}"); errors++; }
        }
        Console.WriteLine($"{passed + failed + errors} scenarios | {passed} passed | {failed} failed | {errors} errors");
        return errors > 0 ? 2 : failed > 0 ? 1 : 0;
    }

    internal sealed class Violation : Exception { public Violation(string message) : base(message) {} }
    readonly GameSession host = new();
    readonly Instruments ui;
    World W => host.State;
    Hand Cap => host.Self;
    Ship Home => host.Vessel;
    Hand[] Crew => W.people.Where(h => h.ship == Home.id).ToArray();
    int nextId = 10;
    readonly Ship rival;
    readonly Hand foe, gunner;

    Chain(int design, int size = 3, bool hired = false) {
        host.Begin(new Passage { name = "Ash", design = design, crew = size, raid = false });
        ui = new Instruments(host);
        Add("Reef");
        if (!hired) Add("Jet");
        rival = W.Launch(90, "Ember", design == 10 ? 2 : 10, 3);
        foe = W.Captain(rival.id);
        gunner = W.Enlist(91, "Fire", rival.id);
        Require(W.Enlist(92, "Ice", rival.id) != null && gunner != null && W.automated, "missing rival crew or watch clock");
        Require(V.Distance(Home.p, rival.p) < 64 && !W.CanBoard(Home, rival), "normal launch slots required");
    }

    Hand Add(string name) {
        var h = W.Enlist(++nextId, name, Home.id);
        Require(h != null && !h.bot && h.credits == 250 && h.aboard == 0, "new berth " + name);
        return h;
    }
    void Require(bool ok, string reason) { if (!ok) throw new Violation($"frame {W.frame}: {reason}"); }
    void Note(string msg) => Console.WriteLine($"  t={W.frame,6}: {msg}");
    void Tick(int frames) { Require(frames >= 0, "invalid elapsed time"); for (int i=0; i<frames; ++i) host.Tick(); }
    void Wait(Func<bool> done, int limit, string reason) {
        while (!done() && limit-- > 0) host.Tick();
        Require(done(), $"timeout: {reason}; home={Home.mode} rival={rival.mode} hp={Cap.hp:F2} hull={Home.hull:F1} nav={Home.nav}");
    }
    void Order(Hand h, string op, int n=0, int m=0, int k=0, bool allow=true, float x=0, float z=0) {
        var cmd = new Order { op=op, n=n, m=m, k=k, x=x, z=z };
        bool accepted = W.Act(h.id, cmd);
        Require(accepted == allow, $"#{h.id} {op}({n},{m},{k}) accepted={accepted}; {Explain.Denied(W,h,cmd)}");
    }
    void Station(Hand h, Room room, int slot=0) => Order(h, "room", (int)room, slot);
    void Hit(Hand a, Hand b) {
        float before = b.hp;
        Order(a, "strike", b.id, k:1);
        var e = W.events.Last(e => e.victim == b.id);
        Require(e.frame == W.frame && e.who == a.id && e.kind == "bullet" && b.hp < before, "missing sidearm hit");
    }
    void Drive(Hand shooter, Ship victim) {
        // From the second launch slot the machinery is to starboard of the neutral aim.
        Order(shooter, "special", victim.id, (int)Area.Drive, x:victim == Home ? .16f : 0);
        Wait(() => W.shots.Count == 0, 35, "drive impact");
        Require(victim.mode == Mode.Drifting && W.Loss(victim, Area.Drive) == 42 && victim.hull == 100,
            $"#{victim.id} did not take a clean drive hit: {victim.mode}, hull={victim.hull}");
    }
    void Ranks(int n) {
        var crew = Crew;
        Require(crew.Length == n && W.Captain(Home.id) == Cap && crew[0] == Cap &&
                crew.All(h => !h.bot && !h.rebel && !h.exiled), "lost a crew member or the original captain");
        for (int i=0; i<n; i++) {
            var h = crew[i];
            int max = i == 0 ? 240 : i < 3 ? 160 : 120;
            Require(h.rank == (i == 0 ? 2 : i < 3 ? 1 : 0) && h.MaxHealth() == max && h.hp >= 0 && h.hp <= max,
                    $"#{h.id} rank {h.rank} hp={h.hp}/{h.MaxHealth()} (expected cap {max})");
        }
    }
    void NoCommand(Hand h) {
        int nav = Home.nav;
        var room = h.room;
        Order(h, "room", (int)Room.Helm, allow:false);
        Order(h, "course", -1, allow:false);
        Order(h, "brake", allow:false);
        Order(h, "dock", allow:false);
        Order(h, "assist", allow:false);
        Require(h.room == room && Home.nav == nav && !World.Helm(h, Home), "denied order altered conning rights");
    }
    void Regroup() {
        Require(Cap.hp == 240 && Cap.tank == Cap.TankSize() && Cap.aboard == 0 && Cap.room == Room.Helm &&
                World.Helm(Cap, Home) && Crew.Count(h => World.Helm(h, Home)) == 1, "captain never reclaimed sole helm");
        var route = W.nodes.First(n => n.cool==0 && V.Dot(n.p-Home.p,Home.f)>0 && V.Distance(n.p,Home.p)>100);
        ui.Press("target:" + route.id);
        Require(ui.View().canPilot, "recovered helm not actionable");
        ui.Press("course"); Tick(3);
        Require(Home.nav == route.id && Home.throttle > 0, "recovered helm ignored course");
        ui.Press("brake");
        Require(Home.nav == 0 && Home.throttle == 0, "recovered helm ignored brake");
    }
}
