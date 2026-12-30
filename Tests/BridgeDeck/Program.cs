using System;
using System.Linq;
using Solar;

static class BridgeDeck {
    static int errors;
    static void Check(bool ok,string text){
        if(!ok)errors++;
        Console.WriteLine((ok?"PASS ":"FAIL ")+text);
    }
    static GameSession Start(bool raid=false){
        var g=new GameSession();g.Begin(new Passage{name="Juno",design=2,crew=4,raid=raid});return g;
    }
    static void Step(GameSession g,Instruments ui,int frames){
        for(int i=0;i<frames;i++){g.Tick();if(i%3==0)ui.View();}
    }
    static bool Has(Readout u,string key)=>u.items.Any(x=>x.key==key||x.key.StartsWith(key+":"));
    static bool Shows(Readout u,string line)=>line.Length>0&&u.items.Any(x=>x.key==""&&x.text==line);
    static void Repairs(){
        var g=Start();var w=g.State;var s=g.Vessel;var h=g.Self;var ui=new Instruments(g);
        ui.Press("assist");ui.Press("cabin");ui.Press("tab:4");
        var hole=w.Hit(s,Area.Hull,24);var a=ui.View();
        Check(a.warning.Contains("R to repair")&&Has(a,"repair:"+hole.id),"Unattended pressure leak offers an actionable repair");
        Check(Shows(a,Triage.Status(w,s,h)),"Repair watch presents the authoritative triage estimate");
        var helper=w.people.First(p=>p.ship==s.id&&p!=h);
        helper.walk=hole.id;var assigned=ui.View();
        Check(!assigned.warning.Contains("R to repair")&&!Has(assigned,"repair")&&!Has(assigned,"repair:"+hole.id),"A crewmate en route reserves the breach");
        helper.walk=0;ui.Press("repair");Step(g,ui,132);var busy=ui.View();
        Check(hole.done>w.frame&&busy.activity.Contains("hands free")&&busy.leaks==1,"Real robot started, but the leak is still open");
        Check(!busy.warning.Contains("R to repair")&&busy.warning.Contains("air leak")&&!Has(busy,"repair")&&busy.primary!="Repair","No duplicate deployment or misleading alarm while robot works");
        Check(Shows(busy,Triage.Status(w,s,h)),"Triage continues through a robot's autonomous countdown");
        Step(g,ui,450);var closed=ui.View();
        Check(closed.leaks==0&&Has(closed,"repair:"+hole.id),"Closing pressure leak reopens the exterior skin action");
    }
    static void Route(){
        var g=Start();var w=g.State;var ui=new Instruments(g);ui.Press("ore");g.Self.contract=1;
        var id=ui.Target;ui.Press("tab:1");var line=PilotBook.Report(w,g.Vessel,g.Self);
        Check(Shows(ui.View(),line),"Chart shows a route to the contracted deposit");
        ui.Press("course");Step(g,ui,480);ui.Press("mine");
        Check(g.Self.mine==id&&ui.View().primary=="Stop mining","A running cutter advertises its actual cancel action");
        Step(g,ui,310);
        Check(w.nodes.Single(n=>n.id==id).cool>0&&g.Self.progress>0,"Iron mined in the simulation");
        var chart=ui.View();ui.Press("tab:6");var trade=ui.View();
        Check(chart.locked==id&&chart.primary!="Mine"&&chart.secondaryKey!="course"&&!Has(chart,"course")&&!Has(trade,"mine")&&!Has(trade,"course"),"Depleted rock remains inspectable without dead actions");
        Check(Shows(trade,PilotBook.Report(w,g.Vessel,g.Self)),"Trade shows return leg, not another cut");
        ui.Press("home");Step(g,ui,780);ui.Press("dock");Step(g,ui,4);ui.Press("tab:7");
        Check(Has(ui.View(),"tab:8")&&!Has(ui.View(),"mentor"),"Log accessible in all modes; mentor disabled outside solo");
        ui.Press("tab:8");var log=ui.View();
        Check(log.items.Any(x=>x.text.StartsWith("Deliveries 1"))&&log.items.Any(x=>x.text.Contains("Contracts 1")),"Log records the one observed delivery and contract");
        var repeat=ui.View();Check(log.tab==8&&log.items.Select(x=>x.text).SequenceEqual(repeat.items.Select(x=>x.text)),"Rereading a log does not award progress");
    }
    static void Director(){
        var g=Start(true);var ui=new Instruments(g);ui.Press("tab:3");
        foreach(var post in new[]{"helm","gun"}){
            ui.Press(post);var u=ui.View();
            var expect=GunDirector.Hint(g.State,g.Vessel,g.Self,g.State.Find(u.locked),u.zone,u.kind);
            Check(Shows(u,expect),"Gunnery shows the measured firing solution for "+post);
            Check(Has(u,"look")&&!Has(u,"flare")&&!Has(u,"spot"),"Gunnery offers moving to a lookout instead of invalid actions at "+post);
        }
        ui.Press("look");var lookout=ui.View();
        Check(g.Self.room==Room.Lookout&&Has(lookout,"flare")&&lookout.items.Count(x=>x.key=="spot")==1,"A lookout has exactly one live mark and a live intercept");
        ui.Press("flare");
        Check(g.Vessel.flares==5&&!Has(ui.View(),"flare"),"No second intercept while the field is active");
        ui.Press("target:-1");var port=ui.View();
        Check(port.secondaryKey!="spot"&&!Has(port,"spot"),"A lookout cannot paint the Anchorage as a hostile");
        Step(g,ui,195);
        Check(Has(ui.View(),"flare"),"Countermeasures available once recharged");
    }
    static void Mentor(){
        foreach(bool raid in new[]{false,true}){
            var game=Start(raid);var panel=new Instruments(game,true);
            panel.Press("tab:7");var opening=panel.View();
            Check(opening.advice.Length>0&&opening.advice==(new FirstWatch()).Hint(game.State,game.Vessel,game.Self,opening),"Solo HUD follows the current lesson");
            Check(Has(opening,"mentor")&&opening.items.Any(x=>x.key=="mentor"&&x.sub=="On"),"Solo guide can toggle First Watch");
            panel.Press("mentor");Check(panel.View().advice!=opening.advice&&panel.View().items.Any(x=>x.key=="mentor"&&x.sub=="Off"),"Mentor can be dismissed for this voyage");
            panel.Press("mentor");panel.Press("tab:0");
            if(!raid)panel.Press("dock");else panel.Press("area:"+(int)Area.Drive);
            var now=panel.View();
            Check(now.tab==(raid?0:6)&&now.primary==(raid?"Storm lance":"Market"),"Guide does not change station controls");
        }
    }
    static void Counters(){
        var g=Start();var ui=new Instruments(g);var h=g.Self;
        ui.Press("dock");ui.Press("market");h.x=-7;h.z=3;
        Check(Has(ui.View(),"buy:0"),"Shipwright can sell a fresh crawlway");ui.Press("buy:0");
        var bought=ui.View();
        Check(g.Vessel.crawl&&h.credits==95&&!Has(bought,"buy:0")&&bought.items.Any(x=>x.sub=="Fitted"),"Single refit remains listed, not clickable again");
        Check(!bought.items.Any(x=>x.key.StartsWith("buy:"))&&bought.items.Any(x=>x.sub.Contains("110")),"Unaffordable fittings show their price without a dead action");
        ui.Press("buy:1");Check(g.Notice.Contains("110"),"A stale purchase request explains the cost");
        h.x=0;Check(Has(ui.View(),"buy:4")&&!Has(ui.View(),"buy:5"),"Only affordable equipment is actionable");
        h.x=7;Check(Has(ui.View(),"quest:1"),"Available iron contract at the factor");ui.Press("quest:1");
        Check(h.contract==1&&!ui.View().items.Any(x=>x.key.StartsWith("quest:")),"No competing contracts while one is signed");
        h.rank=1;var guest=ui.View();
        Check(guest.secondaryKey!="dock"&&!guest.tip.Contains("undock"),"Officer is not told to cast off");
    }
    static void Claims(){
        var g=Start(true);var w=g.State;var ui=new Instruments(g);var s=g.Vessel;var n=w.nodes[0];var other=w.ships.First(x=>x!=s);
        s.p=n.p+s.f*44;s.v=default;n.owner=other.id;ui.Press("ore");
        Check(ui.Target!=n.id&&ui.Target>0,"N skips another crew's working deposit");
        ui.Press("tab:1");Check(Has(ui.View(),"target:"+n.id),"A contested deposit can still be deliberately charted");
        ui.Press("target:"+n.id);ui.Press("tab:6");var rival=ui.View();
        Check(rival.locked==n.id&&rival.details.Contains("Claimed")&&!Has(rival,"mine")&&rival.primary!="Mine","Claim is visible without a futile mining prompt");
        ui.Press("mine");Check(g.Self.mine==0&&n.owner==other.id&&g.Notice.Contains("claimed by another crew"),"Racing cutters get an actionable claim denial");
        n.owner=0;s.v=s.f*10;ui.Press("mine");Check(g.Self.mine==0&&g.Notice.Contains("8 m/s"),"Moving ship sees the actual speed limit");
        s.v=default;ui.Press("mine");Check(n.owner==s.id&&ui.View().primary=="Stop mining","Released deposit can be claimed without retargeting");
        ui.Press("mine");Check(g.Self.mine==0,"Owner can still cancel");
    }
    static void Service(){
        var captain=Start();var peer=new GameSession();
        captain.Send=(id,b)=>peer.Receive(0,b);peer.Send=(id,b)=>captain.Receive(19,b);
        peer.Request(new Passage{name="Zephyr",design=5,crew=4,join=-1});
        var own=new Instruments(captain);var guest=new Instruments(peer);
        guest.Press("dock");int previous=peer.NoticeId;
        Check(peer.Self.rank==1&&peer.Notice.ToLowerInvariant().Contains("captain")&&!peer.Vessel.docked,"Refused docking generates a real remote error");
        own.Press("dock");Step(captain,own,3);
        Check(peer.Vessel.docked&&peer.Notice==""&&peer.NoticeId>previous,"Confirmed service retires the previous remote denial");
        peer.Warn("Backup recovered");own.Press("dock");Step(captain,own,3);
        Check(!peer.Vessel.docked&&peer.Notice=="Backup recovered","A service transition does not hide recovery notices");
        captain.Vessel.combat=1;own.Press("dock");Check(captain.Notice.Contains("closed"),"Captain sees why Anchorage is closed");
        Step(captain,own,35);own.Press("dock");
        Check(captain.Vessel.docked&&captain.Notice=="","A successful retry clears the host's obsolete warning");
    }
    static void Lookout(){
        var g=Start(true);var ui=new Instruments(g);var s=g.Vessel;var rival=g.State.ships.First(x=>x!=s);
        ui.Press("target:"+rival.id);ui.Press("look");ui.Press("tab:3");rival.protection=2;
        var protectedView=ui.View();
        Check(protectedView.secondaryKey=="tab:1"&&protectedView.tip.Contains("F chart")&&!protectedView.tip.Contains("F mark"),"Lookout guidance honours launch protection");
        rival.protection=0;
        Check(ui.View().tip.Contains("F mark"),"Available sight gives actual marking shortcut");
        var boarder=g.State.Captain(rival.id);boarder.aboard=s.id;boarder.room=Room.Boarding;boarder.x=0;boarder.z=0;
        var alert=ui.View();
        Check(alert.foe==boarder.id&&alert.secondaryKey=="sidearm"&&alert.tip.Contains("F sidearm")&&!alert.tip.Contains("mark"),"Intruder takes precedence over paint while on watch");
        ui.Press("target:-1");var fought=ui.View();
        Check(fought.sightNote==""&&fought.duel.Contains(boarder.name),"A boarder is visible even without a ship lock");
        ui.Press("sidearm");Check(boarder.hp<boarder.MaxHealth(),"Sidearm lands on the identified intruder");
        boarder.aboard=0;boarder.room=Room.Helm;
        Check(ui.View().sightNote!=""&&ui.View().foe==0,"Sight parks again after release");
        var local=Start();var remote=new GameSession();
        local.Send=(id,b)=>remote.Receive(0,b);remote.Send=(id,b)=>local.Receive(8,b);
        remote.Request(new Passage{name="Vale",design=10,crew=4,join=-1});
        var captain=new Instruments(local);var mate=new Instruments(remote);
        captain.Press("look:0");mate.Press("look:1");Step(local,captain,3);
        Check(local.Self.room==Room.Lookout&&remote.Self.room==Room.Lookout,"Two independent lookouts occupy separate posts");
        captain.Press("flare");Step(local,captain,3);captain.Press("flare");mate.Press("flare");
        Check(remote.Notice.Length>0&&local.Notice.Length>0&&local.Vessel.flares==5,"Refused field confirmed in both displays");
        Step(local,captain,182);mate.Press("flare");Step(local,captain,3);
        Check(local.Vessel.flares==4&&remote.Vessel.flares==4&&remote.Notice=="","Remote field success clears stale rejection");
        Step(local,captain,182);remote.Warn("Save recovered");captain.Press("flare");Step(local,captain,3);
        Check(local.Vessel.flares==3&&local.Notice==""&&remote.Notice=="Save recovered","Captain sees success; unrelated notice survives");
    }
    static void StrandedQuest(){
        foreach(bool raid in new[]{false,true}){
            var g=Start(raid);var ui=new Instruments(g,true);var h=g.Self;
            ui.Press("dock");ui.Press("market");h.x=7;h.z=3;
            var ready=ui.View();int wallet=h.credits;
            Check(Has(ready,"quest:3"),"Can book a future prize at the factor");
            ui.Press("quest:3");var held=ui.View();
            Check(h.contract==3&&!Has(held,"quest:3")&&Has(held,"quest:1")==!raid&&Has(held,"quest:2")==!raid,
                  raid?"An available target keeps the signed prize":"Stranded prize can switch to either ore job");
            if(!raid){
                Check(held.items.Count(x=>x.key.StartsWith("quest:")&&x.sub=="175 on sale")==2,
                      "Swap shows the eventual reward, not an immediate cash award");
                h.progress=1;
                Check(!Has(ui.View(),"quest:1")&&!g.Input(new Order{op="quest",n=1}),"A fulfilled prize must settle, not swap");
                h.progress=0;h.x=0;
                Check(!Has(ui.View(),"quest:2")&&!g.Input(new Order{op="quest",n=2}),"No swaps away from the factor");
                h.x=7;
            }
            ui.Press("quest:2");
            Check(h.contract==(raid?3:2)&&h.progress==0&&h.credits==wallet&&!Has(ui.View(),"quest:1"),
                  raid?"No swapping an active prize by stale action":"Swap signs gold once, with no pay or inherited progress");
        }
    }
    static int Main(){StrandedQuest();Lookout();Service();Counters();Claims();Mentor();Repairs();Route();Director();return errors==0?0:1;}
}
