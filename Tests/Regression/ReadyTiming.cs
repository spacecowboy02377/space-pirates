using Solar;

// Use PayAudit's in-memory GameSession link. A successful send isn't a shot:
// compare the guest readout with the actual launch, refusal and published stock.
static partial class Pay {
    static void Relief(string opener, string post, int kind, int ticks, string acknowledged) {
        var m = new Match(3);
        var target = m.Join(0).Vessel.id;
        var first = m.Team[1];
        var next = m.Team[2];
        m.Tick(183); // Let the rival's launch protection lapse.
        foreach (var guest in new[] { first, next }) m.UI(guest).Press("target:" + target);
        m.Press(first, opener); m.Sync();
        m.UI(first).Press("kind:" + kind);
        m.UI(next).Press("kind:2");
        int start = m.W.frame;
        void Expect(GameSession guest, string label, int rounds) {
            var view = m.UI(guest).View();
            Check(view.readiness == label && view.cooling == (label != "Ready") && guest.Vessel.ammo == rounds,
                  $"+{m.W.frame-start}t #{guest.Id}: expected {label}/{rounds}, got {view.readiness}/{guest.Vessel.ammo}, cooling={view.cooling}");
        }
        Expect(first, "Ready", 70);
        m.Press(first, "primary");
        Check(m.S.ammo == 69 && m.W.shots.Single().kind == kind, "missing opening round");
        Expect(first, "Pending", 70);
        m.Press(first, "use"); m.Press(next, post); m.Sync();
        Check(next.Self.delay == 0 && next.Self.room == (post == "look:0" ? Room.Lookout : Room.Gun)
              && next.Self.slot == 0, "wrong relief station");
        Expect(next, acknowledged, 69);
        // With the same guest and magazine, a different barrel is already ready.
        if (opener == post) {
            m.Tick(start + ticks - 3 - m.W.frame);
            Expect(next, "0.1 s", 69);
            m.Tick(2);
            Check(next.State.frame == m.W.frame - 2, "wrong snapshot at last forbidden tick");
            m.Press(next, "primary", false);
            Check(m.S.ammo == 69 && next.Notice == "Reloading", "early shot or missing refusal");
            Expect(next, "0.1 s", 69);
            m.Tick(1);
        }
        Check(m.W.frame == start + ticks && next.State.frame == m.W.frame, "missing release snapshot");
        Expect(next, "Ready", 69);
        Check(next.Notice != "Reloading", "stale reload notice at release");
        m.Press(next, "primary");
        var shot = m.W.shots.Last();
        Check(m.S.ammo == 68 && shot.kind == 2 && shot.target == target && m.W.events.Last().who == next.Id,
              "missing or misdirected relief shot");
        Expect(next, "Pending", 69);
        m.Sync();
        Expect(next, "1.0 s", 68);
    }

    static int Main() {
        int failed = 0;
        foreach (var (opener, post, kind, ticks, label) in new[] {
            ("gun:0", "gun:0", 0, 108, "3.5 s"), ("gun:0", "gun:0", 1, 204, "6.7 s"),
            ("gun:0", "gun:0", 2, 33, "1.0 s"), ("gun:0", "gun:0", 3, 93, "3.0 s"),
            ("look:0", "look:0", 2, 33, "1.0 s"), ("gun:2", "gun:0", 1, 3, "Ready")
        }) {
            string name = $"{opener} -> {post} kind {kind}";
            try {
                Relief(opener, post, kind, ticks, label);
                string before = opener == post ? $"+{ticks-1} refused" : "cold control";
                Console.WriteLine($"PASS {name}: {before}, +{ticks} ready and fired, +{ticks+3} confirmed");
            } catch (Exception error) {
                failed++;
                Console.WriteLine($"FAIL {name}: {error}");
            }
        }
        return failed == 0 ? 0 : 1;
    }
}
