using Solar;

static partial class Pay {
    // First delivery only. Crew is the independent enlistment list, not a copy of World.people.
    static int[] Bank(Match m,int cargo,int gold,int quest=0) {
        int sale=cargo+gold, n=m.Team.Count, bonus=quest==0?0:175;
        Check(m.S.cargo==cargo && m.S.gold==gold && sale>0,"unexpected cargo before port");
        Check(m.Team.All(g=>m.Hand(g).contract==quest && m.Hand(g).progress==(quest==0?0:1)),"wrong contract progress");
        var before=m.Team.Select(g=>m.Hand(g).credits).ToArray();
        var bots=m.Bots.ToDictionary(h=>h.id,h=>h.credits);
        foreach(var g in m.Team) m.UI(g).View(); // pre-sale observation for the actual Voyage log panel
        m.Order(m.Team[1],"dock",ok:false);
        m.Press(m.Host,"dock");
        Check(m.S.docked && m.S.cargo==0 && m.S.gold==0 && m.S.ammo==70,"dock failed to settle, clear hold or restock");
        m.Sync(); m.CompareWallets();
        Check(m.Bots.Count()==bots.Count && m.Bots.All(p=>p.credits==bots[p.id]),"bot received a credit");
        var share=m.Team.Select((g,i)=>g.Self.credits-before[i]-bonus).ToArray();
        int floor=sale/n, remainder=sale%n;
        string split=remainder==0?$"Crew: {n} × {floor} cr":$"Crew: {remainder}×{floor+1} + {n-remainder}×{floor} cr";
        Check(share.Sum()==sale && share.Max()-share.Min()<=1,"unbalanced sale: "+Vector(share));
        for(int i=0;i<n;i++) {
            var g=m.Team[i]; var h=g.Self;
            Check(share[i]==floor+(i<remainder?1:0),"wrong recipient: "+Vector(share));
            Check(h.hp==h.MaxHealth() && h.respawn==0 && h.contract==0 && h.progress==0,"service omitted a hand");
            string[] receipt={$"Last sale {sale} cr · {n} crew",split,$"Your share {share[i]} · Contract {bonus} cr",
                              $"Deliveries 1 · Pay {share[i]+bonus} cr",$"{Instruments.Ranks[h.rank]} · Contracts {(bonus>0?1:0)}"};
            m.Expect(g,receipt);
            var ui=m.UI(g); if(ui.Tab!=8) ui.Press("tab:8");
            var visible=ui.View().items.Select(row=>row.text).ToArray();
            Check(receipt.All(visible.Contains),$"#{g.Id} Voyage log diverged: "+string.Join(" | ",visible));
        }
        return share;
    }
    static void Redock(Match m) {
        var paid=m.Team.Select(g=>g.Self.credits).ToArray();
        m.Press(m.Host,"dock"); m.Sync(); m.Press(m.Host,"dock"); m.Sync(); m.CompareWallets();
        Check(m.S.docked && paid.SequenceEqual(m.Team.Select(g=>g.Self.credits)),"duplicate credit on redock");
        foreach(var g in m.Team) m.Expect(g,"Service only · no payout");
    }
    static void Casualties(Match m,bool reverse,bool allDown=false) {
        var first=reverse?m.Team[^1]:m.Team[1]; var last=reverse?m.Team[1]:m.Team[^1];
        if(allDown) {
            m.Press(m.Host,"deck"); m.Tick(180);
            foreach(var g in m.Team.Skip(1)) m.Press(g,"deck");
            m.Until(()=>m.Team.All(g=>m.Hand(g).hp==0),1200,"not all hands down");
            m.Order(m.Host,"dock",ok:false);
            Check(!m.S.docked && m.S.combat==0 && m.S.cargo>0,"dead captain banked or port still locked");
            m.Until(()=>m.Host.Self.hp>0,340,"captain did not return");
            Check(m.Team.Skip(1).All(g=>m.Hand(g).hp==0),"captain not first to revive");
            foreach(var g in m.Team) m.Expect(g,"Ships lost 0 · Times down 1");
            return;
        }
        m.Press(first,"deck"); m.Tick(120); m.Press(last,"deck");
        m.Until(()=>m.Hand(first).hp==0,1150,"first suit never ran out");
        Check(m.Hand(last).hp>0,"death order wrong");
        m.Until(()=>m.Hand(last).hp==0,210,"second suit never ran out");
        Check(m.Hand(first).hp==0 && m.Hand(last).respawn>0,"expected overlapping medbay clocks");
        m.Order(first,"room",(int)Room.Gun,0,ok:false);
        m.Until(()=>m.Hand(first).hp>0,340,"first natural respawn missed");
        Check(m.Hand(last).hp==0 && m.Hand(last).respawn>0,"second hand should still be down at dock");
        m.Expect(first,"Ships lost 0 · Times down 1"); m.Expect(last,"Ships lost 0 · Times down 1");
    }
}
