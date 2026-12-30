using Solar;
using static Supply;

sealed partial class Voyage {
    // Expected job IDs use the original signing order. In particular, a held ore job is
    // personal work, not a second payment for the same rock on a rescue boat.
    void Work(Sailor[] crew,int iron,int gold,int prize=0) {
        foreach(var p in crew) {
            int expected=p.H.contract switch {1=>iron,2=>gold,3=>prize,_=>-1};
            Need(p.H.credits==250&&p.H.progress==expected,$"{p.Tag} wrong {p.H.contract} progress {p.H.progress} != {expected}");
            string status=expected>0?"dock to collect":"pending";
            p.Require(6,$"{Instruments.Contracts[p.H.contract]} • {status}",$"250 CR   /   {p.S.cargo+p.S.gold} IN HOLD");
        }
    }
    void ReturnLocked(Sailor captain,int? departure=null) {
        var ship=W.Find(captain.S.id);int started=departure??W.frame;
        int hostile=W.events.Last(e=>e.ship==ship.id&&(e.kind is "bullet" or "breach" or "laser"||
            e.kind=="ore"&&e.text.StartsWith("Captured "))).frame;
        int before=ship.cargo+ship.gold;
        if(departure==null)captain.Press("home");
        Until(()=>ship.nav==0&&V.Distance(ship.p,Orbit.Port())<=99,940,"missed combat return window");Sync();
        Need(ship.combat>0&&!ship.docked,"expected a live combat lock inside port");
        captain.Require(6,Closed);
        Need(captain.Panel(6).items.All(r=>r.key!="dock"),"Trade offered blocked dock");
        captain.Press("dock",Closed);
        Need(!ship.docked&&ship.cargo+ship.gold==before,"port denial unloaded the hold");
        int blocked=W.frame;
        Until(()=>ship.combat<=World.Dt,970,"cannot approach end of lock");
        Need(ship.combat>0,"missed last locked tick");
        captain.Press("dock",Closed);
        Need(!ship.docked&&ship.cargo+ship.gold==before,"late refusal sold cargo");
        Tick(1);int cleared=W.frame;
        Need(ship.combat==0&&cleared-hostile>=32*30&&cleared-hostile<=32*30+1,"combat lock diverged from 32 s by more than the float boundary tick");
        Sync();Wallets();
        Need(captain.G.Notice==""&&captain.Panel(6).items.Any(r=>r.key=="dock")&&W.DockBlock(Person(captain),ship)=="","O not restored on clearance");
        Console.WriteLine($"  {captain.Tag} return f{started}, inside 99m f{blocked}, two refusals, unlocked f{cleared} ({cleared-hostile} ticks), hold unchanged {before}");
    }
    void Sale(Sailor captain,Sailor[] crew,int cargo,int gold,params Sailor[] paidJobs) {
        var ship=W.Find(captain.S.id);
        int n=crew.Length,total=cargo+gold,rate=total/n,extra=total%n;
        Need(!ship.docked&&ship.cargo==cargo&&ship.gold==gold&&crew.All(p=>p.H.ship==ship.id&&p.H.credits==250),"wrong pre-sale crew, hold or wallet");
        Need(W.people.Where(h=>h.ship==ship.id&&!h.exiled&&!h.bot).Select(h=>h.id).SequenceEqual(crew.Select(p=>p.Id)),"unexpected recipient order");
        var ledger=Crew.ToDictionary(p=>p,p=>(p.H.credits,p.H.contract,p.H.progress));
        var last=W.events.Last().id;
        captain.Press("dock");Sync();Wallets();
        Need(ship.docked&&ship.cargo==0&&ship.gold==0&&ship.ammo==70&&ship.air==100&&ship.hull==100&&W.Leaks(ship)==0,"service left a hold, wound or shortage");
        var own=W.events.Where(e=>e.id>last&&e.ship==ship.id).ToArray();
        Need(own.Count(e=>e.kind=="dock"&&e.text=="Anchorage • repairs and supplies • +"+rate+" cr")==1,"missing base rate receipt");
        Need(own.Where(e=>e.kind=="buy"&&e.text=="Contract paid • 175 cr").Select(e=>e.who).Order().SequenceEqual(paidJobs.Select(p=>p.Id).Order()),"wrong named contract payments");
        Need(Crew.Except(crew).All(p=>ledger[p]==(p.H.credits,p.H.contract,p.H.progress)),"sale touched a different crew");
        string split=extra==0?$"Crew: {n} × {rate} cr":$"Crew: {extra}×{rate+1} + {n-extra}×{rate} cr";
        for(int i=0;i<n;i++) {
            var p=crew[i];int bonus=paidJobs.Contains(p)?175:0,share=rate+(i<extra?1:0);
            Need(p.H.credits==250+share+bonus&&p.H.contract==(bonus==0?ledger[p].contract:0)&&p.H.progress==0,$"{p.Tag} incorrect settlement");
            p.Require(6,$"{p.H.credits} CR   /   0 IN HOLD",bonus>0?"No contract":$"{Instruments.Contracts[p.H.contract]} • pending");
            p.Require(8,$"Deliveries 1 · Pay {share+bonus} cr",$"Last sale {total} cr · {n} crew",split,
                $"Your share {share} · Contract {bonus} cr",$"{Instruments.Ranks[p.H.rank]} · Contracts {(bonus==0?0:1)}","Service 2 · Repairs & supplies");
            p.Show();
        }
        Need(crew.Sum(p=>p.H.credits-250)==total+paidJobs.Length*175,"crew total diverged");
        Console.WriteLine($"  SOLD #{ship.id} {cargo} cargo + {gold} gold = {total}; {split}; +175 × {paidJobs.Length}");
    }
    void Redock(Sailor captain) {
        var before=Crew.ToDictionary(p=>p,p=>(p.H.credits,p.H.contract,p.H.progress));
        var crew=Crew.Where(p=>p.S.id==captain.S.id).ToArray();
        var receipts=crew.ToDictionary(p=>p,p=>p.Rows(8).Where(x=>!x.StartsWith("Service ")).ToArray());
        captain.Press("dock");Sync();Need(!captain.S.docked,"cannot cast off");
        int last=W.events.Last().id;
        captain.Press("dock");Sync();Wallets();
        Need(captain.S.docked&&Crew.All(p=>before[p]==(p.H.credits,p.H.contract,p.H.progress)),"redock changed a wallet or progress");
        Need(W.events.Where(e=>e.id>last&&e.ship==captain.S.id).Select(e=>e.text).SequenceEqual(new[]{"Anchorage • repairs and supplies • +0 cr"}),"extra settlement on redock");
        foreach(var p in crew) {
            var rows=p.Rows(8);
            Need(rows.Where(x=>!x.StartsWith("Service ")).SequenceEqual(receipts[p]),"replayed or lost a receipt");
            if(receipts[p].Any(x=>x.StartsWith("Your share ")))p.Require(8,"Service only · no payout");
        }
    }
    void EmptyReturn() {
        if(V.Distance(Merchant.p,Orbit.Port())>99) {
            M.Press("home");Until(()=>Merchant.nav==0&&V.Distance(Merchant.p,Orbit.Port())<=99,1000,"rescue return");Sync();
        }
        Need(Merchant.cargo+Merchant.gold==0&&Miners.All(p=>p.H.progress>0&&p.H.credits==250),"returned stolen goods, lost earned job or premature credit");
        M.Press("dock");Sync();Wallets();
        foreach(var p in Miners) {
            Need(p.H.credits==425&&p.H.progress==0&&p.H.contract==0,"rescue contract balance");
            p.Require(8,"Deliveries 0 · Pay 175 cr","Your share 0 · Contract 175 cr","Service 2 · Repairs & supplies");
            Need(!p.Rows(8).Any(row=>row.StartsWith("Last sale ")),"rescued sailors sold missing cargo");
            p.Show();
        }
        Redock(M);
    }
    void Finish(int haul,int contracts) {
        Wallets();
        Need(Crew.Sum(p=>p.H.credits-250)==haul+175*contracts,"match does not balance");
        Need(Crew.All(p=>!p.H.exiled&&p.S.docked&&p.H.mine==0&&p.H.progress==0&&p.H.hp==p.H.MaxHealth())&&
             W.ships.All(s=>s.cargo+s.gold==0)&&W.nodes.All(d=>d.owner==0&&d.progress==0)&&W.shots.Count==0,"dangling haul, worker, wounds or shot");
        Need(Host.Connections==peers.Count&&(!Host.Uncrewed||Host.Id==0&&Host.Self==null)&&W.people.Count==6&&W.people.All(p=>!p.bot),"changed roster");
        Need(peers.Values.All(p=>p.Frames==1+W.frame/3),"missed a scheduled guest snapshot");
        Console.WriteLine($"  FINAL f{W.frame}, {peers.Values.Sum(p=>p.Frames)} remote frames, {peers.Values.Sum(p=>p.Commands)} commands, {peers.Values.Sum(p=>p.Denials)} denied, wallets [{string.Join(",",Crew.Select(p=>p.H.credits))}]; net {haul} cargo + {contracts} jobs = {Crew.Sum(p=>p.H.credits-250)}, empty redocks +0");
    }
}
