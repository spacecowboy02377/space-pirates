using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Solar;

// No server, persistence or fabricated readouts. Guests exchange the real GameSession packets in process.
static class RepairRoster {
    static GameSession captain=new();
    static readonly Dictionary<int,GameSession> peers=new();
    static readonly List<string> failures=new();
    static World W=>captain.State;
    static void Need(bool ok,string what){if(!ok)throw new Exception(what);}
    static void Check(bool ok,string what){if(!ok)failures.Add(what);}
    static void Tick(int steps){while(steps-->0)captain.Tick();}
    static GameSession Join(int peer,string resume=null){
        var g=peers[peer]=new GameSession();g.Send=(_,bytes)=>captain.Receive(peer,bytes);
        g.Request(new Passage{join=-1,name="Morgan",resume=resume});
        Need(g.Self!=null&&g.Self.name=="Morgan"&&g.Vessel.id==captain.Vessel.id,"join crew");return g;
    }
    static Instruments Panel(GameSession g){var ui=new Instruments(g);ui.Press("tab:4");return ui;}
    static string Key(Breach b)=>"repair:"+b.id;
    static Choice Row(Readout view,Breach b){
        var sites=W.holes.Where(x=>x.ship==captain.Vessel.id).OrderByDescending(x=>x.open).ThenBy(x=>x.done).ToList();
        var row=view.items[view.items.Count-sites.Count+sites.IndexOf(b)];
        string site=Triage.Label(W,b);
        // Claimed curtain placements may use Fore/Aft; the loss and ordinal must stay intact.
        Need(row.text.StartsWith(site,StringComparison.Ordinal)||b.worker!=0&&row.text.StartsWith(site.Replace(" curtain",""),StringComparison.Ordinal),
             "site label or order changed: "+row.text);
        return row;
    }
    static void Route(Instruments ui,Breach b)=>ui.Press(ui.View().items.Single(x=>x.key==Key(b)).key);
    static Readout Sample(string name,GameSession g,Instruments ui){
        var u=ui.View();Need(u.tab==(name=="closed"?0:4),"unexpected tab");
        File.WriteAllText(name+".frame.json",Codec.Print(new{ui=u,world=g.State,id=g.Id,online=true,host=g.Hosting,
            channels=g.Connections,version=1,status="",signal=g.NoticeId,notice=g.Notice,paused=false}));
        if(u.tab==0)return u;
        Managed.Sample(g,u);
        Console.WriteLine($"{name} t={g.State.frame} P{g.Id} | "+string.Join(" | ",u.items.TakeLast(W.holes.Count).Select(x=>x.text+" / "+x.sub+" ["+x.key+"]")));
        return u;
    }
    static void Owner(Choice row,int id,string stage){
        string tag=(id>0?"P":"B")+Math.Abs(id);
        var tags=Regex.Matches(row.text+" "+row.sub,@"\b[PB]\d+\b");
        Check(tags.Count==1&&tags[0].Value==tag,stage+" expected only "+tag+" on "+row.text+" / "+row.sub);
        Need(row.key==""&&row.tone==2,"claimed leak must not offer a route or lose its tone");
    }
    static void Robot(Readout view,Breach b){
        var row=Row(view,b);
        Need(row.key==""&&row.sub=="Robot "+((b.done-W.frame+29)/30)+"s"&&b.done>W.frame,"wrong independent clock");
        Need(!Regex.IsMatch(row.text,@"\b[PB]\d+\b"),"robot must not pin an old hand");
        Check(row.text.Contains("Weav",StringComparison.OrdinalIgnoreCase)&&view.items.Any(x=>x.text.Contains("hands free",StringComparison.OrdinalIgnoreCase)),
            "independent weave / release not explicit on H: "+row.text+" / "+row.sub);
    }
    static void Relief(Instruments observer,GameSession one,GameSession two,Breach a,Breach b){
        var departed=two.Id;
        captain.Disconnect(19);Tick(3);
        var reopened=Sample("left",captain,observer);
        Need(Row(reopened,a).key==Key(a)&&Row(reopened,a).text==Triage.Label(W,a),"disconnected hand left a claim");
        Owner(Row(reopened,b),one.Id,"uninterrupted");
        observer.Press(Key(b));Need(captain.Self.walk==0&&captain.Self.job==0&&captain.Notice=="No unattended damage","stale route redirected");
        observer.Press("assist");Tick(6);
        var relief=W.people.Single(p=>p.relief&&p.walk==a.id);int bot=relief.id;
        var watch=Sample("relief",captain,observer);Owner(Row(watch,a),bot,"watch walk");
        Need(bot<0&&Row(watch,a).sub=="Crew en route","relief is not a human or a robot");
        Tick(b.install-W.frame-1);
        var last=Sample("final-hold",captain,observer);
        Need(Row(last,b).sub=="Placing 1s"&&a.worker==bot,"premature handoff");
        Owner(Row(last,a),bot,"watch placement");Owner(Row(last,b),one.Id,"last tick");
        Tick(1);var handed=Sample("weaving",captain,observer);Robot(handed,b);
        Owner(Row(handed,a),bot,"other worker");
        captain.Disconnect(61);observer.Press("assist");Tick(3);
        var resumed=Join(72,two.Resume);Need(resumed.Id==departed,"public hand number changed after resume");
        var returned=Panel(resumed);var open=Sample("resumed",resumed,returned);
        Need(Row(open,a).key==Key(a)&&Row(open,a).text==Triage.Label(W,a),"relief tag survived resume");Robot(open,b);
        Route(returned,a);Tick(3);var retry=Sample("retry",captain,observer);
        Owner(Row(retry,a),departed,"returned hand");Robot(retry,b);
        for(int steps=0;a.done==0&&steps<80;steps++)Tick(3);
        var pair=Sample("two-weaves",captain,observer);Robot(pair,a);Robot(pair,b);
        Need(Row(pair,a).sub!=Row(pair,b).sub,"independent clocks collapsed");
        Tick(b.done-W.frame-1);var ending=Sample("final-weave",captain,observer);Robot(ending,b);Robot(ending,a);
        Tick(1);var skin=Sample("skin",captain,observer);Robot(skin,a);
        Need(Row(skin,b).key==Key(b)&&Row(skin,b).sub=="Outer skin · 3","finished seal didn't return its own exterior action");
    }
    static Instruments Start(int design){
        captain=new GameSession();peers.Clear();
        captain.Begin(new Passage{design=design,crew=3,name="Captain"});
        captain.Send=(peer,bytes)=>peers[peer].Receive(0,bytes);
        var observer=Panel(captain);observer.Press("assist");return observer;
    }
    static void WalkUp(){
        var observer=Start(5);var far=Join(45);var near=Join(55);var uf=Panel(far);var un=Panel(near);
        for(int i=0;i<4;i++){far.Input(new Order{op="move",z=-1});Tick(9);}
        far.Input(new Order{op="move"});
        var wound=W.Hit(captain.Vessel,Area.Hull,4,0,new V(near.Self.x,0,near.Self.z+1.65f));
        Tick(3);Route(uf,wound);un.Press("use");
        Need(W.Player(near.Id).walk==wound.id&&W.Player(far.Id).walk==wound.id,"actual E approach and panel approach");
        var shared=Sample("approaches",captain,observer);
        var text=string.Join(" ",shared.items.Where(i=>i.sub.Contains("en route")).Select(i=>i.text));
        Check(text.Contains("P"+far.Id+" ~2s")&&text.Contains("P"+near.Id+" ~1s"),"E and routed approaches to one site not both shown: "+text);
        Tick(3);var winner=Sample("walk-up",captain,observer);
        Need(wound.worker==near.Id,"walk-up should have arrived");Owner(Row(winner,wound),near.Id,"walk-up winner");
        near.Input(new Order{op="move",x=1});Tick(3);var clear=Sample("interrupted",captain,observer);
        Need(Row(clear,wound).key==Key(wound)&&Row(clear,wound).text==Triage.Label(W,wound),"interrupted tag stuck");
    }
    static void Narrow(int design){
        var observer=Start(design);GameSession last=null;
        for(int i=0;i<11;i++)last=Join(80+i);
        var u=Panel(last);var a=W.Hit(captain.Vessel,Area.ForeSail,15.4f,0,new V(0,12,13));
        var b=W.Hit(captain.Vessel,Area.ForeSail,15.6f,0,new V(0,12,7));
        Tick(3);Route(u,a);Tick(3);
        var v=Sample("curtain-"+design,captain,observer);
        Need(last.Id==12&&last.Self.walk==a.id&&Row(v,b).key==Key(b),"two-digit hand / spare action");
        var priority=v.items.Single(x=>x.key=="repair");
        Need(priority.text.EndsWith(Row(v,b).text,StringComparison.Ordinal)&&priority.sub=="R · first free","long route missing named site or key");
        var busy=Row(v,a);
        Check(busy.text.Contains("P12")&&(busy.text+busy.sub).Contains("~2s")&&busy.sub.Contains("Crew")&&busy.key==""&&busy.tone==0,"longest duplicated curtain omitted P12 or walk ETA");
        observer.Press("repair");Need(captain.Self.walk==b.id,"R must take remaining site");
        var self=Row(Sample("curtain-pair-"+design,captain,observer),b);
        Check(self.text.Contains("P1")&&(self.text+self.sub).Contains("~1s")&&self.sub.Contains("You"),"missing local curtain or walk ETA");
        for(int steps=0;(a.worker==0||b.worker==0)&&steps<30;steps++)Tick(3);
        Need(a.worker==last.Id&&b.worker==captain.Id,"two curtain placements");
        var placing=Sample("curtain-place-"+design,captain,observer);
        foreach(var site in new[]{a,b}){
            var row=Row(placing,site);
            Need(row.key==""&&row.tone==0&&row.sub==(site==a?"Placing ":"Hold ")+Triage.Seconds(site.install-W.frame),"wrong curtain action or countdown");
            Check(row.text.EndsWith("P"+site.worker,StringComparison.Ordinal),"curtain placement missing P"+site.worker);
        }
    }
    static void DuplicateNames(){
        var observer=Start(24);observer.Press("cabin");
        var one=Join(61);var two=Join(19);var ua=Panel(one);var ub=Panel(two);
        var a=W.Hit(captain.Vessel,Area.Hull,6.4f,0,new V(0,0,13));
        var b=W.Hit(captain.Vessel,Area.Hull,6.7f,0,new V(0,0,-13));
        Tick(3);observer.Press("tab:4");Sample("closed",captain,observer);observer.Press("tab:4");
        var before=Sample("free",captain,observer);
        Need(before.items.Any(x=>x.key=="repair")&&Row(before,a).key==Key(a)&&Row(before,b).key==Key(b),"free route keys");
        // Deliberately reverse berth order. A list index is not a hand number.
        Route(ua,b);Route(ub,a);Tick(3);
        Need(two.Self.walk==a.id&&one.Self.walk==b.id&&one.Id!=two.Id&&one.Self.name==two.Self.name,"two namesakes walking");
        int start=W.frame;
        var walking=Sample("walking",captain,observer);var guest=Sample("walking-guest",one,ua);
        foreach(var v in new[]{walking,guest}){
            Owner(Row(v,a),two.Id,"walk A");Owner(Row(v,b),one.Id,"walk B");
            Need(!v.items.Any(x=>x.key.StartsWith("repair")),"busy row still offered");
        }
        Need(Row(guest,b).sub.Contains("You")&&Row(guest,a).sub.Contains("Crew"),"self / crew route distinction");
        Tick(33);var nearing=Sample("nearing",captain,observer);
        foreach(var site in new[]{a,b}){
            var row=Row(nearing,site);
            Check(row.text.Contains("~1s")&&row.sub=="Crew en route","walk estimate did not count down on "+row.text);
        }
        while((a.worker==0||b.worker==0)&&W.frame<start+120)Tick(3);
        Need(a.worker==two.Id&&b.worker==one.Id,"two live placements");
        var placing=Sample("placing",captain,observer);var local=Sample("placing-guest",one,ua);
        foreach(var breach in new[]{a,b}){
            string eta="~"+((breach.install-90-start+29)/30)+"s";
            foreach(var v in new[]{walking,guest}){
                var row=Row(v,breach);Check((row.text+" "+row.sub).Contains(eta),"walking ETA to socket missing: "+eta+" on "+row.text);
            }
            foreach(var v in new[]{placing,local}){
                var row=Row(v,breach);Owner(row,breach.worker,"placement");
                Need(row.sub==(v==local&&breach.worker==one.Id?"Hold ":"Placing ")+((breach.install-W.frame+29)/30)+"s","placement clock or hold instruction");
            }
        }
        Relief(observer,one,two,a,b);
    }
    public static int Main(){
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        try{
            DuplicateNames();WalkUp();Narrow(2);Narrow(10);Managed.Finish();
            foreach(string failure in failures)Console.Error.WriteLine("FAIL "+failure);
            if(failures.Count>0)return 1;
            Console.WriteLine("PASS repair roster");return RepairRoute.Main();
        }catch(Exception e){Console.Error.WriteLine("ERROR "+e);return 2;}
    }
}
