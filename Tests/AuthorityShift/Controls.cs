using System.Collections.Generic;
using Solar;

static partial class AuthorityShift {
    static void Delayed() {
        var m = new Match();
        var old = m.Join(0);
        var p = m.Join(old.Ship.id);
        old.Queue(Axes);
        m.Drop(old);
        var send = m.Host.Send;
        var frames = new Queue<byte[]>();
        m.Host.Send = (to, b) => { Need(to == p.Link && b[0] == Codec.Frame, "unexpected downstream"); frames.Enqueue(b); };
        for (int i = 0; i < 10; ++i) {
            p.Send(Axes); m.Step(3);
            Need(p.Game.Self.room == Room.Cabin && p.Hand.until == 0 && p.Ship.throttle == 0, "timer unlocked stale input");
        }
        m.Host.Send = send;
        Need(frames.Count == 10, "missing notifications");
        foreach (var b in frames) p.Game.Receive(0, b);
        p.Send(Axes);
        var former = m.Join(p.Ship.id, old.Game.Resume);
        old.Deliver();
        Need(former.Game.Id == old.Game.Id && former.Hand.rank == 1 && former.Hand.until == 0, "abandoned link affected rejoin");
        former.Send(new Order { op = "room", n = (int)Room.Helm }, denied: true);
        former.Send(new Order { op = "move", x = -1 }); m.Sync();
        Need(former.Hand.x < 0 && p.Ship.throttle > 0 && p.Ship.yaw > 0 && World.Helm(p.Hand, p.Ship), "wrong controls on resume");
    }
    static void Pilot() {
        var m = new Match();
        var p = m.Join(0);
        p.RoomAt(Room.Cabin); m.Sync();
        p.RoomAt(Room.Helm);
        int target = m.World.nodes[2].id;
        p.Act("course", target);
        p.Send(new Order { op = "move", y = .0001f });
        Need(p.Hand.until == 0, "sub-threshold stale pitch");
        p.Send(Axes);
        Need(p.Hand.until == 0 && p.Ship.nav == target, "old cabin walk cancelled pilot");
        Neutral(p);
        Need(p.Hand.until == m.World.frame + 12 && p.Ship.nav == target, "lost mismatched release");
        m.Sync(); p.Send(Axes);
        Need(p.Hand.axes.y == .5f && p.Ship.nav == 0, "fresh helm did not cancel pilot");
        p.RoomAt(Room.Cabin); p.Send(Axes); m.Sync();
        Need(p.Hand.x == 0 && p.Hand.z == 0, "stale helm moved cabin occupant");
        p.Send(Axes); m.Sync();
        Need(p.Hand.x > 0 && p.Hand.z > 0, "lost fresh cabin walk");
    }
    static void Seats() {
        foreach (var room in new[] { Room.Gun, Room.Lookout, Room.Deck, Room.Underbelly }) {
            var m = new Match();
            var captain = m.Join(0);
            var p = m.Join(captain.Ship.id);
            p.RoomAt(room, room == Room.Gun || room == Room.Lookout ? 2 : 0); m.Sync();
            Need(p.Game.Self.room == room, "not at " + room);
            p.Queue(Axes); m.Drop(captain); p.Deliver(); m.Sync();
            Need(World.Helm(p.Hand, p.Ship) && p.Hand.until == 0 && p.Ship.throttle == 0, "stale " + room);
            p.Send(Axes); m.Sync();
            Need(p.Ship.throttle > 0, "lost fresh input from " + room);
        }
    }
    static void Market() {
        var m = new Match();
        var captain = m.Join(0);
        var p = m.Join(captain.Ship.id);
        captain.Act("course", -1);
        for (int i = 0; i < 600 && V.Distance(captain.Ship.p, Orbit.Port()) > 90; ++i) m.Step(1);
        captain.Act("dock"); m.Sync();
        p.RoomAt(Room.Market); p.Send(new Order { op = "move", z = 1 }); m.Step(12);
        Need(World.Vendor(p.Hand) == 1, "same-frame shop walk lost");
        p.Act("buy", 4); m.Sync();
        Need(p.Game.Self.kit == 1 && p.Game.Self.credits == 165, "purchase drift");
        p.Queue(Axes); m.Drop(captain); p.Deliver();
        Need(p.Ship.docked && p.Hand.until == 0, "market walk armed docked helm");
        p.Act("dock"); p.Send(Axes); m.Sync();
        Need(World.Helm(p.Hand, p.Ship) && p.Ship.throttle == 0 && p.Hand.kit == 1, "stale market walk after cast off");
        p.Send(Axes); m.Sync();
        Need(p.Ship.throttle > 0, "lost fresh cast-off input");
    }
    static void Hulls() {
        var m = new Match();
        var captain = DisableRival(m);
        int prize = captain.Ship.id;
        var p = m.Join(-1);
        p.Act("board", prize); m.Sync(); p.Send(Axes); m.Sync();
        Need(p.Hand.aboard == prize && p.Hand.x > 0, "no boarding walk");
        p.RoomAt(Room.Cabin); m.Sync(); p.Act("return"); p.Send(Axes);
        Need(p.Hand.aboard == 0 && p.Hand.until == 0, "foreign cabin move leaked home");
        m.Sync(); p.Send(Axes); m.Sync();
        Need(p.Hand.x > 0, "home walk lost");
        p.Act("board", prize); captain.Act("yield"); captain.Queue(Axes);
        m.Act("execute", prize); m.Step(246); m.Sync();
        Need(captain.Ship.id != prize && World.Helm(captain.Hand, captain.Ship), "no rescued captain");
        captain.Deliver();
        Need(captain.Hand.until == 0, "old helm steered rescue hull");
        captain.Send(Axes); m.Sync();
        Need(captain.Ship.throttle > 0, "new hull did not respond");
    }
    static void Legacy() {
        var m = new Match();
        var p = m.Join(0);
        m.Host.Receive(p.Link, Codec.Pack(Codec.Run, new Order { op = "move", z = 1 }));
        Need(p.Hand.axes.z == 1 && m.Host.Self.axes.z == 0, "legacy move changed seat");
        var o = new Order { op = "move", n = -9, m = -8, k = -7, x = 2, z = -2 };
        p.Send(o);
        Need(o.n == -9 && o.m == -8 && o.k == -7 && o.x == 2 && o.z == -2, "mutated caller order");
        Need(p.Hand.axes.x == 1 && p.Hand.axes.z == -1, "stamping or normal move clamp changed");
        Need(m.Host.Input(o) && m.Host.Self.axes.z == -1, "host went through remote guard");
    }
}
