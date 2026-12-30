using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Race
{
    static void ThreeWay()
    {
        int races = 0;
        foreach (var target in Posts)
        {
            var t = new Table(24);
            var crew = new[] { t.Join("Red"), t.Join("Green"), t.Join("Blue") };
            var before = new[] {
                Posts.First(p => p.Gun && p != target),
                Posts.First(p => !p.Gun && p != target),
                Posts.Last(p => p.Gun && p != target)
            };
            foreach (var order in new[] { "012", "021", "102", "120", "201", "210" })
            {
                for (int i = 0; i < crew.Length; i++) crew[i].Press(before[i].Key);
                t.Sync();
                var old = Codec.Snapshot(t.W);
                var submissions = crew.Select(p => p.Queue(p.Panel(2).items.Single(item => item.key == target.Key).key)).ToArray();
                int frame = t.Frame;
                int winner = order[0] - '0';
                foreach (var letter in order)
                {
                    int i = letter - '0';
                    crew[i].Deliver(submissions[i], i == winner ? null : "occupied");
                    var map = Occupancy(t.W, t.Host.Vessel.id);
                    Check(map.Count == 3 && map[target].id == crew[winner].Id && !map.ContainsKey(before[winner]),
                          "non-atomic transfer from previous post");
                }
                Check(frame == t.Frame, "not simultaneous");
                t.Sync();
                foreach (var p in crew) p.Game.Receive(0, old);
                t.CheckViews(t.Host.Vessel.id);
                for (int i = 0; i < crew.Length; i++)
                    Check((i == winner ? target : before[i]).Has(crew[i].Game.Self), "loser lost duty or stale snapshot restored old grant");
                crew[winner].Press("use");
                t.Sync();
                Check(!Occupancy(t.W, t.Host.Vessel.id).ContainsKey(target), "automatic queued handoff after release");
                races++;
            }
        }
        Trace($"{races} three-person races (all six arrival orders per post); rejected old snapshots, both losers retained their seats.");
    }

    // The two aft landings have overlapping activation radii. A defeated E claim
    // must not silently turn into a grant for the adjacent, still-free watch.
    static void OverlappingPads()
    {
        foreach (int slot in new[] { 1, 3 })
        {
            var (t, a, b) = Pair();
            var post = new Post(Room.Lookout, slot);
            StandAt(t, a, post);
            float start = a.H.z;
            a.Input(new Order { op = "move", z = slot == 1 ? 1 : -1 });
            t.Sync();
            a.Input(new Order { op = "move" });
            t.Sync();
            Check(Math.Abs(a.H.z - start) > .5f && Math.Abs(a.H.z + 8.55f) < 1.7f && Math.Abs(a.H.z + 6.52f) < 1.7f &&
                  a.Keys.View().useLabel.Contains(post.Label), "not at the shared aft activation area");
            var stale = a.Queue("use");
            b.Press(post.Key);
            a.Deliver(stale, "occupied");
            t.Sync();
            var nearest = a.Game.State.Nearby(a.Game.Self, a.Game.Vessel);
            Check(a.H.room == Room.Deck && post.Has(b.H) && (nearest.type == Touch.None ||
                  nearest.type == Touch.Watch && nearest.slot == slot), "occupancy redirected E to another landing");
            b.Press("use");
            t.Sync();
            a.Press("use");
            Check(post.Has(a.H), "released nearest pad not recoverable");
        }
        Trace("Both aft overlap directions: late E denied without redirect, same physical pad recoverable.");
    }

    static void LateRepair()
    {
        var losses = new List<string>();
        foreach (var design in Hulls)
        {
            var f = new Fight(design);
            var t = f.T;
            var repairer = f.Scout;
            var leak = f.Hole;
            repairer.Press("cabin");
            t.Sync();
            var site = new V(Orbit.Clamp(leak.at.x, -3.6f, 3.6f), 0, Orbit.Clamp(leak.at.z, -15, 15));
            for (int i = 0; i < 35; i++)
            {
                var hand = repairer.Game.Self;
                var delta = site - new V(hand.x, 0, hand.z);
                if (delta.Length() < .75f) break;
                var axis = delta.Unit();
                repairer.Input(new Order { op = "move", x = axis.x, z = axis.z });
                t.Sync();
            }
            repairer.Input(new Order { op = "move" });
            t.Sync();
            Check(repairer.Game.State.Nearby(repairer.Game.Self, repairer.Game.Vessel).type == Touch.Patch,
                  "manual repairer not at the breach");
            var rivalHands = new[] { f.First, f.Second };
            var posts = rivalHands.Select(p => new Post(p.H.room, p.H.slot)).ToArray();
            var requests = rivalHands.Select(p => p.Queue(p.Panel(4).items.Single(item => item.key == "repair:" + leak.id).key)).ToArray();
            var frame = t.Frame;
            repairer.Press("use");
            Check(leak.worker == repairer.Id && repairer.H.job == leak.id, "walk-up did not win the repair");
            for (int i = 0; i < rivalHands.Length; i++)
            {
                var p = rivalHands[i];
                p.Deliver(requests[i], "claimed");
                Check(t.Frame == frame && leak.worker == repairer.Id && p.H.job == 0 && p.H.walk == 0,
                      "late submission replaced a valid repairer");
                if (!posts[i].Has(p.H))
                {
                    losses.Add(posts[i].Key);
                    var sequence = string.Join(" + ", requests[i].Select(packet => Codec.Unpack<Order>(packet).op));
                    Trace($"{design:00} f{frame}: {posts[i].Key} sent {sequence}; refused second repair, stranded in {p.H.room}");
                }
            }
            t.Sync();
            t.CheckViews(f.Ship.id);
        }
        Check(losses.Count == 0, $"{losses.Count} denied repair requests still vacated the human's battery or watch");
    }
}
