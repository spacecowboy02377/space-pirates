using Solar;

// No socket or file is required to play out the entire server session lifecycle here.
static partial class HarbourTests {
    static int checks;
    static void Need(bool ok,string reason){if(!ok)throw new Exception(reason);checks++;}
    sealed class Table {
        public readonly GameSession server=new GameSession();
        readonly Dictionary<int,GameSession> remote=new();
        public Table(bool raid){
            server.BeginHarbour(raid);
            server.Send=(i,p)=>remote[i].Receive(0,p);
        }
        public GameSession Join(int i,int ship=0,int hull=2,int crew=4,string resume=null){
            var guest=remote[i]=new GameSession();guest.Send=(_,p)=>server.Receive(i,p);
            guest.Request(new Passage{join=ship,name="Guest "+i,design=hull,crew=crew,resume=resume});return guest;
        }
        public void Leave(int i){server.Disconnect(i);remote.Remove(i);}
        public void Step(int n=3){while(n-->0)server.Tick();}
    }
    static void RoleHints(){
        foreach(string action in new[]{"room","brake","course","mine","dock","cast off","flare","receipt"}){
            var t=new Table(false);var captain=t.Join(1,hull:5);var officer=t.Join(2,captain.Vessel.id);
            if(action=="cast off")captain.Input(new Order{op="dock"});
            t.Step();var w=t.server.State;
            Need(officer.Self.rank==1&&officer.Vessel.docked==(action=="cast off"),"role fixture: "+action);
            if(action=="receipt")officer.Warn("Trade paid");
            else officer.Input(new Order{op=action=="cast off"?"dock":action,
                n=action=="room"?(int)Room.Helm:w.nodes[0].id});
            t.Step();string pending=officer.Notice;int serial=officer.NoticeId;
            bool keep=action=="receipt"||action=="flare";
            Need(pending.Length>0&&(keep||pending.Contains("captain")),action+" officer refusal not shown: "+pending);
            t.Leave(1);t.Step(2);
            Need(officer.Notice==pending&&officer.Self.rank==1,action+" changed before authoritative handover");
            t.Step(1);Need(officer.Self.rank==2&&officer.Notice==(keep?pending:"")&&officer.NoticeId==(keep?serial:serial+1),
                action+" advice after promotion: "+officer.Notice);
            t.Step(3);Need(officer.NoticeId==(keep?serial:serial+1),action+" repeated promotion signal");
        }
        Console.WriteLine("PASS promotion clears denied helm, brake, course, cutter and port advice; other warnings and receipts remain");
    }
    static void Launch(bool raid){
        var t=new Table(raid);var server=t.server;var state=server.State;
        t.Step(60);
        Need(server.Hosting&&server.Id==0&&server.Self==null&&server.Vessel==null&&server.Connections==0,"unexpected local player");
        Need(!server.Input(new Order{op="move",z=1})&&state.frame==0&&state.ships.Count==0&&state.nodes.Count==0,"empty harbour simulated");
        var stray=t.Join(100,-1);
        Need(stray.State==null&&stray.Notice.Contains("HUD #")&&stray.Notice.Contains("ship")&&server.Connections==0,"direct to a real berth, not a phantom host");
        var absent=t.Join(101,88);
        Need(absent.State==null&&absent.Notice.Contains("#88")&&state.frame==0,"no such ship");
        var a=t.Join(1,hull:24,crew:3);int ship=a.Vessel.id;
        Need(a.Id>1&&a.Self.rank==2&&a.Vessel.design==24&&a.State.Count(ship)==3,"first captain and requested design");
        Need(state.automated&&state.raiders==raid&&state.ships.Count==(raid?4:1)&&state.nodes.Count>0,"start mode and first belt");
        int nodes=state.nodes.Count;var officer=t.Join(2,ship);var rival=t.Join(3,hull:5,crew:12);t.Step();
        Need(state.nodes.Count==nodes&&server.Connections==3&&rival.State.ships.Count==(raid?5:2),"one shared map");
        Need(officer.Self.rank==1&&rival.Self.rank==2&&rival.State.Count(rival.Vessel.id)==12,"seats assigned");
        officer.Input(new Order{op="room",n=(int)Room.Helm});t.Step();
        Need(officer.Self.room!=Room.Helm&&officer.Notice.Length>0,"officer cannot steer");
        var savedId=a.Id;var ticket=a.Resume;t.Leave(1);t.Step();
        Need(server.Connections==2&&officer.Self.rank==2&&officer.Self.room==Room.Helm,"captain exit should not end the match");
        var origin=officer.Vessel.p;officer.Input(new Order{op="move",z=1});t.Step(30);
        Need(V.Distance(origin,officer.Vessel.p)>.05f&&rival.State.frame==officer.State.frame,"successor can sail");
        var back=t.Join(4,-1,resume:ticket);t.Step();
        Need(back.Id==savedId&&back.Self.rank==1&&back.Vessel.id==ship&&officer.Self.rank==2,"reservation follows actual role");
        Need(server.Self==null&&server.Connections==3&&server.BytesSent>0,"no local-only telemetry");
        Console.WriteLine($"PASS {(raid?"Raid":"Free sail")}: first launch, numbered enlistment, captain exit, succession, return and rival snapshots");
    }
    static void Empty(){
        var t=new Table(false);var a=t.Join(1);int id=a.Id;var before=t.server.State;t.Step(12);t.Leave(1);
        int empty=before.frame;t.Step(2700);
        Need(before.frame==empty+2700&&t.server.State==before,"inclusive 90s hold");
        var b=t.Join(2,-1,resume:a.Resume);
        Need(b.Id==id&&b.Self.rank==2&&!b.Vessel.ai,"captain back at 90s");
        t.Step(240);Need(t.server.State==before,"failed to cancel reset");
        t.Leave(2);t.Step(2701);var clean=t.server.State;
        Need(clean!=before&&clean.ships.Count==0&&clean.people.Count==0&&clean.frame==0,"world survived after holds elapsed");
        t.Step(500);Need(t.server.State==clean&&clean.frame==0,"idle churn");
        var c=t.Join(3,hull:10,crew:5,resume:b.Resume);
        Need(c.Id!=id&&c.Vessel.design==10&&c.State.ships.Count==1&&c.State.nodes.Count>0,"new voyage after reset");
        Console.WriteLine("PASS hold through tick 2700, continued voyage on return, final departure clears world after 2700, clean subsequent launch");
    }
    static void Full(){
        var t=new Table(false);var p=new List<GameSession>();
        foreach(int size in new[]{12,12,8}){
            var captain=t.Join(p.Count+1,crew:size);p.Add(captain);
            for(int i=1;i<size;i++)p.Add(t.Join(p.Count+1,captain.Vessel.id));
        }
        t.Step();Need(t.server.Connections==32&&p.Select(c=>c.Id).Distinct().Count()==32&&p.All(c=>c.State.frame==3),"all seats are playable");
        var w=t.server.State;Need(w.people.Count==32&&w.people.All(h=>!h.bot)&&w.ships.Count==3,"no hidden captain or hull");
        foreach(var s in w.ships){
            var crew=w.people.Where(h=>h.ship==s.id);
            Need(crew.Count(h=>h.rank==2)==1&&crew.Count(h=>h.rank==1)==2,"officer count");
        }
        var waiting=t.Join(33,ship:p.Last().Vessel.id);Need(waiting.State==null&&waiting.Notice.Contains("connections"),"32-seat match cap");
        t.Leave(32);var relief=t.Join(34,ship:p.Last().Vessel.id);
        Need(relief.Self!=null&&relief.Id!=p.Last().Id&&t.server.Connections==32,"freed transport slot creates a separate hand");
        Console.WriteLine("PASS 32 remote humans in 12/12/8, roles and cap, spare berth after departure");
    }
    static void Addresses(){
        foreach(var address in new[]{"localhost","127.0.0.1","10.10.9.9","172.16.8.2","172.31.9.10","192.168.130.18","100.64.1.2","100.127.4.5"})
            Need(Direct.PrivateBind(address,out _),"private interface refused");
        foreach(var address in new[]{"","0.0.0.0","::","::1","game.invalid","192.0.2.0","172.15.3.5","172.32.0.1","100.63.0.1","100.128.0.2","127.1"})
            Need(!Direct.PrivateBind(address,out _),"only private IPv4 interfaces permitted");
        Console.WriteLine("PASS loopback/private IPv4 address selection; no wildcard or public bind (parser only)");
    }
    static void Main(string[] args){
        Addresses();RoleHints();Launch(false);Launch(true);Empty();Full();
        if(args.Length==1){RunMatch(args[0],false);RunMatch(args[0],true);}
        Console.WriteLine($"PASS {checks} simulation and session checks");
    }
}
