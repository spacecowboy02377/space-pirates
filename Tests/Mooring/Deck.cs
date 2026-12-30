using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Solar;

// Only a byte sink. Never call Bridge.Serve/StartRun, attach a slot, or open a socket.
sealed class Recorder : WebSocket {
    public string Packet;
    public override Task SendAsync(ArraySegment<byte> data, WebSocketMessageType type, bool end, CancellationToken ct) {
        if (!end || type != WebSocketMessageType.Text) throw new InvalidOperationException("fragmented frame");
        Packet = Encoding.UTF8.GetString(data); return Task.CompletedTask;
    }
    public override WebSocketState State => WebSocketState.Open;
    public override WebSocketCloseStatus? CloseStatus => null;
    public override string CloseStatusDescription => null;
    public override string SubProtocol => null;
    public override void Abort() => throw new NotSupportedException();
    public override Task CloseAsync(WebSocketCloseStatus s,string d,CancellationToken c) => throw new NotSupportedException();
    public override Task CloseOutputAsync(WebSocketCloseStatus s,string d,CancellationToken c) => throw new NotSupportedException();
    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> b,CancellationToken c) => throw new NotSupportedException();
    public override void Dispose() { }
}

sealed class Deck {
    readonly Recorder sink = new();
    readonly Action<byte[]> dispatch;
    readonly Func<CancellationToken, Task> paint;
    public readonly GameSession Game = new();
    public readonly Instruments UI;
    public World W => Game.State;
    public Ship S => Game.Vessel;
    public Hand H => Game.Self;
    public float Range => V.Distance(S.p, Orbit.Port());

    public Deck(int design) {
        Game.Begin(new Passage { design=design, crew=3, name="Pilot" });
        UI = new Instruments(Game, true);
        var bridge = typeof(GameSession).Assembly.GetType("Bridge", true);
        var instance = Activator.CreateInstance(bridge, sink, null);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        bridge.GetField("game",flags).SetValue(instance,Game);
        bridge.GetField("panel",flags).SetValue(instance,UI);
        bridge.GetField("solo",flags).SetValue(instance,true);
        dispatch = bridge.GetMethod("Dispatch",flags).CreateDelegate<Action<byte[]>>(instance);
        paint = bridge.GetMethod("Frame",flags).CreateDelegate<Func<CancellationToken, Task>>(instance);
        Need(H.rank==2 && !H.bot && S.design==design, "human captain");
    }
    public static void Need(bool ok, string label) { if (!ok) throw new InvalidOperationException(label); }
    public void Press(string key) => dispatch(Encoding.UTF8.GetBytes(Codec.Print(new {op="press",key})));
    public void Trade() { if (UI.Tab!=6) Press("tab:6"); }
    public void Tick(int count=1) { while (count-->0) Game.Tick(); }
    public void Move(int x,int z,int ticks) {
        while (ticks>0) {
            int n=Math.Min(ticks,12);
            dispatch(Encoding.UTF8.GetBytes(Codec.Print(new Order{op="move",x=x,z=z})));
            Tick(n); ticks-=n;
        }
        dispatch(Encoding.UTF8.GetBytes(Codec.Print(new Order{op="move"})));
    }
    public void Order(int id,string op,int n=0,int m=0) {
        Need(W.Act(id,new Order{op=op,n=n,m=m}), $"fixture {id} {op}({n},{m}) failed at {W.frame}");
    }
    public JsonElement Frame() {
        sink.Packet=null;
        paint(default).GetAwaiter().GetResult();
        return JsonSerializer.Deserialize<JsonElement>(sink.Packet);
    }
    public string Signal() => Berth.Read(W,W.Find(World.On(H)),H).ToString();
    public bool WouldAccept(string op,int n=0) {
        // Branch the pre-click public state, then issue the real control to the live fixture.
        var copy=Codec.Decode(Codec.Snapshot(W));
        return copy.Act(H.id,new Order{op=op,n=n});
    }
    public object Origin() => new {data=Frame(),signal=Signal()};
    public void Record(string name,string kind,object info,Action action,object origin=null) {
        var before=Frame(); var signal=Signal();
        action();
        var after=Frame();
        Console.WriteLine(Codec.Print(new {name,kind,design=S.design,info,origin,before,signal,after,afterSignal=Signal()}));
    }
    public void Dock(string name,string expected,string cause="",string key="dock",bool corrupt=false,bool ore=false) {
        Press(ore?"ore":"target:-1"); Trade();
        object origin=null;
        if (ore) {
            // A green gate is not yet a berth. Try G before the independent O command.
            Need(!WouldAccept("room",(int)Room.Market),"unmoored market access");
            origin=Origin(); Press("market");
        }
        var info=new {expected,cause,key,corrupt,ore,range=Range,accepted=WouldAccept("dock")};
        Record(name,"dock",info,()=>Press(key),origin);
    }
}
