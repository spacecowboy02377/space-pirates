using Solar;

static partial class Pay {
    static readonly int[] Price={155,110,135,165,85,100,120};
    static void Visit(Match m,int stall) {
        foreach(var g in m.Team) m.Press(g,"market");
        void Walk(int x,int z) {
            foreach(var g in m.Team) m.Order(g,"move",x:x,z:z);
            m.Tick(12);
        }
        Walk(0,1);
        if(stall!=1) for(int k=0;k<3;k++) Walk(stall-1,0);
        foreach(var g in m.Team) {
            m.Order(g,"move");
            Check(World.Vendor(g.Self)==stall && World.Vendor(m.Hand(g))==stall,"missed stall "+stall);
        }
    }
    static void SignAndSail(Match m,int quest) {
        if(!m.S.docked) { m.Press(m.Host,"dock"); m.Sync(); }
        Visit(m,2);
        foreach(var g in m.Team) {
            m.Press(g,"quest:"+quest);
            m.Press(g,"quest:"+quest,false);
            Check(m.Hand(g).contract==quest && m.Hand(g).progress==0,"wrong contract");
        }
        m.Press(m.Host,"dock"); m.Sync();
        Check(!m.S.docked && m.Team.All(g=>g.Self.contract==quest),"failed to cast off with contracts");
    }
    static void Buy(Match m,int index,int item,string block="") {
        var buyer=m.Team[index]; bool ok=block=="";
        int[] before=m.Team.Select(p=>p.Self.credits).ToArray();
        var levels=m.Team.Select(g=>World.Level(g.Self,g.Vessel,item)).ToArray();
        Check(World.PurchaseBlock(buyer.State,buyer.Self,buyer.Vessel,item)==block,"unexpected funding/rank gate for #"+buyer.Id);
        m.Press(buyer,"buy:"+item,ok); m.Sync(); m.CompareWallets();
        for(int i=0;i<m.Team.Count;i++) {
            var g=m.Team[i];
            Check(g.Self.credits==before[i]-(i==index && ok?Price[item]:0) && g.Self.credits>=0,"wrong debit");
            Check(World.Level(g.Self,g.Vessel,item)==levels[i]+(ok && (i==index || item<4)?1:0),"wrong upgrade owner");
        }
    }
    static int Fit(Match m) {
        int n=m.Team.Count;
        Visit(m,0);
        Buy(m,0,3); Buy(m,1,3);
        // Fixed feasible baskets, not an optimisation search. Only the first fitter and captain
        // can contribute the rest of their initial purses on this hull.
        if(n<6) {
            Buy(m,0,3); Buy(m,1,2); Buy(m,2,1); Buy(m,2,1);
            Buy(m,2,1,"Earn at sea");
            if(n==4) Buy(m,3,2);
        } else {
            Buy(m,0,2); Buy(m,1,1); Buy(m,2,3); Buy(m,3,2); Buy(m,4,1); Buy(m,5,1);
            Check(m.S.crawl && m.S.rig==3 && m.S.level==3 && m.S.plates==3,"full earned refit missing");
            foreach(int item in new[]{0,1,2,3}) Buy(m,n-1,item,"Fitted");
        }
        int value=Enumerable.Range(0,4).Sum(i=>World.Level(m.Host.Self,m.S,i)*Price[i]);
        Visit(m,1);
        Buy(m,2,6); Buy(m,2,6); Buy(m,2,4,"Need 85 cr");
        if(n>=4) { Buy(m,3,6,"Officer only"); Buy(m,3,4); }
        return value;
    }
    static void Cut(Match m,Deposit node,int miners) {
        m.Order(m.Host,"course",node.id);
        m.Until(()=>m.S.nav==0 && m.S.v.Length()<4,1800,"pilot never settled at the deposit");
        m.Sync();
        foreach(var g in m.Team.TakeLast(miners)) {
            m.UI(g).Press("target:"+node.id); m.Press(g,"mine");
        }
        Check(m.Team.Count(g=>m.Hand(g).mine==node.id)==miners,"missing miner");
        m.Tick(node.duration*30-1);
        Check(node.owner==m.S.id && m.S.cargo+m.S.gold==0,"stacking hands shortened extraction");
        m.Tick(1);
        Check(node.cool>0 && m.S.cargo+m.S.gold==node.worth && m.Team.All(g=>m.Hand(g).mine==0),"cut lost, repeated or unfinished");
        m.Press(m.Host,"home");
        m.Until(()=>m.S.nav==0 && V.Distance(m.S.p,Orbit.Port())<=99,1800,"failed to reach port"); m.Sync();
    }
    static void Gold(int n) {
        var m=new Match(n);
        m.Press(m.Host,"dock"); m.Sync(); Visit(m,0);
        Buy(m,1,0); Buy(m,0,2);
        for(int i=2;i<n;i++) Buy(m,i,1,"Earn at sea");
        m.Tick(3*(12-n)); // match departure time and wind after the per-buyer snapshot checks
        Check(m.Team.Sum(g=>250-g.Self.credits)==290,"wrong sign-on spend");
        SignAndSail(m,2);
        int frame=m.W.frame;
        var gold=m.W.nodes.First(d=>d.gold);
        Check(gold.worth==185 && gold.duration==20,"unexpected belt");
        Cut(m,gold,n);
        Check(m.Team.Select((g,i)=>g.Self.credits==(i==0?115:i==1?95:250)).All(ok=>ok),"paid before delivery");
        var shares=Bank(m,0,185,2);
        int earned=m.Team.Sum(g=>g.Self.credits-250)+290,trip=m.W.frame-frame;
        Check(earned==185+175*n,"wrong gold revenue");
        int hull=Fit(m);
        int gear=m.Team.Sum(g=>g.Self.kit*85+g.Self.blade*100+g.Self.gun*120);
        Check(m.Team.Sum(g=>g.Self.credits)+hull+gear==250*n+earned,"shipwright/armourer value leaked");
        for(int i=0;i<n;i++) m.Expect(m.Team[i],"Mined: Iron 0 · Gold 185 cr",$"Deliveries 1 · Pay {shares[i]+175} cr");
        Redock(m);
        Console.WriteLine($"  gold n={n} miners={n} cut={gold.duration*30}t trip={trip}t shares={Vector(shares)} contracts={175*n} earned={earned} hull={hull}/1385 gear={gear} cash={Vector(m.Team.Select(g=>g.Self.credits))}");
    }

    static void Raid(int n) {
        var m=new Match(n,raid:true);
        SignAndSail(m,3);
        var target=m.W.ships[1];
        Check(target.ai && target.cargo==55 && target.gold==0,"unexpected opening raider");
        m.Press(m.Team[1],"look:0"); m.Order(m.Team[1],"spot",target.id);
        // The rival headed for ore while we shopped. Let it finish braking after the mark.
        m.Until(()=>target.v.Length()<=1,90,"opening target still underway");
        int start=m.W.frame;
        var ui=m.UI(m.Host); ui.Press("target:"+target.id); ui.Press("area:4");
        m.Press(m.Host,"primary");
        var bolt=m.W.shots.Single(b=>b.owner==m.S.id);
        Check(bolt.target==target.id && bolt.kind==4 && bolt.area==(int)Area.Drive,"wrong opening shot");
        m.Until(()=>!m.W.shots.Contains(bolt),60,"lance missed");
        Check(target.mode==Mode.Drifting,"lance struck: "+string.Join(" | ",m.W.events.TakeLast(5).Select(e=>e.text)));
        m.Press(m.Host,"course");
        m.Until(()=>m.W.CanBoard(m.S,target),480,"boarding distance");
        m.Press(m.Host,"board");
        // A healthy skipper now fights back. Shake the opening captain, not the hull.
        var captain=m.W.Captain(target.id); int landing=m.W.frame;
        m.Until(()=>captain.room==Room.Deck,6,"defender never came on deck");
        ui.Press("pick:"+captain.id);
        m.Press(m.Host,"sword");
        m.Until(()=>m.Host.Self.delay==0,30,"cutlass not ready");
        m.Press(m.Host,"sword");
        Check(captain.hp>0 && captain.hp<=captain.MaxHealth()/2,"did not shake the captain");
        m.Until(()=>target.mode==Mode.Surrendered,240-(m.W.frame-landing),"raider did not yield");
        m.Press(m.Host,"execute");
        Check(m.S.claims==1 && m.S.cargo==205 && target.cargo==0 && target.mode==Mode.Prize,"capture not paid once");
        m.Order(m.Host,"execute",target.id,ok:false); m.Order(m.Host,"dock",ok:false);
        m.Press(m.Host,"home");
        m.Until(()=>m.S.combat==0 && V.Distance(m.S.p,Orbit.Port())<=99,1500,"port not clear"); m.Sync();
        Check(m.Team.All(g=>g.Self.credits==250),"capture paid wallet before dock");
        int elapsed=m.W.frame-start;
        var share=Bank(m,205,0,3);
        foreach(var g in m.Team) m.Expect(g,"Prize 105 · Bounty 45 cr","Crew: Captures 1 · Bounties 1");
        int gross=m.Team.Sum(g=>g.Self.credits-250);
        Check(gross==205+n*175,"capture overpaid");
        Redock(m);
        Console.WriteLine($"  raid n={n} lance-to-dock={elapsed}t shares={Vector(share)} hold=55+105+45 contracts={175*n} earned={gross} avg={gross/(double)n:F2}/hand");
    }
}
