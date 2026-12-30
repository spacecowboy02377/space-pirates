using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Solar;

// Offline Bridge: only the socket is replaced. Multiple real dispatches, then at most one real view.
Console.InputEncoding=Console.OutputEncoding=new UTF8Encoding(false);
var dir=Path.Combine(AppContext.BaseDirectory,"private-"+Guid.NewGuid().ToString("N"));
using var socket=new Sink();
var bridge=new Bridge(socket,dir);
const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
var dispatch=typeof(Bridge).GetMethod("Dispatch",flags).CreateDelegate<Action<byte[]>>(bridge);
var frame=typeof(Bridge).GetMethod("Frame",flags).CreateDelegate<Func<CancellationToken,Task>>(bridge);
var field=typeof(Bridge).GetField("game",flags);
try{
    while(Console.ReadLine() is string line){
        using var doc=JsonDocument.Parse(line);
        var req=doc.RootElement;
        foreach(var packet in req.GetProperty("packets").EnumerateArray())dispatch(Encoding.UTF8.GetBytes(packet.GetRawText()));
        var game=(GameSession)field.GetValue(bridge);
        int ticks=req.GetProperty("ticks").GetInt32();
        for(int i=0;i<ticks;i++)game.Tick();
        await frame(default);
        // Axes are deliberately non-serialized. Inspect the authoritative hand separately from the UI.
        var hand=game?.Self;
        int remaining=hand==null?0:hand.until-game.State.frame;
        Console.WriteLine("{\"axes\":"+Codec.Print(hand?.axes)+",\"remaining\":"+remaining+",\"view\":"+socket.Text+"}");
    }
}finally{
    dispatch("{\"op\":\"stop\"}"u8.ToArray());
    if(Directory.Exists(dir)){
        if(Directory.EnumerateFiles(dir,"*.lock").Any())throw new Exception("Leaked slot lease");
        Directory.Delete(dir,true);
    }
}

sealed class Sink:WebSocket {
    public string Text;
    public override Task SendAsync(ArraySegment<byte> bytes,WebSocketMessageType type,bool end,CancellationToken ct){
        if(!end||type!=WebSocketMessageType.Text)throw new InvalidDataException("Expected one complete view");
        Text=Encoding.UTF8.GetString(bytes);
        return Task.CompletedTask;
    }
    public override WebSocketState State=>WebSocketState.Open;
    public override WebSocketCloseStatus? CloseStatus=>null;
    public override string CloseStatusDescription=>null;
    public override string SubProtocol=>null;
    public override void Dispose(){}
    public override void Abort()=>throw new NotSupportedException();
    public override Task CloseAsync(WebSocketCloseStatus status,string text,CancellationToken ct)=>throw new NotSupportedException();
    public override Task CloseOutputAsync(WebSocketCloseStatus status,string text,CancellationToken ct)=>throw new NotSupportedException();
    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> bytes,CancellationToken ct)=>throw new NotSupportedException();
}
