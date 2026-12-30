using System;
using Solar;

// Run from Tests/Receipts with dotnet run -c Release. No saves, network or engine.
static class Receipts {
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static void Act(World w,int id,string op,int n=0,int m=0){
        Check(w.Act(id,new Order{op=op,n=n,m=m}),$"{op} refused for {id} at {w.frame}");
    }
    static void Tick(World w,int count){while(count-->0)w.Step();}
    static World Peer(World w)=>Codec.Decode(Codec.Snapshot(w));
    static void See(ShipLog log,World w,int id=1){
        var h=w.Player(id);log.Observe(w,w.Find(h.ship),h);
    }
    static void Expect(ShipLog log,params string[] labels){
        string text=string.Join("\n",log.Summary());
        foreach(string label in labels)Check(text.Contains(label,StringComparison.Ordinal),"Missing "+label+":\n"+text);
        foreach(string row in log.Summary())Check(row.Length<=33,"Wide log row: "+row);
    }
    static void Mine(World w,Ship s,int index,int player=1){
        var node=w.nodes[index];node.p=s.p;
        Act(w,player,"mine",node.id);Tick(w,node.duration*30);
        Check(node.cool>0,"deposit did not settle");
    }
    static void Mining(){
        var w=new World();var s=w.Launch(1,"Flag",2);w.SeedBelt();var log=new ShipLog();
        See(log,w);Act(w,1,"dock");See(log,w);
        Expect(log,"Service 1","Repairs & supplies","Deliveries 0","Pay 0 cr");
        Act(w,1,"room",(int)Room.Market);var h=w.Player(1);h.x=7;h.z=3;Act(w,1,"quest",1);
        Act(w,1,"dock");See(log,w);Mine(w,s,0);Act(w,1,"dock");See(log,Peer(w));
        Check(h.credits==250+259,"incorrect solo wallet");
        Expect(log,"Mined: Iron 84 · Gold 0 cr","Pay 259 cr","Deliveries 1","Contracts 1","Service 2");
        Act(w,1,"dock");Mine(w,s,1);See(log,w);See(log,Peer(w));
        Expect(log,"Mined: Iron 84 · Gold 185 cr","Pay 259 cr");
        Act(w,1,"dock");See(log,w);Expect(log,"Deliveries 2","Service 3","Pay 444 cr");
        Console.WriteLine("PASS empty service, real iron + contract 259 cr, mined gold and sparse sale");
    }
    static void Take(World w,Ship s,Ship t,string op){
        t.p=s.p+s.Right()*46;w.Hit(t,Area.Drive,42,s.id);
        Act(w,1,"board",t.id);Act(w,w.Captain(t.id).id,"yield");Act(w,1,op,t.id);
        Check(!w.Act(1,new Order{op="execute",n=t.id}),"second command accepted");
    }
    static void Share(int count,bool gold){
        var w=new World();var s=w.Launch(1,"Raider",10);var victim=w.Launch(50,"Miner",2);
        w.SeedBelt();var logs=new ShipLog[count];
        for(int i=0;i<count;i++){
            if(i>0)Check(w.Enlist(i+1,"Mate",s.id)!=null,"enlist");
            logs[i]=new ShipLog();
        }
        void Observe(){
            var snapshot=Peer(w);
            for(int i=0;i<count;i++)See(logs[i],i==0?w:snapshot,i+1);
        }
        w.Player(1).contract=3;Observe();Mine(w,victim,0,50);Observe();
        if(gold){Mine(w,victim,1,50);Observe();}
        int iron=victim.cargo,metal=victim.gold,haul=iron+metal+105+45;
        Check(iron==84&&metal==(gold?185:0),"mine setup");
        Take(w,s,victim,"execute");Observe();Observe();
        Check(s.cargo+s.gold==haul&&victim.gold+victim.cargo==0&&w.Player(1).credits==250,"transfer, not pay");
        foreach(var log in logs)Expect(log,$"Capture +{haul} cr to hold",$"Loot: Iron {iron} · Gold {metal} cr",
            "Prize 105 · Bounty 45 cr","Pay 0 cr","Deliveries 0");
        Check(!w.Act(1,new Order{op="dock"}),"combat dock accepted");
        Tick(w,990);Observe();Act(w,1,"dock");
        // Purchase and contract settle inside the same observation window as the sale.
        Act(w,1,"room",(int)Room.Market);var cap=w.Player(1);cap.x=-7;cap.z=3;Act(w,1,"buy",1);
        Observe();int banked=0;var shares=new int[count];
        int each=haul/count,extra=haul%count;
        string split=extra==0?$"Crew: {count} × {each} cr":$"Crew: {extra}×{each+1} + {count-extra}×{each} cr";
        for(int i=0;i<count;i++){
            int bonus=i==0?175:0;
            int share=w.Player(i+1).credits-250-bonus+(i==0?World.Prices[1]:0);
            Check(share==each+(i<extra?1:0),"wallet mismatch");banked+=shares[i]=share;
            Expect(logs[i],$"Last sale {haul} cr · {count} crew",split,$"Your share {share} · Contract {bonus} cr",
                $"Pay {share+bonus} cr","Deliveries 1",$"Contracts {(i==0?1:0)}");
        }
        Check(banked==haul,"crew shares did not balance");
        Act(w,1,"dock");Act(w,1,"dock");Observe();
        Expect(logs[0],"Deliveries 1","Service 2",split,$"Pay {shares[0]+175} cr");
        Console.WriteLine($"PASS crew {count}: {iron} iron + {metal} gold + 105 prize + 45 bounty = {haul}; shares [{string.Join(",",shares)}], captain contract +175; redock +0");
    }
    static void Reject(ShipLog log,string label){
        foreach(string row in log.Summary())Check(!row.Contains(label,StringComparison.Ordinal),"Unexpected "+row);
    }
    static void Repeat(bool cargo){
        var w=new World();var s=w.Launch(1,"Flag",2);var rival=w.Launch(2,"Rival",5);
        var log=new ShipLog();var taken=new ShipLog();See(log,w);See(taken,w,2);
        Take(w,s,rival,"accept");See(log,Peer(w));See(taken,Peer(w),2);
        Expect(log,"Dry capture +105 cr to hold","Prize 105 · Bounty 0 cr","Bounties 0");
        Expect(taken,"Taken 1","Captures 0");Reject(taken,"Prize 105");
        var old=log.Summary();Act(w,1,"appoint",rival.id,2);Act(w,2,"break");
        if(cargo){rival.cargo=19;rival.gold=23;}
        w.Player(1).contract=3;See(log,w);Take(w,s,rival,"execute");See(log,Peer(w));
        Check(s.cargo+s.gold==(cargo?147:105)&&s.claims==1&&w.Player(1).progress==0,"repeat award");
        Expect(log,"Captures 2","Crew claims 1","Bounties 0","Repeat: no prize or bounty","Pay 0 cr");
        if(cargo)Expect(log,"Capture +42 cr to hold","Loot: Cargo 19 · Gold 23 cr");
        else Expect(log,"Dry capture +0 cr to hold");
        Reject(log,"Prize 105");Reject(log,"Iron 19");
        Check(Array.Exists(old,line=>line.Contains("Prize 105")),"old receipt mutated");
        Tick(w,990);See(log,w);Act(w,1,"dock");See(log,w);
        Expect(log,cargo?"Pay 147 cr":"Pay 105 cr","Contracts 0");
        Console.WriteLine($"PASS dry acceptance, repeat bounty denied; new cargo={cargo}, no repeat contract or inherited claim");
    }
    static void Blended(){
        var w=new World();var s=w.Launch(1,"Flag",2);var victim=w.Launch(2,"Rival",5);var log=new ShipLog();
        w.SeedBelt();s.cargo=91;s.gold=25;See(log,w);
        // A real cut and the transfer are visible in one read only. The old hold is not loot.
        Mine(w,victim,0,2);Take(w,s,victim,"execute");See(log,Peer(w));
        Expect(log,"Capture +234 cr to hold","Loot: Iron 84 · Gold 0 cr");Reject(log,"Mined:");
        var wreck=w.Launch(3,"Other",2);var second=w.Launch(4,"Other",5);
        w.Hit(wreck,Area.Hull,140,s.id);Take(w,s,second,"accept");See(log,w);
        Expect(log,"Salvage 1","Captures 2","Capture · loot not itemised");Reject(log,"Loot:");
        Console.WriteLine("PASS same-view mined transfer, pre-existing hold, mixed salvage not attributed to a capture");
    }
    static void SmallSale(){
        var w=new World();var s=w.Launch(1,"Flag",2);w.Enlist(2,"Officer",s.id);w.Enlist(3,"Mate",s.id);
        s.gold=1;var log=new ShipLog();See(log,w,3);Act(w,1,"dock");See(log,Peer(w),3);
        Expect(log,"Deliveries 1","Pay 0 cr","Crew: 1×1 + 2×0 cr","Your share 0 · Contract 0 cr");
        Act(w,1,"dock");s.gold=11;See(log,w,3);Act(w,1,"dock");w.Enlist(4,"Late",s.id);See(log,Peer(w),3);
        Expect(log,"Deliveries 2","Pay 3 cr","Sale · crew split unconfirmed","Your share 3 · Contract 0 cr");
        Reject(log,"4 crew");
        Console.WriteLine("PASS zero base share, zero personal share, no fabricated split after roster changes");
    }
    static void Attribution(){
        var w=new World();var s=w.Launch(1,"Flag",2);var t=w.Launch(2,"Trader",5);
        w.SeedBelt();t.cargo=13;var log=new ShipLog();See(log,w);
        Mine(w,t,0,2);See(log,w);Take(w,s,t,"execute");See(log,Peer(w));
        Check(s.cargo==247,"mixed prize value");
        Expect(log,"Capture +247 cr to hold","Loot: Iron 84 · Gold 0 cr","Other cargo 13 cr");
        var other=w.Launch(3,"Trader",5);other.cargo=84;See(log,w);Take(w,s,other,"execute");See(log,Peer(w));
        // Same hull name, same amount, but no observed mining event for this shipment.
        Expect(log,"Loot: Cargo 84 · Gold 0 cr");Reject(log,"Iron 84");Reject(log,"Other cargo");
        var rows=log.Summary();string text=Codec.Print(w);
        var h=w.Player(1);
        void View(){w.frame++;log.Observe(w,s,h);log.Summary();}
        for(int i=0;i<500;i++)View();
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<10000;i++){w.frame++;log.Observe(w,s,h);Check(ReferenceEquals(rows,log.Summary()),"cache");}
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        w.frame-=10500;Check(bytes==0&&text==Codec.Print(w),"mutated world or allocated "+bytes);
        log.Reset();See(log,w);Reject(log,"Loot:");Expect(log,"Pay 0 cr","Captures 0");
        Console.WriteLine($"PASS partial provenance, unproven cargo, duplicate hull names; 10000 unchanged prize views {bytes} bytes");
    }
    static void Sparse(){
        var w=new World();var s=w.Launch(1,"Flag",2);var t=w.Launch(2,"Trader",5);
        var log=new ShipLog();See(log,w);
        for(int i=0;i<30;i++)w.Say(s,"click","activity");
        Take(w,s,t,"execute");See(log,Peer(w));
        Expect(log,"Capture · loot not itemised","Captures 1","Bounties 1");Reject(log,"Dry capture");
        Tick(w,990);See(log,w);Act(w,1,"dock");See(log,w);Expect(log,"Pay 150 cr","Crew: 1 × 150 cr");
        Act(w,1,"dock");Act(w,1,"dock");See(log,w);
        Expect(log,"Service 2","Service only · no payout","Pay 150 cr","Deliveries 1");
        Act(w,1,"dock");s.gold=10000;var h=w.Player(1);h.contract=2;h.progress=1;w.Step();See(log,w);
        Act(w,1,"dock");See(log,w);Expect(log,"Last sale 10000 cr","Pay 10325 cr","Contract 175 cr");
        Reject(log,"Service only");
        Console.WriteLine("PASS rolled event window, empty return after payday, large payout fits HUD");
    }
    static void Main(){
        Mining();Repeat(false);Repeat(true);SmallSale();Blended();Attribution();Sparse();
        foreach(int crew in new[]{1,2,3,12}){Share(crew,false);Share(crew,true);}
    }
}
