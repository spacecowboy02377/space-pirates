using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static System.MathF;

static partial class Checks {
    static void Broadside(List<Fitting> cabin) {
        var world = new World(); var ship = world.Launch(1,"Rook",10); var hand = world.Player(1);
        Require(world.Station(hand,ship,(int)Room.Cabin,0), "cannot board cabin");
        var pads = cabin.Where(p => p.tag=="station pad").ToList();
        Require(pads.Count == 8,"missing gun pads");
        var blocked = new HashSet<string>();
        for (int i=0; i<8; i++) {
            var seat = World.Seat(Room.Gun,i); var side = Sign(seat.x);
            var pad = pads.Single(p => Over(p,seat.x,seat.z));
            hand.x=pad.x; hand.z=pad.z;
            var prompt = world.Nearby(hand,ship);
            Require(prompt.type==Touch.Battery && prompt.slot==i && pad.x==side*2.78f && pad.z==seat.z,"gun pad not over use point "+i);
            var bay = cabin.Where(p => side*p.x > 2 && Abs(p.z-pad.z)<1.49f).ToList();
            var gun = bay.Single(p => p.tag=="battery");
            Require(gun.pipe && Abs(gun.bank)==90 && gun.h>=1.2f && gun.z==seat.z,"horizontal barrel "+i);
            var bars = bay.Where(p => p.tag=="battery stripes").ToList();
            Require(bars.Count==i/2+1 && bars.All(p => p.w>=.48f && p.d>=.086f && p.glow>1 && Over(pad,p.x,p.z)),"tactile battery ID "+i);
            foreach (var bar in bars) {
                int red=Convert.ToInt32(bar.hex.Substring(0,2),16), green=Convert.ToInt32(bar.hex.Substring(2,2),16);
                Require((green-red)*side>90 && bar.hex==bay.Single(p=>p.tag=="sight").hex,"port/starboard sight "+i);
            }
            foreach (var p in bay.Where(p=>Top(p)>.12f && Over(p,seat.x,seat.z,.77f))) blocked.Add(p.tag);
            Require(bay.Count(p=>p.tag=="barrel band" && p.pipe && Abs(p.bank)==90 && p.w>gun.w)>=2,"visible barrel hoops "+i);
            Require(bay.Any(p=>p.tag=="rammer" && p.surface=="wood" && p.w>.8f && Abs(p.z-gun.z)>.65f),"rammer not stowed clear of cannon "+i);
            Require(bay.Count(p=>p.tag=="breeching rope" && p.surface=="cloth" && p.bank!=0)>=2,"recoil lashings "+i);
        }
        // The narrow bays between pairs hold the gunner's loose equipment, never a new station.
        foreach (float z in new[]{-5f,7f}) {
            var tools=cabin.Where(p=>Abs(p.z-z)<1.12f && Abs(p.x)>3.7f && Top(p)<1.05f).ToList();
            Require(tools.Count(p=>p.tag=="charge" && p.pipe)>=3,"ready rack in the gun bay");
            Require(tools.Any(p=>p.tag=="spanner" && p.w>.49f && p.surface=="metal"),"tool beside the ready rack");
            Require(tools.Where(p=>p.tag=="charge" || p.tag=="spanner").Select(p=>Sign(p.x)).Distinct().Count()==2,"equipment must clear the crossing");
        }
        Require(blocked.Count==0,"crew clipping gun hardware: "+string.Join(", ",blocked));
    }
}
