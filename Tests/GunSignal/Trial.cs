using Solar;

// Each gunner is a real GameSession over Codec; only the transport is in memory.
static partial class Crew {
    static int checks, matches, triggers, blocks;
    static void Need(bool ok, string message) {
        checks++;
        if (!ok) throw new InvalidOperationException(message);
    }
    static bool ActionRow(Choice row) => row.key.StartsWith("match:", StringComparison.Ordinal);
    static string Offered(Instruments ui, Ship rival, int area) {
        var r = ui.View();
        var row = r.items.SingleOrDefault(ActionRow);
        var name = Instruments.Areas[area];
        Need(row != null && row.text == "Match #"+rival.id && row.sub == name,
             $"K did not offer the signalled #{rival.id} / {name}: {r.tip}");
        Need(r.tab == 3 && r.tip.Contains("Choose Match") && r.tip.Contains("#"+rival.id) && r.tip.Contains(name), "no live order hint");
        return row.key;
    }
    static void Matched(Instruments ui, Ship rival, int area) {
        var r = ui.View();
        Need(r.locked == rival.id && r.zone == area && r.tip.Contains("K close") && !r.items.Any(ActionRow)
            && r.items.Any(z => z.key == "" && z.text == "Matched #"+rival.id && z.sub == Instruments.Areas[area]),
            "matching order should be passive, not another action");
    }
    static void Manual(int design, int hands) {
        var m = new Battle(design, hands, true);
        var c = m.Team[0]; var g = m.Team[1]; var l = m.Team[2];
        g.Station(Room.Gun,1); l.Station(Room.Lookout,2); m.Tick(3);
        c.Lock(m.East); g.Lock(m.West); l.Lock(m.West);
        g.UI.Press("kind:1"); g.UI.Press("tab:3");
        var old = g.UI.View();
        Need(!old.items.Any(ActionRow) && old.kind == 1 && old.zone == 1, "pre-order selection");
        c.UI.Press("area:5"); c.UI.Press("secondary"); m.Tick(3);
        Need(m.Home.focus == m.East.id && m.Home.aim == 5, "F did not name fore curtain");
        var key = Offered(g.UI,m.East,5);
        Need(g.UI.Target == m.West.id && g.UI.View().zone == 1 && l.UI.Target == m.West.id, "receiving stole a lock");
        Need(l.UI.View().tab == 0 && l.UI.View().tip.Contains("L intercept") && l.UI.View().tip.Contains("Fore curtain"), "closed lookout hint");
        c.UI.Press("sector"); c.UI.Press("tab:3");
        var flag = c.UI.View();
        Need(flag.zone == 6 && flag.secondary == "Hold fire" && flag.tip.Contains("Fore curtain") && flag.tip.Contains("Space")
            && flag.items.Any(z => z.key == "" && z.text == "Volley #"+m.East.id && z.sub == "Fore curtain"), "helm confused local dial and live signal");
        l.UI.Press("tab:3"); l.UI.Press(Offered(l.UI,m.East,5)); Matched(l.UI,m.East,5);
        g.UI.Press(key); Matched(g.UI,m.East,5); matches+=2;
        Need(g.UI.View().kind == 1 && g.UI.View().targetChoice == m.East.id, "match changed ammunition or failed to set deliberate lock");
        Need(l.UI.View().secondaryKey == "spot" && l.UI.View().items.Any(z => z.key == "flare"), "lookout mark or screen lost");
        l.UI.Press("secondary"); l.Screen();
        m.Tick(90); m.CompareHull();
        Need(m.Home.ammo == 70 && m.Home.special == 0 && m.W.shots.Count == 0 && m.East.hull == 100, "signal or match pulled a trigger");
        Need(m.Home.focus == m.East.id && m.Home.aim == 5, "captain cycling local dial edited the live order");
        g.UI.Press("tab:3");
        Need(g.UI.View().tip.Contains("Space fires"), "ready battery should show manual trigger");
        g.UI.Press("primary");
        Need(!g.UI.View().tip.Contains("Space fires"), "pending / hot battery showed fire cue");
        var b = m.W.shots.Single();
        Need(b.gunner == g.Hand.id && b.owner == m.Home.id && b.target == m.East.id && b.area == 5 && b.kind == 1 && m.Home.ammo == 69, "manual missile not on signal");
        triggers++;
        g.UI.Press("tab:3"); Matched(g.UI,m.East,5);
        g.UI.Press("area:1"); Offered(g.UI,m.East,5);
        c.UI.Press(flag.secondaryKey); m.Tick(3);
        Need(m.Home.focus == 0 && !g.UI.View().items.Any(ActionRow) && g.UI.View().zone == 1 && l.UI.View().zone == 5
            && l.UI.Target == m.East.id && !l.UI.View().tip.Contains("Matched"), "hold reset a human's choice or left a live order");
        m.CompareHull();
        Console.WriteLine($"PASS {design:00} / {hands} humans: F, frozen zone, two opt-ins, mark + screen, 90 ticks silent, manual missile, hold");
    }
    static void Stale() {
        var m = new Battle(10,3,true);
        var c = m.Team[0]; var g = m.Team[1];
        g.Station(Room.Gun,1); m.Tick(3); g.Lock(m.West); g.UI.Press("tab:3");
        c.Lock(m.East); c.UI.Press("area:5"); c.UI.Press("secondary"); m.Tick(3);
        var key = Offered(g.UI,m.East,5);
        void Reject(string reason) {
            var old = g.UI.View();
            g.UI.Press(key);
            var now = g.UI.View();
            Need((old.locked,old.zone,old.kind) == (now.locked,now.zone,now.kind) && m.Home.ammo == 70 && m.W.shots.Count == 0, "stale match: "+reason);
            blocks++;
        }
        g.UI.Press("tab:3"); Reject("K closed"); g.UI.Press("tab:3");
        c.UI.Press("secondary"); m.Tick(3); Reject("withdrawn");
        c.UI.Press("sector"); c.UI.Press("secondary"); m.Tick(3); Reject("new zone");
        key = Offered(g.UI,m.East,6);
        c.Lock(m.West); c.UI.Press("secondary"); m.Tick(3); Reject("twin ship");
        key = Offered(g.UI,m.West,6);
        g.Station(Room.Gun,3); Reject("station pending"); m.Tick(3);
        Reject("moved");
        g.Station(Room.Gun,1); m.Tick(3); Reject("back at old seat");
        key = Offered(g.UI,m.West,6);
        var self = g.Peer.Self; var ship = g.Peer.Vessel; var target = g.Peer.State.Find(m.West.id);
        void Suppress(string reason) {
            Need(!g.UI.View().items.Any(ActionRow), "action visible: "+reason);
            Reject(reason);
        }
        // Fault injection only in a client's copy. These states must not offer a stale selection.
        self.rebel = true; Suppress("rebelling"); self.rebel = false;
        ship.aim = -1; Suppress("negative section"); ship.aim = 7; Suppress("unknown section"); ship.aim = 6;
        ship.docked = true; Suppress("docked"); ship.docked = false;
        ship.mode = Mode.Surrendered; Suppress("yielded"); ship.mode = Mode.Sailing;
        target.mode = Mode.Drifting; Suppress("disabled rival"); target.mode = Mode.Sailing;
        var point = target.p; target.p = ship.p * -1; Suppress("planet in the way"); target.p = point;
        target.protection = 10; Suppress("protected"); target.protection = 0;
        target.leader = ship.id; Suppress("allied prize"); target.leader = 0;
        var mutineer = g.Peer.State.Player(m.Team[2].Hand.id);
        mutineer.rebel = true; Suppress("local fight");
        Need(g.UI.View().foe == mutineer.id && g.UI.View().warning != "", "local duel warning lost");
        mutineer.rebel = false;
        var boarder = g.Peer.State.Player(m.Raiders[0].Hand.id);
        boarder.aboard = ship.id; boarder.room = Room.Boarding;
        Suppress("enemy boarding");
        Need(g.UI.View().foe == boarder.id && g.UI.View().warning != "", "boarder warning lost");
        boarder.aboard = 0;
        key += ":0"; Reject("trailing data");
        g.UI.Press(Offered(g.UI,m.West,6)); Matched(g.UI,m.West,6); matches++;
        Console.WriteLine($"PASS {blocks} stale or forbidden matches blocked; fresh request accepted");
    }
    static void Sections() {
        var m = new Battle(2,4,true);
        var c = m.Team[0]; var g = m.Team[3];
        g.Station(Room.Gun,0); m.Tick(3);
        g.UI.Press("tab:3");
        Need(g.Hand.rank == 0, "need a deckhand");
        c.Lock(m.East);
        for(int area=0;area<7;area++) {
            g.Lock(m.West); c.UI.Press("area:"+area); c.UI.Press("secondary"); m.Tick(3);
            var request = Offered(g.UI,m.East,area);
            g.UI.Press(request); Matched(g.UI,m.East,area); matches++;
            g.UI.Press("tab:3");
            var r = g.UI.View();
            Need(!r.tip.Contains("Space fires") && r.sightNote != "", "port gun offered an impossible shot");
            g.UI.Press("primary");
            Need(m.W.shots.Count == 0 && m.Home.ammo == 70, "match bypassed a broadside arc");
            c.UI.Press("secondary"); m.Tick(3); g.UI.Press("tab:3");
        }
        Console.WriteLine("PASS deckhand: all seven sections; out-of-arc gun remained out of arc");
    }
    static void Host() {
        var m = new Battle(24,3,true);
        var ui = new Instruments(m.Host); var g = m.Raiders[4];
        ui.Press("target:"+m.Home.id); ui.Press("area:4"); ui.Press("secondary"); m.Tick(3);
        g.UI.Press("tab:3"); g.UI.Press(Offered(g.UI,m.Home,4)); Matched(g.UI,m.Home,4); matches++;
        g.UI.Press("primary");
        var b = m.W.shots.Single(z => z.gunner == g.Hand.id);
        Need(b.target == m.Home.id && b.area == 4 && b.kind == 0, "host signal did not reach guest"); triggers++;
        Console.WriteLine("PASS host skipper to guest gunner: manual drive shot");
    }
    static void Main() {
        foreach (int design in new[] {2,5,10,24}) foreach (int hands in new[] {3,4,6,12}) Manual(design,hands);
        Stale(); Sections(); Host();
        Console.WriteLine($"PASS {matches} matches; {triggers} manual shots; {blocks} blocked; {checks} checks including replicated frames");
    }
}
