using System;
using System.Linq;
using Solar;

sealed partial class Boarding {
    void Breach(Hand firstGunner = null) {
        // Normally keep missile reloads off the away team; battery-lock tests the alternative.
        for (int i = 0; i < 3; i++) {
            var gunner = i == 0 && firstGunner != null ? firstGunner : A[i+4];
            Post(gunner, Room.Gun, i*2);
            Do(gunner, "fire", Target.id, (int)Area.Hull, 1);
        }
        Check(W.shots.Count == 3 && W.shots.All(b => b.owner == Home.id && b.kind == 1), "missile salvo missing");
        Tick(20);
        Near(Target.hull, 7, "three missile impacts");
        Check(W.shots.Count == 0 && W.Leaks(Target) == 3 && W.Loss(Target, Area.Drive) == 0 &&
              Target.mode == Mode.Drifting && W.CanBoard(Home, Target), "intact drive, leaking structural disable required");
    }

    string BatteryLock() {
        var gunner = A[1]; var fresh = A[2];
        Breach(gunner);
        Post(B[0], Room.Deck);
        Board(gunner); Board(fresh);
        Near(Range(gunner, B[0]), 4, "gunner range");
        Near(Range(fresh, B[0]), 4, "fresh officer range");
        No(gunner, "strike", B[0].id);
        No(gunner, "strike", B[0].id, k: 1);
        Hit(fresh, B[0], false, 43);
        int landing = W.frame;
        Tick(25);
        Hit(fresh, B[0], true, 32);
        while (gunner.delay > World.Dt && W.frame-landing < 210) Tick(1);
        No(gunner, "strike", B[0].id);
        Tick(1);
        Hit(gunner, B[0], false, 43);
        Check(W.frame-landing > 180, "missile reload no longer shadows melee for six seconds");
        return $"same 4m landing: fresh officer cut at 0t, shot at 25t; missile officer blocked on both, first cut at {W.frame-landing}t";
    }

    void WaitForLoss() {
        int start = W.frame;
        while (!Target.Lost() && W.frame-start < 900) Tick(1);
        Check(Target.mode == Mode.Suffocated && A.All(p => p.aboard == 0) && Target.termsUntil == 0, "wreck retained boarders/terms");
        No(A[0], "accept", Target.id);
        Check(Home.claims == 1 && Home.cargo == 26, "expected salvage only");
    }

    string EmptyCabin() {
        Breach();
        Board(A[1]); Board(A[2]);
        Tick(900);
        Check(A[1].tank == 0 && A[2].tank == 0 && A[1].hp == 160 && A[2].hp == 160, "last suit tick did not protect both officers");
        Check(Target.pressure == 0 && Target.air > 0, "need depressurised cabin before reserve exhaustion");
        Post(A[1], Room.Cabin);
        Tick(90);
        Near(A[2].hp, 82, "three seconds outside without gas");
        Check(Target.pressure == 0 && Target.air > 0 && A[1].aboard == Target.id, "unexpected repressurisation/return");
        string sample = $"0 kPa, reserve {Target.air:F2}%; after 3s below: {A[1].tank:F2}s tank, {A[1].hp:F2} HP; above: {A[2].tank:F2}s, {A[2].hp:F2} HP";
        No(A[1], "strike", B[0].id, k: 1);
        Post(B[0], Room.Cabin);
        Hit(A[1], B[0], false, 43);
        Do(B[0], "yield");
        int offered = W.frame;
        Check(Target.termsUntil == offered+900 && W.CanBoard(Home, Target), "missing late terms");
        WaitForLoss();
        Check(W.frame-offered < 900, "breach did not shorten decision window");
        return $"{sample}; surrendered hull lost after {W.frame-offered}t of 900t terms";
    }

    // Identical cutlass inputs, changing only when the attackers board. Both captains retaliate.
    string LastBreath(int wait, bool captured) {
        Breach();
        var skipper = B[0]; var boarder = A[0];
        Post(skipper, Room.Deck);
        Tick(wait);
        Check(skipper.hp == 240 && Target.pressure == 0 && Target.air > 0, "expected intact skipper with falling reserve");
        Board(boarder);
        Near(Range(boarder, skipper), 4, "deck duel range");
        int start = W.frame;
        while (skipper.hp > 0 && boarder.hp > 0 && W.frame-start < 100) {
            int t = W.frame-start;
            if (t % 27 == 0) Fight(boarder, skipper);
            if (t % 27 == 3) Fight(skipper, boarder);
            if (skipper.hp > 0) Tick(1);
        }
        Check(skipper.hp == 0 && boarder.hp > 0 && boarder.aboard == Target.id && replies == 3 && Target.air > 0,
              "no live boarder at captain down");
        Near(boarder.hp, 40.05f, "surviving boarder");
        string detail = $"boarded after {wait}t EVA; {cuts} cuts, {replies} replies, defending captain 0 HP in {W.frame-start}t; {Target.mode}, kills={boarder.kills}";
        if (captured) {
            Check(cuts == 4 && boarder.kills == 1 && Target.mode == Mode.Surrendered, detail);
            Do(boarder, "accept", Target.id);
            Check(Target.mode == Mode.Prize && W.Leaks(Target) == 0 && Home.cargo == 105 && Home.claims == 1, "prize not stabilised");
        } else {
            Check(cuts == 3 && boarder.kills == 0 && skipper.tank == 0 && Target.mode == Mode.Drifting, detail);
            No(boarder, "accept", Target.id);
            WaitForLoss();
        }
        return $"{detail}; {Target.mode}, cargo={Home.cargo}";
    }
}
