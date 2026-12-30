using System;
using System.Globalization;
using System.Linq;
using Solar;

// Share BoardBalance's real launch, enlist, drive hit and order helpers, not its expectations.
sealed partial class Boarding {
    static int Main() {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        int count = 0, failed = 0;
        void Run(string name, Func<string> body) {
            count++;
            try { Console.WriteLine($"PASS {name}: {body()}"); }
            catch (Exception ex) { failed++; Console.WriteLine($"FAIL {name}: {ex.Message}"); }
        }
        foreach (int d in new[]{2,5,10,24}) {
            Run($"{d:00} early finish", () => new Boarding(botDesign:d).EarlyFinish());
            foreach (int shots in new[]{2,3})
                Run($"{d:00} {shots} shots", () => new Boarding(botDesign:d).Wound(shots));
            for (int phase = 0; phase < 6; phase++) {
                Run($"{d:00} prize.mjs +{phase}t", () => Prize(d, phase));
                // The two acceptance runs take a screenshot between boarding and F.
                if (d == 5 || d == 24)
                    Run($"{d:00} +333ms before F, +{phase}t", () => Prize(d, phase, 333));
            }
        }
        Run("wounded 05, home captain", () => new Boarding(botDesign:5).Wound(3, remote:true));
        Run("caretaker on reload", () => new Boarding().Reload());
        foreach (int slot in new[]{0,1,3})
            Run($"incapacitated slot {slot}", () => new Boarding().Incapacitated(slot));
        Console.WriteLine($"{count-failed}/{count} passed");
        return failed == 0 ? 0 : 1;
    }

    string EarlyFinish() {
        Disable(); Board(A[0]); Board(A[1]);
        int landing = W.frame;
        for (int volley = 0; volley < 3; volley++) {
            if (volley > 0) Tick(21);
            Hit(A[0], B[0], true, 49.6f);
            Check(Target.mode == Mode.Drifting, "premature terms");
            Hit(A[1], B[0], true, 32);
        }
        Check(W.frame-landing == 42 && B[0].hp == 0 && A[1].kills == 1 &&
              Target.mode == Mode.Surrendered && Target.termsUntil == W.frame+900, "finisher did not force immediate terms");
        Tick(90);
        Check(A.All(h => h.hp == h.MaxHealth()) && B[0].hp == 0 && Home.claims == 0, "counter or respawn during truce");
        No(A[1], "accept", Target.id); Do(A[0], "accept", Target.id);
        Check(Home.claims == 1 && Home.cargo == 105 && Target.mode == Mode.Prize, "captain could not settle");
        return "officer downed skipper at +42t; truce through +132t, captain accepted";
    }

    string Wound(int shots, bool remote = false) {
        Disable(); Board(A[0]);
        int landing = W.frame;
        for (int i = 0; i < shots; i++) {
            if (i != 0) Tick(21);
            Hit(A[0], B[0], true, 49.6f);
        }
        Tick(86-(W.frame-landing));
        Check(Target.mode == Mode.Drifting && Target.hull == 100 && Target.air == 100, "early or crisis terms");
        float hp = B[0].hp;
        Near(hp, shots == 2 ? 140.8f : 91.2f, "skipper HP");
        if (remote) { Board(A[3]); Do(A[0], "return"); }
        Tick(1);
        bool terms = shots == 3 && (Target.design == 5 || Target.design == 24);
        Check(Target.mode == (terms ? Mode.Surrendered : Mode.Drifting), $"wrong morale at +87t, {hp:F2} HP: {Target.mode}");
        Near(A[0].hp, 98.35f, "skipper and both free guards must fight before terms");
        if (terms) {
            Check(Target.termsUntil == W.frame+900 && Home.claims == 0, "missing decision window");
            if (remote) {
                Check(A[3].hp == 120 && A[3].aboard == Target.id && A[0].aboard == 0, "relief hand not aboard alone");
                No(A[3], "accept", Target.id); No(A[3], "execute", Target.id);
            }
            Do(A[0], "accept", Target.id);
            Check(Home.claims == 1 && Home.cargo == 105 && A.All(h => h.kills == 0 && h.aboard == 0) &&
                  Target.mode == Mode.Prize, "wounded surrender not actionable");
        } else {
            No(A[0], "accept", Target.id); Tick(42);
            Check(A[0].hp == 0 && A[0].aboard == 0 && Home.claims == 0 && Target.mode == Mode.Drifting, "idle survivor not repelled");
        }
        return $"{hp:F2} HP; " + (terms ? "terms +87t, accepted" : "held +87t, repelled +129t");
    }

    void Takeover() {
        foreach (var hand in B.Skip(1)) W.Leave(hand.id);
        W.Leave(B[0].id);
        Check(Target.caretaker && Target.ai && B.All(h => h.bot), "caretaker takeover");
    }

    string Reload() {
        Disable();
        Post(B[0], Room.Gun, 1);
        Do(B[0], "fire", Home.id, (int)Area.ForeSail);
        int ready = Target.postReady[1];
        Takeover(); Board(A[0]);
        Tick(45);
        Check(B[0].delay > 0 && Target.postReady[1] == ready && A[0].hp == 240, "first counter bypassed gun recovery");
        Tick(83);
        Check(A[0].hp > 0 && B[0].delay == 0 && Target.mode == Mode.Drifting, "premature follow-up");
        Tick(1);
        Check(W.events.Any(e => e.frame == W.frame && e.who == B[0].id && e.victim == A[0].id && e.kind == "cutlass"), "missing next counter");
        return "no counter during cannon recovery; cutlass +129t";
    }

    string Incapacitated(int slot) {
        // Real suit depletion. Let the whole crew disconnect only after the drive hit.
        var down = B[slot];
        Post(down, Room.Deck);
        while (down.hp > 0 && W.frame < 1200) Tick(1);
        Check(down.hp == 0 && down.tank == 0 && down.respawn > 0, "suit did not run out");
        Disable(); Takeover();
        Check(down.hp == 0, "caretaker takeover healed a casualty");
        Board(A[0]);
        int landing = W.frame, replies = 0;
        for (int t = 0; t < 96; t++) {
            Tick(1);
            Check(Target.mode == Mode.Drifting && down.hp == 0 && down.job == 0 && down.walk == 0, "downed watch acted or yielded");
            foreach (var hit in W.events.Where(e => e.frame == W.frame && e.victim == A[0].id)) {
                Check(hit.who != down.id && B.Any(h => h.id == hit.who && h.hp > 0), "casualty attacked");
                replies++;
            }
        }
        Check(replies == 3 && A[0].hp > 0 && Home.claims == 0, $"expected three living defenders, got {replies} replies");
        No(A[0], "accept", Target.id); Do(A[0], "return");
        while (down.hp == 0 && W.frame-landing < 350) Tick(1);
        Check(down.hp == down.MaxHealth() && Target.mode == Mode.Drifting, "casualty did not recover");
        int restored = W.frame-landing;
        Board(A[1]); Tick(42);
        Near(A[1].hp, 160, "stale counter after relief");
        Tick(6);
        Near(A[1].hp, 93.35f, "no fresh cutlass response after relief");
        return $"3 living replies; casualty recovered +{restored}t, fresh counter on reboarding";
    }
}
