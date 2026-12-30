using System;
using System.Linq;
using Solar;

static partial class PopulationFinal {
    const int Hz=30;
    static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static void Do(World w,int actor,string op,int n=0,int m=0){
        Check(w.Act(actor,new Order{op=op,n=n,m=m}),$"#{actor} denied {op}({n},{m}) at {w.frame}");
    }
    static void Advance(GameSession g,int frames){while(frames-->0)g.Tick();}
    static void Factor(GameSession g){
        Do(g.State,g.Id,"dock");Do(g.State,g.Id,"room",(int)Room.Market);
        for(int i=0;i<4;i++){
            Check(g.Input(new Order{op="move",x=1,z=1}),"cannot walk to factor");
            Advance(g,12);
        }
        Check(World.Vendor(g.Self)==2,"wrong stall");
    }
    static int[] Offers(GameSession g){
        var ui=new Instruments(g);ui.Press("tab:6");
        return ui.View().items.Where(c=>c.key.StartsWith("quest:")).Select(c=>int.Parse(c.key.Substring(6))).ToArray();
    }
    static void EmptyChart(int replacement){
        var g=new GameSession();g.Begin(new Passage{design=2,crew=6,name="Solo"});
        Factor(g);Do(g.State,1,"quest",3);
        var ledger=Ledger.Capture(g.Self,g.Vessel);
        g=new GameSession();g.Begin(new Passage{design=2,crew=6,name="Solo"},ledger);
        Advance(g,900*Hz);
        Check(g.Self.contract==3&&g.Self.progress==0&&g.State.ships.Count==1&&!g.Vessel.ai,"lost ledger or introduced raiders in Free sail");
        Check(!g.Input(new Order{op="quest",n=replacement}),"remote quest replacement");
        Factor(g);var offers=Offers(g);
        bool changed=g.Input(new Order{op="quest",n=replacement});
        Check(changed&&offers.SequenceEqual(new[]{1,2}),$"stranded prize: trade=[{string.Join(",",offers)}], factor accepted #{replacement}={changed}");
        Check(g.Self.contract==replacement&&g.Self.progress==0&&g.Self.credits==ledger.credits,"replacement credited an unearned bounty");
        Check(!g.Input(new Order{op="quest",n=3}),"overwrote active ore job");
    }
    static void RemoteSwap(){
        var g=new GameSession();g.Begin(new Passage{design=2,name="Flag"});
        Factor(g);var mate=Join(g,10,-1);var w=g.State;
        g.Send=(id,data)=>{if(id==10)mate.Receive(0,data);};
        mate.Input(new Order{op="room",n=(int)Room.Market});
        for(int i=0;i<4;i++){mate.Input(new Order{op="move",x=1,z=1});Advance(g,12);}
        var ui=new Instruments(mate);ui.Press("quest:3");Advance(g,3);
        Check(mate.Self.contract==3&&Offers(mate).SequenceEqual(new[]{1,2}),"guest cannot see replacement jobs");
        int balance=mate.Self.credits,notices=mate.NoticeId;
        w.Launch(100,"Rival",5); // Guest is still holding an old Trade panel.
        ui.Press("quest:1");Advance(g,3);
        Check(mate.NoticeId>notices&&mate.Self.contract==3&&!Offers(mate).Any(),"stale offer overrode a new rival");
        Do(w,100,"course",-1);Advance(g,20*Hz);Do(w,100,"dock");Advance(g,3);
        Check(Offers(mate).SequenceEqual(new[]{1,2}),"guest cannot exchange after rival docks");
        ui.Press("quest:2");Advance(g,3);
        Check(mate.Self.contract==2&&w.Player(mate.Id).contract==2&&mate.Self.progress==0&&mate.Self.credits==balance&&
            g.Self.contract==0&&!Offers(mate).Any(),"peer wallet, quest or replication drift");
    }
    static void FactorRule(){
        var g=new GameSession();g.Begin(new Passage{design=2,name="Captain"},new Ledger{design=2,credits=380,contract=3});
        var w=g.State;var h=g.Self;var s=g.Vessel;
        Check(!w.CanSignContract(h,s,1),"replacement outside port");
        Factor(g);
        Check(!w.HasPrizeOpponent(s)&&w.CanSignContract(h,s,1)&&w.CanSignContract(h,s,2)&&!w.CanSignContract(h,s,3),"empty Free sail chart blocked a replacement");
        Check(!w.CanSignContract(h,s,0)&&!w.CanSignContract(h,s,4),"unrecognised job");
        var rival=w.Launch(2,"Visitor",5);
        Check(w.HasPrizeOpponent(s)&&!w.CanSignContract(h,s,1)&&!w.CanSignContract(h,rival,2),"active opponent or wrong ship permitted swap");
        Do(w,2,"course",-1);Advance(g,20*Hz);
        Do(w,2,"dock");Check(w.CanSignContract(h,s,1),"docked ship counted");
        Do(w,2,"dock");Check(!w.CanSignContract(h,s,2),"grace made a fresh rival ineligible");
        Advance(g,7*Hz);w.Hit(rival,Area.Hull,150,s.id);
        Check(rival.Lost()&&w.CanSignContract(h,s,2),"lost hull counted");
        h.progress=1;Check(!w.CanSignContract(h,s,1),"earned bounty can be discarded");
        h.progress=0;h.contract=2;Check(!w.CanSignContract(h,s,1),"ore job can be discarded");
        h.contract=0;Check(w.CanSignContract(h,s,3)&&w.CanSignContract(h,s,2)&&w.CanSignContract(h,s,1),"empty contract slot lost stock");
    }
    static GameSession Join(GameSession g,int peer,int join=0,string resume=null,Passage request=null){
        var guest=new GameSession();
        g.Send=(id,data)=>{if(id==peer)guest.Receive(0,data);};
        guest.Send=(_,data)=>g.Receive(peer,data);
        guest.Request(request??new Passage{name="Guest",join=join,design=5,crew=3,resume=resume});
        g.Send=(_,__)=>{};
        return guest;
    }
    static void PaidDeserter(){
        var g=new GameSession();g.Begin(new Passage{design=2,name="Home"});
        var w=g.State;var flag=g.Vessel;var guest=Join(g,20);var captain=w.Player(guest.Id);
        var ally=w.Find(captain.ship);Advance(g,7*Hz);
        w.Hit(ally,Area.Drive,42,flag.id);Do(w,1,"board",ally.id);Do(w,guest.Id,"yield");
        Do(w,1,"accept",ally.id);Do(w,1,"appoint",ally.id,guest.Id);Do(w,1,"command",ally.id,0);
        Check(!w.HasPrizeOpponent(flag)&&ally.Faction()==flag.id,"released escort counted as opposition");
        Advance(g,33*Hz);Factor(g);Do(w,1,"quest",3);
        Check(guest.Input(new Order{op="break"})&&ally.deserter&&ally.Faction()!=flag.Faction(),"desertion failed");
        var ui=new Instruments(g);ui.Press("next");
        Check(ui.Target==ally.id&&World.Enemy(flag,ally),"paid deserter is not visible");
        Check(!w.HasPrizeOpponent(flag)&&w.CanSignContract(g.Self,flag,1),"paid hull can still earn a bounty");
        var peer=Codec.Decode(Codec.Snapshot(w));
        Check(!peer.HasPrizeOpponent(peer.Find(flag.id))&&peer.CanSignContract(peer.Player(1),peer.Find(flag.id),1),
            "snapshot advertises an already-paid deserter as a fresh prize");
        g.Disconnect(20);Advance(g,90*Hz);
        Check(captain.relief&&w.Captain(ally.id)==captain&&w.ships.Count==2,"last reconnect frame lost the deserter");
        var back=Join(g,21,0,guest.Resume);
        Check(back.Id==guest.Id&&back.Vessel.id==ally.id&&back.Vessel.deserter&&!ally.ai&&w.Captain(ally.id)==captain,
            "return lost helm, allegiance or human identity");
        Check(!back.State.HasPrizeOpponent(back.State.Find(flag.id))&&!w.HasPrizeOpponent(flag),"resume reset bounty eligibility");
    }
    static void FullRaid(){
        var g=new GameSession();g.Begin(new Passage{design=2,crew=6,name="Flag",raid=true});
        var w=g.State;var home=g.Vessel;var visitor=Join(g,20,-1);var captain=w.Player(visitor.Id);
        var prize=w.ships[1];
        while(w.ships.Count<12)Check(w.Launch(100+w.ships.Count,"Sailor",2,3)!=null,"fixture failed to launch");
        foreach(var t in w.ships.Skip(1)){
            var rival=w.Captain(t.id);t.p=home.p+home.f*48;
            w.Hit(t,Area.Drive,42,home.id);Do(w,1,"board",t.id);Do(w,rival.id,"yield");
            Do(w,1,rival.bot?"execute":"accept",t.id);
            var pick=t==prize?captain:rival.bot?w.people.First(p=>p.ship==home.id&&p.bot):rival;
            Do(w,1,"appoint",t.id,pick.id);Do(w,1,"command",t.id,0);
            t.p=Orbit.Point(t==prize?2.4f:.11f*w.ships.IndexOf(t));
        }
        var original=w.ships.ToArray();Advance(g,92*Hz);Factor(g);Do(w,1,"quest",3);
        Check(w.ships.SequenceEqual(original)&&w.CanSignContract(g.Self,home,2),"a full appointed fleet displaced a captain or blocked a swap");
        Do(w,captain.id,"break");g.Disconnect(20);Advance(g,90*Hz);
        Check(w.ships.SequenceEqual(original)&&captain.relief&&w.Captain(prize.id)==captain&&Join(g,21).Id==0,
            "reinforcement or newcomer displaced a reserved deserter");
        Check(!w.HasPrizeOpponent(home)&&w.CanSignContract(g.Self,home,2),"a reserved paid caretaker blocked the factor");
        Advance(g,Hz);
        var relief=w.ships.Single(t=>t.Faction()!=home.id);
        Check(w.ships.Count==12&&original.Where(t=>t!=prize).All(w.ships.Contains)&&w.Find(prize.id)==null&&
            relief.ai&&!relief.settled&&w.HasPrizeOpponent(home)&&!w.CanSignContract(g.Self,home,2),"missing eligible relief after expiry or another ship displaced");
        Check(g.Self.progress==0&&Join(g,22,0,visitor.Resume).Id==0,"expired ticket resurrected a berth or awarded a bounty");
    }
    static int Main(string[] args){
        try{
            FactorRule();Console.WriteLine("PASS saved contract, proximity, stock, active, docked, protected and lost rivals, unearned and earned jobs");
            PaidDeserter();Console.WriteLine("PASS paid deserter visible but not a prize on host and peer, disconnect and last-frame reconnect");
            FullRaid();Console.WriteLine("PASS 12 staffed hulls, paid deserter reserved through 90 s, then replaced on demand by one fresh Raid opponent");
            if(args.Length==2&&args[0]=="cap"){ReplayCap(args[1]);return 0;}
            if(args.Contains("rules"))return 0;
            RemoteSwap();Console.WriteLine("PASS remote crew swaps, authoritative stale-offer denial, wallet and snapshot agreement");
            EmptyChart(1);EmptyChart(2);Console.WriteLine("PASS Free sail: saved prize replaces for iron or gold at the factor without pay, no AI");
            return 0;
        }catch(Exception e){Console.WriteLine("FAIL "+e.Message);return 1;}
    }
}
