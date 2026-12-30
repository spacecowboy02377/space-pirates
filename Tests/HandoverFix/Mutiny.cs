using Solar;

static partial class Program {
    static (Guest captain,Guest loyal,Guest rebel) Mutiny(Loopback net) {
        var captain=net.Join("Captain",0);int ship=captain.Game.Vessel.id;
        var rebel=net.Join("Officer",ship);var loyal=net.Join("Mate",ship);
        Send(net,rebel,"mutiny");net.Sync();
        Need(rebel.Game.Self.rebel,"no declaration");
        net.Close(rebel);
        return (captain,loyal,rebel);
    }
    static void MidMutiny() {
        using var net=new Loopback();var (captain,loyal,rebel)=Mutiny(net);
        net.Close(captain);Advance(net,240);
        var back=Resume(net,rebel).Game;
        Need(back.State.Captain(back.Self.ship).id==loyal.Game.Id&&back.Self.rebel&&back.Self.kills==0,
            "normal succession pardoned a rebel or handed command to its bot");
        Need(back.State.Player(loyal.Game.Id).hp==240,"absent hand attacked the crew");
    }
    static void Overthrow() {
        using var net=new Loopback();var (captain,other,rebel)=Mutiny(net);
        Send(net,captain,"room",(int)Room.Cabin);Send(net,other,"mutiny");
        for(int i=0;i<6;i++) {
            Send(net,other,"strike",captain.Game.Id);Advance(net,26);
        }
        var back=Resume(net,rebel).Game;
        Need(back.State.Captain(back.Self.ship).id==other.Game.Id&&!back.Self.rebel,
            "ticket revived a resolved mutiny");
        Need(back.State.Player(other.Game.Id).hp==240,"absent hand fought its own coalition");
    }
    static void Defeated() {
        using var net=new Loopback();var (captain,_,rebel)=Mutiny(net);
        var w=net.Host.State;var reserved=w.people.Find(h=>h.ship==captain.Game.Vessel.id&&h.relief);
        Send(net,captain,"room",(int)Room.Cabin);
        for(int i=0;i<3;i++) {
            Send(net,captain,"strike",reserved.id);Advance(net,26);
        }
        Need(reserved.hp==0,"disconnect shielded mutineer from loyalists");
        Advance(net,340);
        var back=Resume(net,rebel).Game;
        Need(!back.Self.rebel&&back.Self.hp==back.Self.MaxHealth(),"death did not end mutiny for this hand");
    }
    static void VesselLoss(bool relaunch) {
        using var net=new Loopback();var (captain,_,rebel)=Mutiny(net);
        var w=net.Host.State;var ship=w.Find(captain.Game.Vessel.id);
        Advance(net,186);w.Hit(ship,Area.Hull,150,net.Host.Vessel.id);
        Need(ship.Lost(),"expected a wreck");
        if(relaunch) { Advance(net,165);Send(net,captain,"relaunch"); }
        var back=Resume(net,rebel).Game;
        Need((back.Self.ship!=ship.id)==relaunch&&!back.Self.rebel,"pledge survived vessel loss");
    }
    static void AfterCapture(bool accept) {
        using var net=new Loopback();var (captain,_,rebel)=Mutiny(net);
        var host=net.Host;var target=host.State.Find(captain.Game.Vessel.id);
        target.p=host.Vessel.p+host.Vessel.Right()*38;target.protection=0;
        host.State.Hit(target,Area.Drive,42,host.Vessel.id);
        Need(host.Input(new Order{op="board",n=target.id}),"board mutinous ship");
        Send(net,captain,"yield");
        Need(host.Input(new Order{op=accept?"accept":"execute",n=target.id}),"settle prize");
        if(!accept)Advance(net,250);
        var back=Resume(net,rebel).Game;
        Need(back.Self.ship!=target.id&&(back.Self.ship==host.Vessel.id)==accept&&
            back.Self.hp>0&&!back.Self.exiled&&!back.Self.rebel,"ticket carried mutiny to a new crew");
    }
    static void TicketExpiry() {
        using var net=new Loopback();var (captain,_,rebel)=Mutiny(net);
        int ship=captain.Game.Vessel.id;
        Advance(net,2701);
        var fresh=net.Join("New",ship,rebel.Game.Resume).Game;
        Need(fresh.Id!=rebel.Game.Id&&!fresh.Self.rebel&&fresh.Self.rank==1&&fresh.State.Count(ship)==3,
            "expired ticket kept a hostile berth or transferred identity");
    }
}
