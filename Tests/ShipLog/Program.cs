using System;
using Solar;

// From Tests/ShipLog: dotnet run -c Release
static class Checks {
    static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static void Do(World w,int id,string op,int n=0,int m=0){
        Require(w.Act(id,new Order{op=op,n=n,m=m}),$"{id} denied {op} at {w.frame}");
    }
    static void See(ShipLog log,World w,int id=1){
        var h=w.Player(id);log.Observe(w,w.Find(h.ship),h);
    }
    static void Expect(ShipLog log,params string[] parts){
        string text=string.Join("\n",log.Summary());
        foreach(string part in parts)Require(text.Contains(part,StringComparison.Ordinal),$"Missing {part}:\n{text}");
    }
    static void Delivery(){
        var w=new World();var ship=w.Launch(1,"Captain",2);var officer=w.Enlist(7,"Mate",ship.id);
        var log=new ShipLog();var other=new ShipLog();
        w.Player(1).credits=4200;officer.credits=650;
        Do(w,1,"dock");See(log,w,7);See(other,w);
        Expect(log,"Deliveries 0","Pay 0 cr","Contracts 0");
        Do(w,1,"dock");ship.cargo=80;ship.gold=5;officer.contract=1;officer.progress=1;
        See(log,w,7);See(other,w);Expect(log,"Deliveries 0","Pay 0 cr");
        Do(w,1,"dock");
        // Both hands buy shared gear before the next readout. Only one was paid a contract.
        foreach(int id in new[]{1,7}){
            Do(w,id,"room",(int)Room.Market);var h=w.Player(id);h.x=-7;h.z=3;Do(w,id,"buy",1);
        }
        See(log,w,7);See(other,w);
        Expect(log,"Deliveries 1","Pay 217 cr","Contracts 1");
        Expect(other,"Deliveries 1","Pay 43 cr","Contracts 0");
        Do(w,7,"buy",2);See(log,w,7);
        Do(w,1,"dock");See(log,w,7);Do(w,1,"dock");See(log,w,7);
        Expect(log,"Deliveries 1","Pay 217 cr","Contracts 1");
    }
    static World Copy(World w)=>Codec.Decode(Codec.Snapshot(w));
    static void Tick(World w,int frames){while(frames-->0)w.Step();}
    static void Service(){
        var w=new World();var ship=w.Launch(1,"Cove",2);var rival=w.Launch(9,"Vale",5);
        rival.p=ship.p+ship.Right()*46;
        var mate=w.Enlist(7,"Mate",ship.id);var log=new ShipLog();var cap=new ShipLog();
        var hole=w.Hit(ship,Area.Hull,8);var other=w.Hit(ship,Area.Bow,7);
        void Scan(){See(log,Copy(w),7);See(cap,w);}
        Scan();Require(w.Patch(mate,hole.id),"begin patch");Scan();
        Tick(w,10);Do(w,7,"room",(int)Room.Gun,1);
        var relief=w.people.Find(p=>p.bot&&p.ship==ship.id&&p.room==Room.Cabin);
        Require(w.Patch(relief,hole.id),"relief worker");
        Tick(w,90);Scan();Expect(log,"Officer","Robots 0");
        Do(w,7,"fire",rival.id,1);Do(w,1,"special",rival.id,1);Scan();
        Expect(log,"Shots 1");Expect(cap,"Shots 1");
        Do(w,7,"room",(int)Room.Cabin);Require(w.Patch(mate,other.id),"start another job");Scan();
        Tick(w,89);Scan();Expect(log,"Robots 0");Tick(w,1);Scan();Scan();
        Expect(log,"Robots 1");Expect(cap,"Robots 0");
        Require(mate.delay>0,"the cannon is reloading");Tick(w,30);
        w.Hit(rival,Area.Drive,42,ship.id);Do(w,7,"board",rival.id);Scan();
        Do(w,7,"room",(int)Room.Cabin);Scan();Do(w,7,"room",(int)Room.Deck);Scan();
        w.Player(9).hp=1;Require(w.Strike(mate,w.Player(9),true),"sidearm strike");Scan();
        Expect(log,"Shots 1","Boardings 1","Takedowns 1");
        Expect(cap,"Shots 1","Boardings 0","Takedowns 0");
    }
    static void Yield(World w,Ship winner,Ship target){
        target.p=winner.p+winner.Right()*46;
        w.Hit(target,Area.Drive,42,winner.id);
        Do(w,w.Captain(winner.id).id,"board",target.id);Do(w,w.Captain(target.id).id,"yield");
    }
    static void Prizes(){
        var w=new World();var flag=w.Launch(1,"Flag",2);var prize=w.Launch(2,"Rival",5);
        w.Enlist(7,"Mate",flag.id);flag.claims=4;prize.claims=10;
        var cap=new ShipLog();var mate=new ShipLog();var rival=new ShipLog();
        void Scan(){See(cap,w);See(mate,Copy(w),7);See(rival,w,2);}
        Scan();Yield(w,flag,prize);Scan();
        Expect(cap,"Crew claims 0","Captures 0","Bounties 0","Boardings 1");
        Do(w,1,"accept",prize.id);Scan();Scan();
        Expect(cap,"Crew claims 1","Captures 1","Bounties 0","Salvage 0","Pay 0 cr");
        Expect(mate,"Crew claims 1","Captures 1","Boardings 0","Officer");
        Expect(rival,"Crew claims 0","Captures 0","Deckhand","Taken 1");
        Do(w,1,"appoint",prize.id,7);Scan();
        Expect(mate,"Captain","Crew claims 1");
        var next=w.Launch(3,"Rival",10);Yield(w,flag,next);Do(w,1,"execute",next.id);Scan();
        Expect(mate,"Crew claims 1","Bounties 0");
        Expect(rival,"Crew claims 1","Captures 1","Bounties 1");
        Expect(cap,"Crew claims 2","Captures 2","Bounties 1");
        var wreck=w.Launch(4,"Rival",24);w.Hit(wreck,Area.Hull,120,prize.id);Scan();
        Expect(mate,"Crew claims 2","Captures 1","Salvage 1");
        Expect(cap,"Crew claims 2","Captures 2","Salvage 0");
        Do(w,7,"break");Yield(w,flag,prize);Do(w,1,"accept",prize.id);Scan();
        // Recapturing an already settled hull does not issue another first claim.
        Expect(cap,"Crew claims 2","Captures 3","Bounties 1");
        Expect(mate,"Deckhand","Crew claims 2","Taken 1");
    }
    static void Casualties(){
        var w=new World();var ship=w.Launch(1,"Cove",2);var h=w.Player(1);var log=new ShipLog();
        ship.cargo=150;Do(w,1,"room",(int)Room.Deck);h.tank=0;h.hp=.1f;See(log,w);
        w.Step();See(log,w);See(log,Copy(w));Tick(w,10);See(log,w);
        Expect(log,"Times down 1","Empty suit","Ships lost 0");
        Tick(w,340);See(log,w);Require(h.hp>0,"respawn");
        w.Hit(ship,Area.Hull,120);See(log,w);See(log,Copy(w));
        Expect(log,"Ships lost 1","Hull split","Times down 1","Deliveries 0");
        Tick(w,155);Do(w,1,"relaunch");See(log,w);
        var next=w.Find(h.ship);Require(next.id!=ship.id,"new hull");
        Tick(w,365);w.Hit(next,Area.Hull,10);next.air=.01f;See(log,w);w.Step();See(log,w);
        Expect(log,"Ships lost 2","seal leaks","Empty suit","Times down 1");
        Require(!Array.Exists(log.Summary(),line=>line.StartsWith("Taken ",StringComparison.Ordinal)),"relaunch is not capture");
        var joining=new ShipLog();See(joining,w);Expect(joining,"Ships lost 0","Times down 0");
    }
    static void Rescue(){
        var w=new World();var flag=w.Launch(1,"Flag",2);var target=w.Launch(2,"Target",5);
        var log=new ShipLog();See(log,w,2);Yield(w,flag,target);See(log,w,2);
        Do(w,1,"execute",target.id);See(log,Copy(w),2);See(log,w,2);
        Expect(log,"Awaiting rescue","Taken 1","Times down 0","Ships lost 0","Crew claims 0");
        w.Hit(target,Area.Hull,130);See(log,w,2);Tick(w,250);See(log,w,2);
        Expect(log,"Captain","Taken 1","Times down 0","Ships lost 0");
        var fresh=w.Find(w.Player(2).ship);Require(fresh.id!=target.id,"rescue");
        var officer=w.Enlist(7,"Mate",fresh.id);Do(w,7,"mutiny");Do(w,7,"room",(int)Room.Deck);
        w.Player(2).hp=1;Require(w.Strike(officer,w.Player(2),true),"mutiny");See(log,w,2);
        Expect(log,"Deckhand","Times down 1","cutlass","Taken 1");
    }
    static void SparseDock(){
        var w=new World();var ship=w.Launch(1,"Flag",2);var log=new ShipLog();
        w.SeedBelt();var node=w.nodes[0];node.p=ship.p;
        See(log,w);Do(w,1,"mine",node.id);Tick(w,310);Require(ship.cargo==node.worth,"mined");
        // The entire cut and sale fit between readouts. The new Anchorage receipt confirms it.
        Do(w,1,"dock");Do(w,1,"dock");See(log,Copy(w));See(log,w);
        Expect(log,"Deliveries 1",$"Pay {node.worth} cr","Contracts 0");
        var h=w.Player(1);h.contract=3;h.progress=1;See(log,w);
        Do(w,1,"dock");See(log,w);Expect(log,"Deliveries 1",$"Pay {node.worth+175} cr","Contracts 1");
        Do(w,1,"dock");ship.gold=45;See(log,w);
        Do(w,1,"dock");for(int i=0;i<30;i++)w.Say(ship,"click","Other activity");
        See(log,Copy(w));Expect(log,"Deliveries 2",$"Pay {node.worth+175+45} cr","Contracts 1");
    }
    static void Replay(){
        var w=new World();var ship=w.Launch(1,"Same",2);var rival=w.Launch(2,"Same",5);
        var log=new ShipLog();w.Enlist(7,"Same",ship.id);See(log,w);
        rival.p=ship.p+ship.Right()*46;w.Hit(rival,Area.Drive,42,ship.id);
        Do(w,1,"board",rival.id);var boarded=Copy(w);See(log,w);Do(w,1,"return");See(log,w);
        See(log,boarded);See(log,w);Expect(log,"Boardings 1");
        Do(w,1,"board",rival.id);See(log,w);Expect(log,"Boardings 2");
        var before=Copy(w);Do(w,2,"yield");Do(w,1,"accept",rival.id);See(log,w);
        var entries=log.Summary();See(log,before);See(log,w);See(log,Copy(w));
        Require(ReferenceEquals(entries,log.Summary()),"replayed frame changed report");
        w.Step();See(log,w);See(log,before);See(log,w);log.Observe(null,null,null);
        Require(ReferenceEquals(entries,log.Summary()),"late frame or missing player changed report");
        Expect(log,"Crew claims 1","Captures 1","Boardings 2");
        See(log,w,7);Expect(log,"Officer","Crew claims 0","Captures 0","Boardings 0");
        log.Reset();Require(log.Summary().Length==0,"reset");See(log,before);
        Expect(log,"Captain","Boardings 0","Crew claims 0");
    }
    static void Readout(){
        var w=new World();var ship=w.Launch(1,"Cove",2);var h=w.Player(1);var log=new ShipLog();
        for(int i=0;i<30;i++)w.Say(ship,"click","Old activity");
        var old=Codec.Print(w);log.Observe(w,ship,h);var rows=log.Summary();
        Require(old==Codec.Print(w),"observing changed the snapshot");
        for(int n=0;n<1000;n++){w.frame++;log.Observe(w,ship,h);log.Summary();}
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int n=0;n<10000;n++){
            w.frame++;log.Observe(w,ship,h);Require(ReferenceEquals(rows,log.Summary()),"uncached summary");
        }
        long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Require(bytes==0,$"idle log allocated {bytes} bytes");
        Console.WriteLine($"PASS no snapshot mutation; 10000 unchanged views allocated {bytes} bytes");
        var prior=string.Join("\n",rows);ship.cargo=125;w.Step();See(log,w);Do(w,1,"dock");See(log,w);
        Require(prior==string.Join("\n",rows),"an already returned report changed");
        foreach(var line in log.Summary())Require(line.Length<=33,"expanded guide-height row: "+line);
    }
    static void Peer(){
        var host=new GameSession();var peer=new GameSession();
        host.Begin(new Passage{design=2,crew=4,name="Flag"});
        host.Send=(id,bytes)=>peer.Receive(0,bytes);peer.Send=(id,bytes)=>host.Receive(2,bytes);
        peer.Request(new Passage{join=-1,name="Mate"});
        var ui=new Instruments(peer);var log=new ShipLog();ui.Press("tab:5");
        Readout View(){
            var r=ui.View();log.Observe(peer.State,peer.Vessel,peer.Self);
            Require(r.ship==peer.Vessel.id&&r.rank==peer.Self.rank,"wrong observation target");
            foreach(var line in log.Summary())r.Row("",line);
            return Codec.Read<Readout>(Codec.Print(r));
        }
        View();host.Vessel.gold=101;for(int i=0;i<3;i++)host.Tick();View();
        Require(host.Input(new Order{op="dock"}),"host dock");View();Expect(log,"Deliveries 0");
        for(int i=0;i<3;i++)host.Tick();var report=View();
        Require(report.items.Exists(row=>row.key==""&&row.text.Contains("Pay 50 cr")),"crew report not serializable");
        Expect(log,report.rankName,"Deliveries 1");
    }
    static void Transfer(){
        var w=new World();var flag=w.Launch(1,"Flag",2);var rival=w.Launch(2,"Rival",5);
        var mate=w.Enlist(7,"Mate",flag.id);var log=new ShipLog();
        rival.p=flag.p+flag.Right()*46;w.Hit(rival,Area.Drive,42,flag.id);
        Do(w,7,"board",rival.id);See(log,w,7);
        var rivalCap=w.Player(2);rivalCap.hp=1;Require(w.Strike(mate,rivalCap,true),"down their captain");
        // The player changed command between reads; the new hull's history is not theirs.
        rival.claims=9;Do(w,1,"accept",rival.id);Do(w,1,"appoint",rival.id,7);See(log,Copy(w),7);
        Expect(log,"Captain","Takedowns 1","Crew claims 0","Bounties 0");
    }
    static void Main(){
        Delivery();Console.WriteLine("PASS shared delivery, credit split, individual purchases and contracts");
        Service();Console.WriteLine("PASS confirmed deployments, fire, boarding and personal takedowns");
        Prizes();Console.WriteLine("PASS surrender, capture, bounty, salvage, recapture and rank changes");
        Casualties();Console.WriteLine("PASS suit, respawn, split, relaunch, air loss and joining a wreck");
        Rescue();Console.WriteLine("PASS exile, rescue and mutiny distinguish loss from being downed");
        Replay();Console.WriteLine("PASS same-frame replays, late snapshots, new identity and reset");
        SparseDock();Console.WriteLine("PASS rapid dock, contract-only payment and evicted receipt");
        Readout();Console.WriteLine("PASS compact crew rows and stable prior summaries");
        Peer();Console.WriteLine("PASS remote readout waits for host settlement and serializes crew entries");
        Transfer();Console.WriteLine("PASS personal takedown spans a rapid promotion without inherited claims");
    }
}
