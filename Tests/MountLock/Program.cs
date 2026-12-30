using Solar;
using System.Globalization;

// Reuse the unmodified PayAudit in-memory GameSession link; a successful send isn't a shot.
static partial class Pay {
    static void Decline(Match m, GameSession g, int target, int kind) {
        string before = Codec.Print(m.W);
        m.Order(g, "fire", target, (int)Area.Hull, kind, ok:false);
        Check(before == Codec.Print(m.W), "refusal changed snapshot: ammo, timers, combat or events");
    }

    static void Handoff() {
        foreach (var (post, kind, ticks) in new[] {
            ("gun:0", 0, 108), ("gun:2", 1, 204), ("gun:4", 2, 33), ("gun:6", 3, 93), ("look:0", 1, 33)
        }) {
            var m = new Match(3);
            var other = m.Join(0);
            int id = other.Vessel.id;
            var opener = m.Team[1]; var relief = m.Team[2];
            m.Tick(183);
            m.Press(opener, post); m.Sync();
            var keys = m.UI(opener);
            keys.Press("target:" + id); keys.Press("kind:" + kind); m.Press(opener, "primary");
            int round = post.StartsWith("look") ? 2 : kind;
            Check(m.S.ammo == 69 && m.W.shots.Single().kind == round, "wrong initial launch");
            m.Press(opener, "use"); m.Press(relief, post);
            Decline(m, relief, id, (kind+1)%4);
            m.Sync();
            var stale = relief.State;
            Check(stale != m.W && relief.Self.delay == 0 && m.Hand(relief).delay == 0,
                  "the post lock leaked to a fresh hand");
            foreach (var peer in new[] {m.Host, opener, relief, other}) {
                var ship = peer.State.Find(m.S.id); var h = peer.State.Player(relief.Id);
                Check(Math.Abs(peer.State.PostDelay(ship, h) / World.Dt - (ticks-3)) < .001f &&
                      peer.State.PostDelay(ship, h.room, h.slot) == peer.State.PostDelay(ship, h),
                      "host, crew and enemy clocks disagree");
            }
            m.Tick(ticks-4);
            Decline(m, relief, id, 2);
            Check(m.W.PostDelay(m.S, m.Hand(relief)) == World.Dt, "last tick must still be locked");
            m.Tick(1);
            Check(relief.State.PostDelay(relief.Vessel, relief.Self) == 0 &&
                  stale.PostDelay(stale.Find(m.S.id), stale.Player(relief.Id)) > 0, "snapshot clock drift");
            Check(m.Hand(opener).delay == 0, $"{round} operator still waiting at tick {ticks}: {m.Hand(opener).delay}");
            m.Order(relief, "fire", id, (int)Area.Hull, 2);
            Check(m.S.ammo == 68 && m.W.shots.Last().kind == 2 && m.W.events.Last().who == relief.Id,
                  "post did not unlock for relief");
            Console.WriteLine($"PASS {post} round {round}: no relay at 0t or {ticks-1}t; second shot at {ticks}t");
        }
    }

    static void Main() {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        int failed = 0;
        foreach (Action test in new Action[]{ Handoff, Radial, Attribution, WatchAndRepair,
                                              DuelAndRespawn, ReconnectAndDock, CaptureAndRescue, RelaunchWhileHot, LongRange }) {
            try { test(); }
            catch (Exception e) { ++failed; Console.WriteLine($"FAIL {test.Method.Name}: {e.Message}"); }
        }
        Environment.ExitCode = failed == 0 ? 0 : 1;
    }
}
