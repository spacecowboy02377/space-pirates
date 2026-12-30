using Solar;

static partial class Pay {
    static readonly int[] Slots={0,2,4,6,1,3,5,7}; // four facing port, four facing starboard
    static void Posts(Match m,int id,bool helm) {
        var hands=m.Team.Skip(helm?1:0).ToArray();
        for(int i=0;i<hands.Length;i++) m.Press(hands[i],i<8?"gun:"+Slots[i]:"look:"+(i-8));
        m.Sync();
        foreach(var g in m.Team) m.UI(g).Press("target:"+id);
        var mounted=hands.Select(g=>g.Self).ToArray();
        Check(mounted.All(h=>h.room==Room.Gun || h.room==Room.Lookout) &&
              mounted.Select(h=>(h.room,h.slot)).Distinct().Count()==hands.Length,"missing or duplicate station");
        m.Order(m.Team[1],"room",(int)Room.Helm,ok:false);
        m.Order(m.Team[1],"room",(int)Room.Gun,8,ok:false);
        m.Order(m.Team[1],"room",(int)Room.Lookout,4,ok:false);
        m.Order(m.Team[2],"room",(int)Room.Gun,0,ok:false);
        m.Order(m.Team[1],"special",id,(int)Area.Hull,ok:false);
        m.Order(m.Team[1],"fire",id,(int)Area.Hull,ok:false); // fresh rival's protection
        Check(m.S.ammo==70 && m.W.shots.Count==0 && m.S.combat==0,"protected volley changed state");
        if(m.Team.Count==12) m.Join(-1,refused:true);
    }

    // Stationary, unarmed-by-choice human rival. No Hit calls, teleports or injected cargo.
    static void Salvo(int n,string mode) {
        bool helm=mode!="posts";
        var m=new Match(n,mode=="hired"?12:n);
        var enemy=m.Join(0); var t=m.W.Find(enemy.Vessel.id);
        m.Press(enemy,"assist"); // standby: no automated repairs during a timing comparison
        Check(t.hold && V.Distance(m.S.p,t.p)<110 && V.Dot(t.p-m.S.p,m.S.Right())<0,"need close port target");
        Posts(m,t.id,helm);
        m.Until(()=>t.protection==0,190,"rival spawn never cleared"); m.Sync();
        var guns=m.Team.Where(g=>g.Self.room==Room.Gun).ToArray();
        var watch=m.Team.Where(g=>g.Self.room==Room.Lookout).ToArray();
        var live=guns.Where(g=>g.Self.slot%2==0).Concat(watch).ToArray();
        if(!m.Bots.Any()) {
            // F at a battery changes rounds. Give both orders at the helm, then restore Port 1.
            void ToggleVolley() {
                if(!helm) m.Press(m.Host,"helm");
                m.Press(m.Host,"volley");
                if(!helm) m.Press(m.Host,"gun:0");
            }
            ToggleVolley(); m.Tick(12);
            Check(m.S.focus==t.id && m.W.shots.Count==0 && m.S.ammo==70,"focus fired human stations");
            ToggleVolley();
            Check(m.S.focus==0,"focus was not released");
        }
        var shots=m.Team.ToDictionary(g=>g,g=>0);
        void Launch(GameSession g,int kind) {
            int ammo=m.S.ammo, start=m.W.shots.Count;
            m.Press(g,"primary");
            Check(m.W.shots.Count==start+1 && m.W.shots[^1].kind==kind && m.W.shots[^1].target==t.id &&
                  m.W.events[^1].who==g.Id && m.S.ammo==ammo-(kind==4?0:1),"bad launch #"+g.Id);
            shots[g]++; m.Press(g,"primary",false); // actual reloading hand or recharging ship
            Check(m.W.shots.Count==start+1,"double tap fired twice");
        }
        int fired=m.W.frame;
        m.Order(live[0],"fire",t.id,(int)Area.Hull,4,ok:false);
        m.Order(live[0],"fire",m.S.id,(int)Area.Hull,ok:false);
        foreach(var g in guns.Except(live)) {
            Check(m.UI(g).View().sightNote.Contains("Port bears"),"no arc warning");
            m.Press(g,"primary",false);
        }
        if(helm) Launch(m.Host,4);
        foreach(var g in live) Launch(g,g.Self.room==Room.Gun?0:2);
        Check(m.S.ammo==70-live.Length && m.S.combat>0 && t.combat>0,"shared magazine or lock");
        if(!helm) m.Press(m.Host,"helm");
        m.Press(m.Host,"dock",false);
        while(!t.Lost() && m.W.frame-fired<600) {
            m.Tick(1);
            if(!t.Lost()) foreach(var g in live) if(m.Hand(g).delay==0) Launch(g,g.Self.room==Room.Gun?0:2);
        }
        int loss=m.W.frame-fired,ammo=70-m.S.ammo;
        Check(t.mode==Mode.Split && m.S.claims==1 && m.S.cargo==26 && t.cargo+t.gold==0,"dry wreck did not pay exactly 26");
        m.Press(m.Host,"dock",false);
        if(mode is "early" or "late" or "medbay") Casualties(m,mode=="late",mode=="medbay");
        m.Until(()=>m.S.combat<=0,970,"combat lock did not expire");
        Check(m.Team.All(g=>m.Hand(g).credits==250) && enemy.Self.credits==250,"payment in space");
        int dock=m.W.frame-fired;
        var shares=Bank(m,26,0);
        foreach(var g in m.Team) m.Expect(g,$"You: Shots {shots[g]} · Robots 0","Crew claims 1 · Salvage 1");
        Check(enemy.Self.credits==250,"non-crew paid");
        Redock(m);
        string casualty=mode switch {"early"=>"second revived, last down", "late"=>"last revived, second down", "medbay"=>"only captain revived", _=>"none"};
        Console.WriteLine($"  n={n} bots={m.Bots.Count()} helm/gun/look={(helm?1:0)}/{guns.Length}/{watch.Length} first(lance/port/look)={(helm?1:0)}/{live.Length-watch.Length}/{watch.Length} arc-denied={guns.Length+watch.Length-live.Length} ammo-used={ammo} split={loss}t dock={dock}t ship={26*1800.0/dock:F2}cr/min avg={26*1800.0/dock/n:F2}/hand shares={Vector(shares)} medbay={casualty}");
    }
}
