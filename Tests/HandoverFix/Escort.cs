using Solar;

static partial class Program {
    static void Command(Loopback net,Ship prize,int destination) {
        Need(net.Host.Input(new Order{op="command",n=prize.id,m=destination}),"fleet command denied");
    }
    static (Ship prize,Guest officer) ReturnOrder(Loopback net) {
        var host=net.Host;var w=host.State;var flag=host.Vessel;
        var officer=net.Join("Officer",flag.id);var rival=net.Join("Trader",0);
        var prize=w.Find(rival.Game.Vessel.id);
        prize.p=flag.p+flag.Right()*38;prize.protection=0;
        w.Hit(prize,Area.Drive,42,flag.id);
        Need(host.Input(new Order{op="board",n=prize.id}),"board prize");
        Send(net,rival,"yield");
        Need(host.Input(new Order{op="accept",n=prize.id})&&
             host.Input(new Order{op="appoint",n=prize.id,m=officer.Game.Id}),"commission escort");
        net.Sync();Need(officer.Game.Self.rank==2&&officer.Game.Vessel.id==prize.id,"no prize captain");
        net.Close(rival);net.Close(officer);
        prize.ammo=0;prize.air=70;prize.flares=2;
        Command(net,prize,-1);Advance(net,60);
        Need(prize.ai&&prize.order==-1&&prize.nav==-1&&prize.combat>0&&prize.ammo==0&&!prize.docked,
            "lost home order or serviced in combat");
        return (prize,officer);
    }
    static void Service() {
        using var net=new Loopback();var (ship,officer)=ReturnOrder(net);
        Advance(net,930);
        Need(ship.ammo==70&&ship.air==100&&ship.flares==6&&ship.protection>0&&!ship.docked&&
            ship.order==0&&ship.nav==0&&ship.leader==net.Host.Vessel.id,"no complete dock and cast-off");
        ship.ammo=69;Advance(net,210);
        Need(ship.ammo==69&&ship.protection==0,"repeated service without new order");
        var back=Resume(net,officer);var start=back.Game.Vessel;
        Send(net,back,"move",x:1);Advance(net,9);net.Sync();
        Need(!back.Game.Vessel.ai&&V.Dot(start.Right(),back.Game.Vessel.f)>.3f,"helm not free after service");
    }
    static void CancelService(bool release) {
        using var net=new Loopback();var (ship,_)=ReturnOrder(net);
        int replacement=release?0:net.Host.Vessel.id;
        Command(net,ship,replacement);Advance(net,1020);
        Need(ship.combat==0&&ship.order==replacement&&ship.nav==replacement&&ship.ammo==0&&ship.flares==2,
            "stale service overrode a later command");
    }
    static void ActiveCaptain() {
        using var net=new Loopback();var (ship,officer)=ReturnOrder(net);
        var back=Resume(net,officer);
        Need(!back.Game.Vessel.ai&&back.Game.Vessel.order==-1,"missing standing order on resume");
        Advance(net,1020);
        Need(ship.order==0&&ship.nav==0&&ship.ammo==0&&!ship.docked,"automatic service on human watch");
        int route=net.Host.State.nodes[3].id;Command(net,ship,route);
        net.Close(back);Advance(net,12);back=Resume(net,back);
        Send(net,back,"move",x:1);net.Sync();
        Need(back.Game.Vessel.nav==route&&back.Game.Vessel.order==route,"resuming evaded flagship order");
        Command(net,ship,0);Send(net,back,"move",x:1);net.Sync();
        Need(net.Host.State.Player(back.Game.Id).axes.x==1&&ship.nav==0,"release left helm locked");
    }
    static void AwayCrew() {
        using var net=new Loopback();var (ship,_)=ReturnOrder(net);var w=net.Host.State;
        var target=w.Launch(101,"Disabled",5,3);target.p=ship.p+ship.Right()*38;
        w.Enlist(102,"One",target.id);w.Enlist(103,"Two",target.id);
        w.Hit(target,Area.Drive,42,ship.id);
        int crew=w.people.Find(h=>h.ship==ship.id&&h.rank==1).id;
        Need(w.Act(crew,new Order{op="board",n=target.id})&&w.Act(crew,new Order{op="room",n=(int)Room.Cabin}),"away team");
        Advance(net,1020);
        Need(ship.combat==0&&ship.ammo==0&&ship.order==-1&&w.Player(crew).aboard==target.id,
            "service ignored absent crew");
        Need(w.Act(crew,new Order{op="return"}),"crew return");Advance(net,6);
        Need(ship.ammo==70&&ship.order==0&&!ship.docked,"service did not retry after crew returned");
    }
}
