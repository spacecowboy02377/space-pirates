using System;
using System.Text.Json;
using Solar;
using static Solar.Orbit;

static class Checks {
    static void Expect(bool ok, string message) {
        if (!ok) throw new Exception(message);
    }

    static void Selection() {
        var w = new World();
        var s = w.Launch(1, "Helm", 2);
        var h = w.Player(1);
        w.SeedBelt();
        h.contract = 1;
        var gold = w.nodes[1];
        var iron = w.nodes[0];
        gold.p = s.p;
        w.nodes[2].p = s.p;
        w.nodes[2].cool = 1;
        w.nodes[3].p = s.p;
        w.nodes[3].owner = 500;
        w.nodes[5].p = Point(0, Floor - 80);
        w.nodes.Reverse();
        string line = PilotBook.Report(w, s, h);
        Expect(line.StartsWith("Iron #" + iron.id + " "), "Expected nearest free iron, got " + line);
        h.contract = 2;
        Expect(PilotBook.Report(w, s, h).StartsWith("Gold #" + gold.id + " "), "Wrong contract ore");
        foreach (var n in w.nodes) n.cool = 90;
        Expect(PilotBook.Report(w, s, h) == "", "No free deposit");
    }

    static void Objectives() {
        var w = new World();
        var s = w.Launch(1, "Helm", 24);
        var h = w.Player(1);
        w.SeedBelt();
        string Line() => PilotBook.Report(w, s, h);
        Expect(Line() == "", "No contract");
        h.contract = 3;
        Expect(Line() == "", "No ore for a pending prize");
        foreach (int contract in new[] { 1, 2, 3 }) {
            h.contract = contract;
            h.progress = 1;
            Expect(Line().StartsWith("Anchorage") && Line().Contains("Dock now"), "Collect contract: " + Line());
        }
        s.combat = 4.2f;
        Expect(Line().Contains("locked 5s") && !Line().Contains("Dock now"), "Combat blocks docking");
        s.combat = 0;
        w.people[1].aboard = 200;
        Expect(Line().Contains("crew away"), "Away team blocks docking");
        w.people[1].aboard = s.id;
        Expect(Line().Contains("boarders"), "Boarders block docking");
        w.people[1].aboard = 0;
        h.room = Room.Cabin;
        Expect(!Line().Contains("Dock now") && Line().Contains("helm"), "Captain off station");
        h.room = Room.Helm;
        s.docked = true;
        Expect(Line() == "", "Already in port");
        s.docked = false;
        h.contract = 2;
        h.progress = 0;
        s.mode = Mode.Drifting;
        Expect(Line() == "", "Disabled");
        s.mode = Mode.Sailing;
        h.exiled = true;
        Expect(Line() == "", "Exiled");
        h.exiled = false;
        h.aboard = 500;
        Expect(Line() == "", "Away from own ship");
        h.aboard = 0;
        h.hp = 0;
        Expect(Line() == "" && PilotBook.Report(null, null, null) == "", "No active hand");
    }

    static int Eta(string line) {
        const string marker = "ETA ~";
        Expect(line.Contains(marker), "Missing sailing time: " + line);
        int start = line.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        return int.Parse(line.Substring(start, line.IndexOf('s', start) - start));
    }

    static void Sailing() {
        var w = new World();
        var s = w.Launch(1, "Helm", 2);
        var h = w.Player(1);
        h.contract = 1;
        var n = new Deposit { id = 700, p = Point(.6f), worth = 80, duration = 10 };
        w.nodes.Add(n);
        string Line() => PilotBook.Report(w, s, h);
        string tail = Line();
        Expect(tail.Contains("tailwind") && Eta(tail) > 0, "Following wind: " + tail);
        n.p = Point(-.6f);
        s.f = s.f * -1;
        string head = Line();
        Expect(head.Contains("headwind") && Eta(head) > Eta(tail), "Wind against: " + head);
        s.rig = 3;
        Expect(Eta(Line()) < Eta(head), "Foil weave");
        s.deserter = true;
        Expect(Eta(Line()) > Eta(head), "Deserter penalty");
        w.Hit(s, Area.ForeSail, 44);
        int torn = Eta(Line());
        Expect(torn > Eta(head), "Sail tear");
        w.Hit(s, Area.Drive, 30);
        Expect(Eta(Line()) > torn, "Drive damage");
        n.p = Point(0, Ceiling, 0);
        Expect(Eta(Line()) >= 25, "Allow time to climb");
        n.p = s.p * -1;
        Expect(Eta(Line()) > torn, "Pilot now holds the bow to start an antipodal route");
        n.p = s.p;
        n.worth = 0;
        Expect(Line() == "", "Ignore empty rock");
        Console.WriteLine(tail);
    }

    static void Mining() {
        var w = new World();
        var s = w.Launch(1, "Helm", 2);
        var h = w.Player(1);
        w.SeedBelt();
        h.contract = 1;
        var n = w.nodes[0];
        n.p = s.p + s.f * 54;
        string Line() => PilotBook.Report(w, s, h);
        s.v = s.f * 8.1f;
        Expect(Line().Contains("Brake") && !Line().Contains("Mine now"), "Too fast to mine");
        s.v = s.f * 8;
        Expect(Line().Contains("Mine now"), "Mining boundary");
        h.job = 123;
        Expect(!Line().Contains("Mine now"), "Busy repairing");
        h.job = 0;
        n.owner = s.id;
        w.people[1].mine = n.id;
        n.progress = 3.5f;
        w.nodes[2].p = s.p;
        s.v = s.f * 8.5f;
        Expect(Line().Contains("7s left"), "Crew cut already underway: " + Line());
        s.v = default;
        for (int i = 0; i < 200; ++i) w.Step();
        Expect(Line().StartsWith("Anchorage"), "Crew extraction advances this contract");
    }

    static void Risks() {
        var w = new World();
        var s = w.Launch(1, "Helm", 10);
        var h = w.Player(1);
        var rival = w.Launch(2, "Rival", 5);
        h.contract = 2;
        var node = new Deposit { id = int.MaxValue, p = Point(1.5f), gold = true, worth = 160, duration = 60 };
        w.nodes.Add(node);
        rival.p = Point(.75f);
        string Line() => PilotBook.Report(w, s, h);
        bool Risk() => Line().Contains("intercept risk");
        Expect(V.Distance(s.p, rival.p) > 510 && V.Distance(rival.p, node.p) > 510, "Mid-route setup");
        Expect(Risk() && Line().Length <= 68, "Enemy covers the arc: " + Line());
        Console.WriteLine(Line());
        rival.leader = s.id;
        Expect(!Risk(), "Friendly escort");
        rival.leader = 0;
        rival.docked = true;
        Expect(!Risk(), "Docked rival");
        rival.docked = false;
        rival.protection = 5;
        Expect(!Risk(), "Protected rival");
        rival.protection = 0;
        rival.mode = Mode.Surrendered;
        Expect(!Risk(), "Surrendered");
        rival.mode = Mode.Sailing;
        rival.p = Point(-1.5f);
        Expect(!Risk(), "Remote rival");
        rival.p = s.p + s.f * 100;
        node.p = s.p;
        Expect(Risk(), "Hostile covers active mining area");
        s.protection = 5;
        Expect(!Risk(), "Own grace");
        s.protection = 0;
        h.progress = 1;
        s.p = Point(1.5f);
        s.combat = 32;
        rival.p = Point(.75f);
        Expect(Risk() && Line().Contains("locked 32s") && Line().Length <= 68, "Dock and intercept: " + Line());
    }

    static void ReadOnlyChart() {
        var w = new World();
        var s = w.Launch(1, "Helm", 2);
        var h = w.Player(1);
        w.Populate(true);
        h.contract = 1;
        var options = new JsonSerializerOptions { IncludeFields = true };
        string Snapshot() => JsonSerializer.Serialize(w, options);
        string initial = Snapshot();
        string line = PilotBook.Report(w, s, h);
        Console.WriteLine("Raid: " + line);
        Expect(line.StartsWith("Iron #") && line.Contains("intercept risk"), "Seeded raid");
        Expect(line == PilotBook.Report(w, s, h) && Snapshot() == initial, "Chart must not change the world");
        s.leader = 321;
        s.order = -1;
        Expect(PilotBook.Report(w, s, h) == "", "Cannot overrule flagship");
        s.order = w.nodes[0].id;
        Expect(PilotBook.Report(w, s, h).StartsWith("Iron #"), "Following assigned course");
        s.order = 0;
        h.progress = 1;
        s.p = Port() * -1;
        Expect(Eta(PilotBook.Report(w, s, h)) > 0, "Reachable antipodal port has a sailing time");
    }

    static void AirBudget() {
        var w = new World();
        var s = w.Launch(1, "Helm", 2);
        var h = w.Player(1);
        w.SeedBelt();
        h.contract = 1;
        string Line() => PilotBook.Report(w, s, h);
        s.air = 6;
        Expect(!Line().Contains("air"), "No leak, no rundown");
        var hole = w.Hit(s, Area.Hull, 5);
        Expect(Line().Contains("air risk"), "Enough for voyage but not the cut: " + Line());
        hole.done = w.frame + 90;
        Expect(!Line().Contains("air risk"), "Robot will seal in time");
        hole.done = 0;
        h.progress = 1;
        Expect(Line().Contains("air risk") && Line().Contains("locked"), "Air runs out before lock lifts");
        s.combat = 0;
        Expect(!Line().Contains("air risk") && Line().Contains("Dock now"), "Immediate resupply");
    }

    static void SeaTrials(bool damaged) {
        float maxError = 0;
        int trials = 0;
        foreach (int design in new[] { 2, 5, 10, 24 })
        for (int index = 0; index < 32; ++index) {
            var w = new World();
            var s = w.Launch(1, "Helm", design);
            var h = w.Player(1);
            w.SeedBelt();
            var n = w.nodes[index];
            w.nodes.RemoveAll(other => other != n);
            h.contract = n.gold ? 2 : 1;
            w.frame = index * 90;
            if (damaged) {
                s.deserter = true;
                s.rig = 3;
                w.Hit(s, Area.ForeSail, 32);
                w.Hit(s, Area.Drive, 20);
            }
            for (int leg = 0; leg < 2; ++leg) {
                h.progress = leg;
                var line = PilotBook.Report(w, s, h);
                Expect(line.Length <= 68, "Chart width: " + line);
                if (leg == 1 && V.Distance(s.p, Port()) <= 99) {
                    Expect(line.Contains("Dock now"), "Already within port");
                    continue;
                }
                int estimate = Eta(line);
                int start = w.frame;
                // Independent check against actual 30 Hz sailing in this isolated test world.
                s.nav = leg == 0 ? n.id : -1;
                bool Arrived() => leg == 0 ? V.Distance(s.p, n.p) <= 54 && s.v.Length() <= 8 : V.Distance(s.p, Port()) <= 99;
                while (!Arrived() && w.frame - start < 12000) w.Step();
                float actual = (w.frame - start) * World.Dt;
                float error = MathF.Abs(estimate - actual);
                Expect(Arrived() && error <= MathF.Max(3, actual * .12f), $"{design} / {index}: {line}, actual {actual:F1}s");
                maxError = MathF.Max(maxError, error);
                trials++;
                s.v = default;
                s.pitch = 0;
            }
        }
        Console.WriteLine($"{trials} {(damaged ? "damaged" : "intact")} sailing legs, worst ETA error {maxError:F1}s");
    }

    static void OppositeRoutes() {
        int count = 0;
        float worst = 0;
        foreach(int design in new[] {2, 5, 10, 24})
        foreach(bool back in new[] {false, true})
        for(int k = 0; k < 8; k++) {
            var w = new World();
            var s = w.Launch(1, "Gannet", design);
            var h = w.Player(1);
            w.SeedBelt();
            var n = w.nodes[0];
            w.nodes.RemoveAll(x => x != n);
            var point = back ? Port() : n.p;
            s.p = point * -1;
            float angle = k * MathF.PI / 4;
            var east = new V(1, 0, 0).Plane(s.Up()).Unit();
            s.f = east * MathF.Cos(angle) + V.Cross(s.Up(), east) * MathF.Sin(angle);
            h.contract = 1;
            h.progress = back ? 1 : 0;
            var line = PilotBook.Report(w, s, h);
            int estimate = Eta(line);
            Expect(w.Act(1, new Order {op = "course", n = back ? -1 : n.id}), "Rejected opposite route");
            bool Arrived() => back ? V.Distance(s.p, point) <= 99 : V.Distance(s.p, point) <= 54 && s.v.Length() <= 8;
            while (!Arrived() && w.frame < 6300) w.Step();
            float actual = w.frame * World.Dt;
            float error = MathF.Abs(estimate - actual);
            Expect(Arrived() && error <= MathF.Max(3, actual * .12f), $"{design} / {k}: {line}, actual {actual:F1}s");
            worst = MathF.Max(worst, error);
            count++;
        }
        Console.WriteLine($"{count} opposite-side approaches, worst ETA error {worst:F1}s");
    }

    static void Main() {
        OppositeRoutes();
        Selection();
        Objectives();
        Sailing();
        Mining();
        Risks();
        SeaTrials(false);
        SeaTrials(true);
        ReadOnlyChart();
        AirBudget();
        Console.WriteLine("PilotBook passed");
    }
}
