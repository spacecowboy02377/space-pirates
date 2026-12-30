using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using Solar;
using UnityEngine;
using static Assure;

// Bridge.Frame writes one message to this in-memory recorder. Never create or open a socket.
sealed class Sink : WebSocket {
    public string Text;
    public override Task SendAsync(ArraySegment<byte> data,WebSocketMessageType type,bool end,CancellationToken ct) {
        Need(type==WebSocketMessageType.Text && end,"incomplete HUD frame");
        Text=Encoding.UTF8.GetString(data); return Task.CompletedTask;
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

sealed class Display {
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    static int serial;
    public readonly int ID=++serial;
    public readonly GameSession G;
    public readonly Direct Link;
    public readonly Instruments Panel;
    readonly Flight flight=new();
    readonly Sink sink=new();
    readonly Func<CancellationToken,Task> sendFrame;
    public int Denials;
    public readonly List<string> Sent=new();
    public Display(GameSession game,Direct link) {
        G=game; Panel=new Instruments(G);
        Link=link;
        Time.realtimeSinceStartupAsDouble=0; Time.unscaledDeltaTime=0;
        flight.InvokeEvent("Awake");
        typeof(Flight).GetField("link",Private).SetValue(flight,link);
        typeof(Flight).GetProperty("Session").SetValue(flight,G);
        typeof(Flight).GetProperty("Panel").SetValue(flight,Panel);
        flight.InvokeEvent("Show");
        var bridge=new Bridge(sink,null);
        typeof(Bridge).GetField("game",Private).SetValue(bridge,G);
        typeof(Bridge).GetField("panel",Private).SetValue(bridge,Panel);
        sendFrame=typeof(Bridge).GetMethod("Frame",Private).CreateDelegate<Func<CancellationToken,Task>>(bridge);
    }
    public void Press(string key,int frame) {
        // Panel button semantics for both clients, not an OS key or mouse timing test.
        Time.realtimeSinceStartupAsDouble=frame/30d;
        flight.Press(key);
    }
    public (object native,string packet) Paint(int tick) {
        // Match.Tick is the only game clock. Toast wall time advances normally.
        Time.realtimeSinceStartupAsDouble=tick/30d;
        int before=G.State.frame;
        flight.InvokeEvent("Update");
        flight.InvokeEvent("OnGUI");
        Need(G.State.frame==before && CanvasHud.Lines.Count>0,"HUD advanced the game, or failed to paint");
        var n=new {lines=CanvasHud.Lines.ToArray(),buttons=CanvasHud.Titles.ToArray(),room=flight.Info.room,flight.Info.primary,flight.Info.secondary};
        sendFrame(default).GetAwaiter().GetResult();
        return (n,sink.Text);
    }
}
