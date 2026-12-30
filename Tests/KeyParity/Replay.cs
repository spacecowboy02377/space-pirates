using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Solar;
using UnityEngine;
using Keys = Solar.Input;

// Native and WebGL have independent controllers and authoritative worlds. The two
// probes in run.mjs observe Press and Act, including denials and nested use -> patch.
sealed class Journal {
    public static Journal Current;
    public int Id;
    public readonly List<string> Press=new();
    public readonly List<object> Calls=new();
    public string Order="";
    public void Record(int id,Order o,bool ok){
        if(id!=Id)return;
        Calls.Add(new {o.op,o.n,o.m,o.k,o.x,o.y,o.z,ok});
        Order+=(Order==""?"":" ")+(ok?"":"!")+o.op;
    }
}

// RadioWatch's Browser.cs sink pattern. Bridge.Serve, sockets and timers are not run.
sealed class FrameSink : WebSocket {
    public string Text;
    public Readout LastShown;
    public override Task SendAsync(ArraySegment<byte> b,WebSocketMessageType type,bool end,CancellationToken ct){
        if(type!=WebSocketMessageType.Text||!end)throw new Exception("Expected a complete view");
        Text=Encoding.UTF8.GetString(b);
        using var doc=JsonDocument.Parse(Text);
        LastShown=Codec.Read<Readout>(doc.RootElement.GetProperty("ui").GetRawText());
        return Task.CompletedTask;
    }
    public override WebSocketState State=>WebSocketState.Open;
    public override WebSocketCloseStatus? CloseStatus=>null;
    public override string CloseStatusDescription=>null;
    public override string SubProtocol=>null;
    public override void Abort()=>throw new NotSupportedException();
    public override Task CloseAsync(WebSocketCloseStatus s,string d,CancellationToken c)=>throw new NotSupportedException();
    public override Task CloseOutputAsync(WebSocketCloseStatus s,string d,CancellationToken c)=>throw new NotSupportedException();
    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> b,CancellationToken c)=>throw new NotSupportedException();
    public override void Dispose(){}
}
sealed class Request {
    public bool reset {get;set;}
    public bool feed {get;set;}=true;
    public string fixture {get;set;}
    public string mode {get;set;}
    public int hull {get;set;}
    public string mouse {get;set;}
    public string click {get;set;}
    public double ms {get;set;}
    public string[] keys {get;set;}=Array.Empty<string>();
    public JsonElement[] packets {get;set;}=Array.Empty<JsonElement>();
}
sealed class Voyage : IDisposable {
    const BindingFlags Fields=BindingFlags.NonPublic|BindingFlags.Instance;
    readonly GameSession host=new(),player;
    readonly Flight flight;
    readonly Direct privateHost;
    readonly FrameSink sink;
    readonly Bridge bridge;
    readonly Action<byte[]> dispatch;
    readonly Func<CancellationToken,Task> frame;
    readonly Ship rival;
    readonly Instruments panel;
    public string Packet=>sink.Text;
    public World W=>host.State;
    public Hand H=>W.Player(player.Id);
    public Ship S=>W.Find(H.ship);
    public string WorldState=>Codec.Print(W);
    Journal journal;
    double ticks;
    static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,Fields).SetValue(obj,value);
    bool Paused=>flight!=null?flight.Paused:(bool)typeof(Bridge).GetField("paused",Fields).GetValue(bridge);
    public Voyage(Request config,bool native){
        Journal.Current=null;
        bool solo=config.mode=="solo",join=config.mode is "officer" or "deckhand" or "captain";
        var passage=new Passage{name="Pilot",crew=6,design=config.hull,raid=config.fixture=="raid"};
        host.Begin(passage);
        if(config.mode=="deckhand"){
            W.Enlist(81,"First",host.Vessel.id);W.Enlist(82,"Second",host.Vessel.id);
        }
        player=join?new GameSession():host;
        var berth=new Passage{name="Mate",design=config.hull,crew=4,join=config.mode=="captain"?0:-1};
        // Direct is wired to RadioWatch/Lab's memory-only Wire. No real Wire.cs is compiled.
        if(native){
            Keys.Next();Keys.Point(null);Time.realtimeSinceStartupAsDouble=0;Time.unscaledDeltaTime=0;
            flight=new Flight();flight.InvokeEvent("Awake");
            if(!solo){
                var local=new Direct(host,passage,"lab",28777,"test-only");
                if(join)privateHost=local;
                Set(flight,"link",join?new Direct(player,berth,"lab",28777,"test-only"):local);
            }
        }else if(join){
            host.Send=(_,data)=>player.Receive(0,data);
            player.Send=(_,data)=>host.Receive(1,data);
            player.Request(berth);
        }
        if(H==null||H.rank!=(config.mode=="officer"?1:config.mode=="deckhand"?0:2))throw new Exception("Berth not admitted");
        rival=Fixtures.Configure(this,config.fixture);
        if(join)player.Receive(0,Codec.Snapshot(W));
        panel=new Instruments(player,solo);
        if(native){
            // No SoloSlot: exactly the controller seam used by HelmPause.
            typeof(Flight).GetProperty("Session").SetValue(flight,player);
            typeof(Flight).GetProperty("Panel").SetValue(flight,panel);
            flight.InvokeEvent("Show");
        }else{
            sink=new FrameSink();bridge=new Bridge(sink,null);
            Set(bridge,"game",player);Set(bridge,"panel",panel);Set(bridge,"solo",solo);
            dispatch=typeof(Bridge).GetMethod("Dispatch",Fields).CreateDelegate<Action<byte[]>>(bridge);
            frame=typeof(Bridge).GetMethod("Frame",Fields).CreateDelegate<Func<CancellationToken,Task>>(bridge);
        }
    }
    public void Step(Request r){
        var dt=(float)(r.ms/1000);
        journal=Journal.Current=new Journal{Id=player.Id};
        if(flight!=null){
            Keys.Next(r.keys.Select(Enum.Parse<KeyCode>).ToArray());Keys.Point(r.mouse);
            Time.unscaledDeltaTime=dt;Time.realtimeSinceStartupAsDouble+=r.ms/1000;
            flight.InvokeEvent("Update");flight.GetComponent<ProximityVoice>()?.InvokeEvent("Update");
            CanvasHud.Click=r.click??"";flight.InvokeEvent("OnGUI");CanvasHud.Click="";
        }else{
            foreach(var message in r.packets){
                if(message.GetProperty("op").GetString() is not ("move" or "lift" or "press" or "pause"))
                    throw new Exception("Unexpected packet in offline replay: "+message.GetProperty("op"));
                dispatch(Encoding.UTF8.GetBytes(message.GetRawText()));
            }
        }
        if((flight==null||player!=host)&&!Paused){
            // Fixed input turns, not wall time. The native host advances itself in Flight.Update.
            ticks+=r.ms*30d;
            for(int i=0;i<8&&ticks>=1000;i++){host.Tick();ticks-=1000;}
        }
        if(bridge!=null&&r.feed)frame(default).GetAwaiter().GetResult();
        Journal.Current=null;
    }
    public object Result(){
        var h=H;var s=S;var u=flight?.Info??sink.LastShown;
        var b=W.shots.LastOrDefault(q=>q.owner==s.id);
        var titles=flight==null?null:CanvasHud.Titles.ToArray();
        var secondary=titles?.FirstOrDefault(v=>v.StartsWith("F    "));
        var focus=W.Player(u.foe);
        return new {
            press=string.Join(" ",journal.Press),order=journal.Order,commands=journal.Calls,
            h.rank,room=h.room.ToString(),h.slot,h.aboard,h.x,h.z,h.axes,h.hp,h.tank,h.mine,h.walk,h.job,h.rebel,h.contract,h.credits,h.kit,
            ship=s.id,mode=s.mode.ToString(),s.docked,s.throttle,s.yaw,s.pitch,s.nav,s.focus,s.aim,s.ammo,s.flares,s.shield,s.special,fleetOrder=s.order,leader=s.leader,
            shots=W.shots.Count(q=>q.owner==s.id),shot=b==null?null:new {b.kind,b.area,b.target,b.v},
            rival=rival?.id,spot=rival?.spot,rivalMode=rival?.mode.ToString(),foeHp=focus?.hp,
            s.cargo,s.gold,s.hold,s.deserter,s.wreck,h.exiled,h.delay,enemyHp=W.Player(301)?.hp,
            rivalOrder=rival?.order,rivalLeader=rival?.leader,rivalCaptain=rival==null?null:W.Captain(rival.id)?.id,
            bolts=W.shots.Count,firstOre=W.nodes[0].id,rockOwner=W.nodes[0].owner,progress=W.nodes[0].progress,
            range=rival==null?0:V.Distance(s.p,rival.p),portRange=V.Distance(s.p,Orbit.Port()),
            speed=s.v.Length(),oreRange=V.Distance(s.p,W.nodes[0].p),
            hostDeck=H.room.ToString(),snapshotDeck=player.Self.room.ToString(),viewDeck=((Room)u.room).ToString(),
            holes=W.holes.Count(q=>q.ship==s.id),leaks=W.Leaks(s),vendor=World.Vendor(h),
            stationOwners=W.people.Where(q=>q.ship==s.id&&!q.bot&&q!=h&&(q.room==Room.Gun||q.room==Room.Lookout)).Select(q=>q.room+":"+q.slot).ToArray(),
            frame=W.frame,paused=Paused,notice=player.Notice,signal=player.NoticeId,
            @lock=u.locked,u.zone,u.kind,u.tab,u.primary,u.secondaryKey,u.secondary,u.tip,u.warning,u.useLabel,u.foe,
            items=u.items.Select(i=>i.key).Where(k=>k!="").ToArray(),strip=secondary?.Substring(5),buttons=titles,
            holdLit=flight!=null&&CanvasHud.HoldLit,s.crawl,
            hidden=flight?.Hidden,track=flight?.Stage.Track,trim=flight==null?null:new[]{flight.Trim.x,flight.Trim.y},menu=flight?.PauseMenu,
            voice=flight!=null&&Microphone.Active,pose=flight?.Stage.Pose()
        };
    }
    public void Dispose(){flight?.EndGame();privateHost?.Dispose();sink?.Dispose();}
}
static class Replay {
    static void Main(){
        Console.InputEncoding=new UTF8Encoding(false);Console.OutputEncoding=new UTF8Encoding(false);
        System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        Wire.WaitForPoll=false;
        Voyage n=null,w=null;
        try{
            string line;
            while((line=Console.ReadLine())!=null){
                var r=JsonSerializer.Deserialize<Request>(line);
                if(r.reset){n?.Dispose();w?.Dispose();n=new Voyage(r,true);w=new Voyage(r,false);}
                n.Step(r);w.Step(r);
                bool equal=n.WorldState==w.WorldState&&V.Distance(n.H.axes,w.H.axes)<.00001f;
                Console.WriteLine("{\"packet\":"+w.Packet+",\"data\":"+Codec.Print(new {n=n.Result(),w=w.Result(),equal})+"}");
            }
        }finally{n?.Dispose();w?.Dispose();}
    }
}
