using System;
using System.Linq;
using Solar;

static class MarketFix {
    static void Check(bool ok,string message) { if(!ok)throw new InvalidOperationException(message); }
    static void Do(World w,int id,string op,int n=0) {
        Check(w.Act(id,new Order{op=op,n=n}),$"{id}: {op}({n}) denied at tick {w.frame}");
    }
    static void MinuteCut() {
        var w=new World();var s=w.Launch(1,"Captain",2,3);w.SeedBelt();
        var n=w.nodes.First(x=>x.duration==60);s.p=n.p;Do(w,1,"mine",n.id);
        int end=n.duration*30;
        for(int tick=1;tick<end;tick++) {
            w.Step();
            Check(n.owner==s.id&&s.cargo+s.gold==0&&n.progress==tick/30f,
                $"tick {tick}: expected {tick/30f:R}s, got {n.progress:R}s");
        }
        var copy=Codec.Decode(Codec.Snapshot(w));copy.Step();
        Check(copy.Find(s.id).cargo+copy.Find(s.id).gold==n.worth,"decoded last tick failed to pay");
        Do(w,1,"mine",n.id);w.Step();
        Check(n.progress==0&&n.owner==0&&n.cool==0&&s.cargo+s.gold==0,"cancel on last tick settled");
        Do(w,1,"mine",n.id);w.Step();Check(n.progress==1f/30,"restarted with stale ticks");
        n.progress=n.duration-2*World.Dt;w.Step();
        Check(n.progress==(end-1)/30f&&s.cargo+s.gold==0,"directly seeded progress ignored or paid early");
        w.Step();Check(n.owner==0&&n.progress==0&&n.cool>0&&s.cargo+s.gold==n.worth,"last tick settlement");
        for(int j=0;j<90;j++)w.Step();
        Check(s.cargo+s.gold==n.worth,"duplicate settlement");
    }
    static void Visit(World w,int id,int booth=0) {
        Do(w,id,"room",(int)Room.Market);var h=w.Player(id);h.x=(booth-1)*7;h.z=3;
        Check(World.Vendor(h)==booth,"wrong stall");
    }
    static bool Buy(World w,int id,int item)=>w.Act(id,new Order{op="buy",n=item});
    static void CrewWallets() {
        var w=new World();var s=w.Launch(1,"Same",2,3);var captain=w.Player(1);
        var first=w.Enlist(2,"Same",s.id);var second=w.Enlist(3,"Same",s.id);
        Do(w,1,"dock");Visit(w,2);Visit(w,3);
        Do(w,2,"buy",1);
        Check(!Buy(w,3,2)&&second.credits==250&&s.rig==0,"second starter wallet funded a refit");
        Visit(w,3,1);Do(w,3,"buy",4);Visit(w,3);
        Check(second.kit==1&&second.credits==165&&!Buy(w,3,3),"gear laundered starter credits");
        Visit(w,1);Do(w,1,"buy",2);
        Check(captain.credits==115&&first.credits==140&&s.plates==1&&s.rig==1,"captain or first payer blocked");
        Do(w,1,"dock");Do(w,1,"dock");Visit(w,3);
        Check(!Buy(w,3,1),"empty trip unlocked sign-on pay");
        Do(w,1,"dock");w.SeedBelt();var n=w.nodes.First(x=>x.gold&&x.duration==50);
        s.p=n.p;Do(w,3,"mine",n.id);for(int j=0;j<30*n.duration;j++)w.Step();
        Check(s.gold==n.worth,"crew mining did not pay cargo");
        s.p=Orbit.Port();Do(w,1,"dock");Visit(w,3);
        Check(second.credits==165+n.worth/3&&!Buy(w,3,1),"partial earnings unlocked the starter purse");
        Do(w,1,"dock");s.cargo=(World.Prices[1]-n.worth/3)*3;Do(w,1,"dock");Visit(w,3);
        Do(w,3,"buy",1);
        Check(second.credits==165&&s.plates==2&&!Buy(w,3,1),"earned-only price or repeat debit");
    }
    static void EarnedTrip() {
        var g=new GameSession();g.Begin(new Passage{design=2,crew=3,name="Skipper"});
        var w=g.State;var s=g.Vessel;Do(w,1,"dock");Visit(w,1);Do(w,1,"buy",0);
        var h=w.Enlist(2,"Fresh",s.id);Visit(w,2,1);Do(w,2,"buy",4);Visit(w,2,0);
        Check(!World.CanFundRefit(w,h,s,3)&&!Buy(w,2,3),"fresh hand spent starter cash on coils");
        Visit(w,2,2);Do(w,2,"quest",1);Do(w,1,"dock");
        var n=w.nodes.First(x=>!x.gold);Do(w,1,"course",n.id);
        for(int tick=0;tick<30*30;tick++)g.Tick();
        Do(w,2,"mine",n.id);for(int tick=0;tick<30*n.duration;tick++)g.Tick();
        Check(h.progress==1&&s.cargo==n.worth&&h.credits==165,"unsettled contract credited early");
        Do(w,1,"course",-1);for(int tick=0;tick<30*30;tick++)g.Tick();
        Do(w,1,"dock");Visit(w,2);
        Check(World.CanFundRefit(w,h,s,3)&&Buy(w,2,3)&&s.level==1&&h.credits==175+n.worth/2,
            "fresh hand could not fit coils from an iron contract and cargo share");
        Check(!World.CanFundRefit(w,h,s,1)&&!Buy(w,2,1),"one voyage released the entire purse");
        Check(!World.CanFundRefit(w,h,s,-1)&&!World.CanFundRefit(w,h,s,4),"non-fitting ID accepted");
    }
    static void Handover() {
        var host=new GameSession();host.Begin(new Passage{name="Same",design=2,crew=3});
        var guests=new System.Collections.Generic.Dictionary<int,GameSession>();
        int refusals=0;
        host.Send=(peer,bytes)=>{
            if(bytes[0]==Codec.Denied)refusals++;
            guests[peer].Receive(0,bytes);
        };
        GameSession Join(int peer,int ship,string resume=null) {
            var g=new GameSession();guests[peer]=g;g.Send=(_,bytes)=>host.Receive(peer,bytes);
            g.Request(new Passage{name="Same",design=5,crew=3,join=ship,resume=resume});
            Check(g.Self!=null,"could not join: "+g.Notice);return g;
        }
        void Update() { for(int j=0;j<3;j++)host.Tick(); }
        void TryRefit(GameSession buyer,bool allowed) {
            Visit(host.State,buyer.Id);Update();
            int cash=buyer.Self.credits,before=refusals,level=buyer.Vessel.plates;
            Check(World.CanFundRefit(buyer.State,buyer.Self,buyer.Vessel,1)==allowed,"snapshot funding mismatch");
            buyer.Input(new Order{op="buy",n=1});Update();
            Check(buyer.Vessel.plates==level+(allowed?1:0)&&buyer.Self.credits==cash-(allowed?World.Prices[1]:0)
                &&refusals==before+(allowed?0:1)&&(buyer.Notice.Length==0)==allowed,
                $"purchase disagrees with funding check: allowed={allowed}, packets={refusals-before}, message={buyer.Notice}, plates={level}->{buyer.Vessel.plates}, credit={cash}->{buyer.Self.credits}");
        }
        var cap=Join(4,0);int ship=cap.Vessel.id;var mate=Join(5,ship);
        host.State.Find(ship).p=Orbit.Port();Do(host.State,cap.Id,"dock");TryRefit(mate,true);
        host.Disconnect(5);var guest=Join(5,ship);TryRefit(guest,false);
        var resumed=Join(6,ship,mate.Resume);Check(resumed.Id==mate.Id,"ticket did not resume");
        TryRefit(resumed,true);TryRefit(guest,false);
        host.Disconnect(4);Update();
        var next=guest.Self.rank==2?guest:resumed;
        Check(next.Self.rank==2,"captain did not hand over");
        Visit(host.State,next.Id);Update();
        if(next.Self.credits<World.Prices[2]) {
            Do(host.State,next.Id,"dock");host.State.Find(ship).cargo=2*World.Prices[2];Do(host.State,next.Id,"dock");
            Visit(host.State,next.Id);Update();
        }
        Check(World.CanFundRefit(next.State,next.Self,next.Vessel,2),"new captain cannot fund upgrade");
        Do(host.State,next.Id,"buy",2);Update();
        var fresh=Join(7,ship);TryRefit(fresh,false);
        host.Disconnect(5);host.Disconnect(6);Update();
        Check(fresh.Self.rank==2,"second handover did not reach fresh hand");TryRefit(fresh,false);
        Do(host.State,fresh.Id,"dock");host.State.Find(ship).cargo=World.Prices[1];Do(host.State,fresh.Id,"dock");
        TryRefit(fresh,true);
        Check(host.Self.credits==250&&host.Vessel.plates==0,"crossed hulls");
    }
    static int Main() {
        try {
            MinuteCut();Console.WriteLine("PASS exact display, snapshot, interruption and seeded last ticks");
            CrewWallets();Console.WriteLine("PASS three wallets, personal gear, empty trip and exact earned balance");
            EarnedTrip();Console.WriteLine("PASS captain fit, rookie gear, full iron voyage, contract-funded coils");
            Handover();Console.WriteLine("PASS peer ID reuse, resume, handovers and remote eligibility");
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
    }
}
