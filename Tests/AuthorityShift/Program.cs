using System;
using Solar;

static partial class AuthorityShift {
    internal static void Need(bool test, string why) {
        if (!test) throw new InvalidOperationException(why);
    }
    static readonly Order Axes = new Order { op = "move", x = 1, y = .5f, z = 1 };
    static void Neutral(Peer p) => p.Act("move");

    // No artificial hits, station grants or edits to the public or private worlds.
    static Peer DisableRival(Match m) {
        var captain = m.Join(0);
        var ship = captain.Ship;
        m.Join(ship.id); m.Join(ship.id);
        m.Step(186);
        m.Act("special", ship.id, (int)Area.Drive);
        for (int i = 0; i < 24 && m.World.shots.Count != 0; i++) m.Step(1);
        Need(ship.mode == Mode.Drifting && m.World.CanBoard(m.Host.Vessel, ship), "drive shot missed");
        return captain;
    }
    static void Transfer(bool prize) {
        var m = new Match();
        var captain = prize ? DisableRival(m) : m.Join(0);
        var ship = captain.Ship;
        var mate = m.Join(prize ? -1 : ship.id);
        if (prize) {
            mate.Act("board", ship.id);
            mate.RoomAt(Room.Cabin);
            captain.Act("yield");
        }
        m.Sync();
        Need(mate.Game.Self.rank == 1 && mate.Game.Self.room == Room.Cabin && World.On(mate.Game.Self) == ship.id,
            "wrong departure station");
        mate.Queue(Axes);
        if (prize) {
            m.Act("accept", ship.id);
            m.Act("appoint", ship.id, mate.Game.Id);
            m.Act("command", ship.id, 0);
        } else m.Drop(captain);
        Need(mate.Game.Self.rank == 1 && World.Helm(mate.Hand, ship) && ship.order == 0, "missing notification gap");
        mate.Queue(Axes); // Sent after promotion but before learning about it.
        var start = ship.p;
        var bow = ship.f;
        for (int i = 0; i < 2; ++i) {
            mate.Deliver();
            Need(mate.Hand.axes.Length() == 0 && mate.Hand.until <= m.World.frame,
                 $"stale walk {i} armed the helm at f{m.World.frame} for {mate.Hand.until - m.World.frame} ticks");
        }
        m.Sync();
        Need(mate.Game.Self.rank == 2 && mate.Game.Self.room == Room.Helm && ship.throttle == 0 &&
            ship.yaw == 0 && ship.pitch == 0 && V.Distance(start, ship.p) < .01f && V.Dot(ship.f, bow) > .99999f,
            "motion before notification");
        mate.Send(Axes); // Same object and values. No fabricated release edge or grace timeout.
        Need(mate.Hand.until == m.World.frame + 12 && mate.Hand.axes.y == .5f, "lost intentional lease");
        m.Sync();
        Need(ship.throttle > .05f && ship.yaw > 0 && ship.pitch > 0 && V.Dot(bow, ship.f) < .999f, "helm did not respond");
        Neutral(mate);
        float throttle = ship.throttle;
        m.Step(15);
        Need(mate.Hand.axes.Length() == 0 && ship.throttle == throttle, "release changed persistent throttle");
    }
    static int Main() {
        int failed = 0;
        void Test(string name, Action body) {
            try { body(); Console.WriteLine("PASS " + name); }
            catch (Exception ex) { Console.WriteLine("FAIL " + name + ": " + ex.Message); failed++; }
        }
        Test("departing captain: queued, pre-notification, same axes after snapshot, release", () => Transfer(false));
        Test("captured hull: boarding cabin to free prize helm, same four controls", () => Transfer(true));
        Test("delayed snapshots, returning officer and abandoned link", Delayed);
        Test("same rank helm change, pilot, neutral and fresh input", Pilot);
        Test("gun, lookout, deck and crawlway transfers", Seats);
        Test("immediate market walk, purchase, dockside transfer and cast off", Market);
        Test("foreign cabin return and defeated captain's new hull", Hulls);
        Test("legacy sender, caller-owned orders, clamp and local input", Legacy);
        return failed == 0 ? 0 : 1;
    }
}
