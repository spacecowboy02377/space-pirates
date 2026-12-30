using Solar;

static partial class Crew {
    static float Outward(Ship ship, V mount, V ray) => V.Dot(ray.Unit(), ship.Right())*Math.Sign(mount.x);

    // One connected peer per post; the officers and captain are part of the 12, not extra berths.
    static Player[] AllPosts(Battle m) {
        var guns = m.Team.Where(p => p.Hand.rank == 0).Take(8).ToArray();
        var posts = guns.Concat(m.Team.Except(guns)).ToArray();
        Need(guns.Length == 8 && posts.Length == 12 && posts.Select(p => p.Hand.id).Distinct().Count() == 12
             && posts.Skip(8).Count(p => p.Hand.rank == 1) == 2, "busy crew composition");
        for (int i = 0; i < posts.Length; i++) posts[i].Station(i < 8 ? Room.Gun : Room.Lookout, i%8);
        m.Tick(3);
        Need(!World.Helm(m.Team[0].Hand, m.Home) && posts.All(p => p.Peer.Self.room == p.Hand.room), "captain still steering");
        foreach (var p in guns) {
            var blocked = m.Beam(p.Hand.slot ^ 1);
            var muzzle = World.Muzzle(m.Home.design, p.Hand.slot);
            var ray = World.Aim(blocked, (int)Area.Hull) - m.Home.At(muzzle.x, muzzle.y, muzzle.z);
            int prior = p.Peer.NoticeId;
            p.Lock(blocked);
            p.UI.Press("primary");
            Need(!World.InBatteryArc(m.Home, muzzle, ray) && m.W.shots.Count == 0 && m.Home.ammo == 70
                 && p.Peer.NoticeId > prior && m.W.PostDelay(m.Home, p.Hand) == 0, "opposite beam not rejected");
        }
        return posts;
    }

    static void CheckClock(Battle m, Player p, int index, int remaining) {
        int ticks = (int)MathF.Round(m.W.PostDelay(m.Home, p.Hand.room, p.Hand.slot)/World.Dt);
        Need(ticks == remaining && Math.Abs(m.W.PostDelay(m.Home, p.Hand)/World.Dt - ticks) < .002f,
             $"{index}: clock divergence {ticks} vs {remaining} at t{m.W.frame}");
        if (m.W.frame%3 == 0)
            Need(p.Peer.Vessel.postReady[index] == m.Home.postReady[index] &&
                 Math.Abs(p.Peer.State.PostDelay(p.Peer.Vessel, p.Peer.Self)/World.Dt - ticks) < .002f,
                 "client/host cooldown mismatch");
    }

    static object Busy(int design, bool protect) {
        var m = new Battle(design, 12, crossfire:true, busy:true);
        var posts = AllPosts(m);
        var cap = m.Team.First();
        cap.UI.Press("tab:3");
        var ui = cap.UI.View();
        string armed = ui.items.SingleOrDefault(row => row.sub == "ARMED")?.text;
        cap.UI.Press("tab:3");
        var opening = new List<object>();
        var waves = new List<object>();
        var starts = new HashSet<V>();
        var firstReload = new int[posts.Length];
        int firstFrame = m.W.frame, frames = m.Frames, fieldEnded = -1;
        int takenOpening = -1;
        foreach (var rival in m.Guards) rival.Screen();
        int finalTick = protect ? 147 : 15;
        for (int t = 0; t <= finalTick; t++) {
            if (t != 0) {
                m.Tick(1);
                if (m.Home.shield <= 0 && fieldEnded == -1) fieldEnded = t;
                for (int i = 0; i < posts.Length; i++)
                    CheckClock(m, posts[i], i, Math.Max(0, m.Home.postReady[i]-m.W.frame));
            }
            if (t == 15) {
                takenOpening = (int)(100-m.Home.hull);
                Need(takenOpening == (protect ? 0 : 72) && m.East.hull == 100 && m.West.hull == 100,
                     "matched screen control failed");
            }
            if (t%3 != 0) continue;
            int cannons = 0, lasers = 0, lookouts = 0, incoming = 0;
            for (int i = 0; i < posts.Length; i++) {
                var p = posts[i];
                if (m.W.PostDelay(m.Home, p.Hand) > 0) continue;
                int kind = i >= 8 ? 2 : t == 0 ? 0 : 3;
                var target = m.Beam(p.Hand.slot);
                var shot = p.Shoot(target, kind);
                if (kind == 0) cannons++; else if (kind == 2) lookouts++; else lasers++;
                if (t != 0) continue;
                Need(starts.Add(shot.p), "non-unique origin");
                var mount = i < 8 ? World.Muzzle(design, i) : World.Seat(Room.Lookout, p.Hand.slot);
                var ray = World.Aim(target, shot.area)-shot.p;
                int readyIn = m.Home.postReady[i]-firstFrame;
                firstReload[i] = readyIn;
                opening.Add(new { index=i, player=p.Hand.id, role=Instruments.Ranks[p.Hand.rank],
                    post=p.UI.View().roomName, muzzleM=new[] {mount.x,mount.y,mount.z},
                    beam=target == m.West ? "port" : "starboard", aimM=ray.Length(),
                    aimDot=i<8 ? Outward(m.Home, mount, ray) : (float?)null,
                    launchDot=i<8 ? Outward(m.Home, mount, shot.v) : (float?)null,
                    shot.id, shot.kind, shot.damage, readyIn });
            }
            foreach (var enemy in m.Raiders) {
                if (m.W.PostDelay(enemy.Ship, enemy.Hand) > 0) continue;
                enemy.Shoot(m.Home, 2);
                ++incoming;
            }
            if (t == 0) {
                Need(m.W.shots.Count == 20 && starts.Count == 12 && m.W.frame == firstFrame, "not a same-frame crossfire");
                Need(firstReload.Take(8).All(n => n == 108) && firstReload.Skip(8).All(n => n == 33), "unexpected post clock");
                if (protect) {
                    var officers = posts.Where(p => p.Hand.rank == 1).ToArray();
                    officers[0].Screen();
                    var other = officers[1].Peer;
                    int notices = other.NoticeId;
                    officers[1].UI.Press("flare");
                    Need(other.NoticeId > notices && m.Home.flares == 5, "independent lookout field or double charge");
                }
            }
            if (cannons+lasers+lookouts+incoming > 0)
                waves.Add(new { t, cannons, lasers, lookouts, incoming, roundsLeft=m.Home.ammo });
        }
        m.CompareHull();
        Need(m.W.shots.Count == 0 && frames + 31*(finalTick/3) == m.Frames, "incomplete busy replay");
        int stopped = m.Receipts.Count(e => e.ship != m.Home.id && e.kind == "flare");
        int away = m.Receipts.Count(e => e.ship == m.Home.id && e.kind == "flare");
        int hits = m.Receipts.Count(e => e.ship == m.Home.id && e.kind == "impact");
        int dealt = (int)(200-m.East.hull-m.West.hull);
        if (protect) {
            Need(stopped == 32 && away == 24 && hits == 12 && m.Home.ammo == 34, $"wrong receipts: {stopped}/{away}/{hits}");
            Need(m.East.hull == 14 && m.West.hull == 14 && m.Home.hull == 28, $"damage {m.East.hull}/{m.West.hull}/{m.Home.hull}");
            foreach (var p in posts) {
                int shielded = p.Hand.room == Room.Gun ? 1 : 4;
                Need(m.Receipts.Count(e => e.who == p.Hand.id && e.kind == "flare") == shielded
                     && m.Receipts.Count(e => e.who == p.Hand.id && e.kind == "impact") == 1,
                     "each post must land one hit after opposing screens expire");
            }
        } else Need(stopped == 0 && away == 12 && hits == 0 && m.Home.ammo == 58, "Space-only control");
        if (armed == "Cannon" && ui.primary == "Point defence")
            Wording.Add("Lookout K says Cannon ARMED but Space fires a short-range repeater at a ship. L, not Space, intercepts incoming rounds.");
        return new { design, humans=1+m.Host.Connections, protect, helmOccupied=World.Helm(cap.Hand, m.Home),
            firstFrame, finalTick, snapshots=m.Frames-frames, portM=V.Distance(m.Home.p,m.West.p),
            starboardM=V.Distance(m.Home.p,m.East.p), ui.primary, armed, opening, waves,
            takenOpening, stopped, fieldEnded=protect ? fieldEnded : (int?)null,
            taken=100-m.Home.hull, dealt, hits, opposingDeflections=away };
    }
}
