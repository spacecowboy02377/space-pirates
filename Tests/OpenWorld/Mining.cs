using System;
using System.Linq;
using Solar;

sealed partial class Voyage
{
    bool InRange(int id, Deposit n) => V.Distance(Vessel(id).p,n.p)<=54 && Vessel(id).v.Length()<=8;
    void Mine(int id, Deposit n)
    {
        Do("course",n.id,id:id);
        Until(()=>InRange(id,n),160,"mining range");
        Do("mine",n.id,id:id);
        Until(()=>n.cool>0, n.duration+1, "cut completion");
    }
    // A dozen live captains: eleven drain every gold deposit at once, then #12 signs up.
    void GoldRush()
    {
        var gold=W.nodes.Where(n=>n.gold).ToArray();
        Require(gold.Length==11, "gold distribution changed");
        int[] ids=new int[gold.Length]; ids[0]=1;
        for (int i=1;i<ids.Length;i++) { ids[i]=Join(0); Require(ids[i]>0, "miner denied"); }
        for (int i=0;i<ids.Length;i++) Do("course", gold[i].id,id:ids[i]);
        Until(()=>Enumerable.Range(0,ids.Length).All(i=>InRange(ids[i],gold[i])),180,"all gold positions");
        int start=W.frame, duration=gold.Max(n=>n.duration);
        foreach (int i in Enumerable.Range(0,ids.Length).OrderByDescending(i=>gold[i].duration))
        {
            Advance(start+(duration-gold[i].duration)*Hz-W.frame);
            Do("mine",gold[i].id,id:ids[i]);
        }
        Until(()=>gold.All(n=>n.cool>0),duration+1,"simultaneous scarcity");
        int gone=W.frame;
        Log($"gold free=0/{gold.Length}, iron free={W.nodes.Count(n=>!n.gold && n.cool==0 && n.owner==0)}, min recharge={gold.Min(n=>n.cool):F1}s");
        foreach(int id in ids) Do("course",-1,id:id);
        int late=Join(0,24);
        Require(late>0 && W.ships.Count==12, "twelfth launch failed");
        Home(late); Factor(late); Do("quest",2,id:late); Do("dock",id:late);
        Require(gold.All(n=>n.cool>0 && !W.Destination(Vessel(late),n.id,out _,out _)),"no dry period for late captain");
        Until(()=>gold.All(n=>n.cool==0),92,"gold replenishment");
        int elapsed=W.frame-gone;
        var g=gold.OrderBy(n=>V.Distance(n.p,Vessel(late).p)).First();
        Log($"all gold returned after {elapsed} ticks; newcomer #{late} plots to #{g.id}");
        var h=W.Player(late); int old=h.credits;
        Mine(late,g);
        Home(late);
        Check(elapsed<=91*Hz && h.contract==0 && h.credits-old==g.worth+175,
              "Late gold contract pays after complete depletion", $"deposit value={g.worth}, wallet change={h.credits-old}, contract={h.contract}, hulls={W.ships.Count}");
        Finish();
    }
    void Trade()
    {
        int mate=Join(-1);
        Require(mate>0 && W.Player(mate).rank==1,"boarding officer missing");
        TakeRaiders(mate);
        Home();
        // A lost flagship also costs it any unstaffed prizes. Bring the actual remaining
        // fleet to six with independent human launches, not manufactured replacements.
        Advance(32*Hz);
        Do("dock");
        int arrivals=6-W.ships.Count;
        Log($"post-repair hulls={W.ships.Count}, independent arrivals={arrivals}");
        for (int i=0;i<arrivals;i++) Duel(Join(0),"accept");
        Home();
        Require(W.ships.Count==6 && W.people.Count(p=>!p.bot && p.ship==H.ship)==2+arrivals,"merged crews");
        Log($"Six hulls, {2+arrivals} players on one ship, no disconnects. Alternating deposit runs begin.");
        int Wallet()=>W.people.Where(p=>!p.bot).Sum(p=>p.credits);
        int old=Wallet(),expected=0,start=W.frame,cycles=0;
        var iron=W.nodes.First(n=>!n.gold);
        var gold=W.nodes.First(n=>n.gold);
        // No session events or vacancies during this long block. Avoid encoding 10 snapshots
        // per second for clients without renderers. The independent replay uses the same ticks.
        worldOnly=true;
        const int runs=252;
        for(int i=0;i<runs;i++)
        {
            var n=i%2==0?iron:gold;
            Factor(); Do("quest",n.gold?2:1); Do("dock");
            Until(()=>n.cool==0,92,"ore refresh");
            Do("course",n.id);
            Until(()=>InRange(1,n),160,"mining range");
            Do("mine",n.id,id:mate);
            Until(()=>n.cool>0,n.duration+1,"crew extraction");
            Require(H.progress==1 && S.gold+S.cargo==n.worth,"wrong extraction");
            Home(); expected+=n.worth+175;
            Require(Wallet()-old==expected && H.contract==0,"wrong delivery");
            cycles++;
            if(cycles%63==0) Log($"{cycles} deliveries, crew earnings={Wallet()-old}, rivals now={RivalCount}");
        }
        worldOnly=false;
        Check(cycles==runs && expected==Wallet()-old, "Post-capture iron and gold repeat and settle", $"{cycles} contracts on two deposits, +{expected} credits in {(W.frame-start)/Hz}s");
        Check(tradePeak>0,"Raid repopulates during active trade",$"peak chart rivals over {W.frame-start} ticks={tradePeak}, hulls={W.ships.Count}");
        EmptyContract(120);
        Finish();
    }
}
