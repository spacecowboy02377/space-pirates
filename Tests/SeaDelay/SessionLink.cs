using Solar;
using System.Text.Json;
using static SeaDelay;

// U = 1/3 ms. Integer clock: tick every 100 U, broadcast every 300 U.
// Ordered, independent full-duplex paths. Only real copies of the session's bytes cross them.
sealed class Sea {
    public readonly GameSession Host = new();
    public readonly Instruments Opponent;
    public World W => Host.State;
    public int Now { get; private set; }
    public int Up, Down, Clamps, Denied, Frames;
    readonly Dictionary<int, Sailor> peers = new();
    readonly PriorityQueue<Action,(int due,int sequence)> due = new();
    readonly int rtt, spread, seed;
    int serial, nextTick=100;
    public readonly List<object> Trace = new();
    public readonly List<int> FrameDelays = new();
    public readonly List<int> SnapshotGaps = new();
    public readonly List<int> Ages = new();
    public readonly List<int> InputDelays = new();
    public Sea(int rtt, int spread, int seed) {
        this.rtt=rtt; this.spread=spread; this.seed=seed;
        Host.Begin(new Passage{name="East", design=5, crew=3});
        Opponent=new Instruments(Host);
        Host.Send=(to, bytes)=>Queue(peers[to],false,bytes);
    }
    public void Record(string tag, object detail) => Trace.Add(new {u=Now, f=W.frame, tag, detail});
    public Sailor Request(int join, string name) {
        int id=peers.Count+1;
        var s=new Sailor(this, id, name, seed+17*id);
        peers.Add(id,s);
        s.Game.Send=(to,bytes)=>{ Need(to==0,"not addressed to authority"); Queue(s,true,bytes); };
        s.Game.Request(new Passage{name=name, design=2, crew=3, join=join});
        Need(s.Game.State==null && s.Game.Id==0 && s.Hud.View()==null,"predicted a seat");
        return s;
    }
    void Queue(Sailor s, bool up, byte[] original) {
        byte[] bytes=(byte[])original.Clone();
        byte tag=bytes[0];
        var path=up?s.Outgoing:s.Incoming;
        int jitter=spread==0?0:path.Next(2*spread+1)-spread;
        int sent=Now, frame=W.frame, arrive=sent+3*(rtt/2+jitter);
        if(arrive<path.Last){arrive=path.Last;Clamps++;}
        path.Last=arrive;
        // Capture the host's send time now, not when a delayed client reads the snapshot.
        due.Enqueue(()=>{
            Need(Now==arrive && Now>sent,"clock error");
            if(up){
                Up++;
                if(tag==Codec.Hello){
                    Need(Codec.Unpack<Passage>(bytes).protocol==Codec.Protocol,"wrong Hello");
                    s.Allocated=Now;
                    Record("Hello",new {s.Name,sent});
                }else{
                    Need(tag==Codec.Run,"unexpected uplink");
                    var o=Codec.Unpack<Order>(bytes);
                    int age=o.at==null?-1:W.frame-o.at.frame;
                    if(age>=0)Ages.Add(age);
                    InputDelays.Add(Now-sent);
                    s.Orders.Add(new SentOrder(o,age,sent,Now,W.frame));
                    Record("Run",new {s.Name,sent,o.op,o.n,o.m,o.k,o.x,o.z,age,revision=o.at?.revision,origin=o.at?.frame});
                }
                Host.Receive(s.Link,bytes);
            }else{
                Down++;
                s.Game.Receive(0,bytes);
                if(tag==Codec.Accepted){
                    Need(s.Game.Id>1 && s.Game.State==null && s.Game.Resume.Length>0 && s.Hud.View()==null,"bad acceptance");
                    s.Accepted=Now;
                    Record("Accepted",new {s.Name,sent,s.Game.Id});
                }else if(tag==Codec.Frame){
                    Frames++;
                    Need(s.Game.State!=W && s.Game.State?.frame==frame && s.Game.Self!=null,"not a decoded host frame");
                    if(s.First<0){
                        s.First=Now;
                        Record("Playable",new {s.Name,sent,frame,s.Game.Self.ship,s.Game.Self.rank});
                    }else{
                        Need(frame%3==0 && frame-s.LastFrame is >=1 and <=3,"skipped snapshot");
                        FrameDelays.Add(Now-sent);
                        if(s.Periodic>=0)SnapshotGaps.Add(Now-s.Periodic);
                        s.Periodic=Now;
                    }
                    s.LastFrame=frame;
                }else{
                    Need(tag==Codec.Denied,"unexpected downstream");
                    Denied++;s.Denied++;s.LastDenial=Now;
                    Record("Denied",new {s.Name,sent,s.Game.Notice});
                }
                s.Paint();
            }
        },(arrive,++serial));
    }
    // Ties: the host tick, then due packets in send order, then scripted input.
    public void To(int time) {
        Need(time>=Now,$"late script {Now} > {time}");
        while(true){
            var next=due.TryPeek(out _,out var key)?key.due:int.MaxValue;
            if(Math.Min(next,nextTick)>time)break;
            if(nextTick<=next){Now=nextTick;nextTick+=100;Host.Tick();}
            else{Now=next;due.Dequeue()();}
        }
        Now=time;
    }
    public void Through(int time,Action sample) {
        while(Now<time){
            int t=due.TryPeek(out _,out var key)?Math.Min(key.due,nextTick):nextTick;
            To(Math.Min(time,t));sample();
        }
    }
    public void Wait(Func<bool> done, string why, int ms=1000, Action sample=null) {
        int end=Now+3*ms;
        while(!done()){
            var t=due.TryPeek(out _,out var key)?Math.Min(key.due,nextTick):nextTick;
            Need(t<=end,$"timeout {why} at {Now} U, f{W.frame}: {JsonSerializer.Serialize(Trace.TakeLast(5))}");
            To(t);sample?.Invoke();
        }
    }
}

sealed class PathDelay(uint seed) {
    uint state=seed;
    public int Last;
    // Fixed integer sequence; no dependence on runtime Random implementation or wall time.
    public int Next(int width){
        state^=state<<13;state^=state>>17;state^=state<<5;
        return (int)(state%(uint)width);
    }
}

sealed record SentOrder(Order Order,int Age,int Sent,int Arrived,int Frame);
sealed class Sailor {
    readonly Sea sea;
    public readonly GameSession Game=new();
    public readonly Instruments Hud;
    public readonly int Link, Start;
    public readonly string Name;
    public readonly PathDelay Outgoing, Incoming;
    public int Allocated=-1,Accepted=-1,First=-1,Periodic=-1,LastFrame=-1,Denied,LastDenial=-1;
    public Readout View;
    public Hand Actor=>sea.W.Player(Game.Id);
    public Ship Ship=>sea.W.Find(Actor.ship);
    public readonly List<SentOrder> Orders=new();
    public Sailor(Sea sea, int id, string name, int seed){
        this.sea=sea;Link=id;Name=name;Start=sea.Now;
        Outgoing=new PathDelay(unchecked((uint)seed*2654435761u));
        Incoming=new PathDelay(unchecked((uint)seed*2246822519u));
        Hud=new Instruments(Game);
    }
    public void Paint()=>View=Hud.View();
    public void Press(string key){
        sea.Record("Press",new{Name,key,seen=Game.State.frame});
        Hud.Press(key);Paint();
    }
    public void Tab(int id){if(View.tab!=id)Press("tab:"+id);Need(View.tab==id,"panel did not open");}
    public void Move(int value){
        Need(Game.Input(new Order{op="move",x=value,z=value}),"motion not submitted");
    }
    public bool Row(string text)=>View.items.Any(i=>i.text==text);
    public bool Score(int shots,int robots)=>Row($"You: Shots {shots} · Robots {robots}");
    public void Log(){
        Tab(5);Need(View.items.Any(x=>x.key=="tab:8"),"no log button");Tab(8);
    }
}
