using System;
using Solar;

// Reuse Flotilla's loopback-only Wire transport. Every drop closes a real TCP client.
static partial class Program {
    internal static void Need(bool ok,string why) {
        if(!ok)throw new InvalidOperationException(why);
    }
    static void Advance(Loopback net,int ticks) {
        for(int i=0;i<ticks;i++) {
            net.Host.Tick();
            if(net.Host.State.frame%3==0)net.Poll();
        }
    }
    static void Send(Loopback net,Guest g,string op,int n=0,float x=0,float z=0) {
        bool received=false;
        void Observe(int peer,byte[] packet) {
            if(peer==g.Socket.PeerId&&packet[0]==Codec.Run)received=true;
        }
        net.Server.Message+=Observe;
        Need(g.Game.Input(new Order{op=op,n=n,x=x,z=z}),"submit "+op);
        net.Await(()=>received,"host apply "+op);
        net.Server.Message-=Observe;
    }
    static Guest Resume(Loopback net,Guest gone) {
        var back=net.Join(gone.Name,0,gone.Game.Resume);
        Need(back.Game.Id==gone.Game.Id&&back.Game.Resume!=gone.Game.Resume,"lost identity or reused ticket");
        return back;
    }
    static void FreshInput() {
        using var net=new Loopback();
        var gone=net.Join("Helm",0);var w=net.Host.State;var hand=w.Player(gone.Game.Id);
        net.Close(gone);Advance(net,600);
        Need(hand.bot&&hand.axes.x<-.9f&&hand.until>w.frame,"no active caretaker turn");
        var back=Resume(net,gone);var ship=back.Game.Vessel;
        Need(!ship.ai&&hand.axes.Length()==0&&hand.until<=w.frame,"caretaker input still armed");
        Send(net,back,"move",x:1,z:1);
        for(int i=0;i<4;i++)net.Sync();
        Need(V.Dot(ship.Right(),back.Game.Vessel.f)>.3f&&back.Game.Vessel.throttle>ship.throttle,
            "fresh helm input lost before expiry");
    }
    static void SuccessorInput() {
        using var net=new Loopback();
        var gone=net.Join("First",0);var mate=net.Join("Second",gone.Game.Vessel.id);
        net.Close(gone);net.Sync();
        Need(mate.Game.Self.rank==2,"no live successor");
        Send(net,mate,"move",x:1);
        var before=mate.Game.Vessel;var back=Resume(net,gone);
        for(int i=0;i<4;i++)net.Sync();
        Need(back.Game.Self.rank<2&&V.Dot(before.Right(),back.Game.Vessel.f)>.3f,
            "returning officer stole or cancelled live helm");
    }
    static int Main() {
        int failed=0;
        void Run(string name,Action test) {
            try { test();Console.WriteLine("PASS "+name); }
            catch(Exception e) { failed++;Console.WriteLine("FAIL "+name+": "+e.Message); }
        }
        Run("fresh-input-through-watch",FreshInput);
        Run("successor-input-through-rejoin",SuccessorInput);
        Run("loyal-succession-while-rebel-away",MidMutiny);
        Run("coalition-won-while-away",Overthrow);
        Run("fallen-while-away",Defeated);
        Run("wreck-while-away",()=>VesselLoss(false));
        Run("relaunch-while-away",()=>VesselLoss(true));
        Run("recruited-while-away",()=>AfterCapture(true));
        Run("rescued-while-away",()=>AfterCapture(false));
        Run("expired-rebel-berth",TicketExpiry);
        Run("service-once-then-return",Service);
        Run("release-cancels-service",()=>CancelService(true));
        Run("retask-cancels-service",()=>CancelService(false));
        Run("human-helm-and-live-orders",ActiveCaptain);
        Run("wait-for-away-crew",AwayCrew);
        return failed==0?0:1;
    }
}
