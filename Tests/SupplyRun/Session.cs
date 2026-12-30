using Solar;
using static Supply;

// Production handshakes, orders, denials, 10 Hz compressed snapshots and local HUDs.
// Delivery is synchronous in memory. Only the host advances the world.
sealed class Sailor(GameSession session) {
    public readonly GameSession G=session;
    public readonly Instruments UI=new(session);
    public int Frames, Denials, Commands;
    public bool Coalesce;
    public int Id=>G.Id;
    public Ship S=>G.Vessel;
    public Hand H=>G.Self;
    public string Tag=>$"P{Id}/#{H.ship}";
    public Readout Panel(int tab) {
        UI.View();
        if(UI.Tab!=tab) UI.Press("tab:"+tab);
        var pane=UI.View();
        Need(pane.tab==tab,$"{Tag} cannot open {Instruments.Tabs[tab]}");
        return pane;
    }
    public string[] Rows(int tab)=>Panel(tab).items.Where(r=>r.key=="").Select(r=>r.text).ToArray();
    public void Require(int tab,params string[] rows) {
        var actual=Rows(tab);
        foreach(string row in rows) Need(actual.Contains(row),$"{Tag} missing '{row}': {string.Join(" | ",actual)}");
    }
    public void Show() {
        var rows=Rows(8);
        Need(rows.All(t=>t.Length<=33),$"{Tag} compact receipt overflow");
        Console.WriteLine($"  {Tag} balance={H.credits}, contract={H.contract}:{H.progress} | "+string.Join(" | ",rows));
    }
    public void Press(string key,string denied=null) {
        int before=G.NoticeId, packets=Denials, sent=Commands;
        UI.Press(key);
        if(!G.Hosting) {
            Need(Commands==sent+1,$"{Tag} did not send {key}");
            Need(Denials==packets+(denied==null?0:1),$"{Tag} unexpected reply to {key}: {G.Notice}");
        }
        if(denied!=null) Need(G.NoticeId>before&&G.Notice==denied,$"{Tag} expected {denied}, got {G.Notice}");
        else Need(G.NoticeId==before||G.Notice=="",$"{Tag} refused {key}: {G.Notice}");
    }
    public void Lock(int id) {
        UI.Press("target:"+id);
        Need(UI.View().locked==id,$"{Tag} missed lock #{id}");
    }
}

sealed partial class Voyage {
    public readonly GameSession Host=new();
    public World W=>Host.State;
    readonly Dictionary<int,Sailor> peers=new();
    public readonly Sailor[] Miners, Raiders;
    public Sailor M=>Miners[0];
    public Sailor R=>Raiders[0];
    public Ship Merchant=>W.Find(Person(M).ship);
    public Ship Attacker=>W.Find(Person(R).ship);
    public Hand Person(Sailor p)=>W.Player(p.Id);
    public Sailor[] Crew=>Miners.Concat(Raiders).ToArray();
    public Voyage(bool harbour) {
        Host.Send=(peer,packet)=>{
            var sailor=peers[peer];
            sailor.G.Receive(0,packet);
            if(packet[0]==Codec.Denied) sailor.Denials++;
            if(packet[0]!=Codec.Frame) return;
            Need(sailor.G.State.frame==W.frame&&sailor.G.State!=W,"remote did not adopt an independent world");
            sailor.Frames++;
            if(!sailor.Coalesce)sailor.UI.View();
            sailor.Coalesce=false;
        };
        Sailor Join(string name,int join,int design=5) {
            int peer=peers.Count+100;
            var g=new GameSession();var person=peers[peer]=new Sailor(g);
            g.Send=(_,packet)=>{ if(packet[0]==Codec.Run)person.Commands++;Host.Receive(peer,packet); };
            g.Request(new Passage{name=name,join=join,design=design,crew=3});
            Need(g.Id>1&&person.Frames==1&&g.Self!=null&&!g.Self.bot,$"failed to join {name}: {g.Notice}");
            return person;
        }
        Sailor first;
        if(harbour) {
            Host.BeginHarbour(false);Host.Tick();
            Need(Host.Uncrewed&&Host.Id==0&&Host.Self==null&&W.frame==0&&W.ships.Count==0&&W.nodes.Count==0,"an empty harbour acquired a captain or belt");
            first=Join("Kite",0);
        } else {
            Host.Begin(new Passage{name="Kite",design=5,crew=3,raid=false});
            first=new Sailor(Host);first.UI.View();
        }
        Miners=new[]{first,Join("Hail",harbour?first.S.id:-1),Join("Beam",first.S.id)};
        var hunter=Join("Kite",0,2);
        Raiders=new[]{hunter,Join("Hail",hunter.S.id),Join("Beam",hunter.S.id)};
        Sync();
        Need(W.nodes.Count==32&&W.ships.Count==2&&W.people.Count==6&&W.people.All(h=>!h.bot&&h.credits==250)&&
             Host.Uncrewed==harbour&&Host.Connections==(harbour?6:5)&&Crew.Select(p=>p.Id).Distinct().Count()==6,"bad opening roster");
        Console.WriteLine($"  {(harbour?"harbour":"host")} {Host.Connections} guests, miners {Tags(Miners)}, raiders {Tags(Raiders)}");
    }
    static string Tags(Sailor[] players)=>string.Join(",",players.Select(p=>p.Tag));
    public void Tick(int n) {
        Need(n>=0&&W.frame+n<=15500,"voyage budget");
        for(int i=0;i<n;i++) {
            Host.Tick();
            if(!Host.Uncrewed) M.UI.View();
        }
    }
    public void Sync()=>Tick(3-W.frame%3);
    public void Until(Func<bool> condition,int limit,string why) {
        int end=W.frame+limit;
        while(!condition()&&W.frame<end)Tick(1);
        Need(condition(),$"tick {W.frame}: {why}, M/R distance={V.Distance(Merchant.p,Attacker.p):F1}, nav={Merchant.nav}/{Attacker.nav}, mode={Merchant.mode}/{Attacker.mode}");
    }
    public void Wallets() {
        foreach(var p in Crew) foreach(var other in Crew) {
            var local=p.G.State.Player(other.Id);var host=Person(other);
            Need(local!=null&&local.credits==host.credits&&local.ship==host.ship&&local.contract==host.contract&&local.progress==host.progress&&local.exiled==host.exiled,$"{p.Tag} stale wallet P{other.Id}");
            var a=p.G.State.Find(local.ship);var b=W.Find(host.ship);
            Need((a.cargo,a.gold,a.claims,a.docked,a.mode)==(b.cargo,b.gold,b.claims,b.docked,b.mode),$"{p.Tag} stale hold #{a.id}");
        }
    }
    public void Start(int[] miners,int[] raiders) {
        R.Press("home");
        Until(()=>Attacker.nav==0&&V.Distance(Attacker.p,Orbit.Port())<=99,500,"second launch never reached port");Sync();
        foreach(var (team,jobs) in new[]{(Miners,miners),(Raiders,raiders)}) {
            var cap=team[0];cap.Press("dock");Sync();
            Need(cap.S.docked,"opening service");
            foreach(var sailor in team) {
                sailor.Press("market");Sync();
                for(int i=0;i<4;i++) {
                    Need(sailor.G.Input(new Order{op="move",x=i==0?0:1,z=i==0?1:0}),"walk");Tick(12);
                }
                Need(sailor.G.Input(new Order{op="move"}),"release");Sync();
                int job=jobs[Array.IndexOf(team,sailor)];
                var quote=sailor.Panel(6).items.SingleOrDefault(r=>r.key=="quest:"+job);
                Need(World.Vendor(sailor.H)==2&&quote?.sub=="+175 cr",$"{sailor.Tag} not at factor ({sailor.H.x}, {sailor.H.z})");
                sailor.Press(quote.key);Sync();
                Need(sailor.H.contract==job&&sailor.H.progress==0&&sailor.H.credits==250,"signing changed wallet or lost order");
                sailor.Press("cabin");Sync();
            }
            cap.Press("dock");Sync();
            Need(!cap.S.docked&&cap.H.room==Room.Helm,"cast off");
        }
        Wallets();
    }
    public Deposit Node(int seconds)=>W.nodes.First(n=>n.duration==seconds);
    public void Plot(Sailor cap,Deposit n) {
        cap.Lock(n.id);cap.Press("course");
        Need(W.Find(cap.S.id).nav==n.id,"pilot did not accept selected seam");
    }
    public void Arrive(Deposit n,params Sailor[] skippers) {
        bool Stopped(Sailor skipper) {
            var s=W.Find(skipper.S.id);
            return s.nav==0&&V.Distance(s.p,n.p)<=54&&s.v.Length()<3;
        }
        Until(()=>skippers.All(Stopped),2200,"could not reach "+n.duration+"s seam");Sync();
        foreach(var skipper in skippers) Need(Stopped(skipper),"outside working tether");
    }
}
