using System;
using Solar;

static class Checks {
    static int longest;
    static void Need(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static void Step(World w,int ticks){for(int i=0;i<ticks;i++)w.Step();}
    static string Read(World w,Ship s,Hand h,params string[] expected){
        string line=Triage.Status(w,s,h);
        Need(line!=null&&line.Length<70&&!line.Contains('\n')&&!line.Contains('\r'),"One short line: "+line);
        longest=Math.Max(longest,line.Length);
        foreach(string token in expected)Need(line.Contains(token,StringComparison.OrdinalIgnoreCase),$"Expected '{token}' in '{line}'");
        return line;
    }
    static void UntilLoss(World w,Ship s){
        int eta=Triage.ReserveTicks(w,s);
        Need(eta>0&&eta<4000,"Expected finite reserve deadline");
        Step(w,eta-1);
        Need(!s.Lost()&&Triage.ReserveTicks(w,s)==1,"One tick of reserve remains");
        w.Step();Need(s.mode==Mode.Suffocated&&Triage.ReserveTicks(w,s)==0,"Lost on the forecast tick");
    }
    static void ChangingLeaks(){
        var w=new World();var s=w.Launch(1,"Cove",2);var h=w.Player(1);
        var rival=w.Launch(2,"Other",5);w.Hit(rival,Area.Stern,22);
        Need(Read(w,s,h)==""&&Triage.ReserveTicks(w,s)==-1,"Rival's leak is not ours");
        w.Hit(s,Area.Bow,1);s.pressure=3;
        Read(w,s,h,"Reserve","120s","Bow");
        Step(w,300);Need(s.pressure==0&&s.air>90,"Cabin can hit zero long before reserve");
        int single=Triage.ReserveTicks(w,s);
        w.Hit(s,Area.Hull,33);int two=Triage.ReserveTicks(w,s);
        Need(Math.Abs(single-2*two)<=2,"Each open hole has the same flow, irrespective of damage");
        Read(w,s,h,"Reserve","55s","Hull");
        UntilLoss(w,s);Need(Read(w,s,h)=="","No instructions on a wreck");
        Console.WriteLine("PASS changing leaks, ship isolation, pressure vs reserve, exact suffocation tick");
    }
    static void Robots(){
        var g=new GameSession();g.Begin(new Passage{design=5,crew=3});
        var w=g.State;var s=g.Vessel;var h=g.Self;var ui=new Instruments(g);
        ui.Press("assist");ui.Press("cabin");
        var other=w.Enlist(20,"Mate",s.id);
        var first=w.Hit(s,Area.Bow,9,0,new V());var second=w.Hit(s,Area.Stern,12,0,new V());
        ui.Press("use");Need(h.job==first.id,"Local use began deployment");
        int initial=Triage.ReserveTicks(w,s);
        Step(w,60);Need(w.Act(other.id,new Order{op="patch",n=second.id}),"Mate starts later");
        Need(Triage.ReserveTicks(w,s)==initial-60,"Cancellable placements do not guarantee a seal");
        Step(w,30);Need(first.done==w.frame+450&&h.job==0,"First robot is autonomous");
        Need(Triage.ReserveTicks(w,s)>initial-90,"One committed robot extends the deadline");
        Step(w,60);Need(Triage.ReserveTicks(w,s)==-1,"Both staggered robots finish before depletion");
        Read(w,s,h,"reserve holds","Bow","robot","13s","hands free");
        var marginal=Codec.Decode(Codec.Snapshot(w));var shortShip=marginal.Find(s.id);shortShip.air=22.5f;
        Read(marginal,shortShip,marginal.Player(h.id),"Stern","robot 15s","too late");
        UntilLoss(marginal,shortShip);
        var again=Codec.Decode(Codec.Snapshot(w));var mirror=again.Find(s.id);
        again.Hit(mirror,Area.Keel,8);Read(again,mirror,again.Player(h.id),"Keel","Reserve");
        UntilLoss(again,mirror);
        Step(w,390);Need(!first.open&&second.open,"Only the first leak has sealed");
        Read(w,s,h,"Stern","robot","2s");
        Step(w,59);Need(Triage.ReserveTicks(w,s)==-1,"Final paid tick is safe with sufficient air");
        s.air=World.Dt*.83f;Need(Triage.ReserveTicks(w,s)==1,"LifeSupport consumes air before closing the breach");
        Read(w,s,h,"<1s","too late");UntilLoss(w,s);
        Console.WriteLine("PASS staggered robots, new leak mid-repair, loss before seal on same tick");
    }
    static void Crew(){
        var g=new GameSession();g.Begin(new Passage{design=10,crew=3});
        var w=g.State;var s=g.Vessel;var h=g.Self;var ui=new Instruments(g);
        ui.Press("cabin");
        var bow=w.Hit(s,Area.Bow,24);var hull=w.Hit(s,Area.Hull,5);var stern=w.Hit(s,Area.Stern,11);
        Read(w,s,h,"Seal Hull","cabin");
        Step(w,6);Need(w.people.Exists(p=>p.walk==bow.id)&&w.people.Exists(p=>p.walk==hull.id),"Watch routes to the first two leaks");
        Read(w,s,h,"Seal Stern","cabin");
        ui.Press("repair:"+stern.id);Need(h.walk==stern.id,"Panel routes to the unattended leak");
        Read(w,s,h,"Stern","approach","3s","robot","15s");
        Step(w,70);Need(h.job==stern.id,"Approach leads to deployment");
        Read(w,s,h,"Stern","hold","robot","15s");
        g.Input(new Order{op="move",x=1});Need(h.job==0&&stern.worker==0,"Move interrupts placement");
        Read(w,s,h,"E seal Stern");ui.Press("use");
        Read(w,s,h,"hold 3s","robot 15s");Step(w,89);
        Read(w,s,h,"hold 1s","robot 15s");Step(w,1);
        Need(stern.done==w.frame+450&&h.job==0,"Released after exactly 3 seconds");
        Read(w,s,h,"reserve holds","robot","hands free");
        Step(w,450);Need(w.Leaks(s)==0&&w.holes.Count==3,"All cabin seals still need skin");
        Console.WriteLine("PASS watch reservations, targeted panel repair, interruption, E retry, 3+15 stages");
    }
    static void Keel(){
        var g=new GameSession();g.Begin(new Passage{design=24,crew=3});
        var w=g.State;var s=g.Vessel;var h=g.Self;var ui=new Instruments(g);
        ui.Press("assist");ui.Press("cabin");
        var keel=w.Hit(s,Area.Keel,16);h.tank=1;
        Read(w,s,h,"Reserve","Keel","2 refill");
        s.crawl=true;
        string access=Read(w,s,h,"Seal Keel","crawlway");Need(!access.Contains("EVA"),"Crawlway avoids exposure");
        ui.Press("repair:"+keel.id);Need(h.room==Room.Cabin&&keel.inside,"Route via cabin");
        Step(w,540);float gas=s.air,pressure=s.pressure;
        Need(!keel.open&&keel.skin&&s.hull==84,"Interior seal does not replace plating");
        Read(w,s,h,"pressure rising","reserve","Keel skin","6 EVA OK");
        Step(w,210);Need(s.pressure>pressure&&s.air==gas,"Only pressure recovers");
        h.tank=1;Read(w,s,h,"2 refill","Keel skin");
        Step(w,15);Read(w,s,h,"Keel skin","6 EVA OK");
        ui.Press("repair:"+keel.id);Need(h.room==Room.Underbelly&&!keel.inside,"Crawlway never repairs skin");
        Read(w,s,h,"hold 3s","robot 15s");Step(w,90);
        Need(h.hp==h.MaxHealth()&&h.tank>2,"Walk and placement leave a return margin");
        Read(w,s,h,"2 refill","robot 15s");ui.Press("cabin");Step(w,450);
        Need(s.hull==100&&w.holes.Count==0&&s.air==gas,"Robot restores skin after EVA exit, not reserve");
        Read(w,s,h,"reserve","dock");
        s.air=9;s.pressure=0;Step(w,300);Need(s.pressure==45,"Pressure capped at five times reserve");
        Read(w,s,h,"pressure capped","reserve 9%","dock");
        Console.WriteLine("PASS crawlway, skin EVA, suit refill margin, hands-free exit, reserve-limited cabin recovery");
    }
    static void Tank(){
        var g=new GameSession();g.Begin(new Passage{design=2,crew=4});
        var w=g.State;var s=g.Vessel;var h=g.Self;var ui=new Instruments(g);
        ui.Press("assist");ui.Press("deck");h.tank=4;
        Read(w,s,h,"2 refill");
        var tear=w.Hit(s,Area.ForeSail,10);var drive=w.Hit(s,Area.Drive,40);
        h.z=15;h.tank=6;Read(w,s,h,"Ion drive","2 refill");
        ui.Press("repair:"+drive.id);Need(h.walk==drive.id,"Routing to drive socket from bow");
        Read(w,s,h,"2 refill","cancel");ui.Press("cabin");
        Need(h.walk==0,"Refill stops walk");Step(w,6);
        Read(w,s,h,"Ion drive","3 EVA OK");ui.Press("repair:"+drive.id);
        for(int i=0;i<180&&drive.done==0;i++){
            Need(!Read(w,s,h).Contains("refill"),"Safe route does not spuriously cancel");
            w.Step();
        }
        Need(drive.done>0&&h.tank>2&&h.tank<5,"Enough for deployment, not autonomous time");
        Read(w,s,h,"2 refill");ui.Press("cabin");Step(w,450);
        Need(s.mode==Mode.Sailing&&h.hp==h.MaxHealth(),"Drive restored without choking");
        ui.Press("deck");h.x=tear.outlet.x;h.z=tear.outlet.z;h.tank=6;
        Read(w,s,h,"E patch Fore curtain","EVA OK");ui.Press("use");
        h.tank=2;Read(w,s,h,"2 refill","cancel");ui.Press("cabin");
        Need(h.job==0&&tear.worker==0,"Low tank aborts deployment only on explicit room order");
        Console.WriteLine("PASS real deck route, suit budget for approach + placement, abort vs immediate EVA exit");
    }
    static void Urgent(){
        var g=new GameSession();g.Begin(new Passage{design=10,crew=3});var ui=new Instruments(g);
        ui.Press("assist");g.Vessel.air=31;
        g.State.Hit(g.Vessel,Area.Bow,9);var keel=g.State.Hit(g.Vessel,Area.Keel,32);
        Read(g.State,g.Vessel,g.Self,"Reserve 18s","Seal Keel","6 EVA OK");
        ui.Press("repair:"+keel.id);Step(g.State,540);
        Need(!keel.open&&!g.Vessel.Lost(),"Only the closer leak could seal before depletion");
        var w=new World();var s=w.Launch(1,"Cove",2);var h=w.Player(1);
        var t=w.Launch(2,"Raider",10);t.p=s.p+s.Right()*44;w.Hit(t,Area.Drive,42);
        var leak=w.Hit(s,Area.Keel,13);
        Need(w.Act(h.id,new Order{op="board",n=t.id}),"Board disabled opponent");
        h.tank=1;Read(w,s,h,"B return","refill","Reserve");
        Need(w.Act(h.id,new Order{op="return"}),"Return before repairs");
        Step(w,90);s.air=12;
        string late=Read(w,s,h,"Reserve","Keel","18s","too late");
        Need(!late.Contains("EVA OK"),"Tank alone cannot beat the reserve deadline");
        Need(w.Station(h,s,(int)Room.Underbelly,0)&&w.Patch(h,leak.id),"Try anyway");
        Read(w,s,h,"3s","15s","too late");Step(w,90);
        Read(w,s,h,"robot 15s","too late");UntilLoss(w,s);
        var clear=new World();s=clear.Launch(3,"Drift",24);h=clear.Player(3);clear.Hit(s,Area.Hull,22);
        Need(Read(clear,s,clear.people[1],"Hull")!="","Watch sees own vessel");
        h.hp=0;Need(Read(clear,s,h)=="","No task in medbay");h.hp=120;
        h.exiled=true;Need(Read(clear,s,h)=="","No task during rescue");h.exiled=false;
        s.mode=Mode.Surrendered;Need(Read(clear,s,h)=="","No orders while awaiting terms");
        Console.WriteLine("PASS boarder return, no false EVA clearance on a fatal deadline, inactive hands");
    }
    static void MatchingRows(){
        var g=new GameSession();g.Begin(new Passage{design=24,crew=3});var ui=new Instruments(g);
        var w=g.State;var s=g.Vessel;var h=g.Self;ui.Press("assist");ui.Press("cabin");
        var far=w.Hit(s,Area.Hull,7.1f,0,new V(0,0,-13));
        var close=w.Hit(s,Area.Hull,7.8f,0,new V(0,0,2));
        Read(w,s,h,"Seal Hull −8 (2/2)");
        ui.Press("repair:"+close.id);Step(w,100);
        Need(close.done>0&&far.worker==0,"Second matching row was nearer");
        Need(!Read(w,s,h,"Seal Hull −8").Contains("/2"),"Autonomous rows no longer need disambiguation");
        Console.WriteLine("PASS same-zone, same-displayed-loss target identification");
    }
    static void Snapshots(){
        int count=0,lost=0;
        foreach(int design in new[]{2,5,10,24})foreach(int gap in new[]{0,17,58})
        foreach(float reserve in new[]{.4f,15f,34f,90f})foreach(bool extra in new[]{false,true}){
            var w=new World();var s=w.Launch(113,"Watch",design);s.crawl=true;
            for(int i=0;i<3;i++){
                var p=w.people[i];var b=w.Hit(s,(Area)i,7,0,new V());
                Need(w.Station(p,s,(int)Room.Cabin,0)&&w.Act(p.id,new Order{op="patch",n=b.id}),"Deploy robot");
                if(i<2)Step(w,gap);
            }
            Step(w,90);s.air=reserve;
            if(extra)w.Hit(s,Area.Keel,19);
            string before=Codec.Print(w);var peer=Codec.Decode(Codec.Snapshot(w));
            int eta=Triage.ReserveTicks(w,s);
            foreach(var p in w.people){
                string local=Read(w,s,p),remote=Read(peer,peer.Find(s.id),peer.Player(p.id));
                Need(local==remote,"Host and decoded snapshot agree");
            }
            Need(before==Codec.Print(w),"Triage must not mutate the world");
            int start=w.frame;
            while(!s.Lost()&&w.Leaks(s)>0&&w.frame-start<4000)w.Step();
            Need(s.Lost()?eta==w.frame-start:eta==-1&&w.Leaks(s)==0,"Forecast disagrees with an actual tick trajectory");
            count++;if(s.Lost())lost++;
        }
        Console.WriteLine($"PASS {count} simultaneous/staggered trajectories ({lost} losses), read-only snapshot parity, longest line {longest} chars");
    }
    public static void Main(){ChangingLeaks();Robots();Crew();Keel();Tank();Urgent();MatchingRows();Snapshots();}
}
