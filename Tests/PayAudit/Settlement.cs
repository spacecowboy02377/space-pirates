using Solar;

static partial class Pay {
    static void ReceiptPanel(Match m,GameSession g,params string[] expected) {
        var ui=m.UI(g); ui.View(); // observe the authoritative transition before switching tabs
        if(ui.Tab!=8) ui.Press("tab:8");
        var rows=ui.View().items.Select(row=>row.text).ToArray();
        Check(expected.All(rows.Contains),$"#{g.Id} deferred panel: "+string.Join(" | ",rows));
    }

    static void DeferredReceipt() {
        var m=new Match(3);
        Cut(m,m.W.nodes[0],1);
        // Seed only a near-full wallet: room for the first share and a contract, not both shares.
        var buyer=m.Team[^1]; m.Hand(buyer).credits=int.MaxValue-175-28; m.Sync();
        var sparse=new ShipLog(); sparse.Observe(buyer.State,buyer.Vessel,buyer.Self);
        var first=Bank(m,84,0);
        SignAndSail(m,2);
        Cut(m,m.W.nodes.First(d=>d.gold),1);
        var before=m.Team.Select(g=>g.Self.credits).ToArray();
        foreach(var g in m.Team) m.UI(g).View();
        Check(!m.W.SettlementReady(m.S,out _,out _),"last wallet should defer the whole sale");
        m.Press(m.Host,"dock");
        Check(m.S.docked && m.W.events[^1].text==World.ServiceOnly,"expected deferred service");
        m.Press(m.Host,"dock"); m.Sync(); m.CompareWallets(); // peers never see a docked frame
        Check(m.S.gold==185 && before.SequenceEqual(m.Team.Select(g=>g.Self.credits)) &&
              m.Team.All(g=>g.Self.contract==2 && g.Self.progress==1),"partial or premature payment");
        Console.WriteLine($"  held 185 gold + three contracts; before={Vector(before)} cast-off={Vector(m.Team.Select(g=>g.Self.credits))}");
        foreach(var g in m.Team) {
            string[] retained={"Service 2 · Repairs & supplies","Service only · no payout","Last sale 84 cr · 3 crew","Deliveries 1 · Pay 28 cr"};
            m.Expect(g,retained);
            ReceiptPanel(m,g,retained);
        }
        sparse.Observe(buyer.State,buyer.Vessel,buyer.Self);
        string[] paidThenHeld={"Service 2 · Repairs & supplies","Service only · no payout","Deliveries 1 · Pay 28 cr",
                               "Last sale 84 cr · 3 crew","Crew: 3 × 28 cr","Your share 28 · Contract 0 cr"};
        Check(paidThenHeld.All(sparse.Summary().Contains),"sale then deferral: "+string.Join(" | ",sparse.Summary()));
        // Reverse the order: a deferral, an armourer purchase and the only real sale in this view.
        sparse.Reset(); sparse.Observe(buyer.State,buyer.Vessel,buyer.Self);
        m.Press(m.Host,"dock"); m.Sync(); Visit(m,1); Buy(m,2,4);
        Check(m.S.gold==185 && m.W.SettlementReady(m.S,out _,out _),"purchase did not make room");
        m.Press(m.Host,"dock"); m.Press(m.Host,"dock"); m.Sync(); m.CompareWallets();
        var shares=new[]{62,62,61};
        for(int i=0;i<m.Team.Count;i++) {
            var g=m.Team[i];
            Check(g.Self.credits==before[i]-(g==buyer?85:0)+shares[i]+175 && g.Self.contract==0 &&
                  g.Self.progress==0 && g.Vessel.gold==0,"wrong settlement after deferral");
            m.Expect(g,"Service 4 · Repairs & supplies","Last sale 185 cr · 3 crew","Crew: 2×62 + 1×61 cr",
                $"Your share {shares[i]} · Contract 175 cr",$"Deliveries 2 · Pay {first[i]+shares[i]+175} cr");
        }
        sparse.Observe(buyer.State,buyer.Vessel,buyer.Self);
        string[] retry={"Service 2 · Repairs & supplies","Deliveries 1 · Pay 236 cr","Last sale 185 cr · 3 crew",
                        "Crew: 2×62 + 1×61 cr","Your share 61 · Contract 175 cr"};
        Check(retry.All(sparse.Summary().Contains) && !sparse.Summary().Contains("Service only · no payout"),
              "sparse retry: "+string.Join(" | ",sparse.Summary()));
        Redock(m);
        Console.WriteLine($"  armourer -85; paid once {Vector(shares)} + 175 each; final={Vector(m.Team.Select(g=>g.Self.credits))}; redock +0");
    }

    static void StolenOre(bool betray) {
        var m=new Match(3); var rival=m.Join(0); var t=m.W.Find(rival.Vessel.id);
        m.Press(rival,"assist"); // keep the drive disabled until the human skipper yields
        void Take(string action) {
            m.Until(()=>t.protection==0 && m.S.special==0,550,"waiting for rival or lance");
            m.Order(m.Host,"special",t.id,(int)Area.Drive);
            m.Until(()=>t.mode==Mode.Drifting,60,"drive shot missed");
            if(!m.W.CanBoard(m.S,t)) m.Order(m.Host,"course",t.id);
            m.Until(()=>m.W.CanBoard(m.S,t),480,"could not close on the miner");
            m.Order(m.Host,"board",t.id); m.Order(rival,"yield"); m.Order(m.Host,action,t.id);
            m.Order(m.Host,"execute",t.id,ok:false); m.Sync();
            Check(t.mode==Mode.Prize && m.S.claims==1 && t.cargo==0,"wrong prize or repeat claim");
        }
        if(betray) {
            Take("accept");
            m.Expect(m.Host,"Dry capture +105 cr to hold","Prize 105 · Bounty 0 cr");
            m.Order(m.Host,"appoint",t.id,rival.Id); m.Sync();
            m.Order(rival,"break"); m.Order(m.Host,"command",t.id,-1,ok:false);
            Check(t.deserter && t.Power()==.8f && t.leader==0 && t.settled,"desertion lost the settled flag");
        }
        // Match departure time and hold the next payout. No panel reads from cut through service.
        Check(m.W.frame<=210,"missed departure"); m.Tick(210-m.W.frame);
        var buyer=m.Team[^1]; m.Hand(buyer).credits=int.MaxValue; m.Sync();
        foreach(var g in m.Team) m.UI(g).View();
        var wallets=m.Team.Append(rival).Select(g=>g.Self.credits).ToArray();
        var seam=m.W.nodes[0];
        m.Order(rival,"course",seam.id);
        m.Until(()=>t.nav==0 && t.v.Length()<4,1800,"miner never settled");
        m.Order(rival,"mine",seam.id); m.Tick(seam.duration*30);
        Check(t.cargo==84 && seam.cool>0,"no fresh iron");
        m.Order(rival,"course",-1);
        m.Until(()=>t.nav==0 && t.v.Length()<4,1800,"miner never returned");
        Take("execute");
        int haul=84+105+(betray?0:45);
        Check(m.S.cargo==haul && wallets.SequenceEqual(m.Team.Append(rival).Select(g=>g.Self.credits)),"capture transferred cash or repeated a bonus");
        foreach(var g in m.Team) m.Expect(g,"Loot: Iron 84 · Gold 0 cr",betray?"Repeat: no prize or bounty":"Prize 105 · Bounty 45 cr",
            betray?"Capture +84 cr to hold":"Capture +234 cr to hold",betray?"Crew: Captures 2 · Bounties 0":"Crew: Captures 1 · Bounties 1");
        m.Order(m.Host,"dock",ok:false); m.Press(m.Host,"home");
        m.Until(()=>m.S.combat==0 && V.Distance(m.S.p,Orbit.Port())<=99,1500,"port not clear after theft"); m.Sync();
        m.Press(m.Host,"dock"); m.Sync(); m.CompareWallets();
        Check(m.S.docked && m.Host.Notice=="" && m.W.events[^1].text==World.ServiceOnly && m.S.cargo==haul &&
              wallets.SequenceEqual(m.Team.Append(rival).Select(g=>g.Self.credits)),"prize not deferred");
        Console.WriteLine($"  break={betray} deferred={m.S.cargo} claims={m.S.claims} unpaid={Vector(wallets)}");
        foreach(var g in m.Team) ReceiptPanel(m,g,"Loot: Iron 84 · Gold 0 cr","Service only · no payout","Deliveries 0 · Pay 0 cr",
            betray?"Capture +84 cr to hold":"Capture +234 cr to hold",betray?"Repeat: no prize or bounty":"Prize 105 · Bounty 45 cr");
        Visit(m,1); Buy(m,2,4); m.Press(m.Host,"dock"); m.Sync();
        var shares=Bank(m,haul,0); Redock(m);
        Check(rival.Self.ship!=t.id && !rival.Self.exiled && rival.Self.credits==250 && rival.Vessel.cargo==0,"rescue duplicated loot or lost cash");
        m.Expect(rival,"Deliveries 0 · Pay 0 cr",$"Taken {(betray?2:1)}×: guard the captain.");
        Console.WriteLine($"  break={betray} iron=84 claims={m.S.claims} bank={haul} shares={Vector(shares)} rescued={rival.Self.credits} redock +0");
    }
}
