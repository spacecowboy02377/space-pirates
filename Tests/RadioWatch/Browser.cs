using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using Solar;
using UnityEngine;

static partial class Watch {
    // No Serve, timer or listener. Exercise the real Flight Test bridge one message at a time.
    class Sink : WebSocket {
        public readonly List<string> Frames=new();
        public override Task SendAsync(ArraySegment<byte> b,WebSocketMessageType type,bool end,CancellationToken ct){
            Check(type==WebSocketMessageType.Text&&end,"not a view frame");
            Frames.Add(Encoding.UTF8.GetString(b));return Task.CompletedTask;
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
    static void BridgeWatch(Flight f,ProximityVoice v,string lost=null){
        using var sink=new Sink();var bridge=new Bridge(sink,null);
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var dispatch=typeof(Bridge).GetMethod("Dispatch",flags).CreateDelegate<Action<byte[]>>(bridge);
        var frame=typeof(Bridge).GetMethod("Frame",flags).CreateDelegate<Func<CancellationToken,Task>>(bridge);
        var queue=(Queue<byte[]>)typeof(Bridge).GetField("voice",flags).GetValue(bridge);
        void Send(object o)=>dispatch(Encoding.UTF8.GetBytes(Codec.Print(o)));
        void Snapshot(){for(int t=0;t<3;t++)f.Session.Tick();frame(default).GetAwaiter().GetResult();}
        Send(new{op="start",mode="join",name="Pilot",design=2,join=-1,address="lab",code=Code});
        try{
            var game=(GameSession)typeof(Bridge).GetField("game",flags).GetValue(bridge);
            Check(game?.Self!=null&&game.Self.ship==f.Session.Self.ship,"bridge not joined");
            var tx=new byte[1+VoicePacket.SamplesPerPacket*2];tx[0]=VoicePacket.Type;
            for(int i=1;i<tx.Length;i+=2)BitConverter.TryWriteBytes(tx.AsSpan(i),(short)8192);
            byte[] rx=null;
            void Probe(bool hear){
                Snapshot();int starts=Starts(f);dispatch(tx);
                Key(v,true);Key(v,true,.02);Key(v,false);
                Check(Starts(f)-starts==(hear?1:0)&&queue.Count==(hear?1:0),"Bridge radio disagreed with host proximity");
                if(hear){
                    var b=queue.Dequeue();rx??=b;
                    Check(BitConverter.ToInt32(b)==f.Session.Id&&BitConverter.ToInt16(b,12)==8192&&f.gameObject.Sources.Single(s=>s.isPlaying).clip.First==.25f,"duplex PCM changed");
                }
                Advance(.121);Check(Pending(f)==0,"stuck Bridge radio");
            }
            Probe(true);f.Press("dock");Send(new{op="press",key="market"});
            Check(f.Session.State.Player(game.Id).room!=Room.Market,"undocked snapshot entered market");
            Snapshot();Send(new{op="press",key="market"});Probe(false);
            Check(game.Self.room==Room.Market,"market");f.Press("market");Probe(true);
            f.Press("dock");using var rival=new Peer(0);var target=DisableRival(f.Session,rival.Game);
            Snapshot();Send(new{op="press",key="target:"+target.id});Send(new{op="press",key="board"});Probe(false);
            Check(game.Self.aboard==target.id,"bridge boarding");
            f.Press("target:"+target.id);f.Press("board");rival.Game.Input(new Order{op="yield"});Probe(true);
            Check(game.State.Find(target.id).mode==Mode.Surrendered,"terms");
            f.Press("accept");Probe(true);Check(game.Self.aboard==0&&game.State.Find(target.id).mode==Mode.Prize,"acceptance");
            var reinforcements=Enumerable.Range(0,9).Select(_=>new Peer()).ToArray();
            byte[][] dense;
            try{
                Snapshot();f.Session.Talk(Pulse);
                int marker=0;
                foreach(var p in reinforcements.Append(rival)){
                    var value=(short)(-1024*++marker);
                    p.Game.Talk(VoicePacket.Encode(Enumerable.Repeat(value,VoicePacket.SamplesPerPacket).ToArray()));
                }
                dense=queue.ToArray();
                Check(game.State.people.Count(h=>!h.bot)==12&&dense.Length==11&&dense.Select(b=>BitConverter.ToInt32(b)).Distinct().Count()==11&&
                    dense.Select(b=>BitConverter.ToInt16(b,12)).Distinct().Count()==11,"missing or duplicated Bridge speaker");
            }finally{foreach(var p in reinforcements)p.Dispose();}
            Send(new{op="stop"});int stopped=Starts(f);dispatch(tx);
            Check(queue.Count==0&&Starts(f)==stopped,"stale Bridge audio");
            // Stream only to the Node lab, never persist audio or session data.
            if(lost!=null)Console.WriteLine(Codec.Print(new{states=sink.Frames,rx,tx,dense,lost}));
        }finally{Send(new{op="stop"});}
    }
}
