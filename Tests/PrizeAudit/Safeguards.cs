using System.Linq;
using Solar;
static partial class Audit {
    static void Safeguards(){
        Test("release-is-not-a-remote-brake",()=>{
            var (w,_,prize)=Squadron();
            Do(w,1,"command",prize.id,0);Do(w,3,"course",-1);
            Check(!Try(w,1,"command",prize.id,0)&&prize.nav==-1&&prize.order==0,
                "replaying release cancelled an independent course");
        });
        Test("a-surrendered-flagship-cannot-issue-orders",()=>{
            var (w,a,b)=Squadron();var rival=Nearby(w,a,4);Surrender(w,rival,a);
            Check(!Try(w,1,"command",b.id,-1)&&b.order==a.id,"surrender let the captain redirect allies");
        });
        Test("recruit-panel-honours-reconnect-berths",()=>{
            var host=new GameSession();host.Begin(new Passage{name="Fjord",design=24,crew=3});
            var attacker=Join(host,10);var w=host.State;var a=w.Find(attacker.Vessel.id);var b=host.Vessel;
            var mate=Join(host,11,b.id);int old=mate.Id;var reserved=w.Player(old);
            for(int i=0;i<10;i++)Setup(w.Enlist(1000+i,"Crew",b.id)!=null,"fill all twelve berths");
            host.Disconnect(11);a.p=b.p+b.Right()*42;a.protection=0;
            Surrender(w,a,b);for(int k=0;k<3;k++)host.Tick();
            var ui=new Instruments(attacker);ui.Press("terms");var items=ui.View().items;
            Setup(items.Any(c=>c.key=="execute")&&items.Any(c=>c.key.StartsWith("board:")),"remote terms not available");
            Check(!items.Any(c=>c.key=="accept")&&items.Any(c=>c.text.Contains("13 / 12")),"recruit button promised a berth held for reconnect");
            Check(!Try(w,attacker.Id,"accept",b.id)&&b.mode==Mode.Surrendered&&a.cargo==0,"rejection paid out or destroyed terms");
            Check(attacker.State.people.All(h=>h.reservedUntil==0)&&reserved.reservedUntil>w.frame,"private reconnect deadline on wire");
            // Terms expire long before the 90 s reconnect window. Re-engage after it lapses.
            Do(w,attacker.Id,"return");Ticks(w,91*30);a.p=b.p+b.Right()*42;
            if(b.mode==Mode.Sailing)Disable(w,b,a);
            Do(w,attacker.Id,"board",b.id);Do(w,host.Id,"yield");for(int k=0;k<3;k++)host.Tick();
            ui.Press("terms");Check(ui.View().items.Any(c=>c.key=="accept"),"expired reservation still blocks the final berth");
            ui.Press("accept");Check(w.Count(a.id)==12&&w.people.Count(h=>h.ship==a.id&&!h.bot)==12,"not exactly 12 human pirates after capture");
        });
        Test("ai-prize-captain-also-needs-a-berth",()=>{
            var w=new World();var a=w.Launch(1,"First",2);var b=Nearby(w,a,2,12);
            for(int i=0;i<11;i++)Setup(w.Enlist(1000+i,"Crew",b.id)!=null,"fill twelve human berths");
            w.Leave(1);Surrender(w,a,b);
            Check(!Try(w,w.Captain(a.id).id,"accept",b.id)&&w.Count(a.id)<=12,"bot captain plus 12 humans overflowed the ship");
        });
        Test("disconnect-during-final-rescue",()=>{
            var (w,_,b)=Bounty(3,12);var displaced=w.Player(2);w.Leave(2);w.Leave(101);w.Leave(102);
            Ticks(w,10*30);
            Check(w.people.Contains(displaced)&&!displaced.exiled&&w.Find(displaced.ship)?.ai==true&&w.Find(b.id)==null,
                "all connections dropped: reserved crew missing or full world permanently lost a berth");
        });
        Test("rescued-live-officer-takes-command",()=>{
            var (w,_,_)=Bounty(3,3);var human=w.Player(101);w.Leave(2);Ticks(w,10*30);
            Check(human.rank==2&&w.Captain(human.ship)==human&&!w.Find(human.ship).ai,"active survivor didn't take precedence over a disconnected captain");
        });
        Test("deferred-succession",()=>{
            var w=new World();var ship=w.Launch(1,"Hull",10);var mate=w.Enlist(2,"First",ship.id);w.Populate(false);
            mate.hp=0;mate.respawn=1;w.Leave(1);Ticks(w,9);
            Check(w.Captain(ship.id).bot&&mate.rank==1,"dead officer given helm");Ticks(w,60);
            Check(w.Captain(ship.id)==mate&&!ship.ai&&Try(w,2,"course",-1),"recovered officer has no command");
        });
        Test("defender-facing-party-and-recovery",()=>{
            var w=new World();var a=w.Launch(1,"Corsair",2);w.Populate(true);var b=w.ships[1];b.p=a.p+a.Right()*46;
            var foe=w.Captain(b.id);Disable(w,b,a);Do(w,1,"board",b.id);Ticks(w,8);
            Check(foe.room==Room.Deck && V.Distance(w.Position(foe),w.Position(w.Player(1)))<5,"AI skipper hides at back of bridge");
            Do(w,1,"return");Ticks(w,30);Check(foe.room==Room.Helm&&foe.tank>29,"undefended watch still spending air");
        });
        Test("surrender-decision-deadline",()=>{
            var w=new World();var a=w.Launch(1,"A",2);var b=Nearby(w,a,2);
            Surrender(w,a,b);Do(w,1,"room",(int)Room.Cabin);Ticks(w,4*30);
            Check(b.mode==Mode.Surrendered,"terms ended prematurely");Ticks(w,45*30);
            Check(b.mode==Mode.Drifting&&w.Player(1).aboard==0,"parked invader held crew forever");
        });
        Test("nested-prize-appointment",()=>{
            var (w,a,b)=Squadron();var c=Nearby(w,b,4);
            Surrender(w,b,c);Do(w,3,"accept",c.id);
            Check(!Try(w,1,"appoint",c.id,4),"flagship stole right to appoint");
            Do(w,3,"appoint",c.id,4);
            Check(c.leader==a.id && !World.Enemy(c,a)&&Try(w,1,"command",c.id,-1),"wrong faction or command authority");
            Check(!Try(w,1,"command",c.id,c.id),"self targeting pilot");
        });
        Test("rescued-groups-and-last-slot",()=>{
            var (w,_,b)=Bounty(3,10);var other=Nearby(w,b,4);
            Recapture(w,b,other,"execute");Ticks(w,18*30);
            Check(w.ships.Count<=12&&w.people.All(p=>!p.exiled&&w.Find(p.ship)!=null),"overallocated rescue or stranded exile");
        });
        Test("dock-share-conserves-credits",()=>{
            var w=new World();var a=w.Launch(1,"Wind",10,4);w.Enlist(2,"Helio",a.id);
            var initial=w.people.Sum(p=>p.credits);a.cargo=151;Do(w,1,"dock");
            Check(w.people.Sum(p=>p.credits)-initial==151 && w.people.All(p=>!p.bot||p.credits==250),"payment lost, duplicated or given to bot");
        });
        Test("resume-ticket-cannot-commandeer-other-person",()=>{
            var host=new GameSession();host.Begin(new Passage{name="Gangway",design=5,crew=3});
            var old=Join(host,10,-1);var ticket=old.Resume;host.State.Player(old.Id).credits=485;host.Disconnect(10);
            var q=Join(host,11,-1);int newId=q.Id;host.Disconnect(11);
            var visitor=new GameSession();host.Send=(_,data)=>visitor.Receive(0,data);visitor.Send=(_,data)=>host.Receive(12,data);
            visitor.Request(new Passage{name="Return",design=10,crew=3,join=-1,resume=ticket});
            Check(visitor.Self!=null&&visitor.Self.id!=newId&&visitor.Self.credits==485,"returning officer lost their own ledger after berth changed");
        });
        Test("recapture-only-redistributes-new-cargo",()=>{
            var (w,a,b)=Squadron();Do(w,3,"break");int initial=a.cargo;b.gold=132;
            Surrender(w,a,b);Do(w,1,"execute",b.id);
            Check(a.cargo==initial&&a.claims==1&&a.gold==132&&b.gold==0,"same hull paid a second bounty, or earned gold vanished");
        });
    }
}
