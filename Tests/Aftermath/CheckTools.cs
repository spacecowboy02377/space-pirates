// Only linked into the private NativeLifetime recorder. Inspect the actual
// first-frame Impacts objects, not just the underlying SailDamage anchors.
using System;
using System.Linq;
using UnityEngine;
using static Contract;
namespace Solar {
    public sealed partial class OrbitalStage {
        internal static int toolChecks;
        internal static float toolWorst;
        internal static void StartTools(World w,Ship[] others){
            foreach(var target in others){
                var hand=w.people.First(p=>p.ship==target.id);hand.room=Room.Deck;
                var b=w.holes.Single(t=>t.ship==target.id&&t.zone==Area.ForeSail);
                Require(w.Patch(hand,b.id),"Could not activate exterior tool");
            }
        }
        internal void CheckTools(World w){
            foreach(var b in w.holes.Where(b=>b.worker!=0&&b.zone==Area.ForeSail)){
                var boat=fleet[b.ship];var item=wounds[b.id];
                Require(item.activeInHierarchy&&item.transform.GetChild(2).gameObject.activeInHierarchy,"Missing in-progress tool");
                var error=Vector3.Distance(item.transform.position,boat.root.TransformPoint(boat.Wound(b)));
                Require(error<.001f,"Marker still uses the prior tier");
                toolWorst=Math.Max(error,toolWorst);toolChecks++;
            }
        }
    }
}
