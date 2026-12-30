using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

// Three ships at the normal spawn points. Every hand starts as a connected player.
sealed partial class Battle {
    readonly Dictionary<int,GameSession> peers = new();
    readonly GameSession host = new();
    readonly GameSession[] red, blue, grey;
    readonly Ship R, B, G;
    World W => host.State;
    Hand H(GameSession p) => W.Player(p.Id);

    GameSession Join(int ship=0, int design=2, string resume=null) {
        int key=100+peers.Count;
        var p=new GameSession(); peers.Add(key,p);
        p.Send=(_,data)=>host.Receive(key,data);
        p.Request(new Passage{name="Crew"+key,design=design,crew=3,join=ship,resume=resume});
        Check(p.Self!=null, "join denied: "+p.Notice);
        return p;
    }
    GameSession[] Crew(GameSession captain,int count) => Enumerable.Range(0,count)
        .Select(i=>i==0?captain:Join(captain.Self.ship)).ToArray();
    Battle(int r=3,int b=3,int g=3) {
        host.Send=(key,data)=>peers[key].Receive(0,data);
        host.Begin(new Passage{name="Grey",design=10,crew=3});
        var west=Join(design:5);var east=Join(design:2);
        G=host.Vessel;R=W.Find(east.Vessel.id);B=W.Find(west.Vessel.id);
        red=Crew(east,r); blue=Crew(west,b); grey=Crew(host,g);
        Check(W.people.All(p=>!p.bot),"unexpected watch crew");
        Do(east,"special",G.id,(int)Area.Drive); Tick(15);
        Check(G.mode==Mode.Drifting&&W.CanBoard(R,G)&&W.CanBoard(B,G),
              $"opening drive hit missing: {G.mode}, drive={W.Loss(G,Area.Drive)}, hull={G.hull}");
    }
    void Check(bool ok,string why) {
        if(!ok)throw new InvalidOperationException($"frame {W.frame}: {why}");
    }
    void Routes() {
        foreach(var p in W.people) {
            if(p.aboard==0)continue;
            var own=W.Find(p.ship); var deck=W.Find(p.aboard);
            if(p.hp<=0||p.exiled||own==null||own.Lost()||own.docked||deck==null||deck==own||deck.Lost()||deck.docked||deck.mode==Mode.Prize)
                throw new InvalidOperationException($"frame {W.frame}: stranded #{p.id}, home {p.ship}, aboard {p.aboard}");
        }
    }
    void Tick(int n=3) {for(int i=0;i<n;i++){host.Tick();Routes();}}
    void Do(GameSession p,string op,int n=0,int m=0,int k=0,bool deny=false) {
        // Host Input is authoritative; a successful retry can clear a notice and advance NoticeId.
        // Peer Input means 'sent'; refusals arrive synchronously on this wire.
        int before=p.NoticeId;
        bool ok=p.Input(new Order{op=op,n=n,m=m,k=k}) && (p.Hosting || p.NoticeId==before);
        Check(ok!=deny,$"#{p.Id} {op}({n},{m},{k}) "+(ok?"unexpectedly allowed":"denied: "+p.Notice));
        if(deny)Check(p.NoticeId>before && p.Notice!="",$"#{p.Id} {op}: missing fresh refusal");
        Routes();
    }
    void Board(GameSession p, Ship target) {
        Do(p,"board",target.id);
        Check(H(p).aboard==target.id && H(p).room==Room.Boarding,"wrong boarding destination");
    }
    void Withdraw(GameSession p,Ship s) {
        Check(p.Self.aboard!=0 && p.Self.aboard==H(p).aboard,"need a current client boarding snapshot");
        var ui=new Instruments(p); ui.Press("tab:2");
        Check(ui.View().items.Any(i=>i.key.StartsWith("board:")),"Stations has no way home");
        ui.Press("board"); // B must translate to return, including below decks.
        Home(p,s);
    }
    void Down(GameSession attacker,GameSession victim) {
        int kills=H(attacker).kills;
        for(int i=0;i<9 && H(victim).hp>0;i++) {
            Do(attacker,"strike",victim.Id,k:1);
            if(H(victim).hp>0)Tick(21);
        }
        Check(H(victim).hp==0 && H(victim).aboard==0 && H(attacker).kills==kills+1,"failed to down captain");
    }
    void Repair(Ship ship,GameSession engineer) {
        Do(engineer,"room",(int)Room.Deck);
        Do(engineer,"patch",W.holes.Single(h=>h.ship==ship.id&&h.zone==Area.Drive).id);
        Tick(630);
        Check(ship.mode==Mode.Sailing && W.Loss(ship,Area.Drive)==0,"drive not restored");
    }
    void Repair()=>Repair(G,grey[1]);
    void Home(GameSession p,Ship s) {
        var h=H(p);
        Check(h.hp>0 && !h.exiled && h.aboard==0 && h.ship==s.id && h.room==(h.rank==2?Room.Helm:Room.Cabin),
              $"#{p.Id}: ship {h.ship}, aboard {h.aboard}, {h.room}, hp {h.hp}; expected home #{s.id}");
    }
}
