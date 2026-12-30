using System.IO.Compression;
using System.Text;
using Solar;

// Real Stage-L sessions; never instantiate Direct, a TCP listener or a save slot.
// The driver checks Flight's corresponding outgoing orders before delivering each view.
sealed class Tape(StreamWriter output) {
    GameSession host, client, player;
    bool Solo => route is "free" or "mine" or "raid";
    Instruments panel;
    int serial, round, version;
    string route, saved;
    static void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    Passage Captain(int design, bool raid=false) => new Passage { name=$"Pilot {round}", design=design, crew=4, raid=raid };
    string Mate => $"Mate {round}";
    void NewWorld(int design, bool raid=false, bool load=false) {
        host = new GameSession(); serial++;
        host.Begin(Captain(design,raid), load && saved!=null ? Codec.Read<Ledger>(saved) : null);
        Check(host.State.frame==0 && host.Self.room==Room.Helm,"Not a fresh helm");
    }
    void Connect(string resume=null) {
        client=new GameSession();
        host.Send=(_,bytes)=>client.Receive(0,bytes);
        client.Send=(_,bytes)=>host.Receive(17,bytes);
        client.Request(new Passage {name=Mate,design=24,crew=4,join=-1,resume=resume});
        Check(client.Id>1 && client.Self.rank==1 && client.Self.ship==host.Self.ship && client.Resume!="" && host.Connections==1,"No officer");
    }
    void Start(string key, GameSession who) {
        version++; route=key; player=who; panel=new Instruments(who,Solo);
        Write("launch");
    }
    void Write(string step) {
        var packet=new {ui=player.Self==null?null:panel.View(),world=player.State,id=player.Id,
            online=!Solo,host=player.Hosting,channels=player.Connections,
            status="",version,notice=player.Notice,signal=player.NoticeId,paused=false};
        output.WriteLine($"{round}\t{serial}\t{route}\t{step}\t{Codec.Print(packet)}");
    }
    void Advance(int n) { for(int k=0;k<n;k++) host.Tick(); }
    void Press(string key, Room? room=null, int ticks=3) {
        panel.Press(key); Advance(ticks);
        Check(!room.HasValue || player.Self.room==room,$"{route} {key}: {player.Self.room} not {room}: {player.Notice}");
        Write(key);
    }
    void Walk() {
        var h=player.Self;
        float z=h.z;
        Check(player.Input(new Order {op="move",z=1}),"No motion");
        Advance(6); Write("forward");
        Check(player.Self.room==Room.Helm ? player.Vessel.throttle>.04f : Math.Abs(player.Self.z-z)>.1f,"Did not move in "+h.room);
        Check(player.Input(new Order {op="move"}),"No stop"); Advance(3); Write("still");
    }
    void Free() {
        NewWorld(2,load:true); Start("free",host);
        Walk(); Press("brake"); Press("cabin",Room.Cabin); Walk();
        Press("deck",Room.Deck); Press("helm",Room.Helm);
        Press("dock"); Check(host.Vessel.docked,"Not at port");
        Press("market",Room.Market); Walk();
        Check(panel.View().tab==6,"Missing Trade");
        // Bank a private, in-memory ledger. No real save writer is invoked.
        saved=Codec.Print(Ledger.Capture(host.Self,host.Vessel));
    }
    void Hosting() {
        NewWorld(5); Connect(); Start("host",host);
        Press("tab:5"); Press("cabin",Room.Cabin); Walk();
        int id=client.Id;
        string pass=client.Resume;
        host.Disconnect(17); Advance(3); Check(host.Connections==0,"Left peer still counted"); Write("drop");
        Connect(pass); Advance(3); Check(client.Id==id,"Officer seat not restored"); Write("restored");
        Press("tab:5"); Walk();
    }
    void Joining() {
        NewWorld(24); Connect(); Start("join",client);
        Check(client.Self.room==Room.Cabin,"Not in cabin"); Walk();
        Check(host.Input(new Order {op="dock"}),"Captain could not dock"); Advance(3); Write("captainDock");
        Press("market",Room.Market); Walk();
        int id=client.Id; string pass=client.Resume;
        host.Disconnect(17); Advance(6); Connect(pass); Advance(3);
        Check(client.Id==id && client.Self.name==Mate && client.Vessel.docked,"Rejoin lost the reserved officer");
        Start("resume",client); Press("market",Room.Market); Press("cabin",Room.Cabin); Walk();
        client.Disconnect(0); Check(client.State==null,"End of host retained state"); Write("hostEnded");
    }
    void Mining() {
        NewWorld(24); Start("mine",host); Press("ore"); Press("course");
        var s=host.Vessel;
        var n=host.State.nodes.Single(a=>a.id==s.nav);
        bool open=false;
        for(int i=0;i<600 && (V.Distance(s.p,n.p)>54 || s.v.Length()>8);i++) {
            Advance(3);
            if(!open && V.Distance(s.p,Orbit.Port())>104 && V.Distance(s.p,n.p)>60){Write("cruise");open=true;}
        }
        Write("arrived"); Press("mine"); Advance(15); Write("cutting");
        Check(open && host.Self.mine==n.id && n.progress>0,"No open water or cut");
    }
    // Extra isolation case: seed a parallel encounter. Damage, boarding and the
    // peer's movement all go through the Stage-L world/session implementation.
    void Board() {
        NewWorld(10,true); Connect();
        var target=host.State.ships.Single(s=>s.design==24);
        target.p=new V(46,1250,0); target.f=host.Vessel.f; target.v=default;
        Check(host.State.Hit(target,Area.Drive,40,host.Vessel.id)!=null && target.mode==Mode.Drifting,"Drive intact");
        Check(client.Input(new Order {op="board",n=target.id}),"Peer refused");
        Advance(3);
        Check(host.State.Player(client.Id).aboard==target.id&&client.Self.room==Room.Boarding,"Missing officer on prize");
        Start("board",host); Walk();
    }
    void Raid() {
        NewWorld(10,true); Start("raid",host);
        var s=host.Vessel; int old=s.id;
        Press("primary",ticks:1); Check(host.State.shots.Count>0,"No shot");
        Press("look",Room.Lookout); Press("flare"); Check(s.shield>0,"No intercept field");
        Press("helm",Room.Helm);
        // Reproducible impulses, not injected JSON or changes to the renderer.
        Check(host.State.Hit(s,Area.Hull,12)!=null,"Hull protected");
        Check(host.State.Hit(s,Area.ForeSail,10)!=null,"Sail protected");
        Advance(2); Write("breach"); Press("cabin",Room.Cabin); Walk(); Press("helm",Room.Helm);
        host.State.Hit(s,Area.Hull,200); Advance(3); Check(s.mode==Mode.Split,"No loss"); Write("split");
        Advance(154); Write("ready"); Press("relaunch",Room.Helm);
        Check(host.Vessel.id!=old && !host.Vessel.Lost(),"No new vessel"); Walk();
    }
    static void Main(string[] args) {
        using var stream=new GZipStream(new FileStream(args[0],FileMode.CreateNew),CompressionLevel.Fastest);
        using var output=new StreamWriter(stream,new UTF8Encoding(false)) { NewLine="\n" };
        var tape=new Tape(output);
        for(int i=1;i<=int.Parse(args[1]);i++) {
            tape.round=i;
            tape.Free(); tape.Hosting(); tape.Joining(); tape.Mining();
            if(args.Length>2 && args[2]=="--fx")tape.Board();
            tape.Raid();
        }
        Console.WriteLine($"{tape.serial} fresh worlds, {tape.version} launches; in-memory private joins/rejoins and relaunch checked");
    }
}
