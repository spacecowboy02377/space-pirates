using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

// Only in-memory transport. The ordinary remote command codec, peers and snapshots are live.
sealed partial class Convoy {
    sealed class Seat {
        public readonly GameSession game = new GameSession();
        public readonly Instruments ui;
        public Seat() { ui=new Instruments(game); }
        public Hand H => game.Self;
        public Ship S => game.Vessel;
        public Readout View => ui.View();
        public Readout Panel(int tab) {
            ui.View();
            if (ui.Tab!=tab) ui.Press("tab:"+tab);
            var v=View;
            Need(v.tab==tab,$"{H.name} cannot open {Instruments.Tabs[tab]}: {v.warning}");
            return v;
        }
        public void Click(int tab,string key) {
            var panel=Panel(tab);
            var row=panel.items.SingleOrDefault(x=>x.key==key||x.key.StartsWith(key+":",StringComparison.Ordinal));
            Need(row!=null,$"{H.name} missing {key} in {panel.heading}: "+string.Join(" / ",panel.items.Select(r=>r.text+" "+r.sub)));
            Press(row.key);
        }
        public void Press(string key) {
            int old=game.NoticeId;
            ui.Press(key);
            Need(old==game.NoticeId||string.IsNullOrEmpty(game.Notice),$"{H.name} {key} denied: {game.Notice}");
        }
        public void Secondary(string expected) {
            var v=View;
            Need(v.secondaryKey==expected,$"{H.name} F says {v.secondary} instead of {expected}");
            Press(v.secondaryKey);
        }
        public string Denied(string key) {
            int old=game.NoticeId;
            ui.Press(key);
            Need(old!=game.NoticeId && !string.IsNullOrWhiteSpace(game.Notice),$"{H.name} {key} expected denial");
            return game.Notice;
        }
        public void Lock(int id) {
            Click(1,"target:"+id);
            Need(View.locked==id,$"{H.name} wrong chart lock");
        }
        public void Move(int x,int z) => Need(game.Input(new Order{op="move",x=x,z=z}),H.name+" walk");
    }

    readonly List<Seat> seats=new List<Seat>();
    Seat A => seats[0];
    Seat B => seats[1];
    Seat C => seats[2];
    Seat D => seats[3];
    World W => A.game.State;
    int Frame => W.frame;
    static void Need(bool ok,string what) { if (!ok) throw new InvalidOperationException(what); }
    void Log(string message) => Console.WriteLine($"f{Frame,5} | {message}");
    void Join(string name,int hull) {
        int peer=seats.Count;
        var seat=new Seat(); seats.Add(seat);
        seat.game.Send=(_,packet)=>A.game.Receive(peer,packet);
        seat.game.Request(new Passage{name=name,join=hull});
        Need(seat.H!=null && seat.H.ship==hull && !seat.H.bot,"join: "+seat.game.Notice);
    }
    Convoy() {
        seats.Add(new Seat());
        A.game.Begin(new Passage{design=2,crew=6,name="Ash",raid=true});
        A.game.Send=(peer,packet)=>seats[peer].game.Receive(0,packet);
        Join("Birch",A.S.id); Join("Cedar",A.S.id);
        Tick();
        Need(W.raiders && W.ships.Count(s=>s.ai)==3 && B.H.rank==1 && C.H.rank==1,"Raid or crew missing");
    }
    void Tick(int frames=3) {
        Need(frames%3==0 && frames>0,"sample on client frames");
        while(frames>0) {
            for(int i=0;i<3;i++) A.game.Tick();
            frames-=3;
            if (Frame%30==0) Observe();
        }
    }
    void Observe() { foreach(var seat in seats) seat.ui.View(); }
    void Until(Func<bool> ready,int seconds,string stage) {
        int end=Frame+seconds*30;
        while (!ready() && Frame<end) Tick();
        Need(ready(),stage+" timed out");
    }
    void Sync() {
        foreach(var seat in seats) {
            var h=W.Player(seat.game.Id); var s=W.Find(h.ship);
            Need(seat.game.State.frame==Frame && seat.S.id==h.ship && seat.H.credits==h.credits && seat.H.contract==h.contract && seat.H.progress==h.progress && seat.S.cargo==s.cargo && seat.S.gold==s.gold && seat.S.docked==s.docked && seat.S.leader==s.leader && seat.S.order==s.order,"snapshot: "+h.name);
        }
    }
    void Walk(int x,int z,int periods) {
        for(int i=0;i<periods;i++) { foreach(var s in seats) s.Move(x,z); Tick(12); }
        foreach(var s in seats) s.Move(0,0);
        Tick();
    }
    void Market(int direction) {
        foreach(var s in seats) s.Press("market");
        Tick(); Walk(direction,1,4);
        Need(seats.All(s=>World.Vendor(s.H)==direction+1),"missed stall");
    }
    void Sign(int job) {
        foreach(var s in seats) s.Click(6,"quest:"+job);
        Tick(); Sync();
        Need(seats.All(s=>s.H.contract==job && s.H.progress==0),"signing failed");
        Log("All signed: "+Instruments.Contracts[job]);
    }
    int[] Wallets() => seats.Select(x=>x.H.credits).ToArray();
    static int Hold(Ship s) => s.cargo+s.gold;
    static float Port(Ship s) => V.Distance(Orbit.Port(),s.p);
    void Dump() {
        foreach(var s in W.ships) Log($"#{s.id} {s.name} {s.mode} F{s.Faction()} port={Port(s):F1} nav={s.nav} ord={s.order} focus={s.focus} cargo={s.cargo}+{s.gold} hull={s.hull:F1} air={s.air:F1} ammo={s.ammo} combat={s.combat:F1} nearest="+string.Join(" ",W.nodes.OrderBy(x=>V.Distance(x.p,s.p)).Take(3).Select(x=>$"#{x.id}/{V.Distance(x.p,s.p):F0}m/{x.owner}/{x.cool:F0}")));
    }
    void Commission() {
        A.Press("dock"); Tick(); Market(1); Sign(3);
        A.Press("dock"); Tick();
        var raid=W.ships.Where(x=>x.ai).OrderBy(x=>V.Distance(A.S.p,x.p)).First();
        A.Lock(raid.id); A.Click(3,"area:"+(int)Area.Drive);
        B.Lock(raid.id); B.Press("look"); Tick(); B.Secondary("spot"); Tick();
        A.Press("course");
        Until(()=>A.View.distance<110,6,"lance approach");
        Log($"{A.View.target} {A.View.distance:F1}m {A.View.zoneName} {A.View.primary}");
        A.Press("primary");
        Until(()=>W.CanBoard(A.S,raid),12,"approach drift");
        A.Press("board"); Tick();
        // A healthy defending captain resists a passive boarder. Fight for surrender.
        var skipper=W.Captain(raid.id);
        int deadline=Frame+8*30;
        while(raid.mode!=Mode.Surrendered && Frame<deadline){
            if(A.H.hp>0 && A.H.aboard==raid.id && A.H.delay==0 && skipper.hp>0){
                A.Press("pick:"+skipper.id); A.Press("sidearm");
            }
            Tick();
        }
        Need(raid.mode==Mode.Surrendered,"raider surrender timed out");
        Need(raid.cargo==55 && raid.gold==0 && !raid.settled,"unexpected NPC cargo");
        A.Click(5,"accept"); Tick();
        Need(raid.mode==Mode.Prize && seats.All(x=>x.H.progress==1) && Hold(A.S)==160 && Hold(raid)==0,"capture and contract credit");
        A.Click(5,"pick:"+B.H.id); A.Click(5,$"appoint:{B.H.id}:{raid.id}"); Tick();
        Need(B.H.ship==raid.id && B.H.rank==2 && B.S.leader==A.S.id && B.S.order==A.S.id && !B.S.ai && B.H.progress==1,"human appointment");
        Join("Dune",raid.id); Tick(); Sync();
        Need(C.H.ship==A.S.id && D.H.ship==B.S.id && seats.All(x=>!x.H.bot && x.H.credits==250)
            && W.Captain(A.S.id).id==A.H.id && W.Captain(B.S.id).id==B.H.id,"human crews changed");
        Log($"Two crews Ash+Cedar #{A.S.id}, Birch+Dune #{B.S.id}. Holds {Hold(A.S)}/{Hold(B.S)}, prize progress {string.Join("/",seats.Select(s=>s.H.progress))}");
        B.Lock(-1);
        Log($"Birch under orders: {B.View.pilotHint}; P: {B.Denied("home")}");
        A.Click(5,"release:"+B.S.id); Tick();
        Need(B.S.order==0 && B.S.leader==A.S.id && B.View.canPilot,"release helm");
        A.Press("home"); B.Press("home"); Tick();
        Until(()=>Port(A.S)<=99 && Port(B.S)<=99,25,"reach Anchorage");
        Log("Pre-service: "+A.Denied("dock")+" / "+B.Denied("dock"));
        Until(()=>A.S.combat==0 && B.S.combat==0,35,"port lock");
        Observe(); B.Press("dock"); Tick(); Sync(); Observe();
        Need(Wallets().SequenceEqual(new[]{250,425,250,250}) && Hold(A.S)==160,"transferred quest vs hull share");
        A.Press("dock"); Tick(); Sync(); Observe();
        Need(Wallets().SequenceEqual(new[]{505,425,505,250}) && seats.All(x=>x.H.contract==0 && x.S.docked && Hold(x.S)==0),"setup service");
        Log("Setup (Ash/Birch/Cedar/Dune) NPC hold 55 + first capture 105 -> shares 80/0/80/0; contracts 175/175/175/0; balances "+string.Join("/",Wallets()));
    }
}
