using Solar;

// All actions use GameSession.Input or Instruments.Press; only the transport is replaced.
// In particular a remote Input(true) means sent, not accepted. Count the host's Denied packet.
static partial class Pay {
    static void Check(bool ok,string why) {
        if(!ok) throw new InvalidOperationException(why);
    }
    static string Vector(IEnumerable<int> v) => "["+string.Join(",",v)+"]";

    sealed class Match {
        public readonly GameSession Host=new();
        public readonly List<GameSession> Team=new(); // original enlistment order
        public World W=>Host.State;
        public Ship S=>Host.Vessel;
        public Hand Hand(GameSession g)=>W.Player(g.Id);
        public IEnumerable<Hand> Bots=>W.people.Where(p=>p.ship==S.id && p.bot);
        readonly Dictionary<int,GameSession> wire=new();
        readonly Dictionary<GameSession,Instruments> controls=new();
        readonly Dictionary<GameSession,ShipLog> logs=new();
        int serial=100,commands,denials;
        public Match(int humans,int berths=0,bool raid=false) {
            Host.Begin(new Passage{name="Skipper",design=2,crew=Math.Max(berths,humans),raid=raid});
            Host.Send=(peer,packet)=>{
                var client=wire[peer];
                if(packet[0]==Codec.Denied) denials++;
                client.Receive(0,packet);
                if(packet[0]!=Codec.Frame) return;
                Check(client.State?.frame==W.frame,"peer missed a snapshot");
                Observe(client);
            };
            Register(Host); Observe(Host); Team.Add(Host);
            for(int i=1;i<humans;i++) Team.Add(Join(-1));
            Tick(3);
            Check(Host.Connections==humans-1 && Bots.Count()==Math.Max(berths-humans,0),"wrong crew mix");
            Check(Team.All(g=>!Hand(g).bot && Hand(g).ship==S.id && Hand(g).credits==250),"initial berth or purse");
            Check(Team.Count(g=>Hand(g).rank==2)==1 && Team.Count(g=>Hand(g).rank==1)==2,"rank distribution");
        }
        void Register(GameSession g) { controls.Add(g,new Instruments(g)); logs.Add(g,new ShipLog()); }
        void Observe(GameSession g)=>logs[g].Observe(g.State,g.Vessel,g.Self);
        public GameSession Join(int ship,string ticket=null,bool refused=false) {
            int peer=++serial;
            var g=new GameSession(); Register(g); wire.Add(peer,g);
            g.Send=(to,packet)=>{
                Check(to==0,"command not addressed to host");
                if(packet[0]==Codec.Run) commands++;
                Host.Receive(peer,packet);
            };
            g.Request(new Passage{join=ship,name="Sailor"+peer,design=10,crew=3,resume=ticket});
            if(refused) {
                Check(g.Self==null && g.Notice.Contains("No open berth"),"overflow berth granted");
                wire.Remove(peer);
            } else Check(g.Self!=null && g.Resume.Length!=0 && g.State!=W,"join failed: "+g.Notice);
            return g;
        }
        public void Drop(GameSession g) {
            var peer=wire.Single(p=>p.Value==g).Key;
            Host.Disconnect(peer); wire.Remove(peer); Team.Remove(g);
        }
        public void Tick(int count) {
            while(count-->0) { Host.Tick(); Observe(Host); }
        }
        public void Sync()=>Tick(3-W.frame%3);
        public void Until(Func<bool> ready,int max,string reason) {
            int end=W.frame+max;
            while(W.frame<end && !ready()) Tick(1);
            Check(ready(),$"tick {W.frame}: {reason}");
        }
        public void Order(GameSession g,string op,int n=0,int m=0,int k=0,float x=0,float y=0,float z=0,bool ok=true) {
            int before=commands,rejects=denials;
            bool sent=g.Input(new Order{op=op,n=n,m=m,k=k,x=x,y=y,z=z});
            if(g!=Host) Check(sent && commands==before+1,"no Run packet for "+op);
            bool accepted=g==Host?sent:denials==rejects;
            Check(accepted==ok,$"tick {W.frame} #{g.Id} {op}({n},{m},{k}) expected {ok}, got {accepted}: {g.Notice}");
            Observe(Host);
        }
        public Instruments UI(GameSession g)=>controls[g];
        public void Press(GameSession g,string key,bool ok=true) {
            int before=commands,rejects=denials,notice=g.NoticeId;
            controls[g].Press(key);
            if(g!=Host) Check(commands==before+1,"no Run packet for "+key);
            bool accepted=g==Host?g.NoticeId==notice || g.Notice=="":denials==rejects;
            Check(accepted==ok,$"tick {W.frame} #{g.Id} {key} expected {ok}, got {accepted}: {g.Notice}");
            Observe(Host);
        }
        public void Expect(GameSession g,params string[] rows) {
            Observe(g);
            var actual=logs[g].Summary();
            foreach(string row in rows) Check(actual.Contains(row),$"#{g.Id} missing '{row}': "+string.Join(" | ",actual));
        }
        public void CompareWallets() {
            var expected=Team.Select(g=>Hand(g).credits).ToArray();
            foreach(var g in Team) {
                Check(g.State.frame==W.frame && g.Vessel.docked==S.docked && g.Vessel.cargo==S.cargo && g.Vessel.gold==S.gold,"stale vessel");
                Check(expected.SequenceEqual(Team.Select(p=>g.State.Player(p.Id).credits)),"stale wallet on #"+g.Id);
            }
        }
    }
}
