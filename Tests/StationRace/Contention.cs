using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Race
{
    static (Table, Sailor, Sailor) Pair()
    {
        var t = new Table();
        var a = t.Join("Ivy");
        var b = t.Join("Nico");
        t.Sync();
        return (t, a, b);
    }

    // Exit through the real E action, not a position write. This also exercises the
    // stern and windscreen landings, which are not their elevated sight origins.
    static void StandAt(Table t, Sailor sailor, Post post)
    {
        sailor.Press(post.Key);
        t.Sync();
        CheckMount(sailor.Keys.View(), sailor.Game.Self, sailor.Game.Vessel, post);
        sailor.Press("use");
        t.Sync();
        var prompt = sailor.Game.State.Nearby(sailor.Game.Self, sailor.Game.Vessel);
        Check(sailor.H.room == post.Floor && prompt.type == post.Touch && prompt.slot == post.Index &&
              sailor.Keys.View().useLabel.Contains(post.Label), $"no way back to {post.Key}");
    }

    static void SameFrame()
    {
        int count = 0;
        var (t, a, b) = Pair();
        var port = t.Join("West", 0);
        var starboard = t.Join("East", 0);
        t.Step(186);
        foreach (var post in Posts)
        {
            int enemy = post.Index % 2 == 0 ? port.S.id : starboard.S.id;
            a.Target(enemy);
            b.Target(enemy);
            Check(World.Enemy(a.S, t.W.Find(enemy)), "protected target would mask stale fire grant");
            StandAt(t, a, post);
            StandAt(t, b, post);
            foreach (var (first, other) in new[] { (a,b), (b,a) })
            {
                var frame = t.Frame;
                var left = first.Queue("use");
                var right = other.Queue("use");
                var one = Codec.Unpack<Order>(left.Single());
                var two = Codec.Unpack<Order>(right.Single());
                // Each occupant has an independent station revision. The touch, not the signature, must match.
                Check(first.Game.State.frame == frame && other.Game.State.frame == frame &&
                      one.at.revision == first.Game.Self.stationRevision && two.at.revision == other.Game.Self.stationRevision &&
                      one.op == "use" && two.op == one.op && one.n == (int)post.Touch && two.n == one.n &&
                      one.m == post.Index && two.m == one.m && one.k == two.k, "contenders did not see the same available E action");
                first.Deliver(left);
                other.Deliver(right, "occupied");
                Check(t.Frame == frame && post.Has(first.H) && other.H.room == post.Floor, "wrong winner or displaced loser");
                Check(Occupancy(t.W, first.H.ship)[post].id == first.Id, "claim did not stick");
                t.Sync();
                t.CheckViews(first.H.ship);
                // Release and a stale action generated on the same last mounted frame.
                var leave = first.Queue("use");
                var stale = first.Queue(post.Gun ? "primary" : "flare");
                first.Deliver(leave);
                int ammo = first.S.ammo, fields = first.S.flares;
                first.Deliver(stale, post.Gun ? "gun" : "lookout");
                t.Sync();
                Check(!Occupancy(t.W, first.H.ship).ContainsKey(post) && first.H.room == post.Floor &&
                      other.H.room == post.Floor && ammo == first.S.ammo && fields == first.S.flares &&
                      t.W.shots.Count == 0, "late grant or retained ability after E");
                count++;
            }
        }
        Trace($"{count} same-frame walk-up races; both orders at every post, no queued loser or retained ability.");
    }

    static void ReleaseOrder()
    {
        int count = 0;
        foreach (var post in Posts)
        foreach (var releaseFirst in new[] { true, false })
        {
            var (t, old, relief) = Pair();
            var previous = post.Gun ? new Post(Room.Lookout, 2) : new Post(Room.Gun, 2);
            relief.Press(previous.Key);
            t.Sync();
            // An exact claim, sent when the slot was free but not delivered yet.
            var delayed = relief.Queue(post.Key);
            old.Press(post.Key);
            t.Sync();
            var release = old.Queue("use");
            var frame = t.Frame;
            if (releaseFirst) old.Deliver(release);
            relief.Deliver(delayed, releaseFirst ? null : "occupied");
            if (!releaseFirst)
            {
                Check(previous.Has(relief.H) && post.Has(old.H), "denied race consumed the loser's earlier seat");
                old.Deliver(release);
            }
            Check(t.Frame == frame && old.H.room == post.Floor && post.Has(relief.H) == releaseFirst, "handoff order inverted");
            t.Sync();
            t.CheckViews(old.H.ship);
            if (!releaseFirst)
            {
                Check(previous.Has(relief.H) && !Occupancy(t.W, old.H.ship).ContainsKey(post), "late automatic grant");
                relief.Press(post.Key);
                t.Sync();
            }
            old.Input(post.Request(), "occupied");
            Check(post.Has(relief.H) && old.H.room == post.Floor && !Occupancy(t.W, old.H.ship).ContainsKey(previous),
                  "former occupant reclaimed a filled post or successor retained two stations");
            t.Sync();
            t.CheckViews(old.H.ship);
            count++;
        }
        Trace($"{count} release/claim permutations: release-first grants, claim-first refuses until explicit retry.");
    }

    static void OccupiedE()
    {
        var blocked = new List<string>();
        foreach (var post in Posts)
        {
            var (t, a, b) = Pair();
            StandAt(t, a, post);
            b.Press(post.Key);
            t.Sync();
            var prompt = a.Game.State.Nearby(a.Game.Self, a.Game.Vessel);
            var view = a.Keys.View();
            if (prompt.type == post.Touch && prompt.slot == post.Index || view.useLabel.Contains(post.Label))
            {
                a.Press("use", "occupied");
                blocked.Add(post.Key);
                Trace($"{post.Key} f{t.Frame}: '{view.useLabel}' while {b.H.name} holds it -> '{a.Game.Notice}'");
            }
            Check(post.Has(b.H) && a.H.room == post.Floor, "walk-up stole a human station");
            b.Press("use");
            t.Sync();
            a.Press("use");
            Check(post.Has(a.H), "prompt did not recover after release");
        }
        Check(blocked.Count == 0, $"{blocked.Count}/12 fresh E prompts offer another human's occupied station");
    }

    static void OccupiedPanel()
    {
        int impossible = 0;
        foreach (var post in Posts)
        {
            var (t, a, b) = Pair();
            a.Press(post.Key);
            t.Sync();
            var row = b.Panel(2).items.Single(x => x.text == post.Label);
            Check(row.sub == Callsigns.Pirate(a.H, 13), "occupant not identified");
            if (row.key != "")
            {
                b.Press(row.key, "occupied");
                impossible++;
            }
            a.Press("use");
            t.Sync();
            var released = b.Panel(2).items.Single(x => x.text == post.Label);
            Check(released.key == post.Key && released.sub == "Free", "panel failed to reopen after release");
            b.Press(released.key);
            Check(post.Has(b.H), "panel grant not usable");
        }
        Trace($"{impossible} labeled human-occupied rows still send guaranteed-denied selectors.");
        Check(impossible == 0, $"{impossible}/12 occupied panel rows remain actionable");
    }

    static void Cycle()
    {
        var stuck = new List<string>();
        foreach (var post in Posts)
        {
            var (t, a, b) = Pair();
            int step = post.Gun ? 2 : 1, count = post.Gun ? 8 : 4;
            var next = new Post(post.Room, (post.Index + step) % count);
            var available = new Post(post.Room, (next.Index + step) % count);
            a.Press(post.Key);
            b.Press(next.Key);
            t.Sync();
            Check(a.Panel(2).items.Any(i => i.key == available.Key && i.sub == "Free"), "missing free alternative");
            for (int attempt = 0; attempt < 4 && post.Has(a.H); attempt++)
            {
                var packet = a.Queue(post.Gun ? "gun" : "look").Single();
                t.Host.Receive(a.Peer, packet);
                t.Sync();
                Check(next.Has(b.H), "cycle displaced human owner");
            }
            if (!available.Has(a.H))
            {
                stuck.Add(post.Key);
                Trace($"{post.Key} -> {next.Key} taken; {available.Key} free but four presses end on {a.H.room}:{a.H.slot} ({a.Game.Notice})");
                a.Press(available.Key);
                Check(available.Has(a.H), "exact selector also blocked");
            }
        }
        Check(stuck.Count == 0, $"cycle stalls at a human blocker from {stuck.Count}/12 starting posts; exact selection works");
    }

    static void StaleExit()
    {
        int stale = 0;
        foreach (var old in Posts.Where(p => p.Index < 4))
        {
            var (t, a, b) = Pair();
            var next = new Post(old.Gun ? Room.Lookout : Room.Gun, old.Index);
            a.Press(old.Key);
            t.Sync();
            // Capture a delayed E on the old post, AND verify that new E is locally
            // suppressed during the handoff. Replay the old packet against the host below.
            var exit = a.Queue("use");
            var change = a.Queue(next.Key);
            a.Keys.Press("use");
            Check(a.Queued == 0, "pending E issued against an unconfirmed post");
            var sent = Codec.Unpack<Order>(exit.Single());
            Check(sent.n == (int)Touch.Unmount && sent.m == old.Index && old.Has(a.Game.Self), "wrong delayed action");
            a.Deliver(change);
            b.Press(old.Key);
            var before = a.Game.NoticeId;
            t.Host.Receive(a.Peer, exit.Single());
            t.Sync();
            Check(old.Has(b.H), "stale exit touched successor");
            if (!next.Has(a.H))
            {
                stale++;
                Trace($"{old.Key} -> {next.Key}, old E (n={sent.n},m={sent.m},k={sent.k}) released replacement; now {a.H.room}");
            }
            else
            {
                Check(a.Game.NoticeId == before + 1, "stale E was not explicitly rejected");
                a.Press("use");
                Check(a.H.room == next.Floor, "fresh unmount must still work");
            }
        }
        Check(stale == 0, $"{stale}/8 old E actions unmounted the new role with the same local slot number");
    }
}
