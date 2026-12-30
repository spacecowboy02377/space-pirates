using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Solar;
using static Check;

// One in-process wire per guest. No world edits, transport sockets or save data.
sealed class Seat {
    public readonly GameSession Game;
    public readonly Instruments UI;
    readonly Action<string> record;
    public int Frames, Orders, Denials;
    public int Id=>Game.Id;
    public Hand H=>Game.Self;
    public Ship S=>Game.Vessel;
    public Readout View=>UI.View();
    public Seat(GameSession game,Action<string> trace){ Game=game;UI=new Instruments(game);record=trace; }
    public Readout Panel(int tab){
        UI.View();
        if(UI.Tab!=tab)Local("tab:"+tab);
        var r=View;
        Need(r.tab==tab,$"P{Id} cannot open {Instruments.Tabs[tab]}");
        return r;
    }
    public Choice Row(int tab,string stem){
        var panel=Panel(tab);
        var choice=panel.items.SingleOrDefault(i=>i.key==stem||i.key.StartsWith(stem+":",StringComparison.Ordinal));
        Need(choice!=null,$"P{Id}: missing {stem} in {panel.heading}: "+string.Join(" | ",panel.items.Select(i=>i.text+" "+i.sub)));
        return choice;
    }
    public void Click(int tab,string stem)=>Press(Row(tab,stem).key);
    public void Local(string action){
        int sent=Orders;
        record($"{Game.State.frame}:P{Id}:local:{action}");
        UI.Press(action);
        Need(Orders==sent,$"P{Id}: local {action} sent an order");
    }
    public void Lock(int number){
        Local(Row(1,"target:"+number).key);
        Need(View.locked==number&&View.targetChoice==number,$"P{Id}: failed chart lock #{number}");
        Panel(0);
    }
    public void Press(string action,string denied=null,bool local=false){
        int msg=Game.NoticeId, sent=Orders, n=Denials;
        record($"{Game.State.frame}:P{Id}:{action}");
        UI.Press(action);
        if(!Game.Hosting){
            Need(Orders==sent+(local?0:1),$"P{Id}: {action} wrong order count ({Orders-sent}): {Game.Notice}");
            Need(Denials==n+(denied==null||local?0:1),$"P{Id}: {action} unexpected denial count: {Game.Notice}");
        }
        if(denied!=null){
            Need(Game.NoticeId>msg&&Game.Notice.Contains(denied,StringComparison.OrdinalIgnoreCase),$"P{Id}: expected {denied} from {action}; got {Game.Notice}");
            Console.WriteLine($"  f{Game.State.frame} P{Id} {action}: {(local?"local":"denied")} | {Game.Notice}");
        } else Need(Game.NoticeId==msg||Game.Notice=="",$"P{Id}: {action} refused: {Game.Notice}");
    }
    public void Move(int x,int z){
        record($"{Game.State.frame}:P{Id}:move:{x}:{z}");
        Need(Game.Input(new Order{op="move",x=x,z=z}),"movement not submitted");
    }
    public Readout See(string point,int tab=0){
        var r=Panel(tab);
        Console.WriteLine($"  f{Game.State.frame} {point} P{Id} #{S.id} {r.rankName}/{r.roomName} · {r.target}: {r.details} | {r.primary} / {r.secondary} | tip={r.tip} | advice={r.advice} | warning={r.warning} | meter={r.activity} {r.fraction:P1}");
        if(tab!=0)Console.WriteLine("    "+r.heading+": "+string.Join(" | ",r.items.Select(i=>i.text+(i.sub==""?"":" ["+i.sub+"]"))));
        return r;
    }
}

sealed partial class CrewRun : IDisposable {
    readonly GameSession Host=new GameSession();
    readonly Dictionary<int,Seat> peers=new Dictionary<int,Seat>();
    readonly IncrementalHash traffic=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    readonly string name;
    readonly Seat Helm, Mate, Watch;
    readonly Seat[] crew;
    World W=>Host.State;
    int Now=>W.frame;
    Ship Main=>W.Find(Helm.S.id);
    static int Hold(Ship ship)=>ship.cargo+ship.gold;
    void Record(string value)=>traffic.AppendData(Encoding.UTF8.GetBytes(value+"\n"));
    public CrewRun(string label,int design,bool harbour,bool raid=false){
        name=label;
        Host.Send=(peer,packet)=>{
            var who=peers[peer];
            if(packet[0]!=Codec.Accepted){Record($"out:{peer}:{packet.Length}");traffic.AppendData(packet);}
            who.Game.Receive(0,packet);
            if(packet[0]==Codec.Denied)who.Denials++;
            if(packet[0]!=Codec.Frame)return;
            Need(who.Game.State!=W&&who.Game.State.frame==Now,"guest did not adopt independent snapshot");
            who.Frames++;who.UI.View();
        };
        Seat Join(Passage p){
            int peer=101+peers.Count;
            var seat=peers[peer]=new Seat(new GameSession(),Record);
            seat.Game.Send=(dest,data)=>{
                Need(dest==0,"guest not addressing host");
                Record($"in:{peer}:{data.Length}");traffic.AppendData(data);
                if(data[0]==Codec.Run)seat.Orders++;
                Host.Receive(peer,data);
            };
            seat.Game.Request(p);
            Need(seat.Id>1&&seat.H!=null&&!seat.H.bot&&seat.Frames==1,"no berth: "+seat.Game.Notice);
            return seat;
        }
        var sailing=new Passage{name="Rowan",design=design,crew=3,raid=raid,join=0};
        if(harbour){Host.BeginHarbour(raid);Helm=Join(sailing);}
        else {Host.Begin(sailing);Helm=new Seat(Host,Record);Helm.UI.View();}
        // The friend's design preference must not launch or replace the selected hull.
        Mate=Join(new Passage{name="Finch",design=design==24?2:24,crew=3,join=harbour?Main.id:-1});
        Watch=Join(new Passage{name="Finch",design=design==5?10:5,crew=3,join=Main.id});
        crew=new[]{Helm,Mate,Watch};
        Tick(3);
        Need(Host.Uncrewed==harbour&&Host.Connections==(harbour?3:2)&&W.ships.Count==(raid?4:1)&&W.nodes.Count==32,"wrong world");
        Need(W.Count(Main.id)==3&&crew.Select(p=>p.Id).Distinct().Count()==3&&crew.All(p=>p.S.id==Main.id&&p.S.design==design&&p.H.credits==250&&p.H.contract==0&&!p.H.bot),"crew allocation or wallet");
        Need(crew.Select(p=>p.H.rank).SequenceEqual(new[]{2,1,1})&&Helm.H.room==Room.Helm&&Mate.H.room==Room.Cabin&&Watch.H.room==Room.Cabin,"wrong starting roles");
        Need(crew.All(p=>p.View.ship==Main.id&&p.S.name==Main.name)&&Mate.H.name==Watch.H.name,"crew launch or callsign");
        Console.WriteLine($"START {label} {(harbour?"harbour":"playing host")} {(raid?"Raid":"Free sail")} {design:00} {Main.name} #{Main.id} | captain P{Helm.Id} + officers P{Mate.Id},P{Watch.Id}");
    }
    public void Dispose()=>traffic.Dispose();
    void Tick(int count=3){
        Need(count>=0&&Now+count<14000,"tick bound");
        for(int i=0;i<count;i++){
            Host.Tick();
            if(!Host.Uncrewed)Helm.UI.View();
        }
    }
    void Until(Func<bool> condition,int limit,string goal){
        int end=Now+limit;
        while(!condition()&&Now<end)Tick();
        Need(condition(),$"f{Now}: {goal} timed out; nav={Main.nav} {Main.mode}, speed={Main.v.Length():F2}, lock={Helm.View.target} dist={Helm.View.distance:F1}");
    }
    public void Finish(){
        Need(peers.Values.All(p=>p.Frames==1+Now/3&&p.Game.State.frame==Now),"missing 10 Hz snapshot");
        foreach(var p in crew)foreach(var q in crew){
            var h=p.Game.State.Player(q.Id);
            var s=p.Game.State.Find(h.ship);
            Need((h.ship,h.rank,h.credits,h.progress,h.contract,h.mine,s.gold,s.cargo)==(q.S.id,q.H.rank,q.H.credits,q.H.progress,q.H.contract,q.H.mine,q.S.gold,q.S.cargo),"settlement not mirrored");
        }
        Console.WriteLine($"TRACE {name} f{Now} frames={peers.Values.Sum(p=>p.Frames)} orders={peers.Values.Sum(p=>p.Orders)} denials={peers.Values.Sum(p=>p.Denials)} wallets={string.Join('/',crew.Select(p=>p.H.credits))} sha256={Convert.ToHexString(traffic.GetHashAndReset())}");
    }
}
