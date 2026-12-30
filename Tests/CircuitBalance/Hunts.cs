using System;
using System.IO;
using System.Linq;
using System.Text;
using Solar;
using static Solar.V;

static partial class CircuitBalance {
    enum Tactic { Duel, Chase, Cutoff, Reverse30, Ring, Pairs, Pass }
    const int HuntSeconds = 300;
    static int Player(int index) => 101+index;

    static void Hunts() {
        using var log = new StreamWriter("encounters.csv");
        log.WriteLine("match,tactic,start_frame,mark,direction,fleet,seat,hull,quarry,start_m,start_gap_deg,assigned,any");
        int match=0;
        foreach (int mark in new[] { 0, 6 }) {
            foreach (int a in Fleet) foreach (int b in Fleet)
            foreach (int sign in new[] { 1, -1 })
            foreach (var policy in new[] { Tactic.Duel, Tactic.Chase, Tactic.Cutoff, Tactic.Reverse30 })
                Hunt(log, ++match, policy, mark, sign, new[] { a, b });
            Console.WriteLine($"Through hunt {match}: two captains, belt offset {mark}");
            foreach (int a in Fleet) foreach (int b in Fleet.Where(b=>b!=a))
            foreach (int c in Fleet.Where(c=>c!=a && c!=b)) {
                int d = Fleet.Single(d=>d!=a && d!=b && d!=c);
                foreach (var policy in new[] { Tactic.Ring, Tactic.Pairs, Tactic.Pass })
                    Hunt(log, ++match, policy, mark, mark==0 ? 1 : -1, new[] { a, b, c, d });
            }
            Console.WriteLine($"Through hunt {match}: four captains, belt offset {mark}");
        }
    }

    // The races start after the split, not at the naturally crowded launch point.
    // No position, heading, throttle, cooldown, allegiance or focus writes.
    static World Spread(int[] fleet, Tactic policy, int mark, int sign) {
        var w = new World();
        for (int i=0; i<fleet.Length; i++) w.Launch(Player(i), "Player"+i, fleet[i]);
        w.Populate(false);
        int stride = fleet.Length==2 ? 11 : 8;
        for (int i=0; i<fleet.Length; i++) {
            int index = (mark+sign*stride*i+w.nodes.Count)%w.nodes.Count;
            Command(w, Player(i), "course", w.nodes[index].id);
        }
        Until(w, () => w.ships.All(s=>s.nav==0 && s.v.Length()<.1f), 175, "split");
        for (int i=0; i<fleet.Length; i++) {
            Ship s = w.ships[i];
            bool counter = policy==Tactic.Cutoff && i==0 || policy==Tactic.Pass && i%2!=0;
            Face(w, Player(i), s, Cross(Polar, s.Up()).Unit()*(counter ? -sign : sign));
        }
        int start = mark==0 ? 8310 : 9360;
        Step(w, start-w.frame);
        Need(w.frame==start && w.ships.Count==fleet.Length && w.people.Count(h=>!h.bot)==fleet.Length, "split timing");
        foreach (var a in w.ships) foreach (var b in w.ships) if (a!=b) {
            Need(!a.ai && !w.Captain(a.id).bot && World.Helm(w.Captain(a.id),a) && a.v.Length()<.01f,
                 "expected stationary human captains");
            Need(World.Enemy(a,b) && !World.Sight(a.p,b.p) && w.Destination(a,b.id,out _,out _),
                 $"mark {mark}: {a.design} and {b.design} must be chartable but Earth-blocked");
        }
        return w;
    }

    // Sample the real commands on a disposable branch, not a centre-distance proxy.
    // Each captain gets at most one launch per branch. No simulated shot or focus
    // can contaminate the parent trajectory, create a reload, or wake the gunners.
    static char TryShot(World branch, int seat, int rival) {
        var s = branch.ships[seat]; var t = branch.ships[rival];
        int id = Player(seat);
        Need(World.Helm(branch.Player(id),s) && s.special==0 && World.Enemy(s,t), "unready sample");
        bool focus = branch.Act(id, new Order { op="focus", n=t.id, m=(int)Area.Hull });
        bool shot = branch.Act(id, new Order { op="special", n=t.id, m=(int)Area.Hull, k=4 });
        Need(focus==World.Sight(s.p,t.p) && (!shot || focus), "focus and horizon disagree");
        if (!shot) return focus ? 'F' : '-';
        var bolt = branch.shots[^1];
        Need(bolt.kind==4 && bolt.owner==s.id && bolt.target==t.id, "no storm lance release");
        return Distance(s.p,t.p)<=200 ? 'C' : 'L';
    }

    static void Hunt(StreamWriter log, int match, Tactic policy, int mark, int sign, int[] fleet) {
        World w = Spread(fleet, policy, mark, sign);
        int start=w.frame, count=fleet.Length;
        // Two-player trials score seat zero in each matched policy.
        int scored = count==2 ? 1 : count;
        int Quarry(int i) => policy==Tactic.Ring ? (i+1)%count : i^1;
        bool Manual(int i) => policy==Tactic.Pass || policy==Tactic.Cutoff ||
                              (policy==Tactic.Chase || policy==Tactic.Reverse30) && i==1;
        var assigned = new StringBuilder[scored]; var any = new StringBuilder[scored];
        var initial = new string[scored];
        for (int i=0; i<count; i++) {
            var s = w.ships[i]; var t = w.ships[Quarry(i)];
            if (!Manual(i)) Command(w, Player(i), "course", t.id);
            if (i>=scored) continue;
            assigned[i] = new StringBuilder(); any[i] = new StringBuilder();
            double angle = Math.Acos(Math.Clamp(Dot(s.Up(),t.Up()),-1,1))*180/Math.PI;
            initial[i] = $"{fleet[i]:00},{t.design:00},{Distance(s.p,t.p):F1},{angle:F2}";
        }
        var formation = string.Join("-",fleet.Select(x=>x.ToString("00")));
        double turn=0;
        for (int sec=0; sec<=HuntSeconds; sec++) {
            if (sec!=0) {
                for (int tick=(sec-1)*Hz; tick<sec*Hz; tick++) {
                    if (tick<=42 && tick%6==0)
                        for (int i=0; i<count; i++) if (Manual(i)) Command(w, Player(i), "move", z:tick==42 ? 0 : 1);
                    // Break the same pursuit after 30 s. D cancels the pilot; integrate
                    // the actual rudder rotation in the tangent frame as in RigTrial.
                    if (policy==Tactic.Reverse30 && tick>=30*Hz && turn<Math.PI) {
                        var s = w.ships[0]; var side=s.Right(); var bow=s.f;
                        if (tick%6==0) Command(w, Player(0), "move", x:1, z:1);
                        w.Step();
                        turn += Math.Atan2(Dot(s.f,side),Dot(s.f,bow));
                        if (turn>=Math.PI) Command(w, Player(0), "move");
                    } else w.Step();
                }
            }
            // Full public state as consumed by the shared HUD. Only the isolated branch fires.
            var branch = Codec.Read<World>(Codec.Print(w));
            for (int i=0; i<scored; i++) {
                int q = Quarry(i);
                char selected = TryShot(branch, i, q), best = selected;
                for (int j=0; j<count && best!='L' && best!='C'; j++) {
                    if (j==i || j==q) continue;
                    var other = TryShot(branch,i,j);
                    if (other!='-') best=other;
                }
                if (sec==0) Need(best=='-', "horizon control was not denied");
                else {
                    assigned[i].Append(selected);
                    any[i].Append(best=='C' ? 'L' : best);
                }
            }
        }
        Need(policy!=Tactic.Reverse30 || turn>=Math.PI && w.ships[0].nav==0 && w.ships[0].throttle==1, "manual turn failed");
        Need(w.frame==start+HuntSeconds*Hz && w.shots.Count==0 && w.holes.Count==0 &&
             w.ships.All(s=>s.special==0 && s.focus==0 && s.mode==Mode.Sailing), "probe contaminated live flight");
        for (int i=0; i<scored; i++) {
            log.WriteLine($"{match},{policy},{start},{mark},{sign},{formation},{i},{initial[i]},{assigned[i]},{any[i]}");
        }
    }
}
