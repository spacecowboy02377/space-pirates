using System;
using System.Linq;
using Solar;

sealed partial class Boarding {
    string Reach() {
        Disable();
        var invader = A[1]; var watcher = B[3];
        Board(invader);
        Post(watcher, Room.Deck);
        No(watcher, "strike", invader.id, k: 1);
        Post(watcher, Room.Lookout, 0);
        Hit(watcher, invader, true, 32);
        Post(invader, Room.Cabin);
        Tick(21);
        No(watcher, "strike", invader.id, k: 1);
        No(invader, "strike", B[0].id, k: 1);
        Post(invader, Room.Deck);
        // Walk aft, refreshing the S key within the 12-tick movement horizon.
        for (int i = 0; i < 5; i++) { Move(invader, 0, -1); Tick(9); }
        Near(Range(invader, B[0]), 5, "outside cutlass range");
        No(invader, "strike", B[0].id);
        Tick(2); Move(invader, 0, 0);
        Near(Range(invader, B[0]), 4.6f, "inside cutlass range");
        Hit(invader, B[0], false, 43);
        Tick(24); No(invader, "strike", B[0].id, k: 1);
        Tick(1); Hit(invader, B[0], true, 32);
        return "lookout hand 32 only on own exposed deck; bulkhead blocked both ways, blade 5.0m denied / 4.6m landed; pistol after 25t";
    }

    string Terms(bool strict) {
        Disable();
        var h = A[1];
        var ui = new Instruments(mate);
        Check(mate.Id == h.id && ui.View().locked == Target.id, "wrong peer or target");
        Post(B[0], Room.Deck);
        ui.Press("board"); Tick(3);
        Check(h.aboard == Target.id && ui.View().pick == B[0].id, "B did not acquire defending captain");
        ui.Press("primary");
        Near(B[0].hp, 197, "Space before terms");
        Hit(B[0], h, false, 66.65f);
        No(B[1], "yield");
        Do(B[0], "yield");
        Check(Target.mode == Mode.Surrendered && Target.termsUntil-W.frame == 900, "captain failed to yield");
        Tick(27);
        Check(h.delay == 0 && B[0].delay == 0 && Range(h, B[0]) <= 4.8f, "need two ready opponents");
        Check(mate.State.frame == W.frame && mate.State.Find(Target.id).mode == Mode.Surrendered, "stale crew snapshot");
        No(B[0], "strike", h.id);
        No(h, "strike", B[0].id, k: 1);
        No(h, "accept", Target.id);
        ui.Press("terms");
        var view = ui.View();
        var attacks = view.items.Where(i => i.key == "sword" || i.key == "sidearm").ToArray();
        foreach (var item in attacks) {
            int before = mate.NoticeId;
            ui.Press(item.key);
            Check(mate.NoticeId > before && B[0].hp == 197, "advertised attack not denied");
        }
        string keys = string.Join(",", attacks.Select(i => i.key));
        if (strict) Check(attacks.Length == 0, $"officer J offered [{keys}] after surrender; commands rejected at 4m with no cooldown");
        if (strict) {
            Check(view.foe == 0 && view.duel == "" && view.primary != "Cutlass" && view.secondaryKey != "sidearm", "truce still offered weapon actions");
            Check(view.items.Any(i => i.key.StartsWith("board:")), "withdrawal missing during terms");
        }
        var captain = new Instruments(host);
        captain.Press("terms");
        Check(captain.View().items.Any(i => i.key == "accept"), "no captain settlement control");
        captain.Press("accept"); Tick(3);
        Check(Target.mode == Mode.Prize && Target.grantor == Home.id && mate.Self.aboard == 0 && Home.claims == 1, "wrong settlement");
        string report = attacks.Length == 0 ? "no post-yield attack buttons" : $"UI MISMATCH: officer J offered [{keys}]";
        return $"captain yielded at 197 HP; attacks blocked, home captain accepted; {report}";
    }

    string Watch(bool requireCounter, bool hand = false) {
        Disable();
        var boarder = hand ? A[3] : A[0];
        Board(boarder);
        int landing = W.frame;
        Tick(6);
        var c = B[0];
        float distance = Range(boarder, c);
        Check(c.room == Room.Deck && distance < 4.8f && c.hp == 240 && c.delay == 0, "skipper not combat-ready");
        // Stand in plain sight until repelled or the original +126t sample. No attack from us.
        int start = W.frame;
        int captainHits = 0, guardHits = 0;
        while (W.frame-start < 120 && Target.mode == Mode.Drifting && (!hand || boarder.hp > 0)) {
            Tick(1);
            foreach (var e in W.events.Where(e => e.frame == W.frame && e.victim == boarder.id)) {
                if (e.who == c.id) {
                    captainHits++;
                    if (requireCounter) Check(e.kind == "cutlass" && e.frame-landing == 45, "wrong skipper counter");
                } else guardHits++;
            }
        }
        if (!hand) Check(boarder.hp > 0 && boarder.hp < boarder.MaxHealth() && guardHits > 0, "expected live boarder under return fire");
        Check(c.hp == 240 && Target.hull == 100 && Target.air == 100 && Target.mode == Mode.Drifting,
              $"unexpected {Target.name} morale {Target.mode} after {W.frame-start}t");
        string result = $"{Target.name} {Target.mode} {W.frame-landing}t after boarding, 240 HP, full hull/air; {distance:F2}m, skipper hits={captainHits}, watch hits={guardHits}, passive {Instruments.Ranks[boarder.rank]} HP={boarder.hp:F2}";
        if (requireCounter) {
            Check(captainHits == 1 && guardHits == (hand ? 2 : 4) && W.frame-landing == (hand ? 63 : 126), result);
            Near(boarder.hp, hand ? 0 : 23.35f, "passive boarder HP");
            Check(boarder.aboard == (hand ? 0 : Target.id) && Target.termsUntil == 0, "wrong repulse or terms");
            if (hand) No(boarder, "accept", Target.id);
            No(A[0], "accept", Target.id); No(A[0], "execute", Target.id);
            Check(Home.claims == 0 && Home.cargo == 0 && A.All(h => h.kills == 0), "unearned claim or kill");
            result += "; no terms or claim";
        }
        return result;
    }
}
