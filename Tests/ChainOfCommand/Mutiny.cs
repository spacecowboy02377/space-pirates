using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

// All fighters have their own controller. In-memory GameSession packets only, no sockets.
// Observe 10 Hz snapshots; time inputs at human rather than minimum cooldown intervals.
sealed class Mutiny {
    enum Plan { Solo, Pair, Guard, Blade }
    readonly GameSession host = new();
    readonly List<GameSession> players = new();
    readonly List<Instruments> panel = new();
    readonly List<string> events = new();
    World W => host.State;
    Hand H(int i) => W.Player(players[i].Id);
    int start;

    Mutiny(int size) {
        host.Begin(new Passage { name="Ash", crew=size, design=24, raid=false });
        players.Add(host);
        host.Send = (peer,data) => players[peer].Receive(0,data);
        while (players.Count<size) {
            int id=players.Count;
            var client=new GameSession(); players.Add(client);
            client.Send=(_,data)=>host.Receive(id,data);
            client.Request(new Passage { name="Crew "+id, join=host.Vessel.id, design=24 });
            Need(client.Self!=null && !client.Self.bot,"new player failed to sign on");
        }
        foreach (var p in players) panel.Add(new Instruments(p));
        Tick();
        Need(W.people.Count==size && W.people.All(h=>!h.bot && h.blade==0 && h.gun==0),"expected only stock human berths");
        for (int i=0;i<size;i++) {
            int role=i==0 ? 2 : i<=2 ? 1 : 0;
            int hp=role==2 ? 240 : role==1 ? 160 : 120;
            var view=panel[i].View();
            Need(view.rank==role && view.hpMax==hp && players[i].Self.hp==hp && H(i).hp==hp,"newcomer role/HP");
        }
    }
    void Need(bool ok,string reason) {
        if (!ok) throw new Chain.Violation($"mutiny t={W.frame}: {reason} [{string.Join(' ',events)}]");
    }
    void Tick(int count=3) { for (int t=0;t<count;t++) host.Tick(); }
    void Press(int i,string key) {
        int notice=players[i].NoticeId;
        panel[i].Press(key);
        Need(players[i].NoticeId==notice,$"#{i} {key} rejected: {players[i].Notice}");
    }
    void Row(int i,string key) {
        Need(panel[i].View().items.Any(c=>c.key==key),$"#{i} Crew panel missing {key}");
        Press(i,key);
    }
    void Raise(int i) {
        Row(i,"mutiny");
        Need(H(i).rebel && W.Opposed(H(i),H(0)),"red flag not raised");
        events.Add($"{W.frame-start}:R{i}");
    }
    void Attack(int from, int to, bool blade=false) {
        var a=H(from); var b=H(to); float hp=b.hp;
        Need(a.hp>0 && b.hp>0 && a.delay==0 && W.Opposed(a,b),"invalid combat turn");
        Row(from,"pick:"+b.id);
        var r=panel[from].View();
        Need(r.foe==b.id && r.pick==b.id,"target selection drift");
        if (a.rank==0) Need(r.items.All(x=>x.key!="sidearm"),"deckhand offered a mutiny sidearm");
        float damage=blade?43:from==0?49.6f:32;
        Row(from,blade?"sword":"sidearm");
        var e=W.events.Last(x=>x.victim!=0);
        Need(e.who==a.id && e.victim==b.id && e.frame==W.frame && e.kind==(blade?"cutlass":"bullet") &&
             Math.Abs(b.hp-Math.Max(0,hp-damage))<.001f,"strike receipt, HP or weapon mismatch");
        events.Add($"{W.frame-start}:{from}>{to}={b.hp:F1}");
    }
    void Walk(int i,float x,float z) => players[i].Input(new Order {op="move", x=x, z=z});
    bool Wave(Plan plan,int reaction,int cadence) {
        bool pair=plan==Plan.Pair || plan==Plan.Guard, blade=plan==Plan.Blade;
        int first=blade?3:1;
        float hp=H(0).hp;
        events.Clear();
        Press(first,"deck");
        if (pair) Press(2,"deck");
        Tick();
        if (!blade) Walk(first,1,0);
        if (pair) Walk(2,-1,0);
        Tick(12);
        Need(World.Helm(H(0),host.Vessel) && V.Distance(W.Position(H(first)),W.Position(H(0)))>9,"not a helm ambush");
        foreach (var p in panel) p.Press("terms");
        Row(first,"pick:"+H(0).id);
        if (pair) Row(2,"pick:"+H(0).id);
        start=W.frame;
        Raise(first);
        for (int t=0;t<=300;t+=3) {
            if (pair && t==3) Raise(2);
            if (blade && t<=24 && t%12==0) Walk(first,0,-1);
            if (blade && t==27) Walk(first,0,0);
            if (t==12 && plan==Plan.Guard) Press(3,"deck");
            int open=blade?27:6;
            if (H(first).rebel && t>=open && (t-open)%(blade?30:cadence)==0) Attack(first,0,blade);
            if (pair && H(0).hp>0 && H(2).rebel && t>=9 && (t-9)%cadence==0) Attack(2,0);
            if (H(0).hp==0) break;
            if (t>=reaction && (t-reaction)%cadence==0) Attack(0,H(first).rebel ? first : 2);
            if (!W.people.Any(h=>h.rebel)) break;
            if (plan==Plan.Guard && t>=21 && (t-21)%30==0) Attack(3,H(first).rebel ? first : 2,true);
            if (!W.people.Any(h=>h.rebel)) break;
            Tick();
        }
        int duration=W.frame-start;
        Tick();
        var cap=W.Captain(host.Vessel.id);
        Need(!W.people.Any(h=>h.rebel) && W.people.Count(h=>h.rank==2)==1 && cap.hp>0 && World.Helm(cap,host.Vessel),"unresolved fight");
        Need(players.All(p=>p.State.Captain(p.Self.ship).id==cap.id && p.State.frame==W.frame),"crew views disagree on command");
        bool won=cap.id!=host.Id;
        Need(won==(H(0).hp==0),"skipper status");
        Console.WriteLine($"  {plan} startHP={hp:F1} react={reaction}t cadence={cadence}t end={duration}t ({duration*World.Dt:F2}s) " +
                          $"{(won?"fell":"held")} originalHP={H(0).hp:F1} | {string.Join(' ',events)}");
        return won;
    }
    public static void Ambushes() {
        foreach (int cadence in new[]{24,30}) foreach (int react in new[]{12,24}) {
            var one=new Mutiny(3); var two=new Mutiny(3);
            one.Need(!one.Wave(Plan.Solo,react,cadence),"solo pistol beat a fresh returning captain");
            two.Need(two.Wave(Plan.Pair,react,cadence),"two active officers failed to focus a fresh captain");
        }
        var guard=new Mutiny(4);
        guard.Need(!guard.Wave(Plan.Guard,12,24),"loyal blade failed to break the paired assault");
        var blade=new Mutiny(4);
        blade.Need(!blade.Wave(Plan.Blade,12,24),"solo deckhand won the approach at a guarded helm");
    }
    public static void Rematch() {
        var duel=new Mutiny(3);
        duel.Need(!duel.Wave(Plan.Solo,12,24),"first attack should be repelled");
        float wound=duel.H(0).hp;
        int down=duel.W.frame-3;
        while (duel.H(1).hp==0 && duel.W.frame-down<345) duel.Tick();
        duel.Need(duel.H(0).hp==wound && duel.H(1).hp==160 && !duel.H(1).rebel && duel.H(1).rank==1,"recovery silently healed captain or changed officer");
        Console.WriteLine($"  same officer recovered +{duel.W.frame-down}t; last captain wound retained, no port service");
        duel.Need(duel.Wave(Plan.Solo,12,24),"unassisted repeat attack lost against wounded captain");
        var late=new Mutiny(3);
        late.Need(late.Wave(Plan.Solo,114,24),"distracted captain survived a clean solo ambush");
    }
}
