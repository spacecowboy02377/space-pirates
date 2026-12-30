using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

// Entry point for the existing wall suite, linked against the flight bridge under test.
static partial class Checks {
    public static async Task<int> WallOnly(string target,string folder){
        output=target;saves=folder;
        await RunWall();
        Save("wall-failures.json",failures);
        foreach(var reason in failures)Console.WriteLine("FAIL "+reason);
        if(failures.Count==0)Console.WriteLine("PASS FrameTime.Wall");
        return failures.Count==0?0:1;
    }
}
// Faults that a real TCP peer can't schedule reliably (e.g. exactly the first binary write).
// FrameTime.Direct is an in-process session pair; only the socket below is scripted.
sealed class Probe(string test) : WebSocket {
    readonly Stopwatch clock=new();
    readonly TaskCompletionSource writing=new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<long> voiced=new();
    volatile WebSocketState state=WebSocketState.Open;
    int reads,writers,peak,views,blocks,oldTicks,newFrame=-1;
    long maxAge;
    bool Online=>test is "duplex" or "voice-error" or "switch";
    public override WebSocketState State=>state;
    public override WebSocketCloseStatus? CloseStatus=>null;
    public override string CloseStatusDescription=>null;
    public override string SubProtocol=>null;
    public override void Abort()=>throw new NotSupportedException();
    public override void Dispose(){}
    public override Task CloseAsync(WebSocketCloseStatus s,string d,CancellationToken c)=>throw new NotSupportedException();
    public override Task CloseOutputAsync(WebSocketCloseStatus s,string d,CancellationToken c)=>throw new NotSupportedException();
    public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> b,CancellationToken ct){
        if(reads++>0){
            await writing.Task.WaitAsync(ct);
            if(test=="reset")throw new WebSocketException("read failure");
            if(test=="close"){state=WebSocketState.CloseReceived;return new(0,WebSocketMessageType.Close,true);}
            if(test!="switch"||reads!=2)await Task.Delay(Timeout.Infinite,ct);
        }
        string mode=Online&&reads==1?"host":"solo";
        var command=JsonSerializer.Serialize(new{op="start",mode,design=2,crew=4,name="Probe"});
        return new(Encoding.UTF8.GetBytes(command.AsSpan(),b.AsSpan()),WebSocketMessageType.Text,true);
    }
    public override async Task SendAsync(ArraySegment<byte> b,WebSocketMessageType type,bool end,CancellationToken ct){
        int active=Interlocked.Increment(ref writers);peak=Math.Max(active,peak);
        try{
            if(test!="switch")writing.TrySetResult();
            if(type==WebSocketMessageType.Binary){
                blocks++;
                int clip=BitConverter.ToInt16(b.AsSpan(12));
                maxAge=Math.Max(maxAge,clock.ElapsedMilliseconds-voiced[clip]);
            }else{
                views++;
                using var doc=JsonDocument.Parse(b.AsMemory());
                if(!doc.RootElement.GetProperty("online").GetBoolean()&&newFrame<0)
                    newFrame=doc.RootElement.GetProperty("world").GetProperty("frame").GetInt32();
            }
            if(test=="switch")return;
            if(test is "reset" or "cancel" or "close")await Task.Delay(Timeout.Infinite,ct);
            await Task.Delay(60,ct);
            if(test=="write-error"||test=="voice-error"&&type==WebSocketMessageType.Binary)
                throw new WebSocketException("write failure");
        }finally{Interlocked.Decrement(ref writers);}
    }
    record Result(string test,bool passed,int peak,int writers,int views,int blocks,long maxAge,
                  int oldTicks,int newFrame,string error,long ms);
    async Task<Result> Run(string folder){
        using var stop=new CancellationTokenSource(test switch{"duplex"=>1600,"switch"=>1450,"cancel"=>250,_=>2500});
        Direct link=null;int before=0;
        Direct.OnStart.Value=d=>{
            link=d;
            d.BeforePoll=()=>{
                if(test=="switch"){
                    if(d.Polls==3){before=d.Host.State.frame;writing.TrySetResult();Thread.Sleep(1050);}
                    return;
                }
                if(d.Polls%2!=0)return;
                var pcm=new short[VoicePacket.SamplesPerPacket];pcm[0]=(short)voiced.Count;
                voiced.Add(clock.ElapsedMilliseconds);
                d.Host.GotVoice(2,VoicePacket.Encode(pcm),1,0);
            };
        };
        clock.Start();string error=null;
        try{await new Bridge(this,folder).Serve(stop.Token).WaitAsync(TimeSpan.FromSeconds(4));}
        catch(OperationCanceledException)when(stop.IsCancellationRequested){}
        catch(WebSocketException e){error=e.Message;}
        finally{Direct.OnStart.Value=null;}
        if(link!=null)oldTicks=link.Host.State.frame-before;
        using var reacquired=new SoloSlot(folder,2);
        bool passed=peak==1&&writers==0&&test switch {
            "duplex"=>error==null&&blocks>=6&&views>=6&&maxAge<320&&oldTicks>=40,
            "switch"=>oldTicks==8&&newFrame is >=0 and <=2,
            "cancel"=>stop.IsCancellationRequested&&clock.ElapsedMilliseconds<900,
            "close"=>!stop.IsCancellationRequested&&clock.ElapsedMilliseconds is >=900 and <2000,
            "reset"=>error=="read failure",
            "voice-error"=>error=="write failure"&&blocks==1,
            _=>error=="write failure"&&views==1
        };
        return new(test,passed,peak,writers,views,blocks,maxAge,oldTicks,newFrame,error,clock.ElapsedMilliseconds);
    }
    static async Task<int> Main(string[] args){
        if(args[2]=="wall")return await Checks.WallOnly(args[0],args[1]);
        string[] names={"duplex","switch","reset","cancel","close","write-error","voice-error"};
        var results=await Task.WhenAll(names.Select(name=>new Probe(name).Run(Path.Combine(args[1],name))));
        string text=JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(Path.Combine(args[0],"faults.json"),text);Console.WriteLine(text);
        return results.All(row=>row.passed)?0:1;
    }
}
