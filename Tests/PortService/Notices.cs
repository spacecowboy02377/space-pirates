using System;
using System.Linq;
using Solar;

// Optional checks for the separate Session integration. Intended to fail before that patch.
static partial class PortService {
    static void TradeGate(){
        var game=new GameSession();game.Begin(new Passage{design=2,crew=3});
        var ui=new Instruments(game,true);var w=game.State;var s=game.Vessel;
        ui.Press("target:-1");ui.Press("tab:6");
        void Block(string word){
            var before=Codec.Print(w);var screen=ui.View();var reason=w.DockBlock(game.Self,s);
            Require(reason.Contains(word,StringComparison.OrdinalIgnoreCase)&&screen.items.Any(x=>x.key==""&&x.text==reason)&&
                !screen.items.Any(x=>x.key=="dock")&&screen.primary!="Dock",word+" Trade still offers a barred dock");
            ui.Press("dock");Require(game.Notice==reason&&Codec.Print(w)==before,word+" denial differs from gate");
        }
        s.p=Orbit.Port()+new V(99.25f,0,0);Block("99 m");
        s.p=Orbit.Port()+new V(90,0,0);ui.Press("cabin");Block("helm");ui.Press("helm");
        ui.Press("look:0");ui.Press("flare");ui.Press("helm");Block("combat");
        Require(ui.View().warning.Contains("combat",StringComparison.OrdinalIgnoreCase),"silent combat alarm");
        for(int i=0;i<990&&s.combat>0;i++)game.Tick();
        Require(game.Notice==""&&ui.View().items.Any(x=>x.key=="dock"),"stale denial at clearance");
        ui.Press("primary");Require(s.docked&&ui.View().warning=="Anchorage • serviced","missing normal service");
        ui.Press("dock");s.p=Orbit.Port()+new V(110,0,0);ui.Press("dock");ui.Press("market");
        string denial=game.Notice;s.p=Orbit.Port()+new V(90,0,0);game.Tick();
        Require(denial.Contains("market")&&game.Notice==denial,"unrelated denial dismissed");
    }
    static void ServiceWarning(bool unknown){
        var game=new GameSession();game.Begin(new Passage{design=5,crew=3});
        var ui=new Instruments(game,true);var h=game.Self;var s=game.Vessel;
        h.progress=1;h.contract=unknown?-1:1;s.cargo=int.MaxValue;s.gold=1;
        ui.Press("dock");var screen=ui.View();
        Require(s.docked&&screen.warning==World.ServiceOnly&&screen.items.Any(x=>x.key=="dock"&&x.text=="Cast off")&&
            !screen.items.Any(x=>x.text.Contains("-2147483648")||x.text.Contains("dock to collect")),"false trade or service message: "+screen.warning);
        ui.Press("market");h.x=7;h.z=3;var factor=ui.View();
        Require(factor.useLabel=="Factor"&&!factor.items.Any(x=>x.sub=="+175 cr"),"factor promises an unsafe payment");
        ui.Press("quest:1");Require(game.Notice==World.ServiceOnly,"wrong mission denial: "+game.Notice);
    }
    static void SparseService(){
        var w=new World();var s=w.Launch(1,"Captain",2);var h=w.Player(1);var log=new ShipLog();
        s.gold=5;log.Observe(w,s,h);Act(w,1,"dock");log.Observe(w,s,h);
        Act(w,1,"dock");s.gold=-1;log.Observe(w,s,h);
        Act(w,1,"dock");Act(w,1,"dock");
        var peer=Codec.Decode(Codec.Snapshot(w));log.Observe(peer,peer.Find(s.id),peer.Player(1));
        var rows=log.Summary();
        Require(rows.Contains("Service 2 · Repairs & supplies")&&rows.Contains("Service only · no payout")&&
            rows.Contains("Deliveries 1 · Pay 5 cr"),string.Join(" / ",rows));
    }
}
