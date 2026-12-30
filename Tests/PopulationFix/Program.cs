using System;
using System.Linq;
using Solar;

static class PopulationFix {
    const int Hz=30;
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static void Do(World w,int id,string op,int n=0,int m=0){
        Check(w.Act(id,new Order{op=op,n=n,m=m}),$"#{id} denied {op} {n} {m} at {w.frame}");
    }
    static void Advance(World w,int frames){for(int i=0;i<frames;i++)w.Step();}
    static void Fill(World w,int count=12){
        while(w.ships.Count<count)Check(w.Launch(100+w.ships.Count,"Live",10,3)!=null,"fill refused");
    }
    static void Take(World w,Ship target,string op="accept"){
        Ship home=w.Find(w.Player(1).ship);var victim=w.Captain(target.id);
        target.p=home.p+home.f*46;
        w.Hit(target,Area.Drive,42,home.id);
        Do(w,1,"board",target.id);Do(w,victim.id,"yield");Do(w,1,op,target.id);
        Check(target.mode==Mode.Prize&&w.Count(target.id)==0,"failed to take empty prize");
    }
    static void PrizePressure(){
        var w=new World();var home=w.Launch(1,"Flag",2);Fill(w);
        var first=w.ships[1];var next=w.ships[2];var crew=w.people.ToArray();
        Take(w,first);Advance(w,Hz);Take(w,next);
        Check(w.Launch(9,"Too early",5)==null,"fresh prize taken from its captain");
        Advance(w,91*Hz);
        int claims=home.claims,cargo=home.cargo;
        Check(w.ships.Count==12&&w.Launch(9,"Bad",7)==null&&w.Launch(1,"Duplicate",5)==null,
            "an invalid request or elapsed time retired a prize");
        Check(w.Find(first.id)==first&&w.Find(next.id)==next,"missing unappointed prize before demand");
        var newcomer=w.Launch(9,"Visitor",5);
        Check(newcomer!=null,"old uncrewed prizes blocked an independent helm");
        Check(w.ships.Count==12&&w.Find(first.id)==null&&w.Find(next.id)==next&&newcomer.id!=first.id,
            "did not release exactly the oldest free hull under pressure");
        Check(home.claims==claims&&home.cargo==cargo&&crew.Where(h=>!h.bot).All(w.people.Contains),
            "retirement paid twice or removed a human");
        Do(w,1,"appoint",next.id,102);Do(w,1,"command",next.id,0);
        Advance(w,92*Hz);
        Check(w.Launch(10,"No room",24)==null&&w.Captain(next.id)==w.Player(102)&&next.leader==home.id,
            "released, crewed escort or a real captain was replaced");
    }
    static GameSession Join(GameSession host,int peer,string ticket=null){
        var client=new GameSession();
        host.Send=(to,data)=>{if(to==peer)client.Receive(0,data);};
        client.Send=(_,data)=>host.Receive(peer,data);
        client.Request(new Passage{name="Late",design=24,join=0,resume=ticket});
        host.Send=(_,__)=>{};
        return client;
    }
    static void LastTicket(){
        var game=new GameSession();game.Begin(new Passage{name="Home",design=5});
        var w=game.State;var first=Join(game,2);var captain=w.Player(first.Id);
        var old=w.Find(captain.ship);captain.credits=628;
        Fill(w);
        foreach(var s in w.ships)if(s!=old){s.p=Orbit.Port();Do(w,w.Captain(s.id).id,"dock");}
        game.Disconnect(2);
        for(int i=0;i<90*Hz;i++)game.Tick();
        Check(captain.relief&&Join(game,3).Id==0,"launch displaced a valid return on the final frame");
        var back=Join(game,4,first.Resume);
        Check(back.Id==first.Id&&back.Self.credits==628&&w.Captain(old.id)==captain,"ticket lost captain or wallet");
        game.Disconnect(4);
        for(int i=0;i<=90*Hz;i++)game.Tick();
        Check(!captain.relief&&old.caretaker&&w.ships.Count==12,"expected an expired caretaker awaiting demand");
        var fresh=Join(game,5);
        Check(fresh.Id!=0,"expired all-bot caretaker blocked a new helm");
        Check(fresh.Id!=first.Id&&fresh.Self.credits==250&&fresh.Vessel.id!=old.id&&w.Find(old.id)==null,
            "new captain inherited identity, equipment or a stale hull");
        Check(w.ships.Count==12&&!w.people.Any(p=>p.ship==old.id)&&!w.nodes.Any(n=>n.owner==old.id),
            "old hands or mining claim left behind");
    }
    static void NoVacancy(){
        var w=new World();w.Launch(1,"Flag",2);var old=w.Launch(2,"Captain",5);
        var mate=w.Enlist(3,"Mate",old.id);Fill(w);
        Do(w,3,"mutiny");w.Leave(2);
        Check(old.caretaker&&w.Launch(4,"New",5)==null,"live mutineer's caretaker evicted");
        mate.Reserve(w.frame+90*Hz+1);w.Leave(3);Advance(w,90*Hz);
        Check(w.Launch(4,"New",5)==null,"reserved subordinate overlooked");
        Advance(w,1);Check(w.Launch(4,"New",5)!=null,"unreserved independent watch kept berth");
    }
    static World Sweep(int total,bool staff){
        var w=new World();var home=w.Launch(1,"Flag",2,6);w.Populate(true);Fill(w,total);
        foreach(var s in w.ships.Skip(1).ToArray()){
            Take(w,s,s.ai?"execute":"accept");
            if(staff){
                var mate=w.people.First(p=>p.ship==home.id&&p.rank!=2&&p.hp>0);
                Do(w,1,"appoint",s.id,mate.id);Do(w,1,"command",s.id,0);
            }
        }
        Check(w.ships.All(s=>s.Faction()==home.id),"unexpected rival during sweep");
        return w;
    }
    static void Renew(int total,bool staff){
        var w=Sweep(total,staff);var home=w.ships[0];var originals=w.ships.ToArray();
        int claims=home.claims,cargo=home.cargo;
        Advance(w,89*Hz);
        Check(w.ships.SequenceEqual(originals),"lost a hull during grace");
        Advance(w,17*Hz);
        var rivals=w.ships.Where(s=>World.Enemy(home,s)&&s.ai&&s.leader==0&&s.mode==Mode.Sailing).ToArray();
        if(staff&&total==12){
            Check(rivals.Length==0&&w.ships.SequenceEqual(originals),"full fleet cannibalised for a raid");
            return;
        }
        Check(rivals.Length==1,$"after sweep hulls={total}, staffed={staff}: expected a fresh Raid opponent, got {rivals.Length}");
        var enemy=rivals[0];
        Check(w.Captain(enemy.id)?.bot==true&&w.Count(enemy.id)>=3&&enemy.leader==0&&!originals.Contains(enemy),"bad relief crew");
        Check(w.ships.Count==Math.Min(total+1,12)&&originals.Count(w.ships.Contains)==Math.Min(total,11),"incorrect hull turnover");
        Check(home.claims==claims&&home.cargo==cargo,"renewing opposition paid salvage");
        if(staff)Check(originals.Skip(1).All(s=>s.mode==Mode.Sailing&&s.Faction()==home.id&&w.Captain(s.id)!=null),"AI escorts replaced");
        w.Player(1).contract=3;
        Take(w,enemy,"execute");
        Check(w.Player(1).progress==1&&home.claims==claims+1,"replacement was not a fresh prize");
        Advance(w,110*Hz);
        Check(w.ships.Count(s=>s.ai&&World.Enemy(home,s))==1&&w.ships.Count<=12,"second sweep exhausted the Raid");
    }
    static void Patrol(){
        var w=Sweep(4,false);var home=w.ships[0];Advance(w,110*Hz);
        var enemy=w.ships.Single(s=>World.Enemy(home,s));var from=enemy.p;
        Advance(w,12*Hz);
        Check(V.Distance(enemy.p,from)>80,"new patrol is a stationary target");
        Advance(w,300*Hz);
        Check(!home.Lost()&&home.combat==0&&V.Distance(enemy.p,Orbit.Port())>600,
            "reinforcement ran into Anchorage instead of patrolling the belt");
        home.p=enemy.p+enemy.Right()*145;home.f=enemy.f;
        int ammo=enemy.ammo;Advance(w,2*Hz);
        Check(enemy.focus==home.id&&enemy.ammo<ammo,"patrol did not engage an approaching rival");
    }
    static void RescuePressure(int total){
        var w=new World();var home=w.Launch(1,"Flag",2);Fill(w,total);
        var retired=w.ships[1];var prize=w.ships[2];var defeated=w.Captain(prize.id);
        Take(w,retired);Advance(w,91*Hz);Take(w,prize,"execute");
        int claims=home.claims,cargo=home.cargo;
        Check(defeated.exiled&&prize.rescueHull==(total==12),"incorrect rescue reservation");
        Check(w.Launch(4,"Visitor",5)!=null&&w.Find(retired.id)==null&&w.Find(prize.id)==prize,
            "failed to release the old hull beside a pending rescue");
        Check(w.Launch(5,"No room",5)==null,"new launch consumed a rescue slot");
        Advance(w,9*Hz);
        Check(!defeated.exiled&&defeated.hp>0&&w.Captain(defeated.ship)==defeated&&defeated.ship!=prize.id,
            "defeated captain was not rescued");
        Check(w.ships.Count==12&&(w.Find(prize.id)==null)==(total==12)&&claims==home.claims&&cargo==home.cargo,
            "wrong rescue hull count, recycling or bounty");
    }
    static void MixedFleet(){
        var w=Sweep(12,false);var home=w.ships[0];Advance(w,110*Hz);
        for(int i=0;i<3;i++)Check(w.Launch(10+i,"Late",5)!=null,"late join refused");
        var ally=w.ships.First(s=>s.mode==Mode.Prize);
        Do(w,1,"appoint",ally.id,104);Do(w,1,"command",ally.id,0);
        int Rivals()=>w.ships.Count(s=>!s.Lost()&&!s.docked&&s.Faction()!=home.id);
        int before=Rivals(),claims=home.claims,cargo=home.cargo;
        Do(w,104,"break");
        Check(before==4&&Rivals()==before+1&&ally.deserter,"desertion did not add exactly one rival");
        w.Player(1).contract=3;Take(w,ally,"execute");
        Check(home.claims==claims&&home.cargo==cargo&&w.Player(1).progress==0,"retaking a paid hull paid twice");
        Advance(w,22*Hz);var replacement=w.Find(w.Player(104).ship);
        Check(replacement!=ally&&replacement.deserter&&Rivals()==before+1,"missing or forgiven deserter on rescue");
        Take(w,replacement,"execute");
        Check(home.claims==claims+1&&home.cargo==cargo+150&&w.Player(1).progress==1,"no fresh rescue bounty");
        Check(Enumerable.Range(10,3).All(id=>w.Player(id).rank==2)&&w.ships.Count==12,"displaced an arrival");
    }
    static void Boarders(){
        var w=new World();var home=w.Launch(1,"Flag",2);var rival=w.Launch(2,"Rival",10);Fill(w);
        rival.p=home.p+home.f*46;w.Hit(rival,Area.Drive,42,home.id);
        Do(w,1,"board",rival.id);Do(w,1,"room",(int)Room.Cabin);w.Leave(2);
        Advance(w,35*Hz);
        Check(rival.combat==0&&w.Launch(4,"Denied",5)==null&&w.Player(1).aboard==rival.id,"evicted a boarding party");
        Do(w,1,"return");Check(w.Launch(4,"Visitor",5)!=null,"empty expired watch still blocked launch");
    }
    static void ParkedEscorts(){
        var w=Sweep(4,true);var home=w.ships[0];var originals=w.ships.ToArray();
        // The two starting outer lanes can both contain a newly commissioned prize.
        originals[2].p=Orbit.Point(1.12f);originals[3].p=Orbit.Point(-1.23f);
        Advance(w,91*Hz);
        var relief=w.ships.Single(s=>s.Faction()!=home.id);
        Check(originals.All(s=>V.Distance(s.p,relief.p)>540),"patrol arrived in gun range of a parked escort");
        Advance(w,180*Hz);
        Check(originals.All(s=>w.Find(s.id)==s&&!s.Lost()&&s.combat==0),"patrol sailed straight into the parked fleet");
    }
    static void PaidOpposition(){
        var w=Sweep(4,false);var home=w.ships[0];var rival=w.Launch(2,"Usurper",5);
        home.p=rival.p+rival.f*46;
        w.Hit(home,Area.Drive,42,rival.id);Do(w,2,"board",home.id);Do(w,1,"yield");Do(w,2,"accept",home.id);
        Do(w,2,"appoint",home.id,1);Do(w,1,"break");
        // The first player can capture #2, but #2 has only an already-paid opponent.
        Check(home.settled&&!rival.settled&&home.deserter,"expected one previously claimed hull");
        Advance(w,110*Hz);
        Check(w.ships.Any(s=>s.ai&&World.Enemy(rival,s)&&!s.settled&&s.leader==0),
            "crew order masked a lack of fresh opposition for another player");
    }
    static void LongSweep(){
        var w=Sweep(4,false);var home=w.ships[0];var escort=w.ships[1];
        var mate=w.people.First(p=>p.ship==home.id&&p.bot);
        Do(w,1,"appoint",escort.id,mate.id);Do(w,1,"command",escort.id,0);
        int claims=home.claims,cargo=home.cargo;w.Player(1).contract=3;
        for(int i=1;i<=36;i++){
            Advance(w,106*Hz);
            var target=w.ships.Single(s=>World.Enemy(home,s));
            cargo+=target.cargo+150;Take(w,target,"execute");
            Check(w.ships.Count==Math.Min(12,4+i)&&home.claims==claims+i&&home.cargo==cargo&&w.Player(1).progress==i,
                $"wave {i}: wrong pressure, claim, contract or cargo");
            Check(w.Captain(escort.id)==mate&&escort.leader==home.id&&w.people.All(p=>w.Find(p.ship)!=null)&&
                w.holes.All(b=>w.Find(b.ship)!=null)&&w.events.Count<=24,$"wave {i}: dangling state or lost escort");
        }
        var remote=Codec.Decode(Codec.Snapshot(w));
        Check(remote.ships.Count==12&&remote.ships.All(s=>s.claimUntil==0&&s.patrol==0),"private scheduling leaked to peers");
    }
    static void FreeSail(){
        var w=new World();w.Launch(1,"Flag",2);w.Populate(false);Advance(w,300*Hz);
        Check(w.ships.Count==1&&!w.ships[0].ai,"unexpected opposition in Free sail");
    }
    static int Main(){
        try{
            PrizePressure();Console.WriteLine("PASS demand-only oldest prize, grace, human appointment, cap and payout");
            LastTicket();Console.WriteLine("PASS last reconnect frame, expired caretaker, fresh wallet and hull");
            NoVacancy();Console.WriteLine("PASS mutineer, reserved subordinate, last berth expiration");
            foreach(int n in new[]{4,12})foreach(bool staffed in new[]{false,true}){
                Renew(n,staffed);Console.WriteLine($"PASS Raid after captures: {n} hulls, appointed={staffed}");
            }
            Patrol();Console.WriteLine("PASS moving belt patrol engages outside Anchorage");
            ParkedEscorts();Console.WriteLine("PASS patrol chooses a clear lane around parked escorts");
            RescuePressure(11);RescuePressure(12);Console.WriteLine("PASS pressure alongside queued and recycled rescues");
            MixedFleet();Console.WriteLine("PASS 4 to 5 rivals on desertion, no second claim, fresh rescue bounty");
            Boarders();Console.WriteLine("PASS boarding prevents retirement even after combat expires");
            FreeSail();Console.WriteLine("PASS no new opposition in Free sail");
            PaidOpposition();Console.WriteLine("PASS a paid deserter does not block a fresh rival for the other player");
            LongSweep();Console.WriteLine("PASS 36 successive Raid sweeps across 12-hull pressure, retained hired captain and exact bounties");
            return 0;
        }catch(InvalidOperationException e){Console.WriteLine("FAIL "+e.Message);return 1;}
    }
}
