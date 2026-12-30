using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Bench {
    const int Samples = 64;
    static readonly int[] Ranges = {65,150,300,350,400,450};
    record Shot(float Distance, float Speed, float Damage, char Zone) {
        public bool Hit => Zone!='-';
    }

    // All distances, weapons, marks and hulls reuse the same orbital station,
    // gun side, crossing direction and clock for a given seed. No aim jitter.
    static Shot Trial(int seed, int design, int kind, int nominal, bool moving, bool mark) {
        int frame=137+seed*293;
        int side=(seed&1)==0 ? -1 : 1;
        int slot=side<0 ? 4 : 5;
        var w=new World { frame=frame-90 };
        var s=Launch(w,1,design);
        var t=Launch(w,2,design);
        s.p=Orbit.Point(seed*2.39996f, Orbit.Radius, .48f*MathF.Sin(seed*1.737f));
        var north=Bow.Plane(s.Up()).Unit();
        float angle=seed*1.173f;
        s.f=north*MathF.Cos(angle)+V.Cross(s.Up(),north)*MathF.Sin(angle);
        V direction=s.f*((seed&2)==0 ? -1 : 1);
        t.p=Muzzle(s,slot)+s.Right()*(nominal*side)-direction*(moving ? 60 : 0);
        t.f=direction.Plane(t.Up()).Unit();
        // Bring the target up to crossing speed through the helm, then let throttle persist.
        for (int i=0; i<90; i++) {
            if (moving && i<=30 && i%6==0) Check(w.Act(2,new Order {op="move",z=i==30 ? 0 : .7f}),"Target helm refused");
            w.Step();
        }
        float range=V.Distance(t.p,Muzzle(s,slot));
        float speed=t.v.Length();
        string key=$"{design:00}/{Weapons[kind]} seed={seed} range={range:F2} moving={moving} mark={mark}";
        Check(w.frame==frame && Math.Abs(nominal-range)<7 && (moving ? speed>15 : speed==0),$"Bad station {key}");
        if (mark) {
            Seat(w,1,Room.Lookout);
            Check(w.Act(1,new Order {op="spot",n=t.id}) && t.spot>0,"Mark denied: "+key);
        }
        Seat(w,1,Room.Gun,slot);
        Check(Fire(w,t,kind),"Trigger denied: "+key);
        float damage=w.shots.Single().damage;
        Resolve(w);
        var hole=w.holes.SingleOrDefault();
        if (hole==null) return new Shot(range,speed,0,'-');
        Check(hole.ship==t.id && hole.loss==damage && t.lastHit==s.id,"Unmatched impact: "+key);
        return new Shot(range,speed,hole.loss,"BHSKDFA"[(int)hole.zone]);
    }

    static void Proximity() {
        var csv=Table("range","hull,weapon,moving,marked,nominal_m,min_m,max_m,mean_target_mps,n,hits,center_hits,loss_per_hit,loss_per_trigger,seed_order_zones");
        var groups=new Dictionary<(int kind,bool moving,bool mark,int range),List<Shot>>();
        foreach (int k in Enumerable.Range(0,Weapons.Length)) foreach (bool moving in new[]{false,true})
        foreach (bool mark in new[]{false,true}) foreach (int range in Ranges) {
            var group=new List<Shot>();
            groups.Add((k,moving,mark,range),group);
            foreach (int d in Fleet) {
                var shots=Enumerable.Range(0,Samples).Select(i=>Trial(i,d,k,range,moving,mark)).ToArray();
                group.AddRange(shots);
                var hits=shots.Where(s=>s.Hit).ToArray();
                string loss=hits.Length==0 ? "" : hits.Average(s=>s.Damage).ToString("F2");
                var zones=new string(shots.Select(s=>s.Zone).ToArray());
                csv.AppendLine($"{d:00},{Weapons[k]},{moving},{mark},{range},{shots.Min(s=>s.Distance):F3},{shots.Max(s=>s.Distance):F3},{shots.Average(s=>s.Speed):F3},{shots.Length},{hits.Length},{shots.Count(s=>s.Zone=='H')},{loss},{shots.Average(s=>s.Damage):F3},{zones}");
            }
        }
        var all=groups.Values.SelectMany(x=>x).ToArray();
        int count=Fleet.Length*Samples;
        Check(groups.Values.All(g=>g.Count==count),"Unequal range groups");
        Line("## Proximity: chance of any damage, not an assumed damage multiplier");
        Line();
        Line($"{all.Length:N0} fresh-world shots. {count} per cell (64 seeds × 4 matched hulls). Hull-centre lock, default aim, both sides, varying orbital positions and headings. Moving targets cross at {all.Where(s=>s.Speed>0).Min(s=>s.Speed):F1}–{all.Max(s=>s.Speed):F1} m/s. [Per-hull ranges, zones and damage](range.csv). Percentages are for this grid, not live-player odds.");
        Line();
        Line("|Weapon|Still 65 → 450 m|Crossing 65 / 150 / 300 / 450 m|450 m marked crossing|Near-only / far-only¹|Loss per hit|");
        Line("|---|---:|---:|---:|---:|---:|");
        int nearTotal=0,farTotal=0,markedTotal=0;
        for (int k=0; k<Weapons.Length; k++) {
            List<Shot> Shots(int distance,bool moving=true,bool mark=false) => groups[(k,moving,mark,distance)];
            string Rate(int distance,bool moving=true,bool mark=false) => $"{100.0*Shots(distance,moving,mark).Count(s=>s.Hit)/count:F1}%";
            var near=Shots(Ranges.First()); var far=Shots(Ranges.Last());
            var marked=Shots(Ranges.Last(),true,true);
            int nearOnly=near.Zip(far,(a,b)=>a.Hit&&!b.Hit).Count(x=>x);
            int farOnly=near.Zip(far,(a,b)=>!a.Hit&&b.Hit).Count(x=>x);
            var losses=groups.Where(p=>p.Key.kind==k).SelectMany(p=>p.Value).Where(x=>x.Hit).Select(x=>x.Damage).Distinct().ToArray();
            Check(losses.Length==1,$"{Weapons[k]}: damage per successful hit varies");
            Check(nearOnly>farOnly,$"{Weapons[k]}: no paired near advantage ({nearOnly}/{farOnly})");
            nearTotal+=near.Count(x=>x.Hit); farTotal+=far.Count(x=>x.Hit); markedTotal+=marked.Count(x=>x.Hit);
            Line($"|{Weapons[k]}|{Rate(65,false)} → {Rate(450,false)}|{Rate(65)} / {Rate(150)} / {Rate(300)} / {Rate(450)}|{Rate(450,true,true)}|{nearOnly} / {farOnly}|{losses[0]:F0}|");
        }
        int total=count*Weapons.Length;
        Check(markedTotal>farTotal,"No net spotter benefit at range");
        Line();
        Line($"¹ Same crossing, unmarked: 65 m hit and 450 m miss / the reverse. Combined {nearTotal}/{total} ({100.0*nearTotal/total:F1}%) → {farTotal}/{total} ({100.0*farTotal/total:F1}%); marked far {markedTotal}/{total} ({100.0*markedTotal/total:F1}%). Loss is the struck section’s value, not necessarily hull HP. No per-hit falloff observed.");
        Line();
        string Missile(bool moving,bool mark) => string.Join(" / ",Ranges.Where(r=>r>=300).Select(r=>groups[(1,moving,mark,r)].Count(s=>s.Hit)));
        Line($"Missile hits out of {count} at **300 / 350 / 400 / 450 m**: stationary {Missile(false,false)}; crossing {Missile(true,false)}; marked crossing {Missile(true,true)}. Spotting is not a guaranteed improvement for a given weapon or course.");
        Line();
    }
}
