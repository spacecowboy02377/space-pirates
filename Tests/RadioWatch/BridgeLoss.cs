using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Solar;

static partial class Watch {
    // Run the actual reader, poll and writer against an in-memory socket. Deliver the
    // last voice block and host disconnect during *one* Direct.Poll, as on a lost link.
    class JoinedSink : Sink {
        bool joined;
        public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer,CancellationToken ct){
            if(joined)await Task.Delay(Timeout.Infinite,ct);
            joined=true;
            var hello=new{op="start",mode="join",name="Lookout",design=2,join=-1,address="lab",code=Code};
            int size=Encoding.UTF8.GetBytes(Codec.Print(hello),buffer.AsSpan());
            return new WebSocketReceiveResult(size,WebSocketMessageType.Text,true);
        }
    }
    sealed class DropSink(Flight host,CancellationTokenSource done) : JoinedSink {
        public string Lost;
        public int BeforeNotice;
        public override Task SendAsync(ArraySegment<byte> b,WebSocketMessageType type,bool end,CancellationToken ct){
            if(type==WebSocketMessageType.Binary){
                Check(end&&b.Count==12+VoicePacket.SamplesPerPacket*2&&BitConverter.ToInt16(b.AsSpan(12))==8192,"unexpected last voice block");
                if(!host.Playing&&Lost==null)BeforeNotice++;
            }else{
                using var packet=JsonDocument.Parse(b.AsMemory());
                if(packet.RootElement.GetProperty("world").ValueKind!=JsonValueKind.Null){
                    Wire.NextPoll=()=>{host.Session.Talk(Pulse);host.EndGame();};
                }else if(!host.Playing){
                    Lost=Encoding.UTF8.GetString(b);done.Cancel();
                }
            }
            return Task.CompletedTask;
        }
    }
    static void RunBridge(JoinedSink socket,CancellationTokenSource done){
        try{new Bridge(socket,null).Serve(done.Token).GetAwaiter().GetResult();}
        catch(OperationCanceledException) when(done.IsCancellationRequested){}
        finally{Wire.NextPoll=null;}
    }
    static (string view,int stale) BridgeLoss(Flight host){
        using var done=new CancellationTokenSource(TimeSpan.FromSeconds(4));
        using var socket=new DropSink(host,done);
        RunBridge(socket,done);
        Check(socket.Lost!=null,"no Bridge disconnect snapshot");
        return (socket.Lost,socket.BeforeNotice);
    }
    static void BridgeLossCheck(Flight host,ProximityVoice _){
        int stale=BridgeLoss(host).stale;
        if(stale!=0)throw new ControllerFinding($"Bridge wrote {stale} queued voice block(s) after host loss, before the null-world view");
    }
}
