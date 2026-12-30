using System;
using System.IO;
using System.Linq;
using System.Text;
using Solar;

// Only start geometry is authored. No assigned damage, velocity, air, mode, timer, event or projectile.
sealed class Trace {
    readonly GameSession game = new(), eye = new(), visitor = new();
    readonly Instruments pilot, observer, away;
    readonly Ship target, attacker, skiff;
    readonly string name;
    readonly StreamWriter tape;
    World W => game.State;
    static void Require(bool ok, string msg) { if (!ok) throw new Exception(msg); }
    void Command(int who, string op, int n=0, int m=0, int k=0, float x=0, float y=0, float z=0) {
        Require(W.Act(who,new Order{op=op,n=n,m=m,k=k,x=x,y=y,z=z}),$"{name} {W.frame}: rejected {who}/{op}/{n}/{m}/{k}");
    }
    void Ticks(int n) { for(int i=0;i<n;i++) game.Tick(); }
    Trace(StreamWriter output,string tag,int design) {
        name=tag; tape=output;
        game.Begin(new Passage {name="Rook",design=design,crew=4,raid=false});
        // In-memory snapshots only. Nothing binds or calls a socket. The welcome key is never in the tape.
        game.Send=(peer,data)=>(peer==2?eye:visitor).Receive(0,data);
        eye.Send=(_,data)=>game.Receive(2,data); visitor.Send=(_,data)=>game.Receive(3,data);
        eye.Request(new Passage {name="Gunner",design=2,crew=4});
        visitor.Request(new Passage {name="Boarder",design=5,crew=5});
        target=game.Vessel; attacker=W.Find(eye.Self.ship); skiff=W.Find(visitor.Self.ship);
        var other=W.Launch(4,"Reserve",10); W.Enlist(5,"On deck",target.id);
        W.Enlist(6,"Starboard",skiff.id); W.Enlist(7,"Broadside",skiff.id); W.Enlist(8,"Bows",skiff.id);
        static void Place(Ship s,float x,float z) {
            s.p=new V(x,1250,z); s.f=new V(0,0,1).Plane(s.Up()).Unit();
        }
        Place(target,0,0); Place(attacker,-164,0); Place(skiff,49,-7); Place(other,-275,17);
        Command(1,"assist"); Ticks(186); // let joining protection elapse
        pilot=new Instruments(game); observer=new Instruments(eye); away=new Instruments(visitor);
        observer.Press("target:"+target.id); away.Press("target:"+target.id);
        Command(5,"room",(int)Room.Deck); Command(5,"move",x:.7f,z:-1);
        Command(6,"room",(int)Room.Gun,0); Command(7,"room",(int)Room.Gun,2); Command(8,"room",(int)Room.Gun,4);
    }
    object Frame(GameSession g,Instruments inst) => new {world=g.State, ui=inst.View(),id=g.Id,online=false,host=g.Hosting,channels=0,version=1,notice=g.Notice,signal=g.NoticeId,status="",paused=false};
    void Save(string tag) {
        // Give every viewpoint exactly the same authoritative tick, including non-3-multiple boundaries.
        var state=Codec.Snapshot(W); eye.Receive(0,state); visitor.Receive(0,state);
        tape.WriteLine(Codec.Print(new {name,tag,subject=game.Vessel.id,home=Frame(game,pilot),eye=Frame(eye,observer),away=Frame(visitor,away)}));
    }
    void WaitShot() {
        for(int i=0;i<150&&W.shots.Count>0;i++)Ticks(1);
        Require(W.shots.Count==0,"hung shot");
    }
    void Describe() {
        Console.WriteLine($"{name}, tick {W.frame}: {target.mode}, HP {target.hull}, air {target.air:F3}, speed {target.v.Length():F3}, wounds {string.Join(",",W.holes.Select(b=>b.zone+":"+b.loss))}; {W.events.Last().text}");
    }
    void Run(bool air,bool moving,bool late) {
        Command(6,"fire",target.id,(int)Area.ForeSail,0);
        Command(7,"fire",target.id,(int)Area.Hull,1);
        Command(8,"fire",target.id,(int)Area.Hull,1);
        WaitShot(); Describe();
        Require(W.holes.Any(b=>b.zone>=Area.ForeSail)&&target.hull==38,"expected a torn sail and two missile holes");
        Save("torn");
        if(moving){
            for(int i=0;i<42;i++) {
                if(i%6==0)Command(1,"move",z:1,y:i>=30?.24f:0);
                Ticks(1); if(i%6==5)Save("sail"+(i+1));
            }
        }else{
            Command(1,"move",y:.4f,z:.7f); Ticks(5); Save("drive");
            Command(3,"room",(int)Room.Gun,6);Command(3,"fire",target.id,(int)Area.Hull,0); WaitShot();
            Command(3,"room",(int)Room.Helm); Describe();
            Require(target.mode==Mode.Drifting&&target.hull==14,"expected disabled");
            Save("disabled");
            if(air) {
                Command(5,"room",(int)Room.Cabin);
                while(target.air>8.9f&&!target.Lost())Ticks(1);
                Command(5,"room",(int)Room.Deck);
            }
            if(air)Save("drain");
            var rip=W.holes.Single(b=>b.zone==Area.ForeSail);
            Command(5,"patch",rip.id);
            for(int i=0;i<90&&rip.worker==0;i++)Ticks(1);
            Require(rip.worker==5,"no active tool"); Save("tool");
            if(air) while(target.air>1.8f&&!target.Lost())Ticks(1);
            Command(3,"board",target.id); Ticks(2); Save("boarded");
            Require(W.Player(3).aboard==target.id&&rip.worker==5,"did not board during repair");
        }
        if(!air)Command(2,"special",target.id,(int)Area.Hull);
        int start=W.frame;
        for(int i=0;i<80&&!target.Lost();i++) {
            if(i%3==0)Save("approach"+i);
            Ticks(1);
        }
        Describe();
        Require(target.mode==(air?Mode.Suffocated:Mode.Split),"wrong casualty cause");
        Require(!W.holes.Any(b=>b.ship==target.id)&&W.people.All(h=>h.aboard!=target.id),"live wounds or orphaned boarder");
        Require(air?target.hull==14&&target.air==0:target.hull==0&&W.events.Any(e=>e.kind=="impact"&&e.frame==W.frame&&e.who==2),"not the requested last hit");
        var loss=W.frame; Save("lost");
        Console.WriteLine($"{name}: cause {W.frame-start} ticks after approach. Loss v={Codec.Print(target.v)}, event={Codec.Print(W.events.Last())}");
        foreach(var age in Enumerable.Range(1,153).Where(age=>age<=3||age%3==0||age>=148)) {
            Ticks(loss+age-W.frame); Save("age"+age);
            if(age==148)Require(!W.Act(1,new Order{op="relaunch"}),"early relaunch");
        }
        if(late){Ticks(750); Save("expired");Require(target.wreck==0,"not expired");}
        pilot.Press("relaunch"); Require(game.Vessel.id!=target.id&&W.Find(target.id)==null,"old hull retained");
        Ticks(1);Save("returned");
        Require(W.people.All(p=>W.Find(World.On(p))!=null),"orphan crew");
        if(moving||late)return;
        Ticks(366); var fresh=game.Vessel; Save("fresh");
        Command(7,"fire",fresh.id,(int)Area.Hull,1);Command(8,"fire",fresh.id,(int)Area.Hull,1);
        WaitShot();Require(fresh.hull==38,"fresh setup");Save("fresh-hit");
        Command(3,"special",fresh.id,(int)Area.Hull);WaitShot();
        Require(fresh.mode==Mode.Split&&W.events.Any(e=>e.kind=="impact"&&e.frame==W.frame&&e.who==3),"fresh kill");
        Save("again");Ticks(3);Save("again3");
        Console.WriteLine($"{name}: {target.id} replaced by {fresh.id}, second confirmed casualty tick {W.frame-3}.");
    }
    static void Main(){
        Console.OutputEncoding=new UTF8Encoding(false);
        using var output=new StreamWriter("tape.jsonl",false,new UTF8Encoding(false)){NewLine="\n"};
        new Trace(output,"hit",24).Run(false,false,false);
        new Trace(output,"air",24).Run(true,false,false);
        new Trace(output,"coast",24).Run(false,true,false);
        new Trace(output,"late",24).Run(false,false,true);
    }
}
