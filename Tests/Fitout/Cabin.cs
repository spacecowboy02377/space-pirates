using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static System.MathF;

static partial class Checks {
    static void Cabin(List<Fitting> cabin) {
        var high = cabin.Where(p=>Top(p)>.12f).ToList();
        var blocked = high.Where(p=>Abs(p.x)-Half(p).x<3.35f && Abs(p.z)-Half(p).z<16)
                          .Select(p=>p.tag).Distinct().ToArray();
        Require(blocked.Length==0,"raised obstacles in aisle or station approach: "+string.Join(", ",blocked));
        // The wall breach is clamped on the client; a broad regulator panel here hides the repair drone.
        foreach (int s in new[]{ -1,1 }) {
            var bank=high.Where(p=>p.x*s>3.35f).ToList();
            var hidden=bank.Where(p=>Over(p,4.2f*s,0,.27f) && p.y-Half(p).y<1.85f && Top(p)>.6f).Select(p=>p.tag).Distinct().ToArray();
            Require(hidden.Length==0,"amidships repair point visually covered by "+string.Join(", ",hidden));
            var tanks=bank.Where(p=>p.tag=="pressure bottle" && p.pipe && p.h>1 && p.h>2*p.w).ToList();
            Require(tanks.Count==6,"paired air flasks on each side");
            foreach (var vessel in tanks) {
                Require(bank.Any(p=>p.tag=="level glass" && p.glow>1 && Abs(p.x)<Abs(vessel.x) && p.z==vessel.z),"inboard level visible");
                Require(bank.Any(p=>p.tag=="valve" && p.z==vessel.z && Top(p)>Top(vessel)),"pressure takeoff");
            }
            Require(bank.Count(p=>p.tag=="gauge" && p.pipe && p.glow>0)>=3,"regulator dial per pair");
            Require(bank.Any(p=>p.tag=="supply" && p.pipe && Half(p).z>14 && Top(p)>2),"overhead supply run");
            Require(bank.Count(p=>p.tag=="lantern" && p.h>.27f && p.glow>1)>=4,"caged warm drop lamps");
            Require(bank.Count(p=>p.tag=="porthole" && p.pipe && Abs(p.bank)==90 && p.glow>.2f)>=6,"lit, rimmed portlights");
        }
        foreach (int s in new[]{-1,1}) Require(high.Any(p=>p.tag=="locking wheel" && p.z*s>16 && p.pipe && Half(p).z<.15f),"pressure door wheel");
        var planks=cabin.Where(p=>p.tag=="plank").ToList();
        Require(planks.All(p=>Abs(p.z)+Half(p).z<=17.45f && Top(p)==0),"boards extend past the cabin or above the floor");
        for (int row=-8; row<=8; row++) {
            var run=planks.Where(p=>Over(p,row*.49f,p.z,.015f)).OrderBy(p=>p.z).ToArray();
            Require(run.Length>0 && run.First().z-run.First().d/2<=-16 && run.Last().z+run.Last().d/2>=16 &&
                run.Zip(run.Skip(1),(a,b)=>b.z-a.z-(b.d+a.d)/2).All(gap=>gap<.041f),"planking gap");
        }
        Require(cabin.Sum(p=>p.pipe?64:12)<=27000,"cabin triangle budget");
    }
}
