using System;
using System.Linq;
using Solar;

static partial class PortService {
    static void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
    static void Act(World w,int id,string op,int n=0,int m=0){
        Require(w.Act(id,new Order{op=op,n=n,m=m}),$"{id} refused {op} at {w.frame}");
    }
    static void Tick(World w,int frames){while(frames-->0)w.Step();}
    static void UnsafeSale(int cargo,int gold,int captain,int mate,int contract=3,int progress=1){
        var w=new World();var s=w.Launch(1,"Captain",2);var h=w.Player(1);var p=w.Enlist(2,"Mate",s.id);
        s.cargo=cargo;s.gold=gold;s.ammo=1;s.flares=0;s.air=5;s.pressure=7;
        h.credits=captain;h.contract=1;h.progress=2;
        p.credits=mate;p.contract=contract;p.progress=progress;
        var log=new ShipLog();log.Observe(w,s,p);
        for(int i=0;i<2;i++){
            if(i!=0){Act(w,1,"dock");log.Observe(w,s,p);}
            int start=w.events.Count;
            Act(w,1,"dock");log.Observe(w,s,p);
            Require(s.docked&&s.ammo==70&&s.flares==6&&s.air==100&&s.pressure==100,"failed to service");
            Require(s.cargo==cargo&&s.gold==gold&&h.credits==captain&&p.credits==mate&&
                h.contract==1&&h.progress==2&&p.contract==contract&&p.progress==progress,
                $"hold {cargo}/{gold} -> {s.cargo}/{s.gold}; wallets {captain}/{mate} -> {h.credits}/{p.credits}; event '{w.events.Last().text}'");
            var receipt=w.events.Skip(start).Single();
            Require(receipt.kind=="dock"&&receipt.text.Contains("service only")&&!receipt.text.Contains("+"),"false sale receipt");
            var rows=string.Join("\n",log.Summary());
            Require(rows.Contains("Deliveries 0 · Pay 0 cr")&&rows.Contains("Contracts 0")&&rows.Contains($"Service {i+1} · Repairs & supplies"),rows);
        }
    }
    static void SoloHold(int cargo,int gold){
        var w=new World();var s=w.Launch(1,"Captain",2);var h=w.Player(1);
        s.cargo=cargo;s.gold=gold;
        Act(w,1,"dock");
        Require(h.credits==250&&s.cargo==cargo&&s.gold==gold,$"wallet 250 -> {h.credits}, hold {cargo}/{gold} -> {s.cargo}/{s.gold}");
    }
    static (Ship flag,Ship prize) Appoint(World w,Ship flag,Ship prize,int mate){
        flag.p=Orbit.Port()+new V(49,0,0);prize.p=Orbit.Port()+new V(94,0,0);
        w.Hit(prize,Area.Drive,43,flag.id);Act(w,1,"board",prize.id);
        Act(w,mate,"yield");Act(w,1,"accept",prize.id);Act(w,1,"appoint",prize.id,mate);
        Act(w,1,"command",prize.id,0);
        Require(prize.leader==flag.id&&w.Captain(prize.id).id==mate,"commission");
        return (flag,prize);
    }
    static void Orders(int design,bool home){
        var w=new World();var (flag,s)=Appoint(w,w.Launch(1,"Flag",5),w.Launch(2,"Prize",design),2);
        Act(w,1,"command",s.id,-1);
        Require(!w.Act(2,new Order{op="dock"})&&s.combat>0&&s.order==-1&&s.nav==-1,"denial consumed order");
        Act(w,1,"command",s.id,0);Tick(w,990);
        int target=home?-1:flag.id;
        Act(w,1,"command",s.id,target);
        Require(!w.Act(2,new Order{op="move",z=1})&&s.order==target,"overrode flagship");
        Act(w,2,"dock");Act(w,2,"room",(int)Room.Market);Act(w,2,"dock");
        bool helm=w.Act(2,new Order{op="move",z=1});w.Step();
        Require(helm==home&&s.leader==flag.id&&!s.deserter&&s.order==(home?0:target)&&s.nav==s.order&&(!home||s.throttle>0),
            $"cast-off: move={helm}, order={s.order}, nav={s.nav}, throttle={s.throttle}");
    }
    static void Unattended(){
        var host=new GameSession();host.Begin(new Passage{design=2,crew=3});var w=host.State;
        var peer=new GameSession();host.Send=(_,packet)=>peer.Receive(0,packet);peer.Send=(_,packet)=>host.Receive(7,packet);
        peer.Request(new Passage{design=10,crew=3});int id=peer.Id;string ticket=peer.Resume;
        Tick(w,200); // Wait out the new rival's spawn protection before boarding.
        var (_,s)=Appoint(w,host.Vessel,w.Find(peer.Vessel.id),id);
        var node=w.nodes[0];node.p=s.p;Act(w,id,"mine",node.id);Tick(w,node.duration*30);
        Require(s.cargo==node.worth&&s.combat>0,"no ore before handover");
        host.Disconnect(7);s.ammo=0;Act(w,1,"command",s.id,-1);Tick(w,30);
        Require(s.order==-1&&s.ammo==0,"early AI service");Tick(w,690);
        Require(!s.docked&&s.order==0&&s.ammo==70&&s.protection>0&&w.Captain(s.id).relief,"watch failed to service");
        Require(s.cargo==node.worth&&w.Captain(s.id).credits==250,
            $"no payable hand: cargo {node.worth} -> {s.cargo}; event '{w.events.Last(e=>e.kind=="dock"&&e.ship==s.id&&e.text.StartsWith("Anchorage")).text}'");
        peer=new GameSession();peer.Send=(_,packet)=>host.Receive(7,packet);
        peer.Request(new Passage{design=10,crew=3,resume=ticket});
        Require(peer.Id==id&&peer.Vessel.cargo==node.worth,"missing cargo on return");
        for(int i=0;i<3;i++)Require(peer.Input(new Order{op="dock"}),"send dock");
        for(int i=0;i<3;i++)host.Tick();
        Require(peer.Vessel.docked&&peer.Self.credits==250+node.worth&&peer.Vessel.cargo==0,"returned captain did not bank exactly once");
    }
    static void Splits(int design){
        for(int n=1;n<=12;n++)foreach(int sale in new[]{0,1,n-1,n,2*n+1,int.MaxValue}){
            var w=new World();var s=w.Launch(1,"Captain",design,12);
            for(int i=2;i<=n;i++)Require(w.Enlist(i,"Mate",s.id)!=null,"enlist");
            s.cargo=sale/2;s.gold=sale-s.cargo;
            var humans=w.people.Where(h=>!h.bot).ToArray();var unpaid=w.people.Where(h=>h.bot).ToArray();
            foreach(var b in unpaid){b.credits=int.MaxValue;b.contract=1;b.progress=1;}
            var due=new int[n];var start=new int[n];
            for(int i=0;i<n;i++){
                var h=humans[i];h.contract=i%3+1;
                h.progress=i%2!=0||n==1&&sale==int.MaxValue?0:3;
                due[i]=h.progress>0?175:0;
                h.credits=start[i]=int.MaxValue-due[i]-sale/n-(i<sale%n?1:0);
            }
            Act(w,1,"dock");
            Require(s.cargo==0&&s.gold==0&&w.events.Last().text=="Anchorage • repairs and supplies • +"+sale/n+" cr","incorrect base receipt");
            long sold=0;
            for(int i=0;i<n;i++){
                var p=humans[i];sold+=(long)p.credits-start[i]-due[i];
                Require(p.credits==int.MaxValue&&p.contract==(due[i]>0?0:i%3+1)&&p.progress==0,$"split or mission {i+1}/{n}, sale={sale}");
                Require(w.events.Count(e=>e.kind=="buy"&&e.who==p.id&&e.text=="Contract paid • 175 cr")==due[i]/175,"misattributed mission");
            }
            Require(sold==sale&&unpaid.All(b=>b.credits==int.MaxValue&&b.progress==1&&b.contract==1),"unbalanced or bot paid");
            Act(w,1,"dock");Act(w,1,"dock");
            Require(humans.All(h=>h.credits==int.MaxValue)&&w.events.Last().text.EndsWith("+0 cr"),"paid twice");
        }
    }
    static void Repair(int design,bool deferred){
        var g=new GameSession();g.Begin(new Passage{design=design,crew=5});var w=g.State;w.automated=false;
        var s=g.Vessel;var p=w.Enlist(2,"Mate",s.id);var bot=w.people.First(x=>x.bot);
        var other=w.Launch(3,"Rival",5);var otherHole=w.Hit(other,Area.Hull,4);
        var breach=w.Hit(s,Area.Hull,9,other.id);s.ammo=2;s.flares=1;s.cargo=deferred?-1:41;s.gold=4;
        s.p=Orbit.Port()+new V(99,0,0);
        while(s.combat>World.Dt&&w.frame<990)g.Tick();
        Require(s.combat>0&&s.combat<=World.Dt,"no final tick");
        string before=Codec.Print(w);
        Require(!g.Input(new Order{op="dock"})&&g.Notice.Contains("combat",StringComparison.OrdinalIgnoreCase)&&before==Codec.Print(w),"combat refusal side effects");
        g.Tick();Require(s.combat==0&&s.hull<100&&s.air<100&&s.pressure<100,"no outstanding damage");
        Require(w.Patch(p,breach.id),"repair not claimed");
        bot.hp=0;bot.respawn=5;bot.tank=0;p.kit=2;p.hp=6;p.tank=4;
        s.p=Orbit.Port()+new V(99,0,0);s.v=new V(12,0,0);s.pitch=s.throttle=.5f;s.focus=other.id;
        Act(w,1,"course",-1);
        Require(g.Input(new Order{op="dock"})&&g.Notice==""&&s.docked,"clear berth or stale denial");
        Require(s.hull==100&&s.air==100&&s.pressure==100&&s.flares==6&&s.ammo==70&&s.nav==0&&s.lastHit==0&&
            s.throttle==0&&s.pitch==0&&s.v.Length()==0&&s.focus==0&&w.holes.Single()==otherHole,"incomplete or foreign repair");
        Require(p.job==0&&breach.worker==0&&p.tank==p.TankSize()&&p.hp==p.MaxHealth()&&
            bot.respawn==0&&bot.hp==bot.MaxHealth()&&bot.tank==bot.TankSize(),"hands not restored");
        Require(g.Self.credits==(deferred?250:273)&&p.credits==(deferred?250:272)&&s.cargo==(deferred?-1:0),"wrong sale");
        Act(w,1,"room",(int)Room.Market);Act(w,2,"room",(int)Room.Market);Act(w,1,"dock");
        Require(World.Helm(g.Self,s)&&p.room==Room.Cabin&&s.protection==6&&w.events.Last().text=="Clear of Anchorage","cast off");
    }
    static void Retry(){
        var w=new World();var s=w.Launch(1,"Pilot",10);var p=w.Enlist(2,"Mate",s.id);
        s.cargo=3;p.credits=int.MaxValue-175;p.contract=3;p.progress=2;
        Act(w,1,"dock");Require(s.cargo==3&&w.Player(1).credits==250&&p.progress==2,"partial settlement");
        Act(w,2,"room",(int)Room.Market);Require(w.Act(2,new Order{op="move",z=1}),"market");Tick(w,12);Act(w,2,"buy",4);
        Act(w,1,"dock");Require(s.cargo==3&&p.progress==2,"departure was not service");
        Act(w,1,"dock");Act(w,1,"dock");Act(w,1,"dock");
        Require(w.Player(1).credits==252&&p.credits==int.MaxValue-84&&p.contract==0&&p.progress==0&&s.cargo==0&&
            w.events.Count(e=>e.kind=="buy"&&e.text.StartsWith("Contract paid"))==1,"deferred cargo and mission must bank once");
    }
    static void DirectCaptain(){
        var w=new World();var a=w.Launch(1,"A",2);var b=w.Launch(2,"B",5);b.cargo=10;b.p=Orbit.Port();
        Require(!w.Dock(w.Player(1),b)&&!b.docked&&b.cargo==10,"foreign captain settled another hull");
        w.Player(1).hp=0;
        Require(!w.Dock(w.Player(1),a)&&!a.docked,"downed captain serviced ship");
    }
    static void IndependentWatch(bool relief,bool hurtOnly=false){
        var w=new World();var s=w.Launch(relief?1:-100,"Trader",2,3,!relief);w.Populate(false);
        if(relief){w.Player(1).Reserve(2700);w.Leave(1);}
        var h=w.Captain(s.id);s.cargo=421;
        if(hurtOnly)h.hp=4;else s.ammo=0;
        Tick(w,210);
        var visits=w.events.Count(e=>e.kind=="dock"&&e.text=="Clear of Anchorage");
        Require(h.hp==h.MaxHealth(),"unpaid watch did not receive medical service");
        Require(s.ammo==70&&!s.docked&&visits==1&&s.protection==0,$"NPC service loop: {visits} recent departures, protection {s.protection}");
        Require(s.cargo==(relief?421:0),"AI trader and returning crews need different unloading rules");
        Require(w.people.All(p=>p.credits==250),"bot wallet credited");
    }
    static void Boundary(int design){
        foreach(var axis in new[]{new V(1,0,0),new V(-1,0,0),new V(0,1,0),new V(0,-1,0),new V(0,0,1),new V(0,0,-1)})
        foreach(float range in new[]{99f,99.25f,100f})foreach(bool hot in new[]{false,true}){
            var w=new World();var s=w.Launch(1,"Captain",design);var h=w.Player(1);
            s.p=Orbit.Port()+axis*range;s.cargo=33;s.v=axis*12;
            // The south approach subtracts two floats. Land on the radius, not an epsilon band.
            var d=s.p-Orbit.Port();
            if(range==99&&d.Length()<range&&d.x==0)s.p.x=MathF.Sqrt(range*range-V.Dot(d,d));
            Require(range!=99||V.Distance(s.p,Orbit.Port())==range,"missed the exact rim");
            if(hot){Act(w,1,"room",(int)Room.Lookout);Act(w,1,"flare");Act(w,1,"room",(int)Room.Helm);}
            string before=Codec.Print(w);bool allowed=range==99&&!hot;
            Require((w.DockBlock(h,s)=="")==allowed&&w.Act(1,new Order{op="dock"})==allowed,"gate at "+range);
            if(!allowed)Require(Codec.Print(w)==before,"refusal changed flight or hold");
            else Require(s.docked&&s.v.Length()==0&&s.cargo==0&&h.credits==283,"moving sale at 99 m");
        }
    }
    static int Main(string[] args){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        int failed=0,runs=0;
        void Test(string label,Action action){
            runs++;
            try{action();Console.WriteLine("PASS "+label);}
            catch(Exception e){failed++;Console.WriteLine("FAIL "+label+": "+e.Message);}
        }
        Test("negative cargo cannot debit",()=>SoloHold(-43,3));
        Test("combined hold cannot wrap",()=>SoloHold(int.MaxValue,1));
        Test("single wallet cannot wrap",()=>SoloHold(0,int.MaxValue));
        Test("negative cargo",()=>UnsafeSale(-43,3,250,250));
        Test("bad wallet cannot be repaired by a sale",()=>UnsafeSale(10,10,250,-1));
        Test("counter rolled negative",()=>UnsafeSale(10,10,250,250,1,int.MinValue));
        Test("watch services unstaffed prize without losing ore",Unattended);
        Test("independent NPC completes a normal delivery",()=>IndependentWatch(false));
        Test("relief does not cycle service and immunity",()=>IndependentWatch(true));
        Test("wounded relief still receives medical service",()=>IndependentWatch(true,true));
        Test("direct service requires this ship's live captain",DirectCaptain);
        Test("make room via armourer then bank exactly once",Retry);
        foreach(int design in new[]{2,5,10,24}){
            Test($"{design}: moving 99, 99.25, 100 m on six axes, free and hot",()=>Boundary(design));
            Test($"{design}: 1-12 wallets, free, tiny, odd and maximum splits",()=>Splits(design));
            Test($"{design}: final combat tick, live repair, cast off",()=>Repair(design,false));
            Test($"{design}: combat and repairs with deferred payout",()=>Repair(design,true));
            Test($"{design}: home order retires",()=>Orders(design,true));
            Test($"{design}: follow order retained",()=>Orders(design,false));
        }
        Test("negative gold masked by positive cargo",()=>UnsafeSale(15,-15,250,250));
        Test("two legal fields exceed hold limit",()=>UnsafeSale(int.MaxValue,1,250,250));
        Test("overflow from first remainder",()=>UnsafeSale(1,0,int.MaxValue-175,250));
        Test("later wallet cannot accept its share",()=>UnsafeSale(4,0,250,int.MaxValue-1,0,0));
        Test("later contract cannot fit with share",()=>UnsafeSale(3,0,250,int.MaxValue-175));
        Test("contract-only overflow",()=>UnsafeSale(0,0,250,int.MaxValue-174));
        Test("unknown mission cannot earn a bounty",()=>UnsafeSale(4,5,250,250,4));
        if(args.Contains("--ui")){
            Test("trade and command agree on the gate",TradeGate);
            Test("unsafe hold and deferred mission shown",()=>ServiceWarning(false));
            Test("unknown contract in Trade and at factor",()=>ServiceWarning(true));
            Test("sparse service-only receipt after a paid trip",SparseService);
        }
        Console.WriteLine($"{runs} cases: {runs-failed} passed, {failed} failed");
        return failed==0?0:1;
    }
}
