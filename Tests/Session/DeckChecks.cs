using System;
using System.Linq;
using Solar;
static class DeckChecks {
    static void Need(bool ok,string op){if(!ok)throw new Exception(op);}
    static void Span(GameSession g,int n){while(n-->0)g.Tick();}
    static void WalkUp(){
        var g=new GameSession();g.Begin(new Passage{design=24,raid=false,crew=4,name="Cove"});
        var ui=new Instruments(g);ui.Press("cabin");Need(ui.View().useLabel.Contains("deck"),"deck hatch within reach");
        ui.Press("use");Need(g.Self.room==Room.Deck,"climb ladder");
        g.Self.x=3.1f;Need(ui.View().useLabel.Contains("Starboard"),"starboard watch");
        ui.Press("use");Need(g.Self.room==Room.Lookout&&g.Self.slot==2,"take exact watch");
        ui.Press("use");Need(g.Self.room==Room.Deck&&g.Self.x>2.5f,"return beside watch, not teleported to centre");
        ui.Press("cabin");g.Self.x=-2.55f;g.Self.z=-2;
        Need(ui.View().useLabel.Contains("Port 3"),"walk up to battery");ui.Press("use");
        Need(g.Self.room==Room.Gun&&g.Self.slot==4,"seat port three");ui.Press("use");
        Need(g.Self.room==Room.Cabin&&Math.Abs(g.Self.z+2)<.1f,"step away from battery");
        g.Self.x=0;g.Self.z=7;ui.Press("use");Need(g.Self.room==Room.Cabin&&ui.View().useLabel=="","cannot use a distant control");
        g.Self.z=0;ui.Press("use");g.Self.x=-2.7f;g.Self.z=5.81f;
        var tear=g.State.Hit(g.Vessel,Area.ForeSail,22,0,new V(-2.6f,12,5.8f));
        Need(ui.View().useLabel.Contains("Patch"),"manual EVA target");ui.Press("use");
        Need(g.Self.job==tear.id,"place tool on nearest damage");Span(g,91);Need(tear.done>0,"station use did not cancel the job");
        Console.WriteLine("PASS walk-up interactions: hatches, exact batteries, watches, return point, local damage");
    }
    static void Sights(){
        var fields=new System.Text.Json.JsonSerializerOptions{IncludeFields=true};
        foreach(int design in new[]{2,5,10,24}){
            var g=new GameSession();g.Begin(new Passage{design=design,raid=true,crew=4,name="Sight"});
            var ui=new Instruments(g);
            for(int i=0;i<12;i++){
                bool gun=i<8;int seat=gun?i:i-8;
                ui.Press((gun?"gun:":"look:")+seat);
                var seatPos=gun?World.Muzzle(design,seat):World.Seat(Room.Lookout,seat);
                var packet=System.Text.Json.JsonSerializer.SerializeToElement(ui.View(),fields);
                Need(packet.TryGetProperty("mount",out var p),"station camera lacks shared local firing anchor");
                var pos=System.Text.Json.JsonSerializer.Deserialize<V>(p,fields);
                Need(V.Distance(pos,seatPos)<.001f,$"misplaced sight: {design} / {i}");
                if(!gun){
                    ui.Press("ore");
                    var clear=System.Text.Json.JsonSerializer.SerializeToElement(ui.View(),fields);
                    Need(clear.TryGetProperty("watchAxis",out var axis),"missing lookout bearing");
                    var a=System.Text.Json.JsonSerializer.Deserialize<V>(axis,fields);
                    Need(seat==2?a.x>.95f:seat==1?a.z<-.95f:a.z>.95f,"watch must default to its own direction");
                    ui.Press("next");continue;
                }
                Need(packet.TryGetProperty("sightNote",out var note),"no battery arc feedback in station telemetry");
                string message=note.GetString()??"";
                Need(seat%2==0?message.Contains("Starboard"):message=="",$"{design} / {seat}: wrong broadside advice '{message}'");
                ui.Press("ore");
                var noShip=System.Text.Json.JsonSerializer.SerializeToElement(ui.View(),fields);
                Need(noShip.GetProperty("sightNote").GetString().Contains("hostile"),"ore should not yield a firing solution");
                var side=System.Text.Json.JsonSerializer.Deserialize<V>(noShip.GetProperty("watchAxis"),fields);
                Need(seat%2==0?side.x<-.95f:side.x>.95f,"idle gun points into own ship");
                ui.Press("next");
            }
        }
        Console.WriteLine("PASS both clients receive measured shot anchors: 32 batteries, 16 watches");
    }
    static void BusySky(){
        foreach(var post in new[]{"helm","gun:1","look:2"}){
            var host=new GameSession();host.Begin(new Passage{design=5,crew=4,raid=false});
            var w=host.State;var ship=host.Vessel;var target=w.Launch(101,"Contact",10);
            target.p=ship.At(84,0,0);target.f=ship.f;
            // Give the watch a real guest with a snapshot one launch behind the host.
            var player=host;
            if(post=="look:2"){
                player=new GameSession();host.Send=(_,data)=>player.Receive(0,data);
                player.Send=(_,data)=>host.Receive(7,data);player.Request(new Passage{name="Watch",join=-1});
            }
            var ui=new Instruments(player);ui.Press("target:"+target.id);ui.Press(post);
            void Frame(){if(player!=host)player.Receive(0,Codec.Snapshot(w));}
            Frame();var hand=w.Player(player.Id);var expected=post=="helm"?Room.Helm:post=="gun:1"?Room.Gun:Room.Lookout;
            Need(hand.room==expected&&ui.View().locked==target.id,"fire limit station "+post);
            for(int i=0;i<World.ShotCap;i++)w.shots.Add(new Bolt{id=1200+i,owner=target.id,target=ship.id,p=target.p,life=1});
            int rounds=ship.ammo;
            ui.Press("primary");
            Need(w.shots.Count==World.ShotCap&&ship.ammo==rounds&&w.PostDelay(ship,hand)==0,"denied shot spent ammo or cooldown");
            Need(player.Notice.StartsWith("Fire limit"),post+" full sky gave bad advice: "+player.Notice);
            Frame();var display=ui.View();
            Need(display.readiness=="Fire limit"&&display.cooling&&(post=="helm"||display.sightWarning==display.readiness),post+" showed ready with full sky: "+display.readiness);
            w.shots.RemoveAt(0);Frame();
            if(player==host)host.Input(new Order{op="move"});
            Need(player.Notice==""&&ui.View().readiness.EndsWith("Ready"),post+" failed to clear limit on fresh state");
            ui.Press("primary");Frame();
            Need(w.shots.Count==World.ShotCap&&w.shots.Last().gunner==hand.id&&w.PostDelay(ship,hand)>0,"same shot must launch on retry: "+post+" "+player.Notice);
            ui.Press("primary");
            Need(player.Notice==(post=="helm"?"Storm lance charging":"Reloading"),post+" cap hid cooldown");
        }
        Console.WriteLine("PASS saturated sky: captain, battery, delayed watch, limit clears and same shot fires");
    }
    public static void Run(){
        WalkUp();Sights();BusySky();
        var g=new GameSession();g.Begin(new Passage{design=2,raid=true,crew=4,name="Cove"});
        var ui=new Instruments(g);var view=ui.View();Need(view.locked==g.State.ships[1].id,"first contact auto-selected");
        ui.Press("volley");Need(g.Vessel.focus==view.locked,"targeted");ui.Press("primary");Need(g.Vessel.special>0,"lance");
        ui.Press("gun");Need(g.Self.room==Room.Gun&&g.Self.slot%2==1,"choose target side");ui.Press("primary");Need(g.Self.delay>0,"gun");
        ui.Press("sector");Need(ui.View().zone==2,"cycle target zone");
        ui.Press("look");ui.Press("flare");Need(g.Vessel.flares==5,"flare");
        g.State.Hit(g.Vessel,Area.Keel,14);ui.Press("assist");ui.Press("repair");Need(g.Self.room==Room.Underbelly,"belly trip");
        Span(g,45);var reading=ui.View();Need(reading.activity=="Deploying tool"&&reading.fraction>.42f&&reading.fraction<.54f,"active deployment is visible to both clients");
        Span(g,53);Need(ui.View().activity.Contains("hands free"),"drone status follows deployment");Need(g.State.holes.Any(b=>b.done>0&&b.ship==g.Vessel.id),"deploy");
        Console.WriteLine("PASS instrumentation: cycle, battle stations, repair access and robot deployment");
        g=new GameSession();g.Begin(new Passage{design=2,raid=false,crew=4,name="Cove"});ui=new Instruments(g);
        ui.Press("dock");Need(g.Vessel.docked,"docked");ui.Press("market");g.Input(new Order{op="move",z=1});Span(g,12);ui.Press("buy:4");Need(g.Self.kit==1,"buy suit");
        ui.Press("dock");ui.Press("ore");ui.Press("course");Span(g,480);ui.Press("mine");Span(g,45);Need(ui.View().activity=="Extract iron"&&ui.View().fraction>0,"mining progress");Span(g,265);Need(g.Vessel.cargo>0,"mine");
        ui.Press("home");Span(g,780);ui.Press("dock");Need(g.Vessel.docked&&g.Vessel.cargo==0,"return");
        Console.WriteLine("PASS instrumentation: walk to market, buy, sail, mine, sell");
        g=new GameSession();g.Begin(new Passage{design=24,raid=true,crew=4,name="Rook"});ui=new Instruments(g);
        var target=g.State.ships[1];target.p=g.Vessel.p+g.Vessel.Right()*46;g.State.Hit(target,Area.Drive,43,g.Vessel.id);
        var cap=g.State.Captain(target.id);ui.Press("board");Need(ui.View().pick==cap.id,"default target is the defending captain");
        Need(ui.View().foe==cap.id&&ui.View().duel.Contains("HP"),"duel readout shows the selected foe");
        ui.Press("sidearm");Need(cap.hp<240,"aimed at skipper");g.State.Act(cap.id,new Order{op="yield"});
        Need(ui.View().warning.Contains("30 s"),"visible terms deadline");
        Need(ui.View().primary=="Review terms","yield is a visible choice, not an automatic award");ui.Press("primary");
        Need(ui.View().items.Any(row=>row.key=="accept")&&ui.View().items.Any(row=>row.key=="execute"),"captain sees both outcomes");
        ui.Press("accept");Need(g.State.Player(ui.View().pick).rank==1,"default prize choice is a loyal living officer");
        ui.Press("appoint");Need(target.mode==Mode.Sailing&&target.leader==g.Vessel.id,"prize awarded");
        Need(ui.View().friendly&&ui.View().foe==0,"former enemies now show as friendly");
        Need(ui.View().primary=="Fleet orders","friendly prize cannot be offered as a weapon target");ui.Press("primary");
        string order="command:"+target.id,release="release:"+target.id;
        string DrawnOrder()=>ui.View().items.Single(row=>row.key.StartsWith(order+":")).key;
        Need(ui.View().items.Any(row=>row.key==order+":"+target.id+":"+g.Vessel.id&&row.text.Contains("Recall")),"order cannot point to the selected vessel itself");
        ui.Press("ore");ui.Press(DrawnOrder());Need(target.order==ui.Target&&target.order!=target.id,"escort heads for the selected deposit");
        ui.Press("target:"+target.id);ui.Press(DrawnOrder());Need(target.order==g.Vessel.id,"return to flagship");
        ui.Press(release);Need(target.leader==g.Vessel.id&&target.order==0&&target.nav==0&&!target.deserter,"free helm but keep allegiance");
        Console.WriteLine("PASS friendly prize, command destination, recall and stand down");
        Console.WriteLine("PASS boarding context selects defending captain, requires a choice and offers an officer");
    }
}