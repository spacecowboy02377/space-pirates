using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Solar;

// Local, in-memory play. Never connect GameSession to a host, transport or save.
static class Packets {
    static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields=true };
    static GameSession game;
    static Instruments panel;
    static World W => game.State;
    static Ship Home => game.Vessel;
    static void Require(bool ok, string why) { if(!ok) throw new InvalidOperationException(why); }
    static void Begin(int design, bool raid=false) {
        game=new GameSession();
        game.Begin(new Passage { design=design, raid=raid, crew=4, name="Parallax" });
        panel=new Instruments(game);
        panel.Press("tab:1");
    }
    static void Sample(string name, int target, int watch=0) {
        var ui=panel.View();
        Require(ui.locked==target, name+": wrong lock "+ui.locked+" (expected "+target+")");
        var data=new {name,watch,id=game.Id,world=W,ui,visible=World.Sight(Home.p,ui.point),native=NativeHud.Render(game,ui)};
        Console.WriteLine(JsonSerializer.Serialize(data,Json));
    }
    static void Lock(int id) => panel.Press("target:"+id);
    static void Place(Ship s,V p) { s.p=p; s.f=new V(0,0,1).Plane(p.Unit()).Unit(); }
    static void Baseline(int design) {
        Begin(design); var iron=W.nodes[0]; var gold=W.nodes[1];
        Sample("neutral-iron",iron.id); panel.Press("next"); Sample("neutral-next",W.nodes.OrderBy(n=>V.Distance(Home.p,n.p)).Skip(1).First().id);
        Lock(gold.id); Sample("neutral-gold",gold.id);
        Lock(-1); Sample("neutral-port",-1);
        panel.Press("look:2"); Sample("neutral-watch",-1);
        Begin(design,true);
        Sample("raid-start",W.ships[1].id);
        panel.Press("next"); Sample("raid-next",W.ships[2].id);
        panel.Press("next"); Sample("raid-third",W.ships[3].id);
        panel.Press("next"); Sample("raid-wrap",W.ships[1].id);
        panel.Press("gun"); Sample("raid-gun",W.ships[1].id);
    }
    static void Bearings() {
        Begin(2);
        var right=W.Launch(210,"Right",5); var left=W.Launch(211,"Left",10);
        var friend=W.Launch(212,"Fleet",24); friend.leader=Home.id;
        Place(right,Home.At(125,19,180)); Place(left,Home.At(-160,-45,172)); Place(friend,Home.At(-124,0,-111));
        Lock(right.id); Sample("right",right.id);
        panel.Press("next"); Sample("left",left.id);
        Lock(friend.id); Sample("fleet",friend.id);
        panel.Press("next"); Sample("skip-fleet",right.id);
        panel.Press("course"); Lock(left.id); Sample("retarget-while-sailing",left.id);
        panel.Press("course"); Sample("replot",left.id);
        panel.Press("course"); Require(Home.nav==0,"pilot did not disengage");
        left.docked=true; Sample("docked-fallback",right.id);
        W.Hit(right,Area.Hull,120); Sample("lost-fallback",W.nodes[0].id);
        foreach(var v in new[]{(120,0),(0,120),(-120,0),(0,-120),(120,-115),(-120,-115)}) {
            W.nodes[0].p=Home.At(v.Item1,0,v.Item2); Sample($"axis-{v.Item1}-{v.Item2}",W.nodes[0].id);
        }
        // A controlled neutral and rival at the same slant ranges, no active lock on either.
        Begin(5); var contact=W.Launch(220,"Range",10); Lock(-1);
        W.nodes.RemoveRange(1,W.nodes.Count-1);
        foreach(int r in new[]{599,600,601,650,709,711}) {
            Place(contact,Home.At(r,0,0)); W.nodes[0].p=Home.At(-r,0,0); Sample("range-"+r,-1,contact.id);
        }
        Lock(contact.id); Sample("locked-outside",contact.id);
        Lock(W.nodes[0].id); Sample("ore-outside",W.nodes[0].id);
        W.nodes[0].p=Home.At(0,130,0); Sample("overhead",W.nodes[0].id);
        W.nodes[0].p=Home.p*(-1); Sample("antipode",W.nodes[0].id);
        W.nodes[0].p=Home.At(-210,0,160); W.nodes[0].cool=50; Sample("spent",W.nodes[0].id);
        W.nodes[0].cool=0; Sample("reopen",W.nodes[0].id);
    }
    static void Helm() {
        Begin(10);
        var rival=W.Launch(221,"Fixed",5); Place(rival,Home.At(95,0,195)); Lock(rival.id);
        Sample("before-yaw",rival.id);
        foreach(int direction in new[]{1,-1}) {
            for(int i=0;i<32;i++) {
                if(i%8==0)Require(game.Input(new Order{op="move",x=direction}),"steer");
                game.Tick();
            }
            Sample(direction>0?"yaw-starboard":"yaw-back",rival.id);
        }
    }
    static void Voyage() {
        Begin(5);
        W.automated=false; // stationary witness; prevent AI intervention on a long orbit
        var rival=W.Launch(301,"Horizon",10);
        Place(rival,Orbit.Point(.19f,1250,.034f));
        Lock(rival.id); Sample("departure",rival.id);
        bool crossed=false,portPassed=false,shipPassed=false,returned=false;
        for(int tick=0;tick<7500&&!returned;++tick) {
            if(tick<48 && tick%8==0) Require(game.Input(new Order{op="move",z=1}),"helm");
            game.Tick();
            bool visible=World.Sight(Home.p,rival.p);
            if(!crossed&&!visible) {
                crossed=true; Sample("cross-horizon",rival.id);
                panel.Press("look:2"); Sample("far-watch",rival.id);
                panel.Press("gun:1"); Sample("far-gun",rival.id);
                panel.Press("helm");
            }
            if(crossed&&!portPassed&&V.Dot(Orbit.Port(),Home.f)>0) {
                portPassed=true; Lock(-1); Sample("opposite-port",-1);
                var ore=W.nodes.OrderBy(n=>V.Dot(n.p.Unit(),Home.Up())).First();
                Lock(ore.id); Sample("opposite-ore",ore.id);
                Lock(rival.id); Sample("far-rival",rival.id);
            }
            if(portPassed&&!shipPassed&&V.Dot(rival.p,Home.f)>0) {
                shipPassed=true; Sample("opposite-rival",rival.id);
            }
            if(shipPassed&&visible) { returned=true; Sample("recross-horizon",rival.id); }
        }
        Require(returned,"did not sail through both horizons");
    }
    static void Boarding() {
        Begin(24); var other=W.Launch(501,"Defender",2); var far=W.Launch(502,"Chaser",5);
        Place(other,Home.At(42,0,21)); other.f=other.f*(-1); Place(far,Home.At(-168,0,102));
        W.Hit(other,Area.Drive,45,Home.id); Lock(other.id);
        Require(W.CanBoard(Home,other),"boarding setup"); Sample("approach",other.id);
        panel.Press("board"); Require(game.Self.aboard==other.id,"board failed"); Sample("board",other.id);
        panel.Press("tab:1"); Sample("enemy-deck",other.id);
        panel.Press("next"); Sample("enemy-retarget",far.id);
        panel.Press("cabin"); Require(game.Self.room==Room.Cabin,"cabin failed"); Sample("enemy-cabin",far.id);
        // Cabin instrumentation follows the occupied vessel, even as the home
        // HUD and the chart still refer to two different ships.
        other.pressure=28; Sample("enemy-low",far.id);
        other.pressure=28.01f; Sample("enemy-clear",far.id);
        other.pressure=100;
        panel.Press("board"); Require(game.Self.aboard==0&&game.Self.room==Room.Helm,"return failed"); Sample("back-home",far.id);
    }
    static void Main() {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        foreach(int design in new[]{2,5,10,24}) Baseline(design);
        Bearings(); Helm(); Voyage(); Boarding();
    }
}
