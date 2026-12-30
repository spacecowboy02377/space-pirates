using Solar;

static partial class Pay {
    static void RepeatGold() {
        var m=new Match(12); var node=m.W.nodes.First(d=>d.gold);
        Cut(m,node,1);
        var first=Bank(m,0,185);
        m.Press(m.Host,"dock"); m.Sync();
        m.Until(()=>node.cool==0,2710,"second run never recharged");
        Cut(m,node,1);
        m.Press(m.Host,"dock"); m.Sync(); m.CompareWallets();
        var cumulative=m.Team.Select(g=>g.Self.credits-250).ToArray();
        var second=cumulative.Zip(first,(a,b)=>a-b).ToArray();
        Check(m.S.docked && second.Sum()==185 && second.Max()-second.Min()<=1,"unbalanced return voyage");
        for(int i=0;i<m.Team.Count;i++) m.Expect(m.Team[i],$"Deliveries 2 · Pay {cumulative[i]} cr",
            $"Your share {second[i]} · Contract 0 cr","Last sale 185 cr · 12 crew","Crew: 5×16 + 7×15 cr");
        Console.WriteLine($"  last hand alone mined twice: first={Vector(first)} second={Vector(second)} cumulative={Vector(cumulative)}");
        Redock(m);
    }

    // Repeat with fully decoded snapshots between taking the station and pressing Space.
    // The other captain raises a real screen so all twelve get a turn against a live target.
    static void PanelRelay(bool strict) {
        var m=new Match(12); var enemy=m.Join(0); int id=enemy.Vessel.id;
        m.Tick(183); m.Press(enemy,"look:0"); m.Press(enemy,"flare");
        int start=m.W.frame;
        foreach(var g in m.Team) {
            m.Press(g,"gun:0"); m.Sync();
            var ui=m.UI(g); ui.Press("target:"+id);
            Check(g.Self.room==Room.Gun && g.Self.slot==0 && ui.View().primary=="Cannon","wrong panel station");
            ui.Press("primary"); m.Press(g,"cabin");
        }
        int used=70-m.S.ammo; int interval=m.W.frame-start-3;
        Check(used>0 && used<=12 && m.Host.Self.delay>0,"relay did not fit inside first reload");
        m.Tick(30);
        Check(m.S.cargo==0 && m.W.shots.Count==0 && enemy.Vessel.hull==100 && m.W.events.Any(e=>e.text=="Shot deflected"),"screen did not cover relay");
        Console.WriteLine($"  {(used>1?"FINDING":"guarded")} via Instruments only: {used} cannons on Port 1 over {interval}t before first reload; screened, no salvage");
        Check(!strict || used==1,"fresh hands reused a cooling battery via the normal station panel");
    }

    static void Relaunch(int initiator) {
        var m=new Match(12);
        m.Press(m.Host,"dock"); m.Sync(); Visit(m,0); Buy(m,1,0);
        Visit(m,1); Buy(m,11,4); m.Press(m.Host,"dock"); m.Sync();
        var old=m.S; var enemy=m.Join(0); m.Tick(183);
        m.Press(enemy,"gun:1"); m.Sync();
        for(int i=0;i<6 && !old.Lost();i++) { m.Order(enemy,"fire",old.id,(int)Area.Hull); m.Tick(110); }
        Check(old.mode==Mode.Split && enemy.Vessel.cargo==26,"rival did not split command ship");
        m.Until(()=>old.wreck<=25,160,"relaunch delay");
        var g=m.Team[initiator]; m.Order(g,"relaunch");
        m.Order(m.Team[11-initiator],"relaunch",ok:false); m.Sync();
        Check(m.S.id!=old.id && m.S.crawl && m.S.cargo+m.S.gold==0 && m.Team[11].Self.kit==1,"bad replacement hull/kit");
        Check(m.Team.Select((p,i)=>p.Self.credits==(i==1?95:i==11?165:250) && p.Vessel.id==m.S.id).All(s=>s),"relaunch reset purses or split crew");
        Cut(m,m.W.nodes.First(d=>d.gold),1);
        var shares=Bank(m,0,185);
        Check(enemy.Self.credits==250,"rival wrongly banked salvage");
        Console.WriteLine($"  relaunch requested by #{g.Id}; old wallets/equipment retained; next sale={Vector(shares)}");
    }
}
