using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static Check;

static class Battle
{
    sealed class Shot(int pressed)
    {
        public int Pressed = pressed, Host = -1, Ack = -1, Seen = -1, Signal, Bolt, Ammo, Frame;
        public int Age, Impact = -1, ImpactSeen = -1, ImpactId;
        public bool InFlight, Deflected, Cooling;
        public object Result() => new {
            pressMs = Ms(Pressed), hostMs = Ms(Host - Pressed), snapshotMs = Ms(Frame * 100 - Host),
            wireAckMs = Ms(Ack - Pressed), visibleAckMs = Ms(Seen - Pressed), boltVisible = InFlight, ammo = Ammo,
            signalAgeTicks = Age, cooldownVisible = Cooling, deflected = Deflected,
            impactMs = Ms(Impact - Pressed), visibleImpactMs = Ms(ImpactSeen - Pressed)
        };
    }

    // The two human captains launch alongside one another. No World.Hit, injected
    // breaches, forced station, changed clock, bot toggles or fabricated replies.
    public static object Run(Profile profile)
    {
        var link = new Link(profile, false);
        var host = link.Host;
        var peer = link.Peer;
        var shots = new List<Shot>();
        int fires = 0, denied = -1, ready = -1, stale = 0;
        bool retryShowedReady = false;
        int patchPress = -1, route = -1, install = -1, free = -1, seal = -1;
        int shownRoute = -1, shownInstall = -1, shownFree = -1, shownSeal = -1;
        int wound = 0, hit = -1, shownHit = -1;
        float previous = 0, worstJump = 0;
        string activity = "";
        link.Acted += o => {
            var actor = host.State.Player(peer.Id);
            var ship = host.State.Find(actor.ship);
            if (o.op == "patch")
            {
                That(o.n == wound && actor.walk == wound && actor.room == Room.Cabin, "repair was not routed");
                route = link.Now;
            }
            if (o.op != "fire") return;
            ++fires;
            if (fires == 2)
            {
                That(ship.ammo == 69 && actor.delay > 0, "premature shot spent ammunition");
                return;
            }
            var shot = shots.Last();
            var signal = host.State.events.Last();
            var bolt = host.State.shots.Single(b => b.owner == ship.id);
            That(signal.kind == "bullet" && signal.who == peer.Id && signal.ship == ship.id &&
                 bolt.target == host.Vessel.id && ship.ammo == 70 - shots.Count && actor.delay > 0,
                 "fire not committed once by the correct gunner");
            shot.Host = link.Now;
            shot.Ammo = ship.ammo;
            shot.Signal = signal.id;
            shot.Bolt = bolt.id;
        };
        link.Arrived += world => {
            var shot = shots.LastOrDefault();
            if (shot == null || shot.Host < 0 || shot.Ack >= 0 || !world.events.Any(e => e.id == shot.Signal)) return;
            That(peer.Vessel.ammo == shot.Ammo && peer.Self.delay > 0, "launch without cooldown or debit");
            shot.Ack = link.Now;
            shot.Frame = world.frame;
        };
        link.Run(36, f => {
            if (f == 45) link.Ui.Press("assist"); // Standby, not automatic sealing.
            if (f == 84)
            {
                link.Ui.Press("gun"); link.Ui.Press("kind:2");
                link.Captain.Press("look");
            }
            if (f == 114) link.Captain.Press("flare"); // Intercept the first three rounds to preserve air.
            if (f == 390) link.Captain.Press("gun");
            if (f is 129 or 220 or 301 or 384 or 521 or 603 or 692 or 780)
            {
                That(peer.Self.room == Room.Gun && link.Ui.View().sightNote == "", "no firing solution");
                shots.Add(new Shot(link.Now));
                link.Ui.Press("primary");
                That(peer.Vessel.ammo == 71 - shots.Count, "client predicted debit before receiving snapshot");
            }
            if (f == 141)
            {
                retryShowedReady = peer.Self.delay == 0;
                link.Ui.Press("primary"); // Intentionally early retry.
            }
            if (f == 813)
            {
                link.Captain.Press("primary");
                That(host.Vessel.ammo == 69, "return cannon did not fire");
            }
            if (f == 873)
            {
                link.Ui.Press("tab:4");
                That(link.Ui.View().items.Any(c => c.key == "repair:" + wound), "breach not selectable on H");
                patchPress = link.Now;
                link.Ui.Press("repair:" + wound);
            }
            if (f == 1180) link.Ui.Press("gun"); // After visible hands-free: robot must keep working.
        }, f => {
            var shot = shots.LastOrDefault();
            if (shot != null && shot.Ack >= 0 && shot.Seen < 0)
            {
                var launch = peer.State.events.Find(e => e.id == shot.Signal);
                That(launch != null && peer.Vessel.ammo == shot.Ammo, "launch lost between display samples");
                shot.Seen = link.Now;
                shot.InFlight = peer.State.shots.Any(b => b.id == shot.Bolt);
                shot.Cooling = peer.Self.delay > 0;
                shot.Age = peer.State.frame - launch.frame;
            }
            if (shot != null && shot.Host >= 0 && shot.Impact < 0)
            {
                var hitEvent = host.State.events.Find(e => e.id > shot.Signal && e.ship == peer.Vessel.id && e.kind is "impact" or "flare");
                if (hitEvent != null)
                {
                    shot.Impact = link.Now;
                    shot.ImpactId = hitEvent.id;
                    shot.Deflected = hitEvent.kind == "flare";
                }
            }
            if (shot != null && shot.Impact >= 0 && shot.ImpactSeen < 0 && peer.State.events.Any(e => e.id == shot.ImpactId))
                shot.ImpactSeen = link.Now;
            if (link.Denials == 1 && denied < 0)
            {
                That(peer.Notice == "Reloading", "unexpected rejection: " + peer.Notice);
                denied = link.Now;
            }
            if (denied >= 0 && shots.Count == 1 && peer.Self.delay == 0 && shot.Seen >= 0)
            {
                if (ready < 0) ready = link.Now;
                if (peer.Notice == "Reloading" && link.Now - denied < 3200 * 3) ++stale;
            }
            if (f < 813) return;
            var s = host.State.Find(peer.Vessel.id);
            var hole = host.State.holes.SingleOrDefault(h => h.ship == s.id);
            if (hole == null) return;
            if (hit < 0)
            {
                That(s.hold && hole.open && hole.zone == Area.Hull && s.lastHit == host.Vessel.id,
                     "expected a real cannon breach, got " + hole.zone);
                hit = link.Now;
                wound = hole.id;
            }
            if (install < 0 && hole.worker == peer.Id) install = link.Now;
            if (free < 0 && hole.done > 0) free = link.Now;
            if (seal < 0 && !hole.open) seal = link.Now;
            var ui = link.Ui.View();
            var remote = peer.State.holes.Find(b => b.id == wound);
            if (remote == null) return;
            That(ui.leaks == (remote.open ? 1 : 0), "leak counter disagrees with wound");
            if (shownHit < 0) shownHit = link.Now;
            if (peer.Self.walk == wound && shownRoute < 0)
            {
                That(ui.warning.Contains("Routing"), "route warning missing");
                shownRoute = link.Now;
            }
            if (remote.worker == peer.Id || remote.done > 0)
            {
                bool robot = remote.done > 0;
                if (robot && shownFree < 0) shownFree = link.Now;
                if (!robot && shownInstall < 0) shownInstall = link.Now;
                That(ui.activity == (robot ? "Nanites · hands free" : "Deploying tool"), "wrong repair activity");
                That(robot ? peer.Self.job == 0 : peer.Self.job == wound, "inconsistent repair ownership");
                float expected = 1 - (robot ? (remote.done - peer.State.frame) / 450f : (remote.install - peer.State.frame) / 90f);
                That(Math.Abs(ui.fraction - expected) < .0001f, "repair progress not from authoritative frame");
                if (activity == ui.activity)
                {
                    That(ui.fraction >= previous, "repair meter regressed");
                    worstJump = Math.Max(worstJump, ui.fraction - previous);
                }
                activity = ui.activity;
                previous = ui.fraction;
            }
            if (!remote.open && shownSeal < 0)
            {
                That(ui.activity == "" && remote.skin && remote.inside && peer.Vessel.hull < 100,
                     "cabin seal incorrectly repaired plating or kept the meter");
                shownSeal = link.Now;
            }
        });
        That(shots.Count == 8 && fires == 9 && link.Denials == 1 && ready > denied && denied > 0 &&
             shots.All(s => s.Host >= s.Pressed && s.Ack >= s.Host && s.Seen >= s.Ack && s.Impact >= s.Host && s.ImpactSeen >= s.Impact),
             "missing shot, ACK, impact or denial");
        That(shots.Count(s => s.Deflected) == 3 && host.Vessel.hull == 55 && peer.Vessel.hull == 76,
             "expected three interceptions, five repeater hits and one return hit");
        if (profile.GapMs == 6000)
            That(shots[3].Host == profile.Open && shots[4].Seen < shots[5].Pressed, "held trigger did not resume");
        if (profile.GapMs is 6500 or 6600)
            That(shots[3].Host < profile.GapMs * 3 && shots[3].Ack == profile.Open && shots[3].Seen == shots[3].ImpactSeen,
                 "expected a committed shot and its impact to become visible together");
        That(peer.Vessel.ammo == 62 && peer.Self.room == Room.Gun && !peer.Vessel.Lost() && !host.Vessel.Lost(),
             $"duel diverged: {peer.Vessel.ammo} rounds; {peer.Self.room}, {peer.Vessel.mode}; host {host.Vessel.mode}, air {host.Vessel.air}, hull {host.Vessel.hull}");
        That(hit > 0 && patchPress > shownHit && route >= patchPress && install > route &&
             free - install == 9000 && seal - free == 45000, $"host repair timeline {hit}/{route}/{install}/{free}/{seal}");
        That(shownHit >= hit && shownRoute >= route && shownInstall >= install && shownFree >= free && shownSeal >= seal,
             "repair feedback missing or premature");
        return new {
            network = link.Stats, shots = shots.Select(s => s.Result()).ToArray(),
            deniedMs = Ms(denied - 141 * 50), retryShowedReady, readyAtMs = Ms(ready), staleReadyMs = Ms(stale * 50),
            repair = new {
                hitToHudMs = Ms(shownHit - hit), pressToHostMs = Ms(route - patchPress), pressToRouteMs = Ms(shownRoute - patchPress),
                pressToDeployMs = Ms(shownInstall - patchPress), deployLagMs = Ms(shownInstall - install),
                deployMs = Ms(free - install), robotMs = Ms(seal - free), freeLagMs = Ms(shownFree - free),
                sealLagMs = Ms(shownSeal - seal), pressToSealMs = Ms(shownSeal - patchPress),
                largestMeterStepPct = Math.Round(100 * worstJump, 2), hull = peer.Vessel.hull, air = Math.Round(peer.Vessel.air, 2)
            }
        };
    }
}
