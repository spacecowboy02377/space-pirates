using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Solar;

// Session orders produce the packets. No browser clock, gameplay files, save slot or real peer.
static class AirWindow {
    static int checks;
    static readonly List<string> failures=new();
    static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Check(bool ok,string why){checks++;if(!ok)failures.Add(why);}
    sealed class Run {
        public readonly GameSession G=new();
        public readonly Instruments UI;
        public World W=>G.State;
        public Ship S=>G.Vessel;
        public Hand H=>G.Self;
        public Run(int design=2){
            G.Begin(new Passage{name="Rook",design=design,crew=4});
            UI=new Instruments(G,true);UI.Press("assist");Need(S.hold,"standby");
        }
        public void Tick(int count){Need(count>=0,"negative duration");while(count-->0)G.Tick();}
        public Readout See(string name)=>Sample(name,G,UI);
    }
    static Readout Sample(string name,GameSession g,Instruments ui){
        string before=Codec.Print(g.State);
        var r=ui.View();var h=g.Self;var s=g.Vessel;
        Need(Codec.Print(g.State)==before,name+": presenter mutated world");
        File.WriteAllText(name+".frame.json",Codec.Print(new{ui=r,world=g.State,id=g.Id,online=!g.Hosting,host=g.Hosting,
            channels=g.Connections,status="",version=1,notice=g.Notice,signal=g.NoticeId,paused=false}));
        var occupied=g.State.Find(World.On(h));
        string aboard=h.aboard==0?"":$" occupied={occupied.air:0.00}%/{occupied.pressure:0.00}kPa";
        Console.WriteLine($"{name} @{g.State.frame} {h.room} tank={h.tank:0.000}s hp={h.hp:0.00} reserve={s.air:0.00} pressure={s.pressure:0.00}{aboard} | {r.warning} | {r.advice} | {r.activity}");
        Levels.Capture(name,g);AirPaint.Sample(name,g,r);return r;
    }
    static void DryInstaller(){
        var v=new Run();v.UI.Press("belly");v.Tick(864);
        var wound=v.W.Hit(v.S,Area.Keel,17);v.See("dry-before");
        v.UI.Press("repair");Need(v.H.job==wound.id&&wound.install==v.W.frame+90,"real deployment");
        var early=v.See("dry-start");v.Tick(35);v.See("dry-last");
        v.Tick(1);Need(v.H.tank==0&&v.H.hp==240,"last gas tick not protected");v.See("dry-zero");
        v.Tick(1);Need(Math.Abs(v.H.hp-(240-26*World.Dt))<.0001f,"first dry tick");
        v.Tick(5);var hurt=v.See("dry-hurt");
        foreach(var r in new[]{early,hurt}){
            Check(!r.warning.Contains("hold still")&&r.warning.Contains("refill"),"unsafe placement still orders a hold: "+r.warning);
            Check(r.advice.Contains("cancels")&&r.advice.Contains("Reserve")&&r.activity=="Deploying tool","lost reserve, cancellation or meter");
        }
        v.UI.Press("tab:4");var row=v.See("dry-panel");v.UI.Press("tab:4");
        Check(row.items.Any(i=>i.text.Contains("Keel")&&i.sub=="Placing 2s")&&!row.items.Any(i=>i.sub.StartsWith("Hold ")),"H still orders a hazardous hold");
        float hp=v.H.hp;v.UI.Press("cabin");v.Tick(9);v.See("dry-return");
        Need(v.H.hp==hp&&v.H.tank==3&&v.H.job==0&&wound.open&&wound.worker==0&&wound.install==0,"abort, no heal");
        v.Tick(81);Need(v.H.hp==hp&&v.H.tank==30&&wound.done==0,"full refill without robot or healing");
    }
    static string Budget(int ticks)=>(ticks*100/30/100m).ToString("0.0#")+"s";
    static void Place(){
        var v=new Run();v.UI.Press("belly");v.Tick(735);
        var wound=v.W.Hit(v.S,Area.Keel,17);
        var before=v.See("keel-offer");
        Check(before.advice.Contains("2.5s left after 3s")&&before.advice.Contains("Keel"),"no pre-placement EVA budget");
        v.UI.Press("tab:4");v.See("keel-panel");v.UI.Press("tab:4");
        v.UI.Press("repair");int launch=wound.install;
        Need(v.H.job==wound.id&&launch==v.W.frame+90,"real keel job");
        for(int i=0;i<90;i++){
            var r=i==0?v.See("keel-hold"):i==45?v.See("keel-half"):i==89?v.See("keel-last"):v.UI.View();
            Check(r.warning.Contains("hold still")&&r.advice.Contains("2.5s EVA at handoff")&&r.advice.Contains("robot 15s")&&
                  !r.advice.Contains("refill")&&!r.advice.Contains("hold "),"unstable, missing or redundant budget at t+"+i);
            Need(v.H.job==wound.id&&wound.done==0&&r.activity=="Deploying tool"&&v.H.hp==240,"placement and HP");
            v.Tick(1);
        }
        var free=v.See("keel-free");
        Need(v.H.tank==2.5f&&v.H.job==0&&wound.done==launch+450&&free.activity.Contains("hands free"),"handoff");
        Check(free.advice.Contains("robot 15s")&&free.advice.Contains("2 refill")&&!free.warning.Contains("refill")&&
              !free.advice.Contains("cancels")&&!free.advice.Contains("hands free"),"return cue missing or duplicated at handoff");
        v.UI.Press("cabin");v.Tick(3);v.See("keel-below");v.Tick(446);v.See("keel-sealing");
        Need(wound.open&&v.S.hull==83&&v.H.hp==240&&v.H.tank==30,"must leak for 449 ticks");
        v.Tick(1);v.See("keel-done");Need(!wound.open&&v.S.hull==100&&v.S.air<100,"seal, no free reserve");
    }
    static void Edge(){
        foreach(int ticks in new[]{89,90,91,149,150,151,152,165,200,210,211}){
            var v=new Run();v.UI.Press("belly");v.Tick(900-ticks);
            var b=v.W.Hit(v.S,Area.Keel,9);var pre=v.See("edge-"+ticks);
            v.UI.Press("use");Need(v.H.job==b.id,"E deployment");
            bool safe=ticks>=150;var at=v.UI.View();
            Check(pre.advice.Contains("EVA OK")==safe&&at.warning.Contains("hold still")==safe,"wrong two-second margin "+ticks);
            if(safe){
                v.Tick(90);Need(b.done==v.W.frame+450&&v.H.tank==(ticks-90)/30f,"actual suit at handoff");
                Check(pre.advice.Contains(Budget(ticks-90)+" left after 3s")== (ticks<=210)&&at.advice.Contains(Budget(ticks-90)+" EVA at handoff")== (ticks<=210),"wrong budget "+ticks);
            }else{
                Check(pre.advice.Contains("2 refill")&&at.advice.Contains("cancels"),"one tick short");
                v.Tick(90);Need(b.done==v.W.frame+450&&(v.H.hp==240)==(ticks>=90),"margin is advice, not a restriction");
                if(ticks==90){Need(v.H.tank==0,"last tick handed off");v.UI.Press("cabin");v.Tick(1);Need(v.H.hp==240&&v.H.tank>0,"last-tick switch");}
            }
        }
    }
    static Ship Rival(Run v){
        // Freeze the watch, not life support: allow the wearer to run the tank dry without a bot attack.
        v.W.automated=false;
        var t=v.W.Launch(21,"Crosswind",5,3);t.p=v.S.p+v.S.Right()*46;
        v.UI.Press("target:"+t.id);return t;
    }
    static void Board(){
        var v=new Run();var t=Rival(v);
        v.W.Hit(t,Area.Drive,42,v.S.id);v.UI.Press("deck");v.Tick(684);v.See("board-ready");
        v.UI.Press("board");Need(v.H.aboard==t.id&&v.H.Outside(),"board");
        var normal=v.See("board-normal");v.Tick(6);var low=v.See("board-low");
        Need(normal.duel!=""&&normal.foe==21&&normal.secondaryKey=="sidearm"&&low.duel==normal.duel,"opponent and weapons");
        Check(!normal.advice.Contains("refill")&&low.warning.Contains("7.0 s")&&low.advice.Contains("2 below")&&low.advice.Contains("B return"),"boarding threshold and both exits");
        v.Tick(119);var preceding=v.See("board-before-critical");Check(!preceding.advice.Contains("now"),"urgent boarding cue too early");
        v.Tick(1);var critical=v.See("board-critical");
        Check(critical.warning.StartsWith("Boarding")&&critical.warning.Contains("3.0 s")&&critical.advice.Contains("now"),"critical boarding cue");
        v.Tick(88);var pair=v.See("board-last-pair");Check(pair.warning.Contains("<0.1 s"),"premature zero");
        v.Tick(1);var last=v.See("board-last");
        Check(last.warning.Contains("<0.1 s"),"last protected boarding tick");
        v.Tick(1);Need(v.H.tank==0&&v.H.hp==240,"boarding last protected tick");v.See("board-zero");
        v.Tick(6);var dry=v.See("board-dry");float hp=v.H.hp;
        Need(hp<240&&dry.primary=="Cutlass"&&dry.foe==21&&dry.secondaryKey=="sidearm","real dry boarding fight");
        Check(dry.advice.Contains("2 below")&&dry.advice.Contains("B return")&&dry.warning.Contains("0 s"),"dry boarder loses local exit");
        v.UI.Press("cabin");v.Tick(3);var below=v.See("board-below");
        Need(v.H.hp==hp&&v.H.aboard==t.id&&v.H.room==Room.Cabin&&v.H.tank==1&&below.warning.Contains("lower deck"),"2 remains aboard and refills");
        v.UI.Press("deck");Need(v.H.Outside(),"back above");v.W.Hit(v.S,Area.Keel,9);var leak=v.See("board-leak");
        Check(leak.advice.Contains("Reserve")&&leak.advice.Contains("2 below")&&leak.advice.Contains("B return"),"home breach plus combat plus low tank");
        Need(v.W.Act(21,new Order{op="yield"}),"surrender");var terms=v.See("board-terms");
        Check(terms.warning.StartsWith("Enemy surrendered")&&terms.advice.Contains("Reserve")&&terms.advice.Contains("2 below")&&!terms.advice.Contains("B return"),"keep terms, reserve and local exit; don't order withdrawal");
        v.UI.Press("cabin");v.Tick(3);Need(v.H.aboard==t.id&&t.mode==Mode.Surrendered&&v.H.tank==2,"2 preserves terms");v.See("terms-below");
        v.UI.Press("board");v.Tick(3);var home=v.See("board-home");
        Need(v.H.aboard==0&&v.H.room==Room.Helm&&t.mode==Mode.Drifting&&v.H.hp==hp&&v.H.tank==3&&home.foe==0,"B withdraws last boarder and terms lapse");
    }
    static void ForeignAir(){
        var v=new Run();var t=Rival(v);v.W.Hit(t,Area.Drive,42,v.S.id);v.W.Hit(t,Area.Hull,9,v.S.id);
        v.Tick(1200);v.UI.Press("deck");v.Tick(864);v.UI.Press("board");var on=v.See("foreign-low");
        Need(v.H.aboard==t.id&&t.pressure==0&&t.air>0&&v.S.pressure==100,"separate active hull");
        Check(on.advice.Contains("2 below")&&!on.advice.Contains("Reserve"),"foreign pressure is not a home leak");
        v.UI.Press("cabin");v.Tick(3);var below=v.See("foreign-below");
        Need(v.H.aboard==t.id&&v.H.room==Room.Cabin&&v.H.tank==2.2f&&t.pressure==0,"refill on occupied hull, pressure alone never kills");
        Check(below.warning.Contains("lower deck")&&below.warning.Contains("low pressure")&&below.advice=="","critical bell on foreign lower deck with healthy home gauges unexplained");
        v.UI.Press("board");v.Tick(Triage.ReserveTicks(v.W,t)-1080);
        var hole=v.W.holes.Single(b=>b.ship==t.id&&b.open);
        Need(v.W.Act(21,new Order{op="room",n=(int)Room.Cabin})&&v.W.Act(21,new Order{op="patch",n=hole.id}),"rival starts internal seal");
        v.Tick(870);v.UI.Press("board");v.UI.Press("cabin");v.Tick(3);var low=v.See("foreign-gas");
        Need(v.H.aboard==t.id&&v.H.room==Room.Cabin&&!hole.open&&t.pressure>28&&t.air<=20&&t.air>10,"gas low after compressor recovery");
        Check(low.warning.Contains("low reserve")&&!low.warning.Contains("low pressure"),"occupied hull with reserve-only caution");
        var other=new Run();var intact=Rival(other);other.W.Hit(intact,Area.Drive,42,other.S.id);other.W.Hit(other.S,Area.Keel,9);
        other.Tick(2064);other.UI.Press("board");other.UI.Press("cabin");other.Tick(3);var home=other.See("home-low-abroad");
        Need(other.H.aboard==intact.id&&intact.pressure==100&&other.S.pressure==0,"reversed atmosphere fixture");
        Check(home.warning=="Boarding • lower deck"&&home.advice.Contains("Reserve")&&!home.warning.Contains("low pressure"),"do not attribute home leak to the rival");
    }
    static void Unassigned(){
        var v=new Run(10);v.UI.Press("belly");var first=v.See("fresh");
        Need(first.warning.Contains("30 s")&&first.advice=="","uncluttered full suit");
        v.Tick(689);var green=v.See("early");v.Tick(1);var amber=v.See("caution");
        Check(green.warning.Contains("8 s")&&amber.warning.Contains("7.0 s")&&amber.advice=="","no idle warning until bell");
        v.Tick(124);var low=v.See("urgent");
        Check(low.warning.Contains("2.8 s")&&low.warning.Contains("2 to refill")&&low.warning.Contains("now")&&!low.advice.Contains("refill"),"urgent cue absent or duplicated");
        v.Tick(85);var last=v.See("last");v.Tick(1);var dry=v.See("empty");
        Check(last.warning.Contains("<0.1 s")&&dry.warning=="EVA · 0 s • 2 to refill"&&!dry.advice.Contains("refill"),"unambiguous zero, preserve damage.mjs alarm");
        v.Tick(300);var down=v.See("medbay");Need(down.recovering&&down.warning.StartsWith("Medbay")&&down.advice=="","medbay retains control");
    }
    static Run Closing(int extra,int outside){
        var v=new Run();v.W.automated=false;v.W.Hit(v.S,Area.Keel,17);
        int deadline=Triage.ReserveTicks(v.W,v.S);
        v.Tick(deadline-540-extra-outside);v.UI.Press("belly");v.Tick(outside);
        Need(v.S.pressure==0&&Triage.ReserveTicks(v.W,v.S)==540+extra,"pressure must reach zero before reserve");return v;
    }
    static void Pressure(){
        foreach(int extra in new[]{0,1}){
            var v=Closing(extra,735);bool win=extra==1;string tag=win?"win":"tie";
            var pre=v.See("pressure-"+tag);
            Check(pre.advice.Contains("Reserve 18s")&&pre.advice.Contains("too late")==!win&&pre.advice.Contains("left after 3s")==win&&
                  pre.advice.Contains("2 below")==!win,"lost ship deadline: "+tag);
            v.UI.Press("repair");var during=v.See("pressure-"+tag+"-hold");
            Check(during.advice.Contains("too late")==!win&&during.advice.Contains("EVA at handoff")==win&&
                  during.warning.Contains("hold still")==win&&during.warning.Contains("2 below")==!win,"incorrect reassurance: "+tag);
            v.Tick(90);var robot=v.See("pressure-"+tag+"-free");
            Check(robot.advice.Contains("robot 15s")&&robot.advice.Contains("too late")==!win&&robot.advice.Contains("Reserve holds")==win,"robot deadline: "+tag);
            Need(v.H.tank==2.5f&&v.S.pressure==0&&v.S.air>0,"handoff at zero pressure");
            v.UI.Press("cabin");v.Tick(3);v.See("pressure-"+tag+"-below");
            Need(v.H.tank==3.5f&&v.S.pressure==0&&v.H.hp==240,"zero pressure is not zero reserve");
            v.Tick(446);Need(!v.S.Lost()&&v.S.hull==83&&v.W.Leaks(v.S)==1,"before last charged tick");v.Tick(1);
            if(!win){var lost=v.See("pressure-lost");Need(v.S.mode==Mode.Suffocated&&lost.recovering&&lost.warning.StartsWith("Air depleted")&&lost.advice=="","ship loss outranks tips");}
            else{
                float gas=v.S.air;Need(v.S.hull==100&&gas>0&&v.W.Leaks(v.S)==0,"one tick left");
                v.UI.Press("belly");v.Tick(810);var cap=v.See("pressure-cap");
                Need(v.S.air==gas&&v.S.pressure==gas*5&&v.H.tank==3,"no free reserve");
                Check(cap.warning.Contains("2 to refill")&&cap.advice.Contains("Reserve <1%")&&cap.advice.Contains("pressure capped")&&!cap.advice.Contains("refill"),"pressure cap hidden by suit-only cue");
            }
        }
        var both=Closing(0,864);var offer=both.See("pressure-short");both.UI.Press("repair");var active=both.See("pressure-short-hold");
        Check(offer.advice.Contains("too late")&&offer.advice.Contains("2 refill")&&active.advice.Contains("too late")&&active.advice.Contains("cancels")&&active.warning.Contains("refill"),"both suit and seal short");
        both.W.Hit(both.S,Area.Hull,100);var split=both.See("split");
        Need(split.recovering&&split.warning.StartsWith("Split")&&split.advice==""&&split.activity=="","hull loss supersedes refill");
        var c=new Run();c.S.crawl=true;c.UI.Press("belly");c.Tick(897);c.W.Hit(c.S,Area.Keel,7);c.UI.Press("cabin");
        var cabin=c.See("crawl");Need(cabin.advice.Contains("crawlway")&&!cabin.advice.Contains("EVA"),"cabin seal never needs suit");
        c.UI.Press("use");c.Tick(90);Need(c.H.tank==30&&c.W.holes.Any(b=>b.done>0&&b.inside),"protected deployment refills tank");
    }
    static void Combat(){
        var v=new Run();var t=Rival(v);v.UI.Press("belly");v.Tick(864);
        v.W.Hit(v.S,Area.Keel,17);v.UI.Press("repair");v.W.Hit(v.S,Area.Drive,42);
        Need(v.W.Act(21,new Order{op="board",n=v.S.id}),"opposing boarder");
        var fight=v.See("intruder");Need(fight.foe==21&&fight.duel!=""&&v.H.job!=0,"intruder remains visible");
        Check(fight.warning.Contains("Hostile")&&fight.warning.Contains("refill")&&fight.advice.Contains("Reserve")&&fight.advice.Contains("cancels"),"hostile alarm lost to unsafe placement");
        v.UI.Press("deck");var deck=v.See("intruder-deck");Need(deck.foe==21&&deck.secondaryKey=="sidearm","retain combat focus");
        var rival=v.W.Player(21);float hp=rival.hp;v.UI.Press("sidearm");Need(rival.hp<hp,"real sidearm fire while low");
        Need(v.W.Act(v.H.id,new Order{op="yield"}),"defender offers terms");var defending=v.See("defending");
        Check(defending.warning.StartsWith("Colours struck")&&defending.advice.Contains("2 below")&&defending.advice.Contains("Reserve"),"defender can still go below during terms");
        v.UI.Press("cabin");v.Tick(3);Need(v.H.tank==2.2f&&v.S.mode==Mode.Surrendered,"defender refill without forfeiting terms");
        var own=new Run();var other=Rival(own);var mate=own.W.Enlist(17,"Mate",own.S.id);own.UI.Press("belly");own.Tick(864);
        own.W.Hit(other,Area.Drive,42,own.S.id);own.W.Hit(own.S,Area.Keel,17);own.UI.Press("repair");
        Need(own.W.Act(mate.id,new Order{op="board",n=other.id})&&own.W.Act(21,new Order{op="yield"}),"crew holds rival terms");
        var terms=own.See("terms-hold");
        Check(terms.warning.StartsWith("Enemy surrendered")&&terms.advice.Contains("2 refill")&&terms.advice.Contains("cancels")&&terms.advice.Contains("Reserve"),"captain on home hull loses both air and terms");
        var gun=new Run();Rival(gun);gun.UI.Press("deck");gun.Tick(880);gun.UI.Press("gun");var g=gun.See("gun");
        Need(!gun.H.Outside()&&gun.H.room==Room.Gun&&!g.warning.Contains("refill")&&g.sightMetres!=""&&g.sightNote==""&&g.arcStop>0,"same gun solution");
        gun.UI.Press("look");var watch=gun.See("watch");Need(!gun.H.Outside()&&gun.H.room==Room.Lookout&&!watch.warning.Contains("refill")&&watch.sightMetres!="","protected lookout sight");
    }
    static void Approach(){
        var high=new Run();high.UI.Press("belly");high.W.Hit(high.S,Area.Keel,17);var safe=high.See("high-offer");
        high.UI.Press("repair");var hold=high.See("high-hold");
        Check(!safe.advice.Contains("left after")&&!hold.advice.Contains("handoff")&&hold.warning.Contains("hold still"),"no blanket timer");
        var farWalk=new Run();farWalk.UI.Press("deck");farWalk.Tick(735);var tear=farWalk.W.Hit(farWalk.S,Area.ForeSail,15.1f);
        farWalk.UI.Press("repair");var routed=farWalk.See("walk-short");
        Need(farWalk.H.walk==tear.id&&farWalk.H.job==0,"real routing before installation");
        Check(routed.warning.Contains("2 below")&&routed.advice.Contains("cancels")&&!routed.advice.Contains("handoff"),"unsafe approach without exit");
        farWalk.UI.Press("cabin");Need(farWalk.H.walk==0&&tear.done==0,"cancelled walk has no robot");
        var v=new Run();v.UI.Press("deck");v.Tick(735);v.W.Hit(v.S,Area.ForeSail,15.1f);
        var far=v.See("walk-far");Check(far.advice.Contains("2 refill")&&!far.advice.Contains("left after"),"walk beats 5.5s tank");
        var b=v.W.Hit(v.S,Area.ForeSail,15.9f,0,new V(0,12,1.5f));
        var e=v.See("walk-near");Need(!e.advice.Contains("left after")&&v.W.Nearby(v.H,v.S).slot==b.id,"too far for immediate deployment");
        v.UI.Press("use");Need(v.H.walk==b.id&&v.H.job==0,"E starts walk before placement");v.See("walk");
        for(int i=0;i<15&&v.H.job==0;i++)v.Tick(1);
        Need(v.H.job==b.id&&b.install==v.W.frame+90,"deployed only at service point");var job=v.See("walk-hold");v.Tick(90);
        Check(job.advice.Contains(Budget((int)Math.Round(v.H.tank*30))+" EVA at handoff"),"walk not reflected in actual budget");
        var kit=new Run(24);kit.H.kit=2;kit.Tick(30);Need(kit.H.tank==40,"extended tank");kit.UI.Press("belly");kit.Tick(1035);kit.W.Hit(kit.S,Area.Keel,17);
        var suit=kit.See("extended");Check(suit.tankMax==40&&suit.advice.Contains("2.5s left after 3s"),"must read tank not default kit");
        var pair=new Run();pair.UI.Press("deck");pair.Tick(748);pair.W.Hit(pair.S,Area.ForeSail,15.1f);
        pair.W.Hit(pair.S,Area.ForeSail,15.9f,0,new V(0,12,0));var same=pair.See("pair");
        Check(same.advice.Contains("(2/2)")&&same.advice.Contains("2.06s left after 3s")&&same.advice.Length<70,"retain identical contact labels");
    }
    static void Remote(){
        var host=new Run();var guest=new GameSession();host.G.Send=(_,data)=>guest.Receive(0,data);guest.Send=(_,data)=>host.G.Receive(19,data);
        guest.Request(new Passage{join=-1,name="Ember",design=5,crew=4});var ui=new Instruments(guest);
        ui.Press("belly");host.Tick(735);var b=host.W.Hit(host.S,Area.Keel,17);host.Tick(3);
        Need(guest.Self.tank==5.4f&&guest.State.frame==host.W.frame,"remote suit on third tick");
        ui.Press("repair");host.Tick(3);var remote=Sample("guest-hold",guest,ui);
        Need(guest.Self.job==b.id&&Triage.Status(host.W,host.S,host.W.Player(guest.Id))==remote.triage,"replicated worker");
        Check(remote.advice.Contains("2.4s EVA at handoff")&&remote.warning.Contains("hold still"),"guest budget projection");
        host.Tick(87);Sample("guest-free",guest,ui);Need(b.done==host.W.frame+450&&guest.Self.tank==2.4f,"replicated handoff");
        ui.Press("cabin");host.Tick(3);Sample("guest-below",guest,ui);Need(guest.Self.tank==3.4f&&guest.Self.room==Room.Cabin,"guest refill confirmed");
    }
    static void Regression(){
        Need(RepairRoute.Main()==0,"RepairRoute, Triage, DeckChecks");
        foreach(var suite in new[]{typeof(FirstWatchChecks),typeof(BridgeDeck),typeof(GunneryTests)}){
            var entry=suite.GetMethod("Main",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static);
            var result=entry.Invoke(null,null);Need(result==null||(int)result==0,"failed "+suite.Name);
            Console.WriteLine("PASS "+suite.Name);
        }
    }
    public static int Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;Console.OutputEncoding=System.Text.Encoding.UTF8;
        try{
            DryInstaller();Place();Edge();Board();ForeignAir();Unassigned();Pressure();Combat();Approach();Remote();AirPaint.Finish();Levels.Finish();Regression();
            foreach(var group in failures.GroupBy(f=>f.Split(" at t+")[0]))Console.WriteLine($"FAIL x{group.Count()} {group.Key}");
            Console.WriteLine($"AirWindow: {checks} assertions, {failures.Count} failures");return failures.Count==0?0:1;
        }catch(Exception ex){Console.WriteLine("ERROR "+ex);return 2;}
    }
}