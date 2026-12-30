using System.Linq;
using Solar;

sealed partial class Audit {
    void PilotAgain(Ship ship) {
        ui.Press("target:"+rival.id);
        var r=ui.View();
        Check(r.canPilot && r.primary=="Storm lance" && r.secondaryKey=="volley" && Me.room==Room.Helm,"helm actions did not return",r.primary);
        ui.Press("course");
        Need(ship.nav==rival.id,"recovered pilot ignored");
        ui.Press("brake");
        Need(ship.nav==0,"recovered brake ignored");
    }

    void Repair() {
        foreach(var h in roster) Act(h,"room",(int)Room.Underbelly);
        Until(()=>Me.hp<30,1600);
        Need(roster.Count(h=>h.hp>0)==1 && Me.hp>0,"captain not last alive");
        var keel=W.Hit(home,Area.Keel,7);
        ui.Press("repair:"+keel.id);
        Need(Me.job==keel.id && keel.worker==Me.id && ui.View().activity=="Deploying tool","no live deployment");
        Until(()=>Me.hp==0,60);
        Need(roster.All(h=>h.hp==0) && Me.respawn==11 && Me.job==0 && Me.walk==0 && keel.worker==0 && keel.install==0 && keel.done==0,"fatal repair left a worker or robot");
        Restricted(ui,game,keel.id);
        Sync();
        Restricted(remote,mate,keel.id);
        WaitForService(11);
        Returned(home,Me);
        PilotAgain(home);
        ui.Press("repair:"+keel.id);
        Need(keel.worker==Me.id && Me.job==keel.id,"released repair could not be claimed");
        Until(()=>keel.done>0,90);
        ui.Press("helm");
        Until(()=>!W.holes.Contains(keel),450);
        Need(home.hull==100 && Me.job==0 && W.Leaks(home)==0,"new robot did not finish");
    }

    void Mutiny() {
        Act(Mate,"room",(int)Room.Deck);
        Act(Mate,"mutiny");
        Need(ui.View().foe==Mate.id,"missing rebel");
        while(Me.hp>0) {
            Until(()=>Mate.delay<=0,30);
            Act(Mate,"strike",Me.id,0,1);
        }
        Need(Me.rank==0 && Mate.rank==2 && W.Captain(home.id)==Mate && !Mate.rebel,"mutiny succession");
        Sync();
        var promoted=remote.View();
        Check(promoted.canPilot && promoted.rank==2 && promoted.hpMax==240,"officer did not inherit helm");
        remote.Press("home");
        Need(home.nav==-1,"successor unable to sail");
        Restricted(ui,game);
        Need(home.nav==-1,"fallen captain cancelled course");
        remote.Press("brake");
        WaitForService(11);
        Returned(home,Mate);
        Need(Me.room==Room.Cabin && Me.rank==0 && !ui.View().canPilot && Me.hp==120,"former captain regained helm");
        ui.Press("helm");
        Need(Me.room==Room.Cabin,"demoted player can steal helm");
        // Explicitly reselect after recovery; a leaked selection was already reported by Restricted.
        ui.Press("target:"+rival.id);
        ui.Press("kind:0");
        ui.Press("gun:1");
        int ammo=home.ammo;
        Need(ui.View().primary=="Cannon" && Me.room==Room.Gun,"battery did not return");
        ui.Press("primary");
        Need(home.ammo==ammo-1 && W.shots.Single().owner==home.id && Me.delay>0,"gunner unable to fire");
    }

    void Board(bool last) {
        ui.Press("deck");
        Until(()=>Me.hp<10,1600);
        W.Hit(rival,Area.Drive,43,home.id);
        if(last) ui.Press("board"); else Act(Mate,"board",rival.id);
        Act(Rival,"yield");
        Need(rival.mode==Mode.Surrendered && (last?Me:Mate).aboard==rival.id,"no terms");
        ui.Press("terms");
        Need(ui.View().items.Any(x=>x.key=="execute"),"missing legitimate terms");
        Until(()=>Me.hp==0,20);
        Need(Me.aboard==0 && rival.mode==(last?Mode.Drifting:Mode.Surrendered),"wrong last-boarder transition");
        Restricted(ui,game);
        WaitForService(11);
        ui.Press("target:"+rival.id);
        ui.Press("terms");
        var terms=ui.View();
        if(last) {
            Check(terms.items.All(x=>x.key!="accept" && x.key!="execute") && home.cargo==0,"stale award after sole boarder died");
            Returned(home,Me);
            ui.Press("board");
            Need(Me.aboard==rival.id,"recovered captain cannot board");
            return;
        }
        Need(terms.items.Any(x=>x.key=="execute") && terms.items.Any(x=>x.key=="accept")== (roster.Length<12),"award authority or berth limit");
        ui.Press("execute");
        Need(rival.mode==Mode.Prize && home.claims==1,"live award refused");
        Need(Mate.aboard==0 && Mate.tank<Mate.TankSize(),"away team did not return from EVA");
        Until(()=>Mate.tank==Mate.TankSize(),40);
        Returned(home,Me);
        ui.Press("pick:"+Mate.id);
        string key=$"appoint:{Mate.id}:{rival.id}";
        Need(ui.View().items.Any(x=>x.key==key),"missing legitimate promotion");
        ui.Press(key);
        Sync();
        Need(mate.Self.rank==2 && mate.Vessel.id==rival.id && !remote.View().canPilot,"prize handover");
        ui.Press("release:"+rival.id);
        Sync();
        remote.Press("target:-1");
        Need(remote.View().canPilot && W.Captain(rival.id)==Mate,"prize helm release");
    }

    void Rescue(bool capacity,bool sinkPrize=false) {
        if(capacity) for(int i=0;i<10;i++) Need(W.Launch(600+i,"Other",10,3)!=null,"fill hull limit");
        int ships=W.ships.Count;
        W.Hit(home,Area.Drive,43,rival.id);
        Act(Rival,"board",home.id);
        ui.Press("yield");
        Need(home.mode==Mode.Surrendered && ui.View().warning.Contains("Colours struck"),"no surrender");
        Act(Rival,"execute",home.id);
        Need(roster.All(h=>h.exiled && h.hp==0 && h.respawn==8 && h.rank==0) && home.rescueHull==capacity,"crew not queued together");
        var successor=W.Enlist(700,"Prize",rival.id);
        bool gavePrize=W.Act(Rival.id,new Order{op="appoint",n=home.id,m=successor.id});
        Need(gavePrize!=capacity,"reserved rescue hull changed hands");
        Restricted(ui,game);
        Sync();
        Restricted(remote,mate);
        int captured=W.frame;
        var original=Mate;
        var ticket=mate.Resume;
        if(capacity) {
            game.Disconnect(9);
            mate.Disconnect(0);
            Need(original.relief && original.bot && original.exiled,"rescue did not retain the seat");
        }
        if(sinkPrize) {
            W.Hit(home,Area.Hull,101);
            Need(home.Lost(),"prize survived loss");
            Until(()=>home.wreck<=25,152);
            // This hull is eligible to relaunch for its new owner, never for its former crew.
            Restricted(ui,game);
            Act(successor,"relaunch");
            Need(Me.ship==successor.ship && Me.exiled && home.id!=Me.ship,"exiles lost across replacement");
        }
        WaitForService(8,W.frame-captured);
        if(capacity) {
            Need(original.ship==Me.ship && original.relief && !original.exiled,"wrong relief crew after rescue");
            mate.Request(new Passage { name="Dawn",join=Me.ship,resume=ticket });
            Need(Mate==original && mate.Resume!=ticket && !Mate.relief && !Mate.bot,"officer did not resume original hand");
        }
        var skiff=game.Vessel;
        Need(skiff!=home && skiff.id!=home.id && skiff.design==home.design && skiff.mode==Mode.Sailing && skiff.leader==0 && W.ships.Count==ships+(capacity?0:1),"wrong rescue hull");
        Need(capacity || sinkPrize ? W.Find(home.id)==null : W.Captain(home.id)==successor,"old prize after rescue");
        if(!capacity) Need(W.Captain(successor.ship)==successor && successor.ship!=skiff.id,"exiles reclaimed occupied hull");
        Need(roster.Count(h=>h.rank==1)==2 && Mate.rank==1 && Me.rank==2,"crew rank restoration");
        Returned(skiff,Me);
        PilotAgain(skiff);
    }

    void Wreck() {
        ui.Press("deck");
        Until(()=>Me.hp==0,1600);
        W.Hit(home,Area.Hull,101);
        Need(home.Lost() && Me.hp==0,"lost during medbay");
        Restricted(ui,game,wreck:true);
        Until(()=>home.wreck<=25,152);
        Need(Me.hp==0 && game.Vessel==home,"premature replacement");
        ui.Press("primary"); // Crew relaunch is the exception to the downed-hand block.
        Need(game.Vessel!=home && !game.Vessel.Lost(),"downed captain stranded after loss");
        Returned(game.Vessel,Me);
        PilotAgain(game.Vessel);
    }
}