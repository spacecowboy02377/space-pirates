using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Solar;

// Twenty-four real sessions linked in memory. Only public orders and ticks mutate the world.
static partial class Party {
    static partial void Inspect(string name, GameSession client, Readout readout);
    static readonly Dictionary<string,JsonElement> frames = new Dictionary<string,JsonElement>();
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    // Calibrate a legal broadside on *copies* of the snapshot. On narrow hulls
    // the first thing a neutral lance touches can be the stern, not the engine.
    static Order Aim(World live,int actor,Ship target){
        string initial=Codec.Print(live);
        for(int radius=0;radius<=7;radius++){
            for(int u=-radius;u<=radius;u++)for(int v=-radius;v<=radius;v++){
                if(Math.Max(Math.Abs(u),Math.Abs(v))!=radius)continue;
                var trial=Codec.Read<World>(initial);
                var order=new Order{op="special",n=target.id,m=(int)Area.Drive,x=u*.08f,y=v*.08f};
                Check(trial.Act(actor,order),"captain could not fire");
                for(int t=0;t<15;t++)trial.Step();
                var hit=trial.Find(target.id);
                if(trial.Loss(hit,Area.Drive)==42){
                    Console.WriteLine($"  {target.design:00} drive trim {order.x:F2}/{order.y:F2}");
                    return order;
                }
            }
        }
        throw new InvalidOperationException("cannot disable "+target.design);
    }
    static void Run(int design, int attacker){
        var host=new GameSession();
        var seats=new Dictionary<int,GameSession>();
        host.Begin(new Passage{name="Cinder",design=design,crew=12,raid=false});
        var w=host.State;var target=host.Vessel;
        host.Send=(peer,data)=>seats[peer].Receive(0,data);
        GameSession Join(string name,int ship){
            int peer=seats.Count+1;var client=new GameSession();seats.Add(peer,client);
            client.Send=(_,data)=>host.Receive(peer,data);
            client.Request(new Passage{name=name,join=ship,crew=12,design=attacker});
            Check(client.Self!=null&&client.Id>1,"seat rejected: "+client.Notice);
            return client;
        }
        var guards=new List<GameSession>{host};
        for(int i=1;i<12;i++)guards.Add(Join("Guard"+i,-1));
        var rival=Join("Skylark",0);var attackers=new List<GameSession>{rival};
        for(int i=1;i<12;i++)attackers.Add(Join("Raider"+i,rival.Vessel.id));
        var source=w.Find(rival.Vessel.id);var watch=guards[1];
        var ui=new[]{host,rival,watch}.ToDictionary(s=>s,s=>new Instruments(s));
        void Step(int frames=3){
            for(int i=0;i<frames;i++)host.Tick();
            Check(seats.Values.All(s=>s.State.frame==w.frame),"stale client");
        }
        void Save(GameSession client,string tag,Room room,bool defending=false){
            var readout=ui[client].View();
            Check(client.Self.room==room&&readout.defending==defending,$"{tag}: wrong view ({client.Self.room}, {readout.defending})");
            Check(client.State.people.Count==24&&client.State.people.All(h=>!h.bot&&h.hp>0),"missing active hands");
            Check(host.Id==1&&host.Connections==23,"seat accounting changed");
            if(defending||room==Room.Boarding)Check(readout.foe!=0,"no foe");
            Inspect(design.ToString("00")+"-"+tag, client, readout);
            frames.Add(design.ToString("00")+"-"+tag,JsonSerializer.Deserialize<JsonElement>(Codec.Print(new {ui=readout,world=client.State,id=client.Id})));
        }
        void Change(GameSession client,Room room,int slot=0){
            Check(client.Input(new Order{op="room",n=(int)room,m=slot}),"room refused");
            Check(w.Player(client.Id).room==room,"post not granted: "+client.Notice);
        }
        Change(watch,Room.Lookout,1);
        for(int i=2;i<guards.Count;i++)Change(guards[i],Room.Deck);
        Step();
        Check(!w.CanBoard(source,target),"intact ship boardable");
        Save(host,"before",Room.Helm);Save(watch,"watch",Room.Lookout);
        Check(rival.Input(Aim(w,rival.Id,target)),"special refused");
        Step(15);
        Check(w.CanBoard(source,target)&&target.mode==Mode.Drifting&&w.Loss(target,Area.Drive)==42,"lance failed: "+rival.Notice);
        foreach(var client in attackers)Check(client.Input(new Order{op="board",n=target.id}),"no grapple");
        Step();
        Check(w.people.All(p=>World.On(p)==target.id)&&w.people.Count(p=>p.room==Room.Boarding)==12,"failed to cross");
        Save(rival,"cross",Room.Boarding);Save(host,"helm",Room.Helm,true);Save(watch,"defend",Room.Lookout,true);
        Change(host,Room.Deck);Change(watch,Room.Deck);Step();
        Save(host,"deck",Room.Deck);Save(rival,"board",Room.Boarding);
        Check(w.people.All(p=>p.room==Room.Deck||p.room==Room.Boarding),"not on deck");
        foreach(var client in attackers.Concat(guards))Change(client,Room.Cabin);
        Step();Save(rival,"below",Room.Cabin);Save(host,"cabin",Room.Cabin);
        foreach(var client in attackers)Check(client.Input(new Order{op="return"}),"no withdrawal");
        Change(host,Room.Helm);Change(watch,Room.Lookout,1);Step();
        Check(w.people.All(p=>p.aboard==0),"actor stranded");
        Save(host,"clear",Room.Helm);Save(rival,"home",Room.Helm);Save(watch,"standdown",Room.Lookout);
        Console.WriteLine($"PASS {attacker:00} -> {design:00}: helm, watch, 12+12 deck, 12+12 cabin, withdrawal; {w.frame} ticks");
    }
    static void Main(string[] args){
        Run(2,24);Run(5,10);Run(10,5);Run(24,2);
        using var output=File.Open(args[0],FileMode.CreateNew);JsonSerializer.Serialize(output,frames);
        Console.WriteLine($"PASS {frames.Count} bridge frames (in-memory, no sockets or saves)");
    }
}
