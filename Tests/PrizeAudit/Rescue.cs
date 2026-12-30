using System.Linq;
using Solar;

static partial class Audit {
    static (World w, Ship a, Ship b) Bounty(int defenders,int fleetSize) {
        var w=new World(); var a=w.Launch(1,"Flag",2,3); var b=Nearby(w,a,2,defenders);
        Setup(w.Enlist(3,"Successor",a.id)!=null,"successor");
        for(int i=1;i<defenders;i++) Setup(w.Enlist(100+i,"Crew",b.id)!=null,"defender");
        while(w.ships.Count<fleetSize) Setup(w.Launch(20+w.ships.Count,"Other",2)!=null,"fleet fill");
        b.p=a.p+a.f*50; w.Populate(false);
        Do(w,1,"special",b.id,(int)Area.Drive); Ticks(w,15);
        Do(w,1,"board",b.id); Do(w,2,"yield"); Do(w,1,"execute",b.id);
        Setup(w.Player(2).exiled && w.Player(2).hp==0,"bounty must queue the defeated captain");
        return (w,a,b);
    }
    static void Recapture(World w,Ship b,Ship c,string settlement) {
        // A second gunner can turn the same hull over before the first crew's 8 s rescue.
        c.p=b.p-b.f*50+b.Right()*28;
        if(!Try(w,1,"appoint",b.id,3) || !Try(w,4,"special",b.id,(int)Area.Drive)) return;
        Ticks(w,15);
        Setup(b.mode==Mode.Drifting || b.protection>0,"second lance missed the drive");
        if(!Try(w,4,"board",b.id)) return;
        Do(w,3,"yield"); Try(w,4,settlement,b.id);
    }
    static void Rescue() {
        Test("rescue-last-slot",()=>{
            var (w,_,b)=Bounty(3,11); var captain=w.Player(2);
            bool appointed=Try(w,1,"appoint",b.id,3);
            bool joined=w.Launch(4,"New arrival",24)!=null;
            Ticks(w,120*30);
            Check(!captain.exiled && captain.hp>0 && w.ships.Count<=12,$"appointed={appointed}, new arrival={joined}; after 120s hp={captain.hp}, exiled={captain.exiled}, respawn={captain.respawn:F2}, ships={w.ships.Count}");
        });
        Test("rescue-then-accept",()=>{
            var (w,_,b)=Bounty(3,2); var c=Nearby(w,b,4); var captain=w.Player(2);
            Recapture(w,b,c,"accept");
            Ticks(w,40*30);
            bool canAct=Try(w,2,"room",(int)Room.Cabin);
            Check(!captain.exiled && captain.hp>0 && canAct,$"after quick recapture + accept: original captain hp={captain.hp}, exiled={captain.exiled}, can act={canAct}, now on second captor={captain.ship==c.id}");
        });
        Test("rescue-then-bounty",()=>{
            var (w,_,b)=Bounty(12,2); var c=Nearby(w,b,4);
            Recapture(w,b,c,"execute");
            Ticks(w,40*30);
            var first=w.Player(2); int largest=w.ships.Max(s=>w.Count(s.id));
            Check(largest<=12 && !first.exiled && first.rank==2 && w.Count(first.ship)==12,$"two bounties merged rescues: largest crew={largest}, first captain rank={first.rank}, first crew size={w.Count(first.ship)}");
        });
        Test("rescue-full-world",()=>{
            var (w,a,b)=Bounty(12,12); Ticks(w,10*30);
            var captain=w.Player(2);
            Check(!captain.exiled && captain.rank==2 && w.Count(captain.ship)==12 && w.ships.Count==12 && a.claims==1 && w.Find(b.id)==null,"full world did not recycle one prize for one crew");
        });
    }
}
