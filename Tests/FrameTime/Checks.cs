global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Threading;
global using System.Threading.Tasks;
global using Solar;
using System.Text.Json;

// Only the transport is substituted. Use the real GameSession packets in both directions.
namespace Solar {
    sealed class Direct : IDisposable {
        public const int Port=0;
        public string Error=>"";
        public readonly GameSession Host, Peer=new();
        public int Polls, Snapshots;
        public static readonly AsyncLocal<Action<Direct>> OnStart=new();
        public Direct(GameSession host,Passage passage,string address,int port,string code){
            Host=host;
            Host.Send=(peer,packet)=>{Peer.Receive(0,packet);if(packet[0]==Codec.Frame){Snapshots++;OnSnapshot?.Invoke(Peer.State);}};
            Peer.Send=(_,packet)=>Host.Receive(7,packet);
            Join();OnStart.Value?.Invoke(this);
        }
        public Action<World> OnSnapshot {get;set;}
        public Action BeforePoll {get;set;}
        public void Poll(){BeforePoll?.Invoke();Interlocked.Increment(ref Polls);}
        public void Join()=>Peer.Request(new Passage{name="Peer",join=-1,resume=Peer.Resume});
        public void Drop(){Host.Disconnect(7);Peer.Disconnect(0);}
        public void Dispose(){Host.Send=null;Peer.Send=null;}
    }
}

static partial class Checks {
    static readonly List<string> failures=new();
    static void Check(bool ok,string reason){if(!ok)failures.Add(reason);}
    static readonly JsonSerializerOptions options=new(){WriteIndented=true,IncludeFields=true};
    static void Save(string file,object obj)=>File.WriteAllText(Path.Combine(output,file),JsonSerializer.Serialize(obj,options));
    static string output,saves;
    static GameSession New(int design=2){
        var game=new GameSession();game.Begin(new Passage{name="FrameTime",design=design,crew=4});return game;
    }
    record Move(double ms,string op,float x,float y,float z);
    record Trace(string name,double hz,int draws,Move[] moves);
    record Result(string test,int design,double hz,int rendered,int packets,int turningTicks,double degrees,
        float speedStart,float speedEnd,float[] position,int pauses,int staleAfterShow);
    static Result Steer(Trace t,int design){
        var g=New(design);var s=g.Vessel;
        // Reach full throttle via legal helm commands, then turn for exactly 180 server ticks.
        for(int i=0;i<120;i++){if(i%3==0)g.Input(new Order{op="move",z=1});g.Tick();}
        g.Input(new Order{op="move"});float initial=s.v.Length();
        if(s.throttle!=1)throw new InvalidOperationException("Not at full throttle");
        int n=0,turning=0;double degrees=0;
        int ticks=t.name switch {"blur" or "hide"=>420,"soloMenu" or "hostMenu"=>60,_=>180};
        for(int k=0;k<ticks;k++){
            while(n<t.moves.Length&&t.moves[n].ms<=k*1000.0/30+1e-7){
                var m=t.moves[n++];if(m.op=="move")g.Input(new Order{op=m.op,x=m.x,y=m.y,z=m.z});
            }
            var f=s.f;var r=s.Right();g.Tick();
            double d=Math.Atan2(V.Dot(s.f,r),V.Dot(s.f,f))*180/Math.PI;
            if(d>.5)turning++;degrees+=d;
        }
        return new(t.name,design,t.hz,t.draws,t.moves.Length,turning,Math.Round(degrees,4),initial,s.v.Length(),
            new[]{s.p.x,s.p.y,s.p.z},t.moves.Count(x=>x.op=="pause"),t.moves.Count(x=>x.ms>=13420&&x.x!=0));
    }
    static void Controls(Trace[] inputs){
        var rows=new List<Result>();
        foreach(var hull in new[]{2,5,10,24}){
            var turns=inputs.Where(t=>t.name=="turn").Select(t=>Steer(t,hull)).ToList();rows.AddRange(turns);
            var reference=turns.Single(r=>r.hz==60);
            Check(reference.turningTicks==180,$"{hull}: 60 Hz baseline not full turn");
            var diff=turns.Where(r=>r.turningTicks!=180||!r.position.SequenceEqual(reference.position)).Select(r=>r.hz).ToArray();
            Check(diff.Length==0,$"{hull}: held full-speed turn differs from 60 Hz at {string.Join(", ",diff)} Hz");
        }
        foreach(var t in inputs.Where(t=>t.name!="turn")){
            var r=Steer(t,2);rows.Add(r);
            if(t.name=="tap")Check(r.turningTicks is >=2 and <=4,$"{t.hz} Hz: 98 ms tap turned {r.turningTicks} ticks");
            if(t.name=="blur"||t.name=="hide"){
                Check(t.moves.Any(m=>m.ms>=205&&m.ms<=206&&m.x==0)&&r.staleAfterShow==0,
                    $"{t.name}: no immediate neutral or steering reactivated after 13 s hidden");
            }
            if(t.name.EndsWith("Menu"))Check(r.pauses==(t.name=="soloMenu"?2:0)&&t.moves.Any(m=>m.ms==205&&m.x==0),t.name+": wrong Escape behavior");
        }
        Save("controls.json",new{cases=rows,focusAndMenuInputs=inputs.Where(t=>t.name!="turn"&&t.name!="tap")});
    }
    static object Life(int kit){
        var g=New();var w=g.State;var p=g.Self;var b=w.Hit(g.Vessel,Area.Hull,20);
        p.kit=kit;p.tank=p.TankSize();int deadline=30*(int)p.tank;
        if(!g.Input(new Order{op="room",n=(int)Room.Deck}))throw new InvalidOperationException("Deck");
        int started=0,working=0,sealedAt=0,empty=0,hurt=0,worker=0;var samples=new List<object>();
        for(int k=1;k<=deadline+2;k++){
            g.Tick();
            if(b.worker!=0&&started==0){started=k;worker=b.worker;}
            if(b.done!=0&&working==0)working=k;
            if(!b.open&&sealedAt==0)sealedAt=k;
            if(p.tank==0&&empty==0)empty=k;
            if(p.hp<p.MaxHealth()&&hurt==0)hurt=k;
            if(k==1||Math.Abs(k-deadline)<=1||k==started||k==working||k==sealedAt)
                samples.Add(new{k,p.tank,p.hp,g.Vessel.air,b.worker,b.install,b.done,b.open});
        }
        Check(worker<0&&started>0&&working-started==90&&sealedAt-working==450,"bot installation or autonomous patch deadline");
        Check(empty==deadline&&hurt==deadline+1,$"{deadline/30} s suit: tank first zero {empty}, HP first lost {hurt}");
        return new{kit,deadline,started,working,sealedAt,deployTicks=working-started,robotTicks=sealedAt-working,empty,hurt,samples};
    }
    static object Rejoin(int gap){
        var host=New();using var link=new Direct(host,null,"",0,"");
        var peer=link.Peer;var initial=peer.Id;
        for(int k=0;k<405;k++){host.Tick();peer.Tick();}
        int frame=peer.State.frame,snaps=link.Snapshots;
        Check(frame==405&&snaps==136&&host.Connections==1,"hidden peer: live snapshot cadence");
        link.Drop();Check(host.Connections==0&&peer.State==null,"disconnect did not revoke session");
        for(int k=0;k<gap;k++)host.Tick();
        link.Join();bool same=initial==peer.Id;
        Check(initial>1&&peer.Self!=null&&same==(gap<=2700)&&peer.State.frame==host.State.frame,$"resume after {gap} ticks");
        return new{frame,snaps,gap,same,hostFrame=host.State.frame,clientFrame=peer.State.frame};
    }
    static async Task<int> Main(string[] args){
        output=args[1];if(args[2]!="--saves")throw new ArgumentException();saves=args[3];
        Controls(JsonSerializer.Deserialize<Trace[]>(File.ReadAllText(args[0])));
        Save("simulation.json",new{life=Enumerable.Range(0,4).Select(Life).ToArray(),rejoin=new[]{405,2700,2701}.Select(Rejoin).ToArray()});
        if(args[4]=="all")await RunWall();
        Save(args[4]=="all"?"failures.json":"quick-failures.json",failures);
        Console.WriteLine(failures.Count==0?"PASS":string.Join("\n",failures.Select(f=>"FAIL "+f)));
        return failures.Count==0?0:1;
    }
#if !DIRECT
    static Task RunWall()=>throw new NotSupportedException("compile wall-clock transport first");
#endif
}
