using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static Check;

// Translation only, at 60 Hz. No Unity, JS, camera, GPU or socket. Never feeds
// smoothed positions back into either session. See OrbitalStage.Pose and Vessel.frame.
static class Motion
{
    public record Sample(int Time, int Frame, V Host, V Raw, V Unity, V Flight, V Limited, bool Snap);
    static V Damp(V old, V goal, float gain) => old + (goal - old) * (1 - MathF.Exp(-gain / 60));

    public static Sample[] Sail(Profile p, out object result, Sample[] control = null)
    {
        var link = new Link(p, true);
        var host = link.Host;
        var peer = link.Peer;
        var samples = new List<Sample>();
        V unity = default, flight = default, limited = default;
        int response = -1, denial = -1, lastChange = -1;
        bool turned = false, catchingUp = false;
        link.Run(16, f => {
            // A new officer tries the captain's station and walks instead. Repeat
            // during the interruption, then take a lookout on the restored link.
            if (f is 30 or 380) link.Ui.Press("helm");
            if (f == 32) peer.Input(new Order { op = "move", z = 1 });
            if (f == 44) peer.Input(new Order { op = "move" });
            if (f is 70 or 510) link.Ui.Press("deck");
            if (f == 450) link.Ui.Press("look");
            if (f == 720) link.Captain.Press("brake");
            if (f % 5 != 0) return;
            // Held keys renewed every five display frames; send zero on release.
            var order = new Order { op = "move", z = f is >= 60 and < 150 ? 1 : 0,
                x = f is >= 180 and < 210 ? 1 : f is >= 540 and < 600 ? -1 : 0,
                y = f is >= 240 and < 300 ? 1 : 0 };
            if (order.x != 0 || order.y != 0 || order.z != 0 || f is 150 or 210 or 300 or 600)
                That(host.Input(order), "helm lost steering");
        }, f => {
            That(peer.Self.rank == 1 && peer.Self.ship == host.Self.ship && peer.Self.room != Room.Helm &&
                 host.State.Player(peer.Id).room != Room.Helm && host.Self.room == Room.Helm, "authority changed");
            if (f < 60) That(host.Vessel.throttle == 0, "officer steered the ship");
            if (f == 65) That(peer.Self.z > 0 && link.Denials == 1 && peer.Notice.Contains("captain"), "helm rejection or walk missing");
            if (link.Denials == 2 && denial < 0) denial = link.Now;
            if (peer.Self.room == Room.Lookout && response < 0) response = link.Now;
            if (f < 30) return;
            var s = peer.Vessel;
            if (f == 30) unity = flight = limited = s.p;
            bool snap = V.Dot(s.p - unity, s.p - unity) > 2600;
            unity = snap ? s.p : Damp(unity, s.p, 22);
            var goal = s.p + s.v * Math.Min(.09f, (link.Now - link.LastFrame) / 3000f);
            flight = V.Distance(flight, s.p) > 62 ? goal : Damp(flight, goal, 26);
            // What-if only: cap translation toward the normal Unity pose after
            // the hold, keeping the same ship ID and never extending prediction.
            var delta = unity - limited;
            if (samples.Count == 0 || samples[^1].Frame != peer.State.frame)
            {
                if (lastChange >= 0 && link.Now - lastChange >= 900) catchingUp = true;
                lastChange = link.Now;
            }
            if (delta.Length() <= 2) catchingUp = false;
            limited = catchingUp ? limited + delta.Unit() * 2 : unity;
            samples.Add(new Sample(link.Now, peer.State.frame, host.Vessel.p, s.p, unity, flight, limited, snap));
            if (Math.Abs(host.Vessel.yaw) > .7f) turned = true;
        });
        That(turned && host.Vessel.v.Length() < .01f && response >= 0 && denial >= 0 &&
             link.Denials == 2 && peer.Self.room == Room.Deck, "turn, brake or return to play failed");
        var track = samples.ToArray();
        if (control != null)
            That(track.Length == control.Length && track.Zip(control).All(k => V.Distance(k.First.Host, k.Second.Host) == 0),
                 "helm track diverged from control");
        int[] at = Enumerable.Range(1, track.Length - 1).Where(i => track[i].Time is >= 9000 and < 36000).ToArray();
        double Step(int i, Func<Sample, V> get) => Metres(V.Distance(get(track[i]), get(track[i - 1])));
        double Error(int i, Func<Sample, V> get) => Metres(V.Distance(get(track[i]), track[i].Host));
        double? Settled(Func<Sample, V> get)
        {
            if (p.GapMs < 0) return null;
            int lastBad = at.Where(i => track[i].Time >= p.Open && V.Distance(get(track[i]), get(control[i])) > .1f)
                            .Select(i => track[i].Time).DefaultIfEmpty(p.Open - 50).Max();
            That(lastBad < track[at[^1]].Time - 3000, "did not settle for at least one second");
            return Ms(lastBad + 50 - p.Open);
        }
        object Stats(Func<Sample, V> get) => new {
            errorP95M = P95(at.Select(i => Error(i, get))), peakErrorM = at.Max(i => Error(i, get)),
            stepP95M = P95(at.Select(i => Step(i, get))), peakStepM = at.Max(i => Step(i, get)), settlesMs = Settled(get),
            releaseStepM = Step(Array.FindIndex(track, s => s.Time == 21000), get)
        };
        result = new {
            network = link.Stats, helmDenialMs = Ms(denial - 380 * 50), lookoutMs = Ms(response - 450 * 50),
            ageP95Ms = P95(at.Select(i => Ms(track[i].Time - track[i].Frame * 100))),
            peakAgeMs = at.Max(i => Ms(track[i].Time - track[i].Frame * 100)), hardSnaps = at.Count(i => track[i].Snap),
            host = Stats(s => s.Host), raw = Stats(s => s.Raw), unity = Stats(s => s.Unity),
            flight = Stats(s => s.Flight), candidate = Stats(s => s.Limited)
        };
        return track;
    }
}
