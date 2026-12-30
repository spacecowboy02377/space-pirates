using System;
using Solar;

static class RouteAdvice {
    static int checks;
    static void Check(bool ok, string reason) {
        if (!ok) throw new Exception(reason);
        checks++;
    }

    sealed class Run {
        public readonly GameSession game = new GameSession();
        public readonly Instruments ui;
        public readonly FirstWatch mentor = new FirstWatch();
        public World W => game.State;
        public Ship S => game.Vessel;
        public Hand H => game.Self;
        public Deposit Near => W.nodes[0];
        public Deposit Gold => W.nodes[1];
        public Deposit Far => W.nodes[2];
        public Run(int contract = 1, bool raid = false) {
            game.Begin(new Passage { name = "Tern", design = 2, crew = 4, raid = raid },
                       new Ledger { design = 2, contract = contract });
            ui = new Instruments(game, true);
            ui.Press("tab:1");
        }
        public void Lock(int id) => ui.Press("target:" + id);
        public string Hint() => mentor.Hint(W, S, H, ui.View());
        public string Line() {
            string line = PilotBook.Report(W, S, H, ui.View().locked);
            Check(line.Length <= 68 && !line.Contains('\n'), "HUD width: " + line);
            return line;
        }
    }

    static void CompetingCourses() {
        var v = new Run();
        v.S.p = v.Near.p;
        v.Lock(v.Far.id);
        v.ui.Press("course");
        v.Lock(v.Near.id);
        var hint = v.Hint();
        Check(v.S.nav == v.Far.id && hint.Contains("#" + v.Far.id) && !hint.StartsWith("M "),
              "Changing lock alone must not divert a plotted course: " + hint);
        v.ui.Press("home");
        hint = v.Hint();
        Check(v.S.nav == -1 && !hint.StartsWith("N ") && !hint.StartsWith("Enter"),
              "Do not override an intentional return with a pending job: " + hint);
    }

    static void LocksAndContracts() {
        var v = new Run();
        v.S.p = v.Near.p;
        v.Lock(v.Far.id);
        string line = v.Line();
        Check(line.StartsWith("Iron #" + v.Far.id + " /") && !line.Contains("Mine now"), "Real lock: " + line);
        v.ui.Press("course");
        v.Lock(v.Near.id);
        line = v.Line();
        Check(line.StartsWith("Iron #" + v.Far.id + " /") && line.Contains("ETA") && !line.Contains("Mine now"), "Pilot wins over lock: " + line);
        v.H.contract = 2;
        line = v.Line();
        Check(line.Contains("#" + v.Far.id) && line.Contains("Gold") && !line.Contains("Mine now"), "Crew needs gold on an iron course: " + line);
        v.ui.Press("brake");
        v.Gold.p = v.S.p;
        line = v.Line();
        Check(line.StartsWith("Gold #") && line.Contains("select") && !line.Contains("Mine now"), "Wrong lock labels suggestion: " + line);
        v.Lock(v.Gold.id);
        Check(v.Line().Contains("Mine now"), "Matching gold lock");
        v.S.throttle = -.25f;
        Check(!v.Line().Contains("Mine now"), "Reverse gear");
        v.S.throttle = 0;
        v.Gold.p = v.S.p + v.S.f * 54;
        v.S.v = v.S.f * -8;
        Check(!v.Line().Contains("Mine now"), "Coasting out of tether range");
        v.S.v = default;
        v.ui.Press("course");
        v.Gold.owner = 99;
        line = v.Line();
        Check(line.Contains("claim") && line.Contains("replot") && !line.Contains("Mine now"), "Rival claim: " + line);
        Check(v.S.nav == v.Gold.id, "Chart must not change the pilot");
    }

    static void DamageAndGrace() {
        var v = new Run();
        v.Lock(v.Near.id);
        v.S.p = v.Near.p;
        var rival = v.W.Launch(42, "Ibis", 5);
        rival.p = v.S.p + v.S.Right() * 110;
        void Threat(bool expected, string why) {
            string line = v.Line();
            Check(line.Contains("risk") == expected && (!expected || !line.Contains("Mine now")), why + ": " + line);
        }
        rival.protection = 6;
        Threat(true, "A protected rival can still fire");
        rival.mode = Mode.Drifting;
        Threat(true, "Drifting batteries");
        rival.ammo = 0;
        Threat(false, "No drifting lance");
        rival.mode = Mode.Sailing;
        rival.special = v.Near.duration + 1;
        Threat(false, "No weapon before the cut ends");
        rival.special = 7;
        Threat(true, "Lance recharges during the cut");
        v.S.protection = 11;
        Threat(false, "Grace lasts through work");
        v.S.protection = 5;
        Threat(true, "Grace ends during work");
        v.Near.owner = v.S.id;
        v.Near.progress = 8;
        v.H.mine = v.Near.id;
        Threat(false, "Only two seconds of work remain");
        v.S.protection = 0;
        rival.special = 0;
        string active = v.Line();
        Check(active.Contains("2s left") && active.Contains("risk"), "Ongoing threatened cut: " + active);
        v.H.mine = 0;
        Check(!v.Line().Contains("cutting"), "Stale owner is not a live cutter");
    }

    static void AirDeadline() {
        var v = new Run();
        v.Lock(v.Near.id);
        v.S.p = v.Near.p;
        var a = v.W.Hit(v.S, Area.Hull, 1);
        var b = v.W.Hit(v.S, Area.Keel, 1);
        a.done = v.W.frame + 120;
        b.done = v.W.frame + 300;
        // Exercise both sides of the last tick, with the real reserve clock
        // as oracle. Damage drains air BEFORE completion of the second seal.
        bool survived = false, lost = false;
        for (int i = -5; i <= 5; ++i) {
            v.S.air = (120 + 300) * World.Dt * .83f + i * .00001f;
            int deadline = Triage.ReserveTicks(v.W, v.S);
            bool danger = deadline >= 0 && deadline <= 300;
            survived |= !danger;
            lost |= danger;
            string line = v.Line();
            Check(line.Contains("air risk") == danger && !line.Contains("Mine now"),
                  $"Last seal vs reserve {v.S.air:R}, deadline {deadline}: " + line);
        }
        Check(survived && lost, "Fixture must straddle depletion");
        v.S.air = 1;
        v.S.combat = 0;
        v.ui.Press("home");
        string returning = v.Line();
        Check(returning.StartsWith("Anchorage / ETA") && returning.Contains("air risk"), "Emergency course: " + returning);
        v.S.p = Orbit.Port();
        v.S.nav = 0;
        string dock = v.Line();
        Check(dock.Contains("Dock now") && !dock.Contains("air risk"), "Emergency service: " + dock);
        v.ui.Press("dock");
        Check(v.S.docked && v.S.air == 100 && v.H.contract == 1, "Dock without forfeiting work");
    }

    static void BerthAndCrew() {
        var v = new Run();
        v.W.automated = false;
        v.S.p = Orbit.Point(0);
        v.S.f = new V(0, 0, 1);
        v.Near.p = Orbit.Point(.6f);
        v.S.protection = 20;
        var threat = v.W.Launch(-99, "Kite", 5, 3, true);
        threat.p = Orbit.Point(.175f);
        v.Lock(v.Near.id);
        v.ui.Press("course");
        string plotted = v.Line();
        Check(V.Distance(threat.p, v.Near.p) > 510 && plotted.Contains("risk"),
              "Cover the actual berth after immunity, not just the rock centre: " + plotted);
        for (int i = 0; i < 600 && (v.S.nav != 0 || v.S.v.Length() > 8); i++) v.W.Step();
        Check(v.S.nav == 0 && v.S.protection > 0 && v.S.protection < v.Near.duration && V.Distance(threat.p, v.S.p) <= 510,
              "Arrived under temporary protection inside real gun range");
        Check(!v.Hint().StartsWith("M ") && !v.Line().Contains("Mine now"), "Mentor must also respect gun risk");
        v.ui.Press("mine");
        Check(v.H.mine == v.Near.id, "Started real cut: " + v.game.Notice);
        for (int i = 0; i < 600 && v.S.protection > 0; i++) v.W.Step();
        Check(v.H.mine == v.Near.id && v.W.Act(-99, new Order { op = "special", n = v.S.id, m = (int)Area.Hull }),
              $"Lance during cut: mine={v.H.mine}, distance={V.Distance(threat.p, v.S.p)}, protection={v.S.protection}");
        v.H.room = Room.Deck;
        v.H.tank = 1;
        string outside = v.Line();
        Check(outside.Contains("2 refill") && outside.Contains("risk"), "Tether progress must not hide danger: " + outside);
    }

    static void CrewObjectives() {
        var v = new Run();
        var mate = v.W.Enlist(42, "Teal", v.S.id);
        mate.contract = 2;
        v.Lock(v.Near.id);
        v.ui.Press("course");
        string mateLine = PilotBook.Report(v.W, v.S, mate, v.Gold.id);
        Check(mateLine.StartsWith("Iron #" + v.Near.id) && mateLine.Contains("Gold") && !mateLine.Contains("replot"),
              "Gold contractor cannot steer over the captain: " + mateLine);
        v.ui.Press("brake");
        v.S.p = v.Near.p;
        v.Gold.p = v.S.p;
        v.ui.Press("mine");
        mateLine = PilotBook.Report(v.W, v.S, mate, v.Gold.id);
        Check(v.Line().Contains("cutting") && mateLine.Contains("Mine now"), "Different contracts, two valid locks");
        Check(v.W.Act(mate.id, new Order { op = "mine", n = v.Gold.id }), "Crew gold cut accepted");
        for (int i = 0; i < 300; i++) v.W.Step();
        Check(v.H.progress > 0 && mate.progress == 0 && v.Line().StartsWith("Anchorage") &&
              PilotBook.Report(v.W, v.S, mate, v.Gold.id).Contains("cutting"), "Separate receipts and cut clocks");
    }

    static void ManualDeparture() {
        var v = new Run();
        v.S.p = v.Near.p;
        v.Lock(v.Near.id);
        Check(v.game.Input(new Order { op = "move", z = 1 }), "Ahead command accepted");
        Check(!v.Hint().StartsWith("M ") && !v.Line().Contains("Mine now"), "Thrust is queued before the next tick");
        v.ui.Press("brake");
        v.ui.Press("mine");
        v.Lock(v.Far.id);
        string changed = v.Line();
        Check(changed.Contains("cutting") && changed.StartsWith("Iron #" + v.Near.id), "Active cut survives a lock change: " + changed);
        v.ui.Press("course");
        Check(!v.Hint().Contains("Watch the cutter") && v.Line().StartsWith("Iron #" + v.Far.id), "Departing pilot breaks tether");
    }

    static void CombatDeadline() {
        var v = new Run();
        v.S.p = Orbit.Port();
        v.W.Hit(v.S, Area.Hull, 1);
        v.S.combat = 1.001f;
        v.S.air = 30.5f * World.Dt * .83f;
        v.H.progress = 1;
        Check(Triage.ReserveTicks(v.W, v.S) == 31, "Combat reserve fixture");
        string line = v.Line();
        Check(line.Contains("locked") && line.Contains("air risk"), "Fractional lock still costs a full tick: " + line);
        v.W.automated = false;
        for (int i = 0; i < 30; i++) v.W.Step();
        Check(!v.S.Lost() && !v.W.Act(v.H.id, new Order { op = "dock" }), "Last living tick still locked");
        v.W.Step();
        Check(v.S.mode == Mode.Suffocated, "Depletion and unlock on the same tick");
    }

    static void RaidPriorities() {
        foreach (int contract in new[] { 1, 2 }) {
            var v = new Run(contract, true);
            int rival = v.ui.View().locked;
            Check(v.W.Find(rival) != null && v.Hint().Contains("Ion drive"), "Deliberate hostile target");
            v.Lock(contract == 1 ? v.Near.id : v.Gold.id);
            Check(v.Hint() == "", "Contract selection pre-empts raid");
            v.ui.Press("course");
            v.Lock(rival);
            Check(v.Hint() == "", "Ongoing cargo course pre-empts combat coaching");
            v.ui.Press("brake");
            v.H.progress = 1;
            Check(v.Hint() == "" && v.Line().StartsWith("Anchorage"), "Delivery outranks another fight");
        }
    }

    static void CutWarnings() {
        var v = new Run(2, true);
        v.S.p = v.Near.p;
        v.Lock(v.Near.id);
        v.ui.Press("mine");
        string wrong = v.Hint();
        Check(v.H.mine == v.Near.id && wrong.Contains("Iron") && wrong.Contains("Gold") && wrong.Contains("cancel"),
              "An iron cut does not satisfy the gold contract: " + wrong);
        v.ui.Press("mine");
        v.Gold.p = v.S.p;
        v.Lock(v.Gold.id);
        v.ui.Press("mine");
        Check(v.Line().Contains("risk") && !v.Hint().Contains("Watch the cutter"), "Do not bury gun risk under a lesson");
        var other = new Run();
        other.Lock(other.Near.id);
        other.Near.owner = 99;
        Check(other.Hint().Contains("claim", StringComparison.OrdinalIgnoreCase) && other.Line().Contains("claim"),
              "Name the rival claim, not a gold mismatch");
        other.ui.Press("tab:1");
        other.Far.p = other.S.p + other.S.f * 150;
        other.Near.p = other.S.p;
        other.Lock(-1);
        string suggestion = other.Hint();
        other.ui.Press("ore");
        Check(other.ui.Target == other.Far.id && suggestion.StartsWith("N "),
              "N and the mentor both skip another crew's claim: " + suggestion);
    }

    static void ClaimedThenSpent() {
        var v = new Run();
        v.W.automated = false;
        var rival = v.W.Launch(-99, "Petrel", 5, 3, true);
        rival.p = v.Near.p;
        v.Lock(v.Near.id);
        Check(v.W.Act(-99, new Order { op = "mine", n = v.Near.id }), "Rival started the cut");
        string contested = v.Line();
        Check(contested.Contains("claimed") && contested.Contains("replot") && !v.ui.View().spent,
              "Claim is not a cooldown: " + contested);
        v.ui.Press("ore");
        int free = v.ui.Target;
        Check(free != v.Near.id && v.W.nodes.Exists(n => n.id == free && n.owner == 0), "N selects a free deposit");
        // Intentionally track the rival. N no longer leaves the contested rock selected.
        v.Lock(v.Near.id);
        for (int i = 0; i < 300; i++) v.W.Step();
        var after = v.ui.View();
        Check(after.spent && after.locked == v.Near.id && !after.items.Exists(row => row.key == "target:" + v.Near.id || row.key.StartsWith("course:")),
              "A lock retained through extraction loses its course action");
        Check(!v.Line().Contains("claimed") && !v.Line().Contains("Mine now"), "The spent lock cannot start a cut");
    }

    static void Main() {
        CompetingCourses();
        LocksAndContracts();
        DamageAndGrace();
        AirDeadline();
        BerthAndCrew();
        CrewObjectives();
        RaidPriorities();
        ManualDeparture();
        CombatDeadline();
        CutWarnings();
        ClaimedThenSpent();
        Console.WriteLine(checks + " route advice checks passed");
    }
}
