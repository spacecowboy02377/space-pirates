using Solar;
using static Supply;

sealed partial class Voyage {
    void Cut(Sailor p,Deposit n,int value) {
        var ship=W.Find(p.S.id);int iron=ship.cargo,gold=ship.gold;
        p.Lock(n.id);p.Press("mine");
        Need(n.owner==ship.id&&Person(p).mine==n.id&&n.progress==0,"cut did not start from zero");
        Tick(n.duration*15);
        var hud=p.UI.View();
        Need(hud.activity==(n.gold?"Extract gold":"Extract iron")&&hud.fraction==.5f,"missing halfway receipt");
        Tick(n.duration*15-1);
        Need(n.owner==ship.id&&n.progress>0&&ship.cargo==iron&&ship.gold==gold,"cut paid early");
        Tick(1);
        Need(n.owner==0&&n.progress==0&&n.cool==90&&p.H.mine==0&&ship.cargo==iron+(n.gold?0:value)&&ship.gold==gold+(n.gold?value:0),"paid wrong commodity, value or timing");
        Console.WriteLine($"  {p.Tag} #{n.id} {(n.gold?"gold":"iron")} {n.duration}s completed f{W.frame}, +{value} to hold");
    }
    void MixedHold() {
        Start(new[]{1,2,1},new[]{3,1,2});
        var longIron=Node(60);var shortIron=Node(40);var gold=Node(50);var contested=Node(30);
        Plot(M,longIron);Plot(R,shortIron);Arrive(longIron,M);Arrive(shortIron,R);
        Cut(Miners[1],longIron,299);
        Work(Miners,1,0);Work(Raiders,0,0);
        Plot(M,gold);Cut(Raiders[2],shortIron,213);
        Arrive(gold,M);Cut(Miners[2],gold,314);Work(Miners,1,1);Work(Raiders,1,0);
        Plot(M,contested);Plot(R,contested);Arrive(contested,M,R);
        Relay(contested);Work(Miners,2,1);Work(Raiders,1,0);Wallets();
        foreach(var p in Miners)p.Require(8,"Mined: Iron 469 · Gold 314 cr","Deliveries 0 · Pay 0 cr");
        foreach(var p in Raiders)p.Require(8,"Mined: Iron 213 · Gold 0 cr","Deliveries 0 · Pay 0 cr");
        Need(Merchant.cargo==469&&Merchant.gold==314&&Attacker.cargo==213&&Attacker.gold==0,"mixed haul mismatch");
    }
    public void Plunder(string outcome,bool itemise=false) {
        MixedHold();var target=Merchant;
        var combined=new Instruments(R.G);combined.View();
        Attack(outcome=="split");
        if(outcome=="split") {
            // Floors are per commodity, not floor((iron + bonus + gold) / 4).
            Need(Attacker.cargo==213+(469+105)/4&&Attacker.gold==314/4&&target.cargo+target.gold==0&&Attacker.claims==1,"mixed salvage did not preserve the two separate floors");
            Work(Raiders,1,0);
            foreach(var p in Raiders)p.Require(8,"Crew claims 1 · Salvage 1","Crew: Captures 0 · Bounties 0");
            var atSea=Raiders.Select(p=>p.Rows(8)).ToArray();
            ReturnLocked(R);Sale(R,Raiders,356,78,Raiders[1]);
            // This extra observer renders the split and sale together: the hold delta is unknowable.
            combined.View();combined.Press("tab:8");var sparse=combined.View().items.Select(i=>i.text).ToArray();
            Need(sparse.Any(t=>t.Contains("Salvage 1"))&&!sparse.Any(t=>t.StartsWith("Salvage:")),"sparse view invented a haul");
            Redock(R);
            Miners[1].Press("relaunch");Sync();
            Need(Merchant!=target&&!Merchant.Lost(),"no replacement");
            EmptyReturn();Finish(434,4);
            if(itemise) {
                const string line="Salvage: Cargo 143 · Gold 78 cr";
                Need(atSea.All(rows=>rows.Count(s=>s==line)==1),"salvage count but missing amounts: "+string.Join(" | ",atSea[0]));
                foreach(var p in Raiders)p.Require(8,line);
                Need(sparse.Contains("Salvage · haul not itemised"),"no fallback on sparse receipt");
            }
            return;
        }
        R.Press("board");Sync();
        Need(Person(R).aboard==target.id&&M.Panel(5).items.Any(r=>r.key=="yield"),"not boarded");
        M.Press("yield");Sync();
        Need(target.mode==Mode.Surrendered&&R.Panel(5).items.Any(r=>r.key==outcome),"missing terms");
        R.Press(outcome);Sync();
        bool spare=outcome=="accept";
        int bounty=spare?0:45,cargo=213+469+105+bounty;
        Need(target.mode==Mode.Prize&&target.settled&&target.grantor==Attacker.id&&target.cargo+target.gold==0&&
             Attacker.cargo==cargo&&Attacker.gold==314&&Attacker.claims==1,"wrong prize, bounty or original cargo");
        R.Press("execute","Board a surrendered ship • combined crew limit 12");Sync();
        Need(Attacker.claims==1&&Attacker.cargo==cargo&&Attacker.gold==314&&Crew.All(p=>p.H.credits==250),"duplicate transfer");
        Work(Raiders,1,0,1);
        foreach(var p in Raiders)p.Require(8,"Mined: Iron 213 · Gold 0 cr",$"Capture +{469+314+105+bounty} cr to hold",
            "Loot: Iron 469 · Gold 314 cr",$"Prize 105 · Bounty {bounty} cr","Crew claims 1 · Salvage 0",
            $"Crew: Captures 1 · Bounties {(spare?0:1)}","Deliveries 0 · Pay 0 cr");
        Need(Miners.All(p=>spare?p.H.ship==Attacker.id&&p.H.rank==0:p.H.exiled&&p.H.ship==target.id),"wrong crew outcome");
        ReturnLocked(R);
        foreach(var p in Miners)p.Require(8,"Taken 1×: guard the captain.","Mined: Iron 469 · Gold 314 cr","Crew claims 0 · Salvage 0","Crew: Captures 0 · Bounties 0");
        if(spare) {
            Sale(R,Crew,cargo,314,M,Miners[1],Miners[2],R,Raiders[1]);Redock(R);
        } else {
            Need(Miners.All(p=>!p.H.exiled&&p.S.id==Merchant.id)&&Merchant!=target,"rescue not grouped");
            Sale(R,Raiders,cargo,314,R,Raiders[1]);Redock(R);EmptyReturn();
        }
        Finish(cargo+314,5);
    }
}
