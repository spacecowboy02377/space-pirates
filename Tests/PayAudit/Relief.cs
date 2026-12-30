using Solar;

static partial class Pay {
    static void Watch() {
        var m=new Match(3,12); var rival=m.Join(0); var t=m.W.Find(rival.Vessel.id);
        m.Tick(183); m.Press(rival,"assist");
        m.Order(m.Host,"focus",t.id,(int)Area.Hull);
        m.Until(()=>t.Lost(),900,"bot battery did not split the rival");
        int used=70-m.S.ammo;
        Check(used>0 && m.W.events.Any(e=>e.ship==m.S.id && e.who<0),"no hired gun fired");
        m.Until(()=>m.S.combat==0,970,"watch lockout");
        var shares=Bank(m,26,0);
        foreach(var g in m.Team) m.Expect(g,"You: Shots 0 · Robots 0");
        Console.WriteLine($"  AI-only fire: {used} rounds, {m.Bots.Count()} hired hands, human shares={Vector(shares)}");
    }

    static void Relief(bool before) {
        var m=new Match(12);
        SignAndSail(m,2);
        var absent=m.Team[1]; int left=m.W.frame;
        m.Drop(absent); m.Sync();
        var relief=m.Bots.Single();
        Check(relief.relief && relief.contract==2 && relief.progress==0,"lost reserved berth");
        m.Join(-1,refused:true);
        Cut(m,m.W.nodes.First(d=>d.gold),1);
        Check(relief.credits==250 && relief.relief && m.W.frame-left<2700,"resume window lost");
        int progress=relief.progress;
        GameSession Resume() {
            var g=m.Join(-1,absent.Resume);
            Check(g.Id==absent.Id && !g.Self.bot && !g.Self.relief && g.Self.credits==250,"resume changed identity or wallet");
            m.Team.Insert(1,g); m.Sync();
            return g;
        }
        if(before) Resume();
        var shares=Bank(m,0,185,2);
        Console.WriteLine($"  rejoin {(before?"before":"after")} service, one miner, relief contract progress={progress}; {shares.Length} human shares={Vector(shares)}");
        if(before) { Redock(m); return; }
        Check(relief.bot && relief.credits==250,"absent hand got a share");
        var resumed=Resume();
        Check(resumed.Self.contract==2 && resumed.Self.progress==progress,"unpaid contract changed on return");
        var paid=m.Team.Select(g=>g.Self.credits).ToArray();
        m.Press(m.Host,"dock"); m.Sync(); m.Press(m.Host,"dock"); m.Sync(); m.CompareWallets();
        int bonus=progress==0?0:175;
        for(int i=0;i<m.Team.Count;i++) Check(m.Team[i].Self.credits==paid[i]+(i==1?bonus:0),"retroactive cargo or duplicate pay");
        if(bonus>0) m.Expect(resumed,"Deliveries 0 · Pay 175 cr","Your share 0 · Contract 175 cr");
        Check(m.Team.Sum(g=>g.Self.credits-250)==185+11*175+bonus,"disconnected wallet total");
        Console.WriteLine($"  absent at sale: zero cargo, empty redock paid resumed contract={bonus} cr");
    }
}
