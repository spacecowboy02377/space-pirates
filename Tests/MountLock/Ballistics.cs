using Solar;

static partial class Pay {
    // Compare real launch velocities, not input vectors or reticle positions.
    static V Trim(string seat, int kind, float x, float y) {
        var m = new Match(3);
        var foe = m.Join(0);
        var player = seat == "helm" ? m.Host : m.Team[1];
        m.Press(player, seat); m.Tick(183);
        var ui = m.UI(player);
        ui.Press("target:" + foe.Vessel.id); ui.Press("kind:" + kind); ui.Press("primary", x, y);
        var bolt = m.W.shots.Single();
        Check(bolt.kind == (seat == "helm" ? 4 : seat == "look:0" ? 2 : kind), "wrong projectile");
        return bolt.v;
    }

    static void Radial() {
        foreach (var (seat, kind) in new[]{("helm", 0), ("gun:0", 0), ("gun:2", 1),
                                          ("gun:4", 2), ("gun:6", 3), ("look:0", 3)}) {
            V Shot(float x, float y) => Trim(seat, kind, x, y);
            float q = 1f/MathF.Sqrt(2);
            float diagonal = V.Distance(Shot(1, 1), Shot(q, q));
            Check(diagonal < .0001f, $"{seat} diagonal velocity error {diagonal} m/s");
            Check(V.Distance(Shot(-3, 4), Shot(-.6f, .8f)) < .0001f, "oversize trim changed heading");
            Check(V.Distance(Shot(0, -1), Shot(0, -30)) < .0001f, "vertical limit");
            Check(V.Distance(Shot(.3f, .4f), Shot(.6f, .8f)) > 1, "interior trim forced to full");
        }
        Console.WriteLine("PASS radial trim: lance, four gun types and lookout; diagonal, asymmetric, axial and partial input");
    }

    static void LongRange() {
        var m = new Match(3);
        var far = m.Join(0); int target = far.Vessel.id;
        var a = m.Team[1]; var b = m.Team[2];
        m.Press(a, "gun:0"); m.Press(b, "gun:1"); m.Tick(183);
        float Distance() => V.Distance(m.S.p, m.W.Find(target).p);
        for (int i = 0; i < 5; ++i) { m.Order(far, "move", x:-1); m.Tick(12); }
        for (int i = 0; i < 3; ++i) { m.Order(far, "move", z:1); m.Tick(12); }
        m.Until(() => Distance() > 445, 500, "could not open range");
        m.Order(far, "brake"); m.Tick(90);
        Check(Distance() > 450 && Distance() < 490, "long shot fixture");
        Decline(m, b, target, 0); // wrong side
        m.Order(a, "fire", target, (int)Area.Keel, 2, 1, -1);
        var first = m.W.shots.Single();
        m.Press(a, "use"); m.Press(b, "gun:0"); m.Tick(32);
        Decline(m, b, target, 3); m.Tick(1);
        m.Order(b, "fire", target, (int)Area.Keel, 3, 1, -1);
        Check(m.W.shots.Count == 2 && m.W.shots.Contains(first), "lost legal overlap in flight");
        m.Until(() => m.W.shots.Count == 0, 60, "overlap did not expire"); m.Sync();
        var misses = b.State.events.Where(e => e.kind == "miss").ToArray();
        Check(misses.Length == 2 && misses.Any(e => e.who == a.Id && e.text == "Repeater missed") &&
              misses.Any(e => e.who == b.Id && e.text == "Solar laser missed"), "overlapping receipts crossed");
        Console.WriteLine($"PASS {Distance():F1}m: wrong arc denied, repeater and laser in flight from same post after +33t, two distinct receipts");
    }

    static void Attribution() {
        foreach (string result in new[]{"impact", "flare", "miss"}) {
            var m = new Match(3);
            var other = m.Join(0); int id = other.Vessel.id;
            var gun = m.Team[1]; var relief = m.Team[2];
            m.Press(other, "assist"); m.Press(gun, "gun:0"); m.Tick(183);
            if (result == "flare") { m.Press(other, "look:0"); m.Press(other, "flare"); }
            var ui = m.UI(gun); ui.Press("target:" + id); ui.Press("kind:0");
            if (result == "miss") ui.Press("area:3");
            ui.Press("primary", 0, result == "miss" ? -1 : 0);
            var bolt = m.W.shots.Single();
            Check(m.W.events.Last().text == "Battery 1 • Cannon", "missing launch identification");
            ui.Press("kind:1"); m.Press(gun, "use"); m.Press(relief, "gun:0");
            m.Sync();
            Check(!Codec.Print(gun.State.shots.Single()).Contains("gunner"), "host tracking leaked to wire");
            m.Until(() => m.W.shots.Count == 0, 120, "projectile never resolved"); m.Sync();
            foreach (var peer in new[] {m.Host, gun, relief, other}) {
                var receipt = peer.State.events.Single(e => e.kind == result && e.ship == m.S.id);
                Check(receipt.who == gun.Id && receipt.victim == 0 && V.Distance(receipt.at, bolt.p) < .001f,
                      "receipt did not follow the original gunner and contact");
                Check(receipt.text == (result == "impact" ? "Cannon · " + other.Vessel.name + " • Hull hit" :
                       result == "flare" ? "Shot deflected" : "Cannon missed"), "wrong receipt: " + receipt.text);
            }
            Check(other.Vessel.hull == (result == "impact" ? 76 : 100), "incorrect damage on " + result);
            Console.WriteLine($"PASS {result}: gunner #{gun.Id} after relief by #{relief.Id}, hull {other.Vessel.hull}");
        }
    }
}
