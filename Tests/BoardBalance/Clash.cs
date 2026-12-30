using System;
using System.Linq;
using Solar;

sealed partial class Boarding {
    enum Band { Captain, Officer, Pair, Trio, Command }
    enum Plan { Focus, Relay, Split }

    // Experience is play and equipment, not an invented XP multiplier. Use sign-on pay.
    void Equip() {
        Do(A[0], "dock");
        var visitors = A.Skip(1).Take(3).ToArray();
        foreach (var h in visitors) { Post(h, Room.Market); Move(h, 0, 1); }
        Tick(12);
        foreach (var h in visitors) {
            Check(World.Vendor(h) == 1, "missed armourer");
            if (h.rank == 0) { No(h, "buy", 6); continue; }
            Do(h, "buy", 5); Do(h, "buy", 6);
            Check(h.credits == 30 && h.blade == 1 && h.gun == 1, "incorrect officer fit");
        }
        Do(A[0], "dock");
    }

    static float Damage(Hand h, bool gun) {
        if (h.rank == 2) return gun ? 49.6f : 66.65f;
        if (gun) return h.gun == 1 ? 36.48f : 32;
        return h.blade == 1 ? 49.02f : 43;
    }

    // Check for an opening on a 10 Hz player cadence. No use of World.Strike or stat edits.
    int cuts, shots, replies;
    void Fight(Hand fighter, Hand victim) {
        if (fighter.hp <= 0 || victim.hp <= 0 || fighter.delay > 0) return;
        bool gun = Range(fighter, victim) > 4.8f;
        if (gun && fighter.rank == 0) return;
        Hit(fighter, victim, gun, Damage(fighter, gun));
        if (fighter.ship != Home.id) replies++;
        else if (gun) shots++;
        else cuts++;
    }

    static string Late(Band team, bool terms, bool fit = true) => new Boarding(gunners: true)
        .Clash(team, terms, guards: 1, fit: fit, helm: true, late: true);

    string Clash(Band band, bool terms, int guards = 0, bool first = false, bool fit = false,
                 bool helm = false, Plan plan = Plan.Focus, bool late = false) {
        var team = band switch {
            Band.Captain => new[] { A[0] },
            Band.Officer => new[] { A[1] },
            Band.Pair => new[] { A[1], A[2] },
            Band.Trio => new[] { A[1], A[2], A[3] },
            _ => new[] { A[0], A[1], A[2] }
        };
        if (fit) Equip();
        if (late) {
            Breach(); Tick(930);
            Check(Target.pressure == 0 && Target.air > 0 && Target.air < 25, "expected failing reserve");
        } else Disable();
        var defence = B.Take(1 + guards).ToArray();
        if (!helm) Post(B[0], Room.Deck);
        if (guards > 0) {
            if (helm) Post(B[1], Room.Lookout, 1);
            else { Post(B[1], Room.Deck); Move(B[1], 1, 0); }
        }
        int landed = plan == Plan.Relay ? 1 : team.Length;
        for (int i = 0; i < landed; i++) {
            Board(team[i]);
            if (landed > 1 && i < 2) Move(team[i], i == 0 ? -1 : 1, 0);
        }
        Tick(6);
        foreach (var h in team.Take(landed)) {
            Move(h, 0, 0);
            Check(defence.All(d => (Range(h, d) > 4.8f) == helm), "wrong initial 3D reach");
        }
        if (guards > 0 && !helm) Move(B[1], 0, 0);
        int start = W.frame;
        while (W.frame - start < 270 && Target.mode == Mode.Drifting) {
            int elapsed = W.frame - start;
            var focus = team.FirstOrDefault(h => h.hp > 0 && h.aboard == Target.id);
            if (focus == null) {
                if (landed == team.Length) break;
                Tick(27); // One full exchange between fall and the next boarding.
                Board(team[landed++]);
                Tick(6);
                continue;
            }
            if (helm && elapsed % 6 == 0 && elapsed <= 54)
                foreach (var h in team.Where(h => h.hp > 0)) Move(h, 0, elapsed < 54 ? -1 : 0);
            if (!first || elapsed >= 3) foreach (var h in defence) Fight(h, focus);
            if (first || elapsed >= 3) {
                foreach (var h in team.Where(h => h.aboard == Target.id)) {
                    var target = plan == Plan.Split && h != team.Last() && B[1].hp > 0 ? B[1] : B[0];
                    Fight(h, target);
                    if (Target.mode == Mode.Surrendered) break;
                }
            }
            if (Target.mode == Mode.Surrendered || team.All(h => h.hp == 0)) break;
            Tick(3);
        }
        int frames = W.frame - start;
        bool taken = Target.mode == Mode.Surrendered;
        string Hp(Hand[] crew) => string.Join("/", crew.Select(h => $"{h.hp:F2}"));
        string result = $"{(taken ? "terms" : "repelled")} {frames}t; boarding HP {Hp(team)}, defending HP {Hp(defence)}; landed {cuts} blade + {shots} pistol vs {replies} replies";
        Check(frames < 270 && landed == team.Length && replies > 0 && cuts + shots > 0, "invalid exchange: " + result);
        Check(taken == terms && Home.mode == Mode.Sailing && Home.claims == 0, result);
        if (!taken) {
            Check(Target.mode == Mode.Drifting && B[0].hp > 0 && team.All(h => h.hp == 0 && h.aboard == 0), "not repelled: " + result);
            No(A[0], "accept", Target.id);
            return result;
        }
        if (band == Band.Command) {
            Check((A[0].hp > 0) == fit && shots == (fit ? 6 : 7), "officer kit no longer changes the captain's survival: " + result);
            Near(A[0].hp, fit ? 76.8f : 0, "captain under concentrated fire");
        }
        if (band == Band.Trio && helm) {
            Check(A[1].hp == 0 && A[2].hp == 0 && A[3].kills == 1, "expected hand to finish after losing both officers");
            Near(A[3].hp, 21.35f, "last boarder");
        }
        return result + Settle(team, late);
    }

    string Settle(Hand[] team, bool late) {
        Check(B[0].hp == 0 && team.Any(h => h.hp > 0 && h.aboard == Target.id), "terms without captain knockout or survivors");
        Check(Target.termsUntil == W.frame + 900, "wrong decision window");
        var survivor = team.FirstOrDefault(h => h.rank != 2 && h.hp > 0);
        if (survivor != null) No(survivor, "accept", Target.id);
        if (!team.Contains(A[0])) Check(A[0].room == Room.Helm && A[0].aboard == 0, "captain left the ship");
        string wait = "";
        if (A[0].hp == 0) {
            No(A[0], "accept", Target.id);
            int down = W.frame;
            if (late) {
                WaitForLoss();
                Check(A[0].hp == 0 && A[0].respawn > 0, "captain could recover before loss");
                return $"; suffocated {W.frame-down}t later, captain still down, salvage={Home.cargo}";
            }
            while (A[0].hp <= 0 && W.frame-down < 335) Tick(1);
            Check(A[0].hp == 240 && Target.mode == Mode.Surrendered && Target.termsUntil > W.frame, "lost terms before respawn");
            wait = $"; captain recovered {W.frame-down}t later";
        }
        Do(A[0], "accept", Target.id);
        Check(Home.claims == 1 && Target.mode == Mode.Prize && B[0].rank == 0 && B[0].hp == 120, "settlement/rank reset");
        Check(Home.cargo == 105 && W.Leaks(Target) == 0, "wrong cargo or leaking prize");
        return wait + $"; prize={Home.cargo}";
    }
}
