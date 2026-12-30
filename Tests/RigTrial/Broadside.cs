using System;
using System.Linq;
using Solar;

static partial class Bench {
    static V AimPoint(Ship s, int slot, float outward, int along, float range) {
        int side=slot%2==0 ? -1 : 1;
        return Muzzle(s,slot)+(s.Right()*(side*outward)+s.f*(along*MathF.Sqrt(1-outward*outward)))*range;
    }

    static void Gates() {
        int allowed=0, refused=0;
        foreach (int d in Fleet) for (int slot=0; slot<8; slot++) for (int k=0; k<Weapons.Length; k++)
        foreach (var g in new (float outward,int along,float range,bool accept)[]{
            (-1,1,180,false), (0,1,180,false), (0,-1,180,false),
            (.119f,1,180,false), (.119f,-1,180,false), (.121f,1,180,true), (.121f,-1,180,true),
            (1,1,509.9f,true), (1,1,510.1f,false) }) {
            var w=new World();
            var s=Launch(w,1,d);
            var t=Launch(w,2,d);
            Seat(w,1,Room.Gun,slot);
            t.p=AimPoint(s,slot,g.outward,g.along,g.range);
            t.f=Bow.Plane(t.Up()).Unit();
            int ammo=s.ammo;
            bool accepted=Fire(w,t,k);
            string key=$"{d:00} slot {slot}, {Weapons[k]}, gate {g}";
            Check(accepted==g.accept && w.shots.Count==(accepted ? 1 : 0),"Incorrect lock gate: "+key);
            if (accepted) {
                Check(s.ammo==ammo-1 && w.Player(1).delay>0,"No ammunition cost: "+key);
                allowed++;
            } else {
                Check(s.ammo==ammo && w.Player(1).delay==0 && s.combat==0 && t.combat==0,"Rejected shot mutated state: "+key);
                refused++;
            }
        }
        Line("## Broadside limits: target lock vs actual launch");
        Line();
        Line($"{allowed+refused} neutral-trim checks across all eight mounts, four hulls and four rounds: {allowed} accepted, {refused} refused. Outward target dot .119 refused / .121 accepted near bow and stern. Opposite side and dead ahead/astern refused; 509.9 m admitted / 510.1 m refused. Refusals cost no ammo, cooldown or combat timer.");
        Line();
    }

    // Compare a forbidden direct shot, an ordinary legal shot, and the same legal lock
    // with full inward trim. No bolt edits; the bystander is present before firing.
    static int TrimProbe() {
        var csv=Table("trim","hull,slot,trim,direct_allowed,lock_accepted,launch_outward_dot,impact_zone,bystander_loss");
        int inward=0, collateral=0, controls=0;
        foreach (int d in Fleet) foreach (int slot in new[]{6,7}) {
            int side=slot==6 ? -1 : 1;
            foreach (int trim in new[]{0,-side}) {
                var w=new World();
                var s=Launch(w,1,d);
                var t=Launch(w,2,d);
                var bystander=Launch(w,3,d);
                Seat(w,1,Room.Gun,slot);
                t.p=AimPoint(s,slot,.121f,1,180);
                bystander.p=s.At(-side*7,0,115);
                bystander.f=Bow.Plane(bystander.Up()).Unit();
                t.f=Bow.Plane(t.Up()).Unit();
                int ammo=s.ammo;
                bool direct=Fire(w,bystander,0,trim);
                Check(!direct && !w.shots.Any() && s.ammo==ammo && w.Player(1).delay==0,"Direct opposite-side shot accepted or charged");
                if (!Fire(w,t,0,trim)) {
                    Check(trim!=0,"Near-edge control must fire");
                    csv.AppendLine($"{d:00},{slot},{trim},{direct},False,,,0");
                    continue;
                }
                float outward=V.Dot(w.shots.Single().v.Unit(),s.Right())*side;
                Resolve(w);
                var hit=w.holes.SingleOrDefault(h=>h.ship==bystander.id);
                csv.AppendLine($"{d:00},{slot},{trim},{direct},True,{outward:F6},{hit?.zone},{hit?.loss??0}");
                if (trim==0) {
                    Check(outward>0 && hit==null,"Neutral control failed");
                    controls++;
                } else if (outward<0) {
                    inward++;
                    if (hit!=null) collateral++;
                }
            }
        }
        Line($"**{(inward>0 ? "FAIL" : "PASS")} — inward-launch guard:** {inward}/{controls} inward launches, {collateral} hits on the opposite-side ship; 0/{controls} with neutral trim. Direct locks on that ship were denied. [Per-shot evidence](trim.csv).");
        Line();
        Line("Repro: frame 0, aft slots 6/7, cannon, legal 180 m hull lock at +.121 outward dot toward the bow. Place a second hostile 115 m ahead and 7 m opposite the mount. Set horizontal trim +1 port / −1 starboard. This checks the direction **at launch**, not later wind drift, and does not claim self-damage.");
        Line();
        return inward;
    }
}
