using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Race
{
    static readonly int[] Hulls = { 2, 5, 10, 24 };

    // A captain can temporarily leave the helm; the helm is not one of the 12 posts.
    // Natural launch positions put a hostile within point-defence range on each side.
    static void FullWatch()
    {
        foreach (var design in Hulls)
        {
            var t = new Table();
            var captain = t.Join("Astor", 0, 12, design: design);
            t.Join("Beacon", 0);
            var west = t.Join("West", 0);
            var s = captain.S;
            t.Step(186); // allow the launch grace to expire
            var crew = new[] { captain }.Concat(Enumerable.Range(1, 11).Select(i => t.Join("Hand " + i, s.id))).ToArray();
            t.Sync();
            Check(t.W.Count(s.id) == 12 && s.design == design && World.Enemy(s, west.S) && World.Enemy(s, t.Host.Vessel),
                  "wrong roster or protected targets");
            var packets = crew.Select((p, i) => p.Queue(Posts[i].Key)).ToArray();
            for (int i = 0; i < crew.Length; i++) crew[i].Deliver(packets[i]);
            t.Sync();
            t.CheckViews(s.id, true);
            Check(!World.Helm(captain.H, s), "off-station captain steering");
            captain.Press("brake", "helm");
            var seats = Occupancy(t.W, s.id, true);
            var roster = string.Join(" ", Posts.Select(x => $"{x.Key}={seats[x].id}"));
            var bolts = new HashSet<int>();
            var origins = new HashSet<V>();
            int magazine = s.ammo;
            for (int i = 0; i < crew.Length; i++)
            {
                var person = crew[i];
                var post = Posts[i];
                var target = post.Index % 2 == 0 ? west.S : t.Host.Vessel;
                person.Target(target.id);
                person.Keys.Press("kind:2");
                var hud = person.Keys.View();
                Check(hud.primary == (post.Gun ? "Repeater" : "Point defence") && hud.sightNote == "" &&
                      hud.distance < 110, $"not a viable solution for {post.Key}: {hud.sightNote}");
                if (!post.Gun)
                {
                    Check(hud.secondaryKey == "spot", "no lookout marking action");
                    person.Press(hud.secondaryKey);
                    Check(target.spot > 0, "mark failed");
                }
                var start = s.At(hud.mount.x, hud.mount.y, hud.mount.z);
                person.Press("primary");
                var shot = t.W.shots.Last();
                var signal = t.W.events.Last();
                Check(bolts.Add(shot.id) && origins.Add(start) && shot.owner == s.id && shot.target == target.id &&
                      shot.kind == 2 && V.Distance(shot.p, start) < .001 && signal.who == person.Id &&
                      signal.kind == "bullet" && V.Distance(signal.at, start) < .001 && person.H.delay > 0,
                      $"{post.Key}: no unique projectile from the displayed weapon");
            }
            Check(magazine - s.ammo == 12 && bolts.Count == 12 && origins.Count == 12, "twelve-gun salvo mismatch");
            t.Sync();
            t.CheckViews(s.id, true);
            foreach (var person in crew)
            {
                var w = person.Game.State;
                Check(w.shots.Count(x => bolts.Contains(x.id)) == 12 && person.Game.Vessel.ammo == s.ammo,
                      "peer missed salvo, shot or magazine debit");
            }
            // Saturated ring: no one may take their relief's post by evicting them.
            for (int i = 0; i < crew.Length; i++) crew[i].Input(Posts[(i + 4) % 12].Request(), "occupied");
            t.Sync();
            t.CheckViews(s.id, true);
            var exits = crew.Select(p => p.Queue("use")).ToArray();
            for (int i = crew.Length - 1; i >= 0; i--) crew[i].Deliver(exits[i]);
            t.Sync();
            Check(Occupancy(t.W, s.id).Count == 0, "partial ring exit");
            var swap = crew.Select((p, i) => p.Queue(Posts[(i + 4) % 12].Key)).ToArray();
            for (int i = 0; i < crew.Length; i++) crew[i].Deliver(swap[i]);
            t.Sync();
            t.CheckViews(s.id, true);
            for (int i = 0; i < crew.Length; i++)
                Check(Posts[(i + 4) % 12].Has(crew[i].H) && crew[i].H.delay > 0, "swapped station lost reload/ownership");
            captain.Press("helm");
            captain.Press("brake");
            t.Sync();
            Check(World.Helm(captain.H, s) && Occupancy(t.W, s.id).Count == 11, "captain stuck after full rotation");
            Trace($"{design:00}: {roster}; {bolts.Count} shots, {origins.Count} origins, {crew.Length} refusals, full rotation, helm restored.");
        }
    }

    static void QuickEntry()
    {
        var (t, a, b) = Pair();
        var east = t.Join("East", 0);
        t.Sync();
        a.Target(east.S.id);
        int side = V.Dot(east.S.p - a.S.p, a.S.Right()) > 0 ? 1 : 0;
        var problems = new List<string>();
        foreach (var first in new[] { new Post(Room.Gun, side), new Post(Room.Lookout, 0) })
        {
            b.Press(first.Key);
            a.Press("cabin");
            t.Sync();
            var key = first.Gun ? "gun" : "look";
            var expected = new Post(first.Room, first.Index + (first.Gun ? 2 : 1));
            for (int i = 0; i < 3 && !expected.Has(a.H); i++)
            {
                t.Host.Receive(a.Peer, a.Queue(key).Single());
                t.Sync();
            }
            Check(first.Has(b.H), "quick entry displaced a human");
            if (!expected.Has(a.H)) problems.Add(key + " blocked by " + first.Key + " despite free " + expected.Key);
        }
        var c = t.Join("Mia");
        var d = t.Join("Sol");
        var e = t.Join("Faye");
        a.Press("cabin");
        c.Press("look:1");
        d.Press("look:2");
        e.Press("look:3");
        t.Sync();
        foreach (var p in new[] { a, b })
        {
            var row = p.Panel(3).items.SingleOrDefault(x => x.key == "look");
            if (row != null)
            {
                p.Press(row.key, "occupied");
                problems.Add(row.text + " with all four human-held");
            }
        }
        Check(problems.Count == 0, string.Join("; ", problems));
    }
}
