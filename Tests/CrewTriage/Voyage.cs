using Solar;

static partial class Crew {
    static void Sync(Battle m) { m.Tick((3-m.W.frame%3)%3); m.CompareHull(); }
    static void Until(Battle m,Func<bool> done,int budget,string msg) {
        while(!done() && budget-->0)m.Tick(1);
        Need(done(),msg+" at t="+m.W.frame);
    }
    static Readout Repairs(Player p) {
        if(p.UI.Tab!=4)p.UI.Press("tab:4");
        var r=p.UI.View(); Need(r.tab==4,"repairs not open");return r;
    }
    static void Mirror(Battle m) {
        Sync(m);
        var s=m.Home;
        foreach(var p in m.Team) {
            var g=p.Peer;var v=g.Vessel;
            Need(g.State.frame==m.W.frame && g.Self.id==p.Hand.id && !p.Hand.bot && v.id==s.id && v.air==s.air && v.pressure==s.pressure && v.crawl==s.crawl && v.mode==s.mode,
                 "guest state or crew disagreement");
            Need(g.Self.room==p.Hand.room && g.Self.walk==p.Hand.walk && g.Self.job==p.Hand.job && g.Self.hp==p.Hand.hp && g.Self.tank==p.Hand.tank,"personal HUD mismatch");
            Need(Codec.Print(m.W.holes)==Codec.Print(g.State.holes),"replicated holes or timers changed");
        }
    }
    // Counterfire comes from the opposing host, not a seeded wound or a positioned projectile.
    static void Underway(int hull,int size) {
        var m=new Battle(hull,size); var w=m.W;var s=m.Home;
        var cap=m.Team[0];var observer=m.Team[1];var a=m.Team[^1];
        observer.UI.Press("deck");cap.Peer.Input(new Order{op="move",z=1});m.Tick(12);
        var bridge=new Instruments(m.Host);bridge.Press("target:"+s.id);bridge.Press("gun:0");
        bridge.Press("kind:3");bridge.Press("area:0");bridge.Press("primary");
        Need(w.shots.Count==1 && w.shots[0].target==s.id && s.v.Length()>0,"no real shot at a moving hull");
        Until(m,()=>w.shots.Count==0,30,"incoming fire");
        var b=w.holes.Single(x=>x.ship==s.id);int impact=w.frame;float speed=s.v.Length();
        Need(b.open && b.zone!=Area.Keel && s.hull==83 && s.lastHit==m.East.id,"expected one 17-point cabin breach: "+b.zone);
        Mirror(m);string key="repair:"+b.id;
        Need(!m.Host.Input(new Order{op="patch",m=1,n=b.id}) && m.Host.Self.room==Room.Gun,"foreign repair authority");
        bool hold=s.hold;int n=a.Peer.NoticeId;a.Peer.Input(new Order{op="assist"});
        Need(a.Peer.NoticeId>n && s.hold==hold,"crew changed captain's watch");
        var rejected=new List<int>(); var send=m.Host.Send;
        m.Host.Send=(id,data)=>{if(data[0]==Codec.Denied)rejected.Add(id);send(id,data);};
        foreach(var p in m.Team)Need(Repairs(p).items.Any(x=>x.key==key) && p.Peer.State.frame==w.frame,"wound not offered to whole crew");
        int start=w.frame;var from=s.p;
        foreach(var p in m.Team.AsEnumerable().Reverse()) {
            var before=p.Hand.room; p.UI.Press(key);
            if(p!=a)Need(p.Peer.Notice.Contains("already claimed") && p.Hand.room==before && p.Hand.walk==0 && p.Hand.job==0,"loser displaced or not denied");
        }
        Need(rejected.Distinct().Count()==size-1 && rejected.Count==size-1 && a.Hand.walk==b.id && World.Helm(cap.Hand,s),"nonexclusive H or helm vacated");
        cap.Peer.Input(new Order{op="move",z=1,x=.5f});m.Tick(3);
        var enroute=Repairs(observer);Need(enroute.items.Any(x=>x.key=="" && x.sub=="Crew en route") && !enroute.items.Any(x=>x.key.StartsWith("repair")),"reservation still selectable");
        Until(m,()=>b.worker!=0,100,"no moving installer");int walk=w.frame-start;
        Need(b.worker==a.Hand.id && b.inside && b.install==w.frame+90,"worker not authorized");
        int old=b.install;var pos=w.Position(a.Hand);float x=a.Hand.x,z=a.Hand.z;
        m.Tick(89);
        float carried=V.Distance(pos,w.Position(a.Hand));
        Need(a.Hand.job==b.id && b.done==0 && old==w.frame+1 && carried>1 && a.Hand.x==x && a.Hand.z==z,"motion moved installer relative to ship");
        a.Peer.Input(new Order{op="move",x=1});a.Peer.Input(new Order{op="move"});
        Need(a.Hand.job==0 && b.worker==0 && b.install==0 && b.done==0,"89/90 interruption retained progress");
        // The cancellation was sent *after* the current snapshot, even on a publish tick.
        m.Tick(3-w.frame%3);var prompt=w.Nearby(a.Hand,s);
        Need(prompt.type==Touch.Patch && prompt.slot==b.id && a.UI.View().useLabel.Contains("Seal"),"local retry not offered");
        a.UI.Press("use");Need(b.worker==a.Hand.id && b.install==w.frame+90 && b.install>old,"E retry did not start fresh");
        m.Tick(3);var placing=Repairs(observer);var own=Repairs(a);
        Need(placing.items.Any(q=>q.sub=="Placing 3s") && placing.advice.Contains("crew placing") && own.activity=="Deploying tool" && own.warning.Contains("hold still"),"placement readouts");
        m.Tick(86);Need(a.Hand.job==b.id && b.done==0,"early launch"); m.Tick(1);
        Need(b.worker==0 && a.Hand.job==0 && b.done==w.frame+450 && b.open,"handoff clock");
        var free=Repairs(observer);
        Need(free.activity.Contains("hands free") && free.items.Any(r=>r.sub=="Robot 15s") && free.advice.Contains("robot"),"autonomous feedback");
        a.UI.Press("cabin");m.Tick(449);Need(b.open && s.hull==83,"early cabin seal");m.Tick(1);
        // Ballistics is before LifeSupport: an in-step hit spends air on the strike tick as well.
        float gas=s.air,kpa=s.pressure;int elapsed=w.frame-impact+1;
        Need(!b.open && b.skin && s.hull==83 && Math.Abs(gas-(100-.83f*elapsed/30))<.01f && Math.Abs(kpa-(100-1.55f*elapsed/30))<.01f,$"seal or leak error at {elapsed}t: gas={gas} kPa={kpa} hull={s.hull}");
        Mirror(m);Need(Repairs(observer).items.Any(q=>q.key==key && q.sub.Contains("Outer skin")),"no second pass");
        observer.UI.Press(key);Until(m,()=>b.worker!=0,100,"exterior worker");
        Need(!b.inside && observer.Hand.room==Room.Deck && b.worker==observer.Hand.id,"deck plating");
        m.Tick(90);Need(b.done==w.frame+450,"skin handoff");float suit=observer.Hand.tank;
        observer.UI.Press("cabin");Need(observer.Hand.room==Room.Cabin,"could not leave after launch");
        m.Tick(449); Need(s.hull==83,"skin restored early"); m.Tick(1);Mirror(m);
        Need(!w.holes.Any() && s.hull==100 && s.air==gas && s.pressure==100 && observer.Hand.hp==observer.Hand.MaxHealth() && observer.Hand.tank==30,"unexpected gas/hull after plating");
        Console.WriteLine($"moving {hull:00}/{size} hit={b.zone} speed={speed:F2}m/s race=1/{size} denied={rejected.Count} winner=P{a.Hand.id}/rank{a.Hand.rank} walk={walk}t carried89={carried:F2}m cancel=89 E=90+450 seal={elapsed}t hull=83 air={gas:F3} kPa={kpa:F3} skin=90+450 exitTank={suit:F3} hullNow={s.hull} pressureNow={s.pressure} displaced={V.Distance(from,s.p):F1}m | deck={enroute.advice} / {placing.advice} / {free.advice}");
    }
    static void BuyCrawl(Battle m) {
        var cap=m.Team[0];var s=m.Home;int wallet=cap.Hand.credits;
        if(V.Distance(s.p,Orbit.Port())>99){cap.UI.Press("home");Until(m,()=>s.nav==0,1200,"port approach");Sync(m);}
        cap.UI.Press("dock");m.Tick(3);Need(s.docked,"dock: "+cap.Peer.Notice);
        cap.UI.Press("market");m.Tick(3);cap.UI.Press("buy:0");
        Need(cap.Peer.Notice.Contains("shipwright",StringComparison.OrdinalIgnoreCase) && !s.crawl && wallet==cap.Hand.credits,"remote purchase or missing refusal: "+cap.Peer.Notice);
        for(int i=0;i<4 && World.Vendor(cap.Hand)!=0;i++){cap.Peer.Input(new Order{op="move",x=-1,z=1});m.Tick(12);}
        cap.Peer.Input(new Order{op="move"});
        var buy=cap.UI.View().items.Single(q=>q.key=="buy:0");cap.UI.Press(buy.key);m.Tick(3);
        Need(s.crawl && cap.Hand.credits==wallet-155 && m.Team.Skip(1).All(p=>p.Hand.credits==250 && p.Peer.Vessel.crawl),"crawlway purchase or crew access");
        cap.UI.Press("dock");m.Tick(183);Need(!s.docked && s.protection==0,"did not cast off");
    }
    static void Keel(int hull,int size,bool fitted) {
        var m=new Battle(hull,size);var a=m.Team[1];var h=a.Hand;var s=m.Home;var w=m.W;
        if(fitted)BuyCrawl(m);
        var b=w.Hit(s,Area.Keel,17);m.Tick(3);var key="repair:"+b.id;
        var panel=Repairs(a);var row=panel.items.Single(r=>r.key==key);
        Need(row.sub.EndsWith(fitted?"2":"6") && panel.advice.Contains(fitted?"crawlway":"6 EVA OK"),"access: "+panel.advice);
        if(!fitted){int before=a.Peer.NoticeId;a.Peer.Input(new Order{op="patch",n=b.id});Need(a.Peer.NoticeId>before && h.job==0 && h.walk==0,"stock cabin granted keel access");}
        a.UI.Press(row.key);Until(m,()=>b.worker!=0,20,"keel installer");
        Need(h.room==(fitted?Room.Cabin:Room.Underbelly) && b.inside==fitted && b.install==w.frame+90,"wrong keel station");
        m.Tick(90);float suit=h.tank;Need(b.done==w.frame+450 && suit==(fitted?30:27),"keel handoff or suit");
        a.UI.Press("cabin");m.Tick(449);Need(b.open && s.hull==83,"keel sealed early");m.Tick(1);
        float gas=s.air,kpa=s.pressure;float after=s.hull;
        Need(!b.open && w.holes.Contains(b)==fitted && s.hull==(fitted?83:100) && h.tank==30,"keel impact of crawlway");
        Mirror(m);
        if(fitted){
            var skin=Repairs(a).items.Single(r=>r.key==key);
            Need(skin.sub=="Outer skin · 6","skin not offered at keel");
            int notice=a.Peer.NoticeId;a.Peer.Input(new Order{op="patch",n=b.id});
            Need(a.Peer.NoticeId>notice && h.job==0 && h.walk==0,"crawlway plated skin remotely");
            a.UI.Press(skin.key);Need(h.room==Room.Underbelly && !b.inside && h.job==b.id,"skin not routed under keel");
            m.Tick(90);Need(h.tank==27 && b.done==w.frame+450,"exterior handoff");a.UI.Press("cabin");m.Tick(450);
        }
        m.Tick(180);Mirror(m);
        Need(s.air==gas && s.pressure==100 && s.hull==100 && !w.holes.Any() && h.tank==30,"keel completion");
        Console.WriteLine($"keel {hull:00}/{size} crawl={fitted} wallet={m.Team[0].Hand.credits} {row.sub} tankAtLaunch={suit:F3} firstHull={after} firstAir={gas:F3} firstPressure={kpa:F3} finalHull={s.hull} finalAir={s.air:F3} finalPressure={s.pressure}");
    }
}
