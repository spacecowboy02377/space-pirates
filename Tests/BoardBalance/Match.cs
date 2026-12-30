using System;
using System.Linq;
using Solar;

// Two normal launch slots. No edits to positions, ranks, HP, inventory, timers or damage.
sealed partial class Boarding {
    readonly GameSession host = new();
    readonly GameSession mate;
    World W => host.State;
    readonly Ship Home, Target;
    readonly Hand[] A, B;

    Boarding(bool gunners = false, int botDesign = 0, bool peer = false) {
        int size = gunners ? 7 : 4;
        host.Begin(new Passage { name = "Flag", design = 2, crew = size });
        Home = host.Vessel;
        if (peer) {
            mate = new GameSession();
            host.Send = (_, data) => mate.Receive(0, data);
            mate.Send = (_, data) => host.Receive(1, data);
            mate.Request(new Passage { name = "First", design = 2, join = Home.id });
            Check(mate.Self?.rank == 1, "officer failed to join");
        }
        A = Crew(Home, size);
        Target = botDesign == 0 ? W.Launch(20, "Rival", 10, 4) : W.Launch(-100, "Watch", botDesign, 4, true);
        B = Crew(Target, 4);
        Check(W.ships.Count == 2 && !W.CanBoard(Home, Target), "expected two intact ships");
        Near(V.Distance(Home.p, Target.p), 52.496f, "launch range");
        No(A[0], "board", Target.id);
    }

    Hand[] Crew(Ship s, int size) {
        if (!s.ai) {
            for (int i = 1; i < size; i++) {
                if (s == Home && mate != null && i == 1) continue;
                int id = (s == Home ? 10 : 20) + i;
                Check(W.Enlist(id, "Hand" + id, s.id) != null, "enlist denied");
            }
        }
        var crew = W.people.Where(h => h.ship == s.id).OrderByDescending(h => h.rank).ToArray();
        Check(crew.Length == size && crew.All(h => h.bot == s.ai), "wrong roster");
        for (int i = 0; i < size; i++) {
            Check(crew[i].rank == (i == 0 ? 2 : i < 3 ? 1 : 0), "rank assignment");
            Near(crew[i].hp, i == 0 ? 240 : i < 3 ? 160 : 120, "starting HP");
        }
        return crew;
    }

    void Check(bool ok, string why) {
        if (!ok) throw new InvalidOperationException($"frame {W.frame}: {why}");
    }
    void Near(float actual, float expected, string field) =>
        Check(MathF.Abs(actual-expected) < .002f, $"{field}: expected {expected}, got {actual}");
    void Tick(int count) { for (int i = 0; i < count; i++) host.Tick(); }
    void Do(Hand h, string op, int n = 0, int m = 0, int k = 0) =>
        Check(W.Act(h.id, new Order { op = op, n = n, m = m, k = k }), $"#{h.id} {op}({n},{m},{k}) denied");
    void No(Hand h, string op, int n = 0, int m = 0, int k = 0) =>
        Check(!W.Act(h.id, new Order { op = op, n = n, m = m, k = k }), $"#{h.id} {op}({n},{m},{k}) allowed");
    void Move(Hand h, float x, float z) =>
        Check(W.Act(h.id, new Order { op = "move", x = x, z = z }), $"#{h.id} movement denied");
    void Post(Hand h, Room room, int slot = 0) => Do(h, "room", (int)room, slot);
    float Range(Hand h, Hand v) => V.Distance(W.Position(h), W.Position(v));
    void Disable() {
        Do(A[0], "special", Target.id, (int)Area.Drive);
        Check(W.shots.Single().owner == Home.id, "missing lance");
        Tick(15);
        Near(W.Loss(Target, Area.Drive), 42, $"drive damage ({Target.name}, hull={Target.hull})");
        Check(W.CanBoard(Home, Target) && Target.mode == Mode.Drifting && W.Leaks(Target) == 0, "expected clean disable");
        if (!Target.ai) No(B[0], "yield");
    }
    void Board(Hand h) {
        Do(h, "board", Target.id);
        Check(h.aboard == Target.id && h.room == Room.Boarding, "missed landing");
        Near(V.Distance(W.Position(h), Target.At(0, 2.1f, 4)), 0, "landing site");
    }
    void Hit(Hand h, Hand v, bool gun, float damage) {
        float hp = v.hp;
        V point = W.Position(v);
        Do(h, "strike", v.id, k: gun ? 1 : 0);
        Near(v.hp, MathF.Max(0, hp-damage), $"#{h.id} to #{v.id}");
        var hit = W.events.Last(e => e.victim != 0);
        Check(hit.frame == W.frame && hit.who == h.id && hit.victim == v.id && hit.kind == (gun ? "bullet" : "cutlass"), "missing strike signal");
        Near(V.Distance(point, hit.at), 0, "3D impact");
    }
}
