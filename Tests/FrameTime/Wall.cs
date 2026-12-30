using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

// Real production Bridge.Serve, PeriodicTimer and Stopwatch. No bind/connection/network APIs.
static partial class Checks {
    record Sample(double sec,int frame,bool paused,float tank,float hp,int install,int done,bool open,int peer);
    sealed class Deck(string test) : WebSocket {
        readonly Channel<string> inbound=Channel.CreateUnbounded<string>();
        readonly Stopwatch clock=new();
        readonly List<Sample> samples=new();
        Direct link;
        double? peerStarted,peerWorking,peerSealed;
        int maxPeerLag;
        double lastPoll, maxPollGap, stallDuration;
        int stalls, blockedPolls, blockedFrames, menu, maxConcurrent, writers;
        double Now=>clock.Elapsed.TotalSeconds;
        public override WebSocketState State=>WebSocketState.Open;
        public override WebSocketCloseStatus? CloseStatus=>null;
        public override string CloseStatusDescription=>null;
        public override string SubProtocol=>null;
        public override void Abort(){}
        public override void Dispose(){}
        public override Task CloseAsync(WebSocketCloseStatus status,string reason,CancellationToken ct)=>Task.CompletedTask;
        public override Task CloseOutputAsync(WebSocketCloseStatus status,string reason,CancellationToken ct)=>Task.CompletedTask;
        public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer,CancellationToken ct){
            string text=await inbound.Reader.ReadAsync(ct);
            int length=Encoding.UTF8.GetBytes(text.AsSpan(),buffer.AsSpan());
            return new(length,WebSocketMessageType.Text,true);
        }
        void Send(object msg)=>inbound.Writer.TryWrite(JsonSerializer.Serialize(msg));
        void Launch(Direct d){
            link=d;d.Host.State.Hit(d.Host.Vessel,Area.Hull,20);
            d.OnSnapshot=w=>{
                var hole=w.holes.FirstOrDefault();
                if(hole?.worker!=0&&hole!=null)peerStarted??=Now;
                if(hole?.done>0)peerWorking??=Now;
                if(peerStarted.HasValue&&hole?.open!=true)peerSealed??=Now;
            };
            lastPoll=Now;
            d.BeforePoll=()=>{
                // Inject a short hitch within the budget and a longer hitch past it, separately.
                if(test=="hitches"&&((stalls==0&&Now>1)||(stalls==1&&Now>4))){
                    var t=Now;Thread.Sleep(stalls++==0?120:1150);stallDuration+=Now-t;
                }
                double now=Now;maxPollGap=Math.Max(maxPollGap,now-lastPoll);lastPoll=now;
            };
        }
        async Task BlockBrowser(CancellationToken ct){
            var started=Now;int polls=Volatile.Read(ref link.Polls),frame=link.Peer.State.frame;
            // A deliberately pending WebSocket send. Keep the input endpoint open, as on a slow reader.
            await Task.Delay(13250,ct);
            stallDuration=Now-started;blockedFrames=link.Peer.State.frame-frame;blockedPolls=Volatile.Read(ref link.Polls)-polls;
        }
        public override async Task SendAsync(ArraySegment<byte> buf,WebSocketMessageType type,bool endOfMessage,CancellationToken ct){
            int concurrent=Interlocked.Increment(ref writers);maxConcurrent=Math.Max(maxConcurrent,concurrent);
            try{
                if(type!=WebSocketMessageType.Text)throw new InvalidOperationException("unexpected binary frame");
                using var doc=JsonDocument.Parse(buf.AsMemory());var env=doc.RootElement;var world=env.GetProperty("world");
                if(world.ValueKind==JsonValueKind.Null)throw new Exception("no world: "+env.GetProperty("status").GetString());
                var p=world.GetProperty("people").EnumerateArray().Single(v=>v.GetProperty("id").GetInt32()==1);
                var b=world.GetProperty("holes").EnumerateArray().FirstOrDefault();bool exists=b.ValueKind==JsonValueKind.Object;
                var sample=new Sample(Math.Round(Now,5),world.GetProperty("frame").GetInt32(),env.GetProperty("paused").GetBoolean(),
                    p.GetProperty("tank").GetSingle(),p.GetProperty("hp").GetSingle(),exists?b.GetProperty("install").GetInt32():0,
                    exists?b.GetProperty("done").GetInt32():0,exists&&b.GetProperty("open").GetBoolean(),link?.Peer.State.frame??-1);
                samples.Add(sample);
                if(sample.peer>=0)maxPeerLag=Math.Max(maxPeerLag,Math.Abs(sample.frame-sample.peer));
                if(test is "solo" or "host" && (menu==0&&Now>1.1||menu==1&&Now>3.9)){
                    Send(new{op="move",x=0,y=0,z=0});Send(new{op="pause"});menu++;
                }
                if(test=="backpressure"&&stalls==0&&Now>1.25){stalls++;await BlockBrowser(ct);}
            }finally{Interlocked.Decrement(ref writers);}
        }
        public async Task Run(){
            Direct.OnStart.Value=Launch;
            Send(new{op="start",mode=test=="solo"?"solo":"host",design=2,crew=4,name="Clock",fresh=true,raid=false});
            Send(new{op="room",n=(int)Room.Deck});
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(34.8));
            clock.Start();
            try{await new Bridge(this,Path.Combine(saves,test)).Serve(stop.Token);}
            catch(OperationCanceledException)when(stop.IsCancellationRequested){}
            finally{Direct.OnStart.Value=null;}
        }
        public object Report(){
            Sample first=samples.First(),last=samples.Last();
            var paused=samples.Where(x=>x.paused).ToArray();
            double frozen=paused.Length==0?0:samples.First(x=>x.sec>paused.Last().sec&&!x.paused).sec-paused[0].sec;
            double lag=(last.sec-first.sec)-frozen-(last.frame-first.frame)/30.0;
            var deploy=samples.FirstOrDefault(x=>x.install>0);
            var work=samples.FirstOrDefault(x=>x.done>0);
            var close=samples.FirstOrDefault(x=>x.frame>deploy?.frame&&!x.open);
            var empty=samples.FirstOrDefault(x=>x.tank==0);
            var firstHP=samples.FirstOrDefault(x=>x.hp<first.hp);
            var peak=samples.Zip(samples.Skip(1),(a,b)=>new{from=a.sec,to=b.sec,steps=b.frame-a.frame,delta=b.sec-a.sec}).OrderByDescending(x=>x.steps).Take(3).ToArray();
            Check(maxConcurrent==1,test+": parallel WebSocket writes");
            Check(samples.Zip(samples.Skip(1),(a,b)=>a.frame<=b.frame).All(x=>x),test+": time reversed");
            Check(test=="solo"?paused.Length>=2&&frozen>2.5&&paused.All(x=>x.frame==paused[0].frame&&x.tank==paused[0].tank):paused.Length==0,test+": pause boundary");
            if(test!="solo")Check(last.peer>=last.frame-3&&last.peer<=last.frame+3&&link.Host.Connections==1,test+": observer desynchronized");
            if(test=="backpressure")Check(blockedFrames>375&&blockedPolls>200&&maxPollGap<1,$"pending UI write: peer advanced {blockedFrames} frames, {blockedPolls} polls, max gap {maxPollGap:F3}s");
            Check(Math.Abs(lag)<.16,$"{test}: {lag:F3}s unrecovered active time at end");
            Check(empty!=null&&firstHP!=null&&Math.Abs(empty.sec-first.sec-frozen-30)<.2,test+": suit not empty at 30 active seconds");
            // The blocked UI cannot *show* the transition. Time it at the independent receiving peer.
            if(test!="solo")Check(peerWorking.HasValue&&peerSealed.HasValue&&peerStarted.HasValue&&
                Math.Abs(peerWorking.Value-peerStarted.Value-3)<.20&&Math.Abs(peerSealed.Value-peerWorking.Value-15)<.20,
                test+": peer missed 3+15s seal in real time");
            return new{test,packets=samples.Count,first,last,paused,frozen,stallDuration,blockedFrames,blockedPolls,maxPollGap,maxConcurrent,
                lostSeconds=Math.Round(lag,4),peerStarted,peerWorking,peerSealed,maxPeerLag,deploy,work,close,empty,firstHP,peak,
                checkpoints=new[]{1.7,3.5,7,12,15,19,30.2}.Select(t=>samples.LastOrDefault(x=>x.sec<=t)).ToArray()};
        }
    }
    static async Task RunWall(){
        var decks=new[]{"host","solo","hitches","backpressure"}.Select(name=>new Deck(name)).ToArray();
        await Task.WhenAll(decks.Select(deck=>deck.Run()));Save("wall.json",decks.Select(deck=>deck.Report()).ToArray());
    }
}
