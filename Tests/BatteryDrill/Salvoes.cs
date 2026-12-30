using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Drill {
    static GameSession[] Crew(Rig r) {
        var crew = new GameSession[12];
        crew[0] = r.Host;
        for (int i = 1; i < crew.Length; i++) crew[i] = r.Join();
        Need(r.W.people.Count(h => h.ship == r.S.id && !h.bot) == 12, "twelve humans required");
        return crew;
    }

    static bool Intercept(Rig r, GameSession who) {
        int stock = r.S.flares, ammo = r.S.ammo;
        float shield = r.S.shield, rearm = r.S.rearm, combat = r.S.combat;
        who.Input(new Order { op = "flare" });
        Need(r.S.ammo == ammo && r.S.flares >= 0, "screen charged ammunition or overdrawn");
        if (r.S.flares == stock) {
            Need(r.S.shield == shield && r.S.rearm == rearm && r.S.combat == combat, "rejected flare refreshed screen or combat");
            return false;
        }
        Need(stock == r.S.flares+1 && shield == 0 && rearm == 0 && r.S.shield == 3.6f && r.S.rearm == 6 && r.S.combat == 32, "shared screen cost, overlap or time");
        return true;
    }

    static void Incoming(Rig r) {
        for (int side = 0; side < 2; side++) {
            var foe = r.Foes[side];
            r.Seat(foe, Room.Gun, side^1);
            int live = r.W.shots.Count;
            foe.Input(new Order { op = "fire", n = r.S.id, k = 2, m = (int)Area.Hull });
            Need(r.W.shots.Count == live+1 && r.W.shots.Last().target == r.S.id, "no opposing fire");
        }
    }

    // Four rotations give every gun a turn with every weapon, while all twelve
    // operators contend for one magazine. Read the first accepted repeat, not the HUD.
    static object Mixed() {
        int pairs = 0, limit = Reload.Take(4).Max()+1;
        var measured = new int[4];
        for (int d = 0; d < Hulls.Length; d++) {
            var r = new Rig(Hulls[d]);
            var crew = Crew(r);
            r.ScreenTarget(0);
            r.ScreenTarget(1);
            var repeat = new int[crew.Length];
            for (int i = 0; i < crew.Length; i++) r.Seat(crew[i], i < 8 ? Room.Gun : Room.Lookout, i%8);
            for (int dt = 0; dt <= limit; dt++) {
                if (dt > 0) r.Step();
                for (int k = 0; k < crew.Length; k++) {
                    int i = (k+dt)%crew.Length;
                    if (repeat[i] > 0) continue;
                    int kind = i < 8 ? (i/2+d)%4 : 2;
                    bool shot = r.Fire(crew[i], r.Target(i), kind);
                    if (dt == 0) { Need(shot, "missing mixed first shot"); continue; }
                    if (!shot) continue;
                    Need(dt >= Reload[kind] && dt <= Reload[kind]+1, "mixed salvo changed reload");
                    Need(measured[kind] == 0 || measured[kind] == dt, "operator slot changed recharge interval");
                    measured[kind] = repeat[i] = dt;
                    pairs++;
                }
            }
            Need(repeat.All(t => t > 0) && r.S.ammo == 46, "incomplete mixed fire or wrong cost");
        }
        return new { pairs, repeatTicks = measured };
    }

    static object Salvoes() {
        int full = 0, partial = 0, spent = 0, intercepts = 0, screens = 0, services = 0;
        var gaps = new SortedSet<int>();
        var durations = new SortedSet<int>();
        var portLock = new SortedSet<int>();
        var mark = new SortedSet<int>();
        var lastDenied = new List<string>();
        for (int d = 0; d < Hulls.Length; d++) {
            var r = new Rig(Hulls[d]);
            var crew = Crew(r);
            for (int i = 0; i < 12; i++) r.Seat(crew[i], i < 8 ? Room.Gun : Room.Lookout, i%8);
            Need(r.W.people.Where(h => h.ship == r.S.id).Select(h => (h.room,h.slot)).Distinct().Count() == 12, "duplicate seats");
            for (int wave = 0; wave < 6; wave++) {
                int frame = r.W.frame;
                int ready = r.S.ammo;
                for (int i = 0; i < 4; i++) {
                    int post = (i+d+wave)%4;
                    bool won = Intercept(r, crew[8+post]);
                    Need(won == (i == 0), "simultaneous lookout screen race");
                    if (won) screens++;
                }
                int fired = 0;
                var dry = new List<int>();
                // Alternate order and rotate the short-magazine race across hulls.
                for (int i = 0; i < 12; i++) {
                    int station = ((wave%2 == 0 ? i : 11-i)+d*3)%12;
                    var who = crew[station];
                    Need(r.HandOf(who).delay == 0, "salvo delayed from previous volley");
                    bool shot = r.Fire(who, r.Target(station), 2);
                    Need(shot == (i < ready), "magazine not served in command order");
                    if (shot) fired++;
                    else { dry.Add(station); Need(r.HandOf(who).delay == 0, "dry click consumed reload"); }
                    Need(!r.Fire(who, r.Target(station), 0), "double-tap bypassed charge");
                }
                Need(r.W.frame == frame && fired == Math.Min(12, ready) && r.S.ammo == ready-fired && r.S.ammo >= 0, "simultaneous salvo accounting");
                if (fired == 12) full++;
                else { partial++; lastDenied.Add(string.Join(',', dry)); }
                spent += fired;
                Incoming(r);
                int duration = 0;
                while (r.S.rearm > 0 || r.S.shield > 0) {
                    int dt = r.W.frame-frame;
                    Need(dt < 181 && !Intercept(r, crew[8+dt%4]), "early rearm, timer extension or extra flare");
                    if (r.S.shield > 0) duration++;
                    r.Step();
                    if (dt != 5) continue;
                    var deflected = r.W.events.Count(e => e.frame > frame && e.kind == "flare" && e.text == "Shot deflected");
                    Need(deflected == 2 && r.S.hull == 100 && r.S.air == 100, "screen did not stop both incoming shots");
                    intercepts += deflected;
                    foreach (var peer in crew.Skip(1)) {
                        var h = r.HandOf(peer);
                        Need(peer.Self.room == h.room && peer.Self.slot == h.slot && peer.Vessel.ammo == r.S.ammo &&
                            peer.Vessel.flares == r.S.flares && peer.Vessel.shield > 0 && (peer.Self.delay > 0) == (h.delay > 0), "crew disagrees about seats or supplies");
                    }
                }
                Need(duration is 108 or 109 && (r.W.frame-frame) is 180 or 181, "screen duration/rearm exceeds a tick of tolerance");
                gaps.Add(r.W.frame-frame);
                durations.Add(duration);
            }
            Need(r.S.ammo == 0 && r.S.flares == 0, "not dry");
            for (int i = 0; i < 12; i++) {
                Need(!r.Fire(crew[i], r.Target(i), i%4) && r.HandOf(crew[i]).delay == 0, "dry fire charged or minted a round");
                if (i >= 8) Need(!Intercept(r, crew[i]), "seventh interception");
            }
            crew[8].Input(new Order { op = "spot", n = r.Target(0).id });
            Need(r.Target(0).spot == 14 && r.S.ammo == 0 && r.S.flares == 0, "dry lookout cannot mark");
            r.Seat(r.Host, Room.Helm);
            Need(r.Fire(r.Host, r.Target(1), 4) && !r.Fire(r.Host, r.Target(1), 4), "independent lance or cooldown failed");
            int started = r.W.frame, spotTicks = 0;
            while (r.S.combat > 0) {
                Need(r.W.frame-started < 961 && !r.Host.Input(new Order { op = "dock" }), "port service while in combat or late unlock");
                if (r.Target(0).spot > 0) spotTicks++;
                r.Step();
            }
            Need(r.W.frame-started >= 960 && spotTicks is 420 or 421, "short lockout or wrong mark duration");
            portLock.Add(r.W.frame-started);
            mark.Add(spotTicks);
            Need(r.Host.Input(new Order { op = "dock" }) && r.S.docked && r.S.ammo == 70 && r.S.flares == 6, "port did not replenish magazine and flares");
            Need(!r.Fire(crew[1], r.Target(1), 2) && !Intercept(r, crew[8]), "docked weapons active");
            Need(r.Host.Input(new Order { op = "dock" }) && !r.S.docked, "could not leave port");
            Need(Intercept(r, crew[8]) && r.Fire(crew[1], r.Target(1), 2) && r.S.ammo == 69 && r.S.flares == 5, "new supplies not usable");
            services++;
        }
        Need(full == 20 && partial == 4 && spent == 280 && screens == 24 && intercepts == 48 && services == 4, "incomplete supply/defence matrix");
        if (durations.Max > 108 || gaps.Max > 180 || portLock.Max > 960 || mark.Max > 420)
            Findings["shipClock"] = "At least one ship countdown lasts one tick beyond its nominal duration.";
        return new { full, partial, spent, screens, intercepts, services, lastDenied, shieldTicks = durations, rearmTicks = gaps, spotTicks = mark, dockTicks = portLock };
    }

    static (int launched, int stopped, float hull, bool lost) OneBarrel(bool rotate, bool screen) {
        var r = new Rig(2);
        var crew = Crew(r);
        if (screen) r.ScreenTarget(1);
        int start = r.W.frame;
        foreach (var person in crew) {
            var who = rotate ? person : r.Host;
            r.Seat(who, Room.Gun, 1);
            r.Fire(who, r.Target(1), 1, trim: 0, area: Area.Hull);
            r.Seat(who, Room.Cabin);
            Need(!r.Fire(who, r.Target(1), 1), "released hand fired from cabin");
        }
        int count = r.W.shots.Count;
        Need(count > 0 && r.W.frame == start && r.S.ammo == 70-count && r.W.shots.All(b => b.kind == 1 && b.owner == r.S.id), "relay ammunition or timing");
        Need(r.W.shots.All(b => V.Distance(b.p, r.W.shots[0].p) < .001f), "relay used multiple muzzles");
        r.Step(18);
        int stopped = r.W.events.Count(e => e.text == "Shot deflected");
        var target = r.Target(1);
        if (screen) Need(stopped == count && target.hull == 100, "intercept did not stop live ordnance");
        else Need(stopped == 0 && target.hull == Math.Max(0, 100-Damage[1]*count), "unexpected damage on unshielded control");
        return (count, stopped, target.hull, target.Lost());
    }

    static object Relay() {
        var control = OneBarrel(false, false);
        var open = OneBarrel(true, false);
        var protectedTarget = OneBarrel(true, true);
        Need(control.launched == 1 && !control.lost && open.launched == protectedTarget.launched, "invalid relay controls");
        if (open.launched > 1) Findings["relay"] = $"A change of hands let {open.launched} missiles leave one barrel in one frame. Each cost one round.";
        return new { taps = 12, soloMissiles = control.launched, soloHullRemaining = control.hull,
            sameMuzzleMissiles = open.launched, exposedHullRemaining = open.hull, exposedLost = open.lost,
            stopped = protectedTarget.stopped, screenedHullRemaining = protectedTarget.hull, elapsedTicks = 18 };
    }
}
