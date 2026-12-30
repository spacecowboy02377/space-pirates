using System;
using System.Linq;
using Solar;
using static Solar.Orbit;
using static System.MathF;

static partial class NavigationChecks
{
    static void Transitions()
    {
        foreach (int d in Hulls)
        {
            var game=Start(d);
            var w=game.State;
            var ui=new Instruments(game);
            var s=game.Vessel;
            var r=ui.View();
            Check("free-sail defaults",r.kind==0 && r.zone==1 && s.aim==1 && s.nav==0 && s.order==0 &&
                  r.locked==w.nodes.OrderBy(n=>V.Distance(s.p,n.p)).First().id && r.speed==0 && r.room==(int)Room.Helm,
                  $"hull {d:D2}, target {r.locked}, kind {r.kind}, zone {r.zone}");
            var raid=new GameSession();
            raid.Begin(new Passage { design=d, crew=4, raid=true });
            var rival=raid.State.ships.Where(a=>a!=raid.Vessel).OrderBy(a=>V.Distance(a.p,raid.Vessel.p)).First();
            Check("raid nearest target by default",new Instruments(raid).View().locked==rival.id,$"hull {d:D2}");
            Snapshot(raid.State);

            ui.Press("target:"+w.nodes[6].id);
            ui.Press("course");
            Tick(w,100);
            var prior=s.nav;
            ui.Press("ore");
            Require(ui.Target!=prior && prior!=0 && s.nav==prior,"selection must not steer");
            ui.Press("course");
            Move(w,1);
            Tick(w,3);
            Check("retarget then neutral input",s.nav==ui.Target && s.nav!=0,$"hull {d:D2}, nav {s.nav}");
            Move(w,1,x:-1);
            Tick(w,10);
            Check("manual yaw interrupts course",s.nav==0 && s.yaw<0,$"hull {d:D2}, nav {s.nav}, yaw {s.yaw:F2}");
            ui.Press("home");
            Tick(w,1);
            Check("home overrides held yaw",s.nav==-1 && game.Self.axes.Length()==0,$"hull {d:D2}");
            ui.Press("brake");
            Tick(w,120);
            Check("brake cancels course and settles",s.nav==0 && s.throttle==0 && s.v.Length()<.1f,$"hull {d:D2}, speed {s.v.Length():F2}");
            foreach (bool loss in new[]{false,true}) InvalidateShip(d,loss);
            DepleteNode(d);
            CheckMarket(d);
        }
    }

    static void InvalidateShip(int d, bool loss)
    {
        var game=Start(d);
        var w=game.State;
        var s=game.Vessel;
        var other=w.Launch(2,"target",24);
        Place(s,Point(-.42f),0);
        Place(other,Port(),0);
        var ui=new Instruments(game);
        ui.Press("target:"+other.id);
        ui.Press("course");
        Tick(w,50);
        Require(s.nav==other.id && s.throttle>.1f,"pursuit not underway");
        if (loss) w.Hit(other,Area.Hull,100);
        else Require(w.Act(2,new Order { op="dock" }),"target could not dock");
        Tick(w);
        var copy=Snapshot(w).Find(s.id);
        Check(loss?"lost target cleared":"docked target cleared",copy.nav==0 && copy.throttle==0 && ui.View().locked!=other.id,
              $"hull {d:D2}, nav {s.nav}, selected {ui.Target}");
        if (!loss) return;
        Tick(w,165);
        Require(w.Act(2,new Order { op="relaunch" }),"relaunch");
        Tick(w,3);
        Check("replacement hull does not inherit pursuit",w.Find(other.id)==null && s.nav==0 &&
              !w.Act(1,new Order { op="course", n=other.id }),$"hull {d:D2}");
    }

    static void DepleteNode(int d)
    {
        var game=Start(d);
        var w=game.State;
        var ui=new Instruments(game);
        var s=game.Vessel;
        ui.Press("ore");
        int id=ui.Target;
        var node=w.nodes.Single(n=>n.id==id);
        ui.Press("course");
        Tick(w,450);
        ui.Press("mine");
        Require(game.Self.mine==id,"could not start mining");
        Tick(w,node.duration*30+10);
        Require(node.cool>0 && game.Self.mine==0,"ore not extracted");
        ui.Press("tab:1");
        var r=ui.View();
        bool offers=r.locked==id && (r.secondary=="Set course" || r.items.Any(x=>x.key.StartsWith("course:") && x.text.StartsWith("Sail to")));
        int notice=game.NoticeId;
        ui.Press("course");
        bool denied=game.NoticeId>notice && s.nav==0 && !w.Destination(s,id,out _,out _);
        Check("no dead course action on recharging ore",!(offers && denied),$"hull {d:D2}, node {id}, {r.details}, {r.secondary}, rejected");
        var copy=Snapshot(w);
        Require(copy.nodes.Single(n=>n.id==id).cool==node.cool,"cooldown lost");
        ui.Press("ore");
        Check("N selects active replacement",ui.Target!=id && w.Destination(s,ui.Target,out _,out _),$"hull {d:D2}");

        // A second captain finishes the same node while our ship is still crossing the map.
        game=Start(d);
        w=game.State;
        s=game.Vessel;
        ui=new Instruments(game);
        node=w.nodes[0];
        var miner=w.Launch(2,"miner",10);
        Place(miner,node.p,0);
        Place(s,Point(-1.2f),0);
        Require(w.Act(2,new Order { op="mine", n=node.id }),"other miner");
        ui.Press("target:"+node.id);
        ui.Press("course");
        Tick(w,node.duration*30+4);
        Require(node.cool>0,"other miner did not finish");
        Check("in-flight depletion clears steering",s.nav==0 && s.throttle==0 && s.order==0,$"hull {d:D2}, nav {s.nav}");
        Snapshot(w);
    }

    static void CheckMarket(int d)
    {
        var game=Start(d);
        var w=game.State;
        var ui=new Instruments(game);
        var s=game.Vessel;
        var hand=game.Self;
        ui.Press("home");
        var r=ui.View();
        Require(w.Destination(s,-1,out var berth,out _),"port destination unavailable");
        Check("station anchor agrees with HUD, chart and pilot",V.Distance(berth,Port())==0 && V.Distance(r.port,berth)==0 &&
              V.Distance(r.point,berth)==0 && V.Distance(r.aimPoint,berth)==0 && r.target=="Anchorage" &&
              Abs(r.distance-V.Distance(s.p,berth))<.001f,$"hull {d:D2}");
        Tick(w,450);
        ui.Press("dock");
        Require(s.docked,"unable to dock");
        for (int booth=0; booth<=2; booth++)
        {
            ui.Press("market");
            Require(hand.room==Room.Market,"market entry");
            for (int i=0; i<55; i++)
            {
                if (i==35 || i%6==0) Move(w,1,x:i<35?booth-1:0,z:i>=35?1:0);
                Tick(w);
            }
            var prompt=w.Nearby(hand,s);
            var copy=Snapshot(w);
            var customer=copy.Player(1);
            Check("three market booths, position and prompt",World.Vendor(hand)==booth && World.Vendor(customer)==booth &&
                  prompt.type==Touch.Vendor && prompt.slot==booth && V.Distance(copy.Position(customer),w.Position(hand))==0 &&
                  V.Distance(berth,w.Position(hand))<15 && V.Distance(berth,s.p)<=99,$"hull {d:D2}, booth {booth}");
            ui.Press("helm");
        }
        ui.Press("dock");
        Tick(w,30);
        Check("cast off without inherited market input",!s.docked && hand.room==Room.Helm && s.nav==0 && s.v.Length()<.1f,$"hull {d:D2}");
    }
}
