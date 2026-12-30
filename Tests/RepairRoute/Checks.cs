using System;
using System.Linq;
using Solar;

static class RepairRoute {
    static void Need(bool condition,string explanation){if(!condition)throw new Exception(explanation);}
    static void Tick(GameSession g,int ticks){while(ticks-->0)g.Tick();}
    static Choice Button(Readout r,string key)=>r.items.Single(x=>x.key==key);
    static Choice Damage(Readout r,Breach b)=>Button(r,"repair:"+b.id);
    static bool Status(Readout r,string name,string state)=>r.items.Any(x=>x.key==""&&x.text.StartsWith(name)&&x.sub==state);
    static (GameSession g, Instruments ui) Start(string post){
        var g=new GameSession();g.Begin(new Passage{design=2,crew=4});
        var ui=new Instruments(g,true);ui.Press("assist");ui.Press(post);
        Need(g.Vessel.hold,"Watch must be on standby");return (g,ui);
    }
    static void TwoAreas(){
        string badGuide=null;string primary=null;
        foreach(string key in new[]{"use","repair","primary","row"}){
            var (g,ui)=Start("deck");var w=g.State;var s=g.Vessel;var h=g.Self;
            var fore=w.Hit(s,Area.ForeSail,15.5f);var stern=w.Hit(s,Area.Stern,10.5f);
            for(int i=0;i<3;i++){g.Input(new Order{op="move",z=1});Tick(g,10);}
            g.Input(new Order{op="move"});
            Need(w.Nearby(h,s).slot==fore.id,"Fore socket should be within reach");
            var hud=ui.View();ui.Press("tab:4");var panel=ui.View();
            var local=Damage(panel,fore);
            ui.Press(key=="row"?local.key:key);
            bool here=key=="use"||key=="row";
            Console.WriteLine($"{key}: {hud.tip} | {hud.advice} | started {h.job}, walking {h.walk}; Fore={fore.id}, Stern={stern.id}");
            Need(here?h.job==fore.id&&h.walk==0:h.walk==stern.id&&h.job==0,"Real order selected wrong area");
            if(!hud.tip.Contains("E Patch Fore curtain −16 here")||!hud.tip.Contains("R route Stern −11"))badGuide=hud.tip;
            Need(panel.tip==hud.tip&&hud.warning.Contains("2 to refill")&&hud.advice.Contains("Reserve"),"Lost guidance or air warnings");
            primary=hud.primary;
            var chosen=here?fore:stern;var other=here?stern:fore;
            for(int i=0;i<150&&h.job==0;i++)g.Tick();
            Need(h.job==chosen.id&&chosen.install==w.frame+90&&!chosen.inside,"Route must actually reach the named deck socket");
            Tick(g,90);ui.Press("cabin");Tick(g,450);
            Need(!w.holes.Contains(chosen)&&w.holes.Contains(other)&&s.hull==(here?89.5f:100),"Only the chosen exterior area should be restored");
        }
        Need(badGuide==null,"Guide conflates E here with R's priority trip: "+badGuide);
        Need(primary.Contains("Route"),"Space still looks like a local repair: "+primary);
    }
    static void List(){
        var (g,ui)=Start("cabin");var w=g.State;var s=g.Vessel;var h=g.Self;
        var bow=w.Hit(s,Area.Bow,6);var hull=w.Hit(s,Area.Hull,8,0,new V());
        ui.Press("tab:4");var panel=ui.View();var priority=Button(panel,"repair");
        Need(panel.advice.Contains("E Seal Hull")&&panel.tip.Contains("E Seal Hull −8 here")&&panel.tip.Contains("R route Bow −6"),"Do not equate Triage's nearest advice with R");
        Need(priority.text.Contains("Route Bow −6")&&priority.sub.Contains("R")&&priority.sub.Contains("first free"),"H does not name the priority route: "+priority.text+" / "+priority.sub);
        Need(Damage(panel,hull).sub.Contains("Air leak")&&Damage(panel,hull).sub.Contains("2"),"H omits cabin access");
        Need(panel.items.Any(x=>x.text.Contains("3s")&&x.text.Contains("15s")&&x.text.Contains("ROBOT")),"Crew vs autonomous timing");
        ui.Press(priority.key);var walking=ui.View();
        Need(h.walk==bow.id&&Status(walking,"Bow","You en route")&&walking.warning.Contains("move to cancel"),"H must distinguish my travel from a crew route");
        Need(!walking.items.Any(x=>x.key.StartsWith("repair")),"Cannot accept another assignment during travel");
        g.Input(new Order{op="move",x=1});g.Input(new Order{op="move"});
        var mate=w.Enlist(9,"Mate",s.id);
        Need(w.Act(mate.id,new Order{op="patch",m=1,n=bow.id}),"Real second crew claim");
        var claimed=ui.View();Need(Status(claimed,"Bow","Crew en route")&&Button(claimed,"repair").text.Contains("Hull"),"Skip reserved bow");
        ui.Press(Damage(panel,bow).key);Need(h.walk==0&&h.job==0,"Stale explicit assignment must not redirect to Hull");
        ui.Press(Damage(claimed,hull).key);Need(h.job==hull.id&&hull.inside,"Explicit Hull must start a seal");
        Console.WriteLine("PASS H distinguishes triage vs R, route ownership, cancellation, stale and explicit IDs");
    }
    static void Keel(bool crawl){
        var (g,ui)=Start("cabin");var w=g.State;var s=g.Vessel;var h=g.Self;s.crawl=crawl;
        var keel=w.Hit(s,Area.Keel,17);ui.Press("tab:4");h.tank=1;var panel=ui.View();
        Need(panel.warning.Contains("R to repair")&&panel.advice.Contains("Reserve"),"Lost leak budget");
        Need(Damage(panel,keel).sub.Contains(crawl?"2":"6"),"Wrong keel access");
        if(crawl)Need(panel.tip.Contains("E Seal Keel −17 here")&&panel.tip.Contains("R routes here too")&&panel.advice.Contains("crawlway"),"No manual crawlway seal");
        else Need(panel.advice.Contains("2 refill")&&!panel.tip.Contains("E Seal")&&panel.tip.Contains("R route Keel"),"Stock keel needs EVA; refill first");
        Tick(g,90);ui.Press(crawl?"use":"repair");
        Need(h.job==keel.id&&h.room==(crawl?Room.Cabin:Room.Underbelly)&&keel.inside==crawl,"Incorrect placement room");
        for(int i=0;i<540;i++){
            var r=ui.View();int sec=((i<90?90:540)-i+29)/30;
            Need(!r.items.Any(x=>x.key.StartsWith("repair"))&&!r.warning.Contains("R to repair"),"No repeat invitation at tick "+i);
            if(i<90){
                Need(h.job==keel.id&&keel.done==0&&r.warning.Contains("hold still")&&Status(r,"Keel","Hold "+sec+"s"),"Placement time or assignment at tick "+i);
                Need(!r.warning.Contains("0.0 s"),"HUD says done before handoff: "+r.warning);
            }else{
                Need(h.job==0&&keel.done==w.frame+540-i&&r.activity.Contains("hands free")&&Status(r,"Keel","Robot "+sec+"s"),"Robot time at tick "+i);
                if(i==90)ui.Press("cabin");
                Need(keel.open&&s.hull==83,"Do not close while the robot works");
            }
            g.Tick();
        }
        if(crawl){
            panel=ui.View();var skin=Damage(panel,keel);
            Console.WriteLine($"After seal: open={keel.open} hull={s.hull} | {skin.text} / {skin.sub} | {panel.tip} | {panel.advice} | {panel.triage}");
            Need(!keel.open&&s.hull==83&&skin.sub.Contains("Outer skin")&&skin.sub.Contains("6")&&panel.advice.Contains("6 EVA OK"),"Crawl seal must leave exterior keel work");
            ui.Press(skin.key);Need(h.room==Room.Underbelly&&!keel.inside,"Skin must use EVA");Tick(g,90);ui.Press("cabin");Tick(g,450);
        }
        Need(s.hull==100&&s.air<100&&w.holes.Count==0&&!ui.View().items.Any(x=>x.key.StartsWith("repair")),"Hull restored, spent reserve remains");
        Console.WriteLine($"PASS keel crawl={crawl}: exact 90 placement + 450 robot ticks, seal vs skin, no duplicate orders, reserve");
    }
    static void Overlap(){
        var (g,ui)=Start("deck");var w=g.State;var s=g.Vessel;var h=g.Self;
        var far=w.Hit(s,Area.ForeSail,15.1f);var near=w.Hit(s,Area.ForeSail,15.9f,0,new V(0,12,1.5f));
        ui.Press("tab:4");var panel=ui.View();var first=Damage(panel,far);var second=Damage(panel,near);
        Need(first.text!=second.text&&panel.tip.Contains("E Patch "+second.text+" here")&&panel.tip.Contains("R route "+first.text),"Equal-loss sockets must agree between strip and H: "+panel.tip);
        Need(panel.tip.Length<70,"Overlong guide for two tears: "+panel.tip);
        Need(first.sub.Contains("3")&&second.sub.Contains("3"),"Curtains route to the deck");
        ui.Press("use");Need(h.walk==near.id&&near.worker==0,"E at 1.5m should approach before placing");
        for(int i=0;i<15&&h.job==0;i++)g.Tick();
        Need(h.job==near.id&&near.install==w.frame+90,"Timing starts on arrival");
        Tick(g,90);ui.Press("repair");var moving=ui.View();
        Need(h.walk==far.id&&Status(moving,"Fore","Robot 15s")&&Status(moving,"Fore","You en route"),"Robot and walking rows confused");
        for(int i=0;i<75&&h.job==0;i++)g.Tick();
        var installing=ui.View();
        Need(h.job==far.id&&near.done>w.frame&&installing.activity.Contains("Deploying")&&installing.fraction==0,"Pending placement must win the meter over an older robot");
        Tick(g,90);ui.Press("cabin");var free=ui.View();
        Need(free.activity.Contains("hands free")&&free.advice.Contains("robot")&&free.items.Count(x=>x.sub.StartsWith("Robot "))==2,"Two independent robot clocks");
        Tick(g,450);Need(w.holes.Count==0,"Both robots finish after leaving");
        Console.WriteLine("PASS equal-loss rows, E approach before timing, overlapping assignments and independent robots");
    }
    static void CrewAtSocket(){
        var (g,ui)=Start("cabin");var w=g.State;var s=g.Vessel;var h=g.Self;
        var mate=w.Enlist(12,"Mate",s.id);var breach=w.Hit(s,Area.Hull,7,0,new V(0,0,3));
        g.Input(new Order{op="move",z=1});Tick(g,12);g.Input(new Order{op="move"});
        Need(w.Act(mate.id,new Order{op="patch",m=1,n=breach.id}),"Crew inbound");
        ui.Press("tab:4");var panel=ui.View();
        Need(panel.tip.Contains("E Seal Hull")&&!panel.tip.Contains("R route")&&!panel.tip.Contains("H choose")&&!panel.items.Any(x=>x.key.StartsWith("repair")),"Crew route permits E, not another route: "+panel.tip);
        ui.Press("use");Need(h.job==breach.id&&mate.walk==0,"Local placement wins over crew in transit");
        Console.WriteLine("PASS crew reservation suppresses R, not the legal walk-up");
    }
    public static int Main(){
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        try{
            TwoAreas();List();Keel(false);Keel(true);Overlap();CrewAtSocket();
            Checks.Main();DeckChecks.Run();
            Console.WriteLine("PASS RepairRoute, Triage and Session/DeckChecks");return 0;
        }catch(Exception ex){Console.Error.WriteLine("FAIL "+ex);return 1;}
    }
}
