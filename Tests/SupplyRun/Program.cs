using Solar;
using System.Globalization;
using System.Text;
using static Supply;

static class Supply {
    public static void Need(bool ok,string why) { if(!ok)throw new InvalidOperationException(why); }
    public static int Main(string[] args) {
        Console.OutputEncoding=Encoding.UTF8;
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        bool itemise=args.Contains("--itemise");
        args=args.Where(a=>a!="--itemise").ToArray();
        var cases=new Dictionary<string,Action>{
            ["fast-port"]=()=>new Voyage(false).FastPort(true),
            ["paced-port"]=()=>new Voyage(false).FastPort(false),
            ["harbour-port"]=()=>new Voyage(true).FastPort(false,true),
            ["harbour-bounty"]=()=>new Voyage(true).Plunder("execute"),
            ["host-accept"]=()=>new Voyage(false).Plunder("accept"),
            ["harbour-split"]=()=>new Voyage(true).Plunder("split",itemise),
            ["harbour-retreat"]=()=>new Voyage(true).Retreat(false),
            ["host-retreat"]=()=>new Voyage(false).Retreat(true)
        };
        var names=args.Length==0?cases.Keys.ToArray():args.Distinct().ToArray();
        int failed=0;
        foreach(var name in names) {
            Console.WriteLine("RUN "+name);
            try {cases[name]();Console.WriteLine("PASS "+name);}
            catch(Exception ex) { Console.WriteLine($"FAIL {name}: {ex}");failed++; }
        }
        Console.WriteLine($"{names.Length} voyages: {names.Length-failed} passed, {failed} failed");
        return failed==0?0:1;
    }
}

sealed partial class Voyage {
    const string Closed="Port closed until combat ends";
    const string Claimed="Already claimed by another crew • N for fresh ore";
    public void FastPort(bool tight,bool sparse=false) {
        Start(new[]{1,1,2},new[]{3,2,1});
        var seam=Node(10);
        Plot(M,seam);Plot(R,seam);Arrive(seam,M,R);
        Relay(seam);
        Need(Merchant.cargo==84&&Merchant.gold==0&&Person(M).progress==1&&Person(Miners[1]).progress==1&&Person(Miners[2]).progress==0,"bad initial iron");
        Attack(true);
        Need(Attacker.cargo==(84+105)/4&&Attacker.gold==0&&Person(R).progress==0,"wrong quarter salvage or prize quest");
        var wreck=Merchant;
        Until(()=>wreck.wreck<=25,160,"relaunch unavailable");Sync();
        // Tight: host presses O immediately after a crew relaunch, before the next broadcast.
        // Sparse: all packets delivered, but one guest paints only the latest of two frames.
        if(sparse)Miners[1].Coalesce=true;
        int edge=W.frame;Miners[1].Press("relaunch");
        Need(Merchant!=wreck&&!Merchant.Lost()&&Merchant.cargo+Merchant.gold==0,"lost hull reused");
        if(!tight) Sync();
        M.Press("dock");
        int dock=W.frame;Sync();Wallets();
        Need(Merchant.docked&&M.H.credits==425&&Miners[1].H.credits==425&&Miners[2].H.credits==250&&Miners[2].H.contract==2,"wrong wallet after empty return");
        Console.WriteLine($"  Wreck #{wreck.id} -> #{Merchant.id} relaunch f{edge}, dock f{dock}, visible f{W.frame}, coalesced mate UI={sparse}, salvage={Attacker.cargo}; authority paid two iron contracts, no ore");
        foreach(var p in Miners)p.Show();
        ReturnLocked(R);Sale(R,Raiders,47,0);Redock(R);
        var initial=Miners.Select(p=>p.Rows(8)).ToArray();
        Redock(M);Finish(47,2);
        for(int i=0;i<3;i++)Need(initial[i].Contains("Service 2 · Repairs & supplies")&&initial[i].Contains($"Deliveries 0 · Pay {(i==2?0:175)} cr"),$"{Miners[i].Tag} paid wallet {Miners[i].H.credits} but lost the port receipt: {string.Join(" | ",initial[i])}");
        foreach(var p in Miners.Take(2))p.Require(8,"Deliveries 0 · Pay 175 cr","Your share 0 · Contract 175 cr","Service 3 · Repairs & supplies","Mined: Iron 84 · Gold 0 cr","Ships lost 1 · Times down 0");
        Miners[2].Require(8,"Deliveries 0 · Pay 0 cr","Service 3 · Repairs & supplies");
    }
    void Relay(Deposit n) {
        var start=Miners[1];var second=Miners[2];var rival=Raiders[1];
        foreach(var p in new[]{start,second,rival})p.Lock(n.id);
        start.Press("mine");rival.Press("mine",Claimed);
        int begin=W.frame;Tick(90);
        Need(n.owner==Merchant.id&&n.progress==3&&Person(rival).mine==0,"challenger displaced the cutter");
        rival.Require(6,Claimed);
        second.Press("mine");Tick(30);start.Press("mine");Sync();
        Need(start.H.mine==0&&second.H.mine==n.id&&n.owner==Merchant.id&&second.UI.View().activity=="Extract iron","relay dropped the cutter");
        int before=Merchant.cargo;Tick(begin+30*n.duration-W.frame-1);
        Need(Merchant.cargo==before&&n.owner==Merchant.id&&n.cool==0,"relay paid early");Tick(1);
        Need(n.owner==0&&n.progress==0&&n.cool==90&&Merchant.cargo==before+n.worth&&Crew.All(p=>p.H.mine==0&&p.H.credits==250),"relay did not pay exactly one cut");
        Console.WriteLine($"  Relay #{n.id} iron {n.worth} after {W.frame-begin} ticks, {rival.Tag} denied, {start.Tag} -> {second.Tag}");
    }
    void Attack(bool sink) {
        foreach(var p in Raiders)p.Lock(Merchant.id);
        Raiders[1].Press("look:0");Raiders[2].Press("look:1");Sync();
        Need(V.Distance(Attacker.p,Merchant.p)<64&&Merchant.protection==0&&Attacker.protection==0,"not in boarding range");
        R.Press("primary");
        Until(()=>W.shots.Count==0,30,"lance in flight");Sync();
        Need(Merchant.hull<100&&Merchant.combat>0,"missed storm lance");
        int shots=1;
        for(int wave=0;wave<8&&!Merchant.Lost()&&(sink||Merchant.mode==Mode.Sailing);wave++) {
            Until(()=>Raiders.Skip(1).All(p=>W.PostDelay(Attacker,Person(p))==0),40,"lookout cooldown");Sync();
            foreach(var p in Raiders.Skip(1)) {p.Press("primary");shots++;}
            // The second lookout's round may outlive a split and coast to its range limit.
            Until(()=>W.shots.Count==0,65,"round in flight");Sync();
        }
        Console.WriteLine($"  {shots} live rounds: {Merchant.mode} hull={Merchant.hull}, attacker holds {Attacker.cargo}+{Attacker.gold}, claims={Attacker.claims}");
        Need(Merchant.mode==(sink?Mode.Split:Mode.Drifting),"wrong battle outcome");
        Wallets();
    }
}
