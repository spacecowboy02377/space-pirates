using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static System.MathF;

static partial class Checks {
    static void Weather(List<Fitting> deck) {
        var world = new World(); var ship = world.Launch(1,"Rook",5); var hand = world.Player(1);
        Require(world.Station(hand,ship,(int)Room.Deck,0), "cannot board weather deck");
        var pads = deck.Where(p => p.tag == "lookout pedestal").ToList();
        var seen = new HashSet<int>();
        foreach (var pad in pads) {
            hand.x=pad.x; hand.z=pad.z;
            var point = world.Nearby(hand,ship);
            Require(point.type == Touch.Watch && point.at.x == pad.x && point.at.z == pad.z, "lookout must centre on landing");
            seen.Add(point.slot);
            var marks = deck.Where(p => p.tag=="station id" && Over(pad,p.x,p.z)).ToList();
            Require(marks.Count == point.slot+1 && marks.All(p => p.glow>1 && p.d>.25f && p.w>=.05f), "numbered amber lookout" + point.slot);
        }
        Require(pads.Count == 4 && seen.Count == 4, "all four station prompts");
        // Query the production movement clamp, including the bow taper, at the widest edge of each fitting.
        bool Impedes(Fitting p) {
            var e = Half(p);
            if (p.y+e.y <= 2.12f || p.z+e.z < -9.2f || p.z-e.z > 15.4f) return false;
            hand.x=9; hand.z=p.z-e.z; world.Walk(hand,ship);
            return Abs(p.x)-e.x < hand.x - .001f;
        }
        var blocked = deck.Where(Impedes).Select(o=>o.tag).Distinct().ToArray();
        Require(blocked.Length==0,"raised hardware inside walk/patch envelope: "+string.Join(", ",blocked));
        Require(deck.All(p => p.y-Half(p).y >= 1.98f),"deck fittings penetrate the hull");
        var sockets=deck.Where(p => p.tag=="socket").ToList();
        Require(sockets.Count==4,"four service sockets");
        foreach (var p in sockets) {
            Require(Abs(p.x)==2.61f && (p.z==5.86f || p.z== -6.36f),"service socket drift");
            Require(deck.Count(o => o.tag=="socket jaw" && Over(p,o.x,o.z) && o.surface=="gold")>=3,"socket needs visible mechanical jaws");
        }
        foreach (int side in new[]{-1,1}) {
            var edge=deck.Where(o => side*o.x>2 && o.y>2).ToList();
            Require(edge.Any(p => p.tag=="lantern" && p.z>10 && p.glow>1),"bow goes dark after the rigging ends");
            Require(edge.Count(p => p.tag=="lantern" && p.h>.21f && p.glow>1)>=4,"practical deck lamps");
            var turns=edge.Where(p => p.tag=="hawser" && p.surface=="cloth").ToList();
            Require(turns.Count>=18 && turns.Select(p => (int)p.yaw).Distinct().Count()>=8,"wound line needs visible changes of course");
            Require(edge.Any(p => p.tag=="cleat hitch" && p.surface=="cloth"),"cleat missing tie-off");
            Require(edge.Any(p => p.tag=="cargo net" && p.bank != 0) && edge.Any(p => p.tag=="dunnage" && p.surface=="wood"),"cargo needs criss-cross lashing on timber skids");
        }
        var lamps=deck.Where(p=>p.tag=="lamp stand");
        var bundles=deck.Where(p=>p.tag=="dunnage");
        Require(lamps.All(p=>bundles.All(b=>!Over(b,p.x,p.z,.23f))),"cargo cuts into a lamp post");
        foreach (int side in new[]{-1,1}) {
            var falls=deck.Where(p=>p.tag=="fall" && side*p.x>0).ToList();
            Require(falls.All(p=>side*p.x-Half(p).x>2.95f),"fall cuts back through the centre of its coil");
        }
        var bow = deck.Where(p=>p.z-Half(p).z>15.4f && p.z+Half(p).z<18.1f).ToList();
        Require(bow.Count(p=>p.tag=="fairlead" && p.surface=="gold")==2 && bow.Count(p=>p.tag=="towline" && p.surface=="cloth")>=4,
            "the towing bridle should terminate clear of the bow landing");
        // The rear watch is physically behind its walk-up pad. Check the actual post,
        // not the pedestal in front of the wheel or the compass at the hatch.
        var seat=World.Seat(Room.Lookout,1);
        var stern=deck.Where(p=>p.z<seat.z+3.5f).ToArray();
        Require(stern.Length>0&&stern.All(p=>Top(p)<=seat.y+.10f),"aft instrument missing or penetrates suit");
        foreach(int side in new[]{-1,1}){
            Require(stern.Any(p=>p.glow>1&&side*(p.x-seat.x)>.9f&&Abs(p.z-seat.z)<.2f),"no luminous rail either side of stern watch");
            Require(stern.Any(p=>p.glow>1&&side*(p.z-seat.z)>.9f&&Abs(p.x-seat.x)<.2f),"no luminous fore/aft bearings");
        }
        Require(stern.All(p=>!Over(p,seat.x,seat.z,.58f)),"instrument obscured by the officer");
        Require(deck.Sum(p=>p.pipe?64:12)<=10500, "exposed geometry exceeds triangle budget");
    }
}
