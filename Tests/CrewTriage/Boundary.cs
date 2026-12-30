using Solar;

static partial class Crew {
    // Two guests at the prompt can still beat an H route. The stale second E is not redirected.
    static void OnSite(int hull,int size) {
        var m=new Battle(hull,size);var w=m.W;var s=m.Home;var cap=m.Team[0];var a=m.Team[1];var b=m.Team[2];
        var hole=w.Hit(s,Area.Hull,9,contact:new V(0,0,3));
        foreach(int ticks in new[]{12,9}) {
            foreach(var p in new[]{a,b}) {
                float span=ticks==12?4.2f:1.8f;
                p.Peer.Input(new Order{op="move",x=((p==a?-.5f:.5f)-p.Hand.x)/span,z=(3-p.Hand.z)/span});
            }
            m.Tick(ticks);
        }
        foreach(var p in new[]{a,b})p.Peer.Input(new Order{op="move"});
        cap.UI.Press("repair:"+hole.id);m.Tick(3);Mirror(m);
        Need(cap.Hand.walk==hole.id && hole.worker==0,"missing competing H route");
        foreach(var p in new[]{a,b}) {
            var r=Repairs(p);
            Need(r.useLabel.Contains("Seal Hull") && !r.items.Any(i=>i.key.StartsWith("repair")),"expected E but no second H: "+r.tip);
        }
        int start=w.frame,id=b.Peer.NoticeId;
        a.UI.Press("use");b.UI.Press("use");
        Need(hole.worker==a.Hand.id && cap.Hand.walk==0 && b.Hand.job==0 && b.Hand.walk==0 && b.Hand.room==Room.Cabin && b.Peer.NoticeId>id,
             "E race did not clear the route, deny the second E and preserve its room");
        Need(hole.install==start+90 && w.people.Count(p=>p.job==hole.id)==1,"duplicate placements");
        cap.UI.Press("helm");m.Tick(90);Need(hole.done==start+540 && World.Helm(cap.Hand,s),"outgoing route stayed locked");
        m.Tick(450);Mirror(m);Need(!hole.open && hole.skin && s.hull==91 && w.Leaks(s)==0,"E race double-charged or failed seal");
        Console.WriteLine($"onsite {hull:00}/{size} H=preempted E=1/2 denied=1 installer=P{a.Hand.id} helm=restored seal={w.frame-start}t hull={s.hull}");
    }
    static void Solo(int hull,int size) {
        var g=new GameSession();g.Begin(new Passage{design=hull,crew=size});var ui=new Instruments(g,true);
        var w=g.State;var s=g.Vessel;var h=g.Self;
        void Tick(int n){while(n-->0)g.Tick();}
        ui.Press("assist");Need(s.hold && w.people.Count(p=>p.bot)==size-1,"standby");
        g.Input(new Order{op="move",z=1});Tick(12);ui.Press("belly");
        var b=w.Hit(s,Area.Keel,17);Need(ui.View().useLabel.Contains("Keel"),"E not offered");
        int start=w.frame;var pos=s.p;ui.Press("use");Tick(89);
        Need(b.worker==h.id && b.install==w.frame+1 && b.done==0 && ui.View().warning.Contains("hold still"),"premature solo launch");
        Tick(1);Need(h.job==0 && b.worker==0 && b.done==start+540 && h.tank==27 && ui.View().activity.Contains("hands free"),"solo handoff");
        ui.Press("cabin");Tick(9);Need(h.tank==30,"solo refill");ui.Press("helm");
        g.Input(new Order{op="move",x=.3f,z=1});Tick(440);
        Need(b.open && s.hull==83 && h.room==Room.Helm && V.Distance(s.p,pos)>10,"return or steering cancelled robot");
        Tick(1);Need(w.frame==start+540 && w.holes.Count==0 && s.hull==100 && s.air<100 && ui.View().activity=="","solo robot not complete");
        Console.WriteLine($"solo {hull:00}/{size} humans=1 standbyBots={size-1} E=90t tank=27 cabin=9t helmAt=99t finished=540t travelled={V.Distance(s.p,pos):F2}m air={s.air:F3} pressure={s.pressure:F3}");
    }
    static void Deadline(int hull,int size,int early) {
        var m=new Battle(hull,size);var w=m.W;var s=m.Home;var a=m.Team[^1];var h=a.Hand;
        var b=w.Hit(s,Area.Keel,17);int start=w.frame;int limit=Triage.ReserveTicks(w,s);
        Need(limit==3615,"single-leak natural deadline");
        m.Tick(limit-540-early);
        Need(s.pressure==0 && s.air>0 && !s.Lost(),"pressure was mistaken for reserve");
        a.UI.Press("repair");Need(h.room==Room.Underbelly && b.worker==h.id && b.install==w.frame+90,"last-chance route");
        m.Tick(90);int due=b.done;Need(due==start+limit-early && h.job==0,"wrong robot deadline");
        a.UI.Press("cabin");m.Tick(3);Mirror(m);
        var crew=m.Team[1].UI.View();
        Need(crew.advice.Contains(early==1?"Reserve holds":"too late"),"committed forecast: "+crew.advice);
        m.Tick(due-w.frame-1);Need(b.open && s.air>0 && !s.Lost() && h.tank==30,"early seal or loss");
        m.Tick(1);Need(w.frame==due && !w.holes.Any(),"hole not removed at deadline");
        float gas=s.air;
        if(early==1) {
            Need(!s.Lost() && s.hull==100 && gas>0 && !b.open,"one-tick margin lost");
            m.Tick(60);Need(s.air==gas && s.pressure==5*gas,"post-seal pressure cap or gas creation");
        } else {
            Need(s.mode==Mode.Suffocated && gas==0 && !w.events.Any(e=>e.ship==s.id && e.kind=="seal"),"charge must precede seal on equal tick");
            Need(m.Team.All(p=>p.UI.View().recovering && p.Hand.job==0 && p.Hand.walk==0),"loss not seen by all peers");
        }
        Mirror(m);
        Console.WriteLine($"deadline {hull:00}/{size} due={due-start}t limit={limit}t mode={s.mode} air={gas:F6} pressure={s.pressure:F6} | {crew.advice}");
    }
    static void Split(int hull,int size) {
        var m=new Battle(hull,size);var w=m.W;var s=m.Home;var a=m.Team[1];var b=m.Team[^1];
        var robot=w.Hit(s,Area.Keel,7);m.Tick(3);a.UI.Press("repair");m.Tick(90);
        Need(robot.done==w.frame+450 && a.Hand.job==0,"no autonomous robot");
        a.UI.Press("cabin");var placing=w.Hit(s,Area.Keel,5);var walking=w.Hit(s,Area.Bow,7);
        m.Tick(3);b.UI.Press("repair:"+placing.id);m.Tick(87);a.UI.Press("repair:"+walking.id);m.Tick(2);
        Need(a.Hand.walk==walking.id && b.Hand.job==placing.id && placing.install==w.frame+1 && robot.done>w.frame,"missing simultaneous jobs");
        int lost=w.frame;w.Hit(s,Area.Hull,100);
        Need(s.mode==Mode.Split && !w.holes.Any() && m.Team.All(p=>p.Hand.job==0 && p.Hand.walk==0),"split did not cancel all work synchronously");
        int notice=a.Peer.NoticeId;a.Peer.Input(new Order{op="patch",n=placing.id,m=1});
        Need(a.Peer.NoticeId>notice && a.Peer.Notice.Contains("relaunch"),"stale patch on wreck");
        Mirror(m);Need(m.Team.All(p=>p.UI.View().recovering && p.UI.View().activity=="" && p.UI.View().items.Count==0),"wreck HUD retained patch rows");
        m.Tick(149-(w.frame-lost));int id=b.Peer.NoticeId;b.Peer.Input(new Order{op="relaunch"});
        Need(b.Peer.NoticeId>id && m.Home==s,"premature relaunch");
        Until(m,()=>s.wreck<=25,5,"wreck delay");int eligible=w.frame-lost;
        Sync(m);b.UI.Press("relaunch");Need(m.Home.id!=s.id,"eligible hand cannot relaunch");
        int relaunched=w.frame-lost;m.Tick(3);Mirror(m);var next=m.Home;
        Need(m.Team.All(p=>p.Hand.ship==next.id && !p.UI.View().recovering && p.Hand.tank==30 && p.Hand.hp==p.Hand.MaxHealth()),"crew split on relaunch");
        id=a.Peer.NoticeId;a.Peer.Input(new Order{op="patch",n=robot.id,m=1});
        Need(a.Peer.NoticeId>id && a.Hand.walk==0 && a.Hand.job==0,"wreck robot reclaimed");
        m.Tick(robot.done-w.frame+1);Mirror(m);
        Need(next.hull==100 && next.air==100 && next.pressure==100 && !w.holes.Any() && !w.events.Any(e=>e.kind=="seal"),"wreck seal leaked across relaunch");
        Console.WriteLine($"split {hull:00}/{size} cleared=walk+89/90+robot old=#{s.id} new=#{next.id} eligible={eligible}t relaunched={relaunched}t by=P{b.Hand.id} reunited={w.Count(next.id)} staleSeals=0");
    }
}
