using System.Diagnostics;
using System.Net.WebSockets;
using Solar;

static partial class Watch {
    // Hold one WebSocket write in flight while Direct delivers an additional block.
    // Only the latter is queued and may expire. A fresh negative marker must pass.
    sealed class SlowSink(Flight host,CancellationTokenSource done) : JoinedSink {
        readonly TaskCompletionSource writable=new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly Stopwatch age=new();
        readonly byte[] fresh=VoicePacket.Encode(Enumerable.Repeat((short)-8192,VoicePacket.SamplesPerPacket).ToArray());
        public int Initial,Recovered;
        public override Task SendAsync(ArraySegment<byte> data,WebSocketMessageType type,bool end,CancellationToken ct){
            if(type==WebSocketMessageType.Text){
                if(Initial==0)Wire.NextPoll=()=>host.Session.Talk(Pulse);
                return Task.CompletedTask;
            }
            Check(end&&data.Count==12+VoicePacket.SamplesPerPacket*2,"bad Bridge playout envelope");
            short first=BitConverter.ToInt16(data.AsSpan(12));
            if(first==-8192){Recovered++;done.Cancel();return Task.CompletedTask;}
            Check(first==8192,"unexpected queued sample");
            if(++Initial>1)return Task.CompletedTask;
            Wire.NextPoll=()=>{host.Session.Talk(Pulse);age.Start();Wire.NextPoll=Blocked;};
            return writable.Task.WaitAsync(ct);
        }
        void Blocked(){
            if(age.ElapsedMilliseconds<320){Wire.NextPoll=Blocked;return;}
            writable.SetResult();Wire.NextPoll=()=>host.Session.Talk(fresh);
        }
    }
    static void Backpressure(Flight host,ProximityVoice _){
        using var done=new CancellationTokenSource(TimeSpan.FromSeconds(4));
        using var socket=new SlowSink(host,done);
        RunBridge(socket,done);
        Check(socket.Initial>0&&socket.Recovered==1,"no fresh PCM on one side of a stalled write");
        if(socket.Initial!=1)throw new ControllerFinding("Bridge replayed queued speech after a 320 ms writer stall");
    }
}
