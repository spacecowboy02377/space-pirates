using Solar;

static partial class Trade {
    // The transport is in-memory only. Commands, rejections and compressed snapshots use GameSession.
    sealed class Match {
        public readonly GameSession host=new();
        readonly Dictionary<int,GameSession> clients=new();
        public Match() {
            host.Begin(new Passage{design=2,crew=4,name="Host"});
            host.Send=(peer,packet)=>clients[peer].Receive(0,packet);
        }
        public GameSession Join(int peer,int join) {
            var g=new GameSession(); clients.Add(peer,g);
            g.Send=(_,packet)=>host.Receive(peer,packet);
            g.Request(new Passage{design=10,crew=3,join=join,name="Player"+peer});
            Setup(g.Self!=null,"join denied: "+g.Notice);
            return g;
        }
        public void Leave(int peer) { host.Disconnect(peer); clients.Remove(peer); }
        public void Advance(int frames) { while(frames-->0) host.Tick(); }
    }
    static (Match match,GameSession mate) DeckhandAtArmourer() {
        var m=new Match(); m.Join(10,-1); m.Join(11,-1); var guest=m.Join(12,-1);
        Setup(guest.Self.rank==0 && m.host.Input(new Order{op="dock"}),"need a docked deckhand");
        m.Advance(3); guest.Input(new Order{op="room",n=(int)Room.Market}); guest.Input(new Order{op="move",z=1}); m.Advance(12);
        Setup(World.Vendor(guest.Self)==1,"armourer not reached");
        return (m,guest);
    }
    static void Peers() {
        Test("fresh-berth-shipwright-funding",()=>{
            // Isolate the value of admissions to a docked, private crew; no real transport or profile.
            var m=new Match(); var g=m.host;
            Setup(g.Input(new Order{op="dock"}),"cannot dock host");
            int spent=0,visits=0;
            foreach(var basket in new[]{new[]{0},new[]{1,1},new[]{1,2},new[]{2},new[]{2},new[]{3},new[]{3},new[]{3}}) {
                var hand=m.Join(20,-1);
                hand.Input(new Order{op="room",n=(int)Room.Market}); hand.Input(new Order{op="move",z=1}); m.Advance(12);
                for(int i=0;i<3;i++) { hand.Input(new Order{op="move",x=-1}); m.Advance(12); }
                Setup(World.Vendor(hand.Self)==0,"visitor missed shipwright");
                foreach(int item in basket) hand.Input(new Order{op="buy",n=item});
                m.Advance(3); spent+=250-hand.Self.credits; visits++;
                m.Leave(20);
            }
            var s=g.Vessel; bool max=s.crawl && s.plates==3 && s.rig==3 && s.level==3;
            Console.WriteLine($"  {visits} fresh admissions to one docked ship: spent={spent}, max hull={max}, host credits={g.Self.credits}");
            Check(g.Self.credits==250 && s.docked && s.cargo+s.gold==0 && g.Connections==0 && g.State.people.All(h=>h.credits>=0),"visiting crew debited host or bypassed wallet checks");
            Check(!max,$"one guest at a time signing on fresh bought every hull upgrade ({spent} cr) without a voyage");
        });
        Test("remote-buyer-rank-and-wallet",()=>{
            var (m,guest)=DeckhandAtArmourer(); var ui=new Instruments(guest); int notices=guest.NoticeId;
            ui.Press("buy:6"); m.Advance(3);
            Check(guest.NoticeId>notices && guest.Self.credits==250 && guest.Self.gun==0,"deckhand bought an officer sidearm");
            ui.Press("buy:4"); m.Advance(3); var authoritative=m.host.State.Player(guest.Id);
            Check(guest.Self.credits==250-85 && guest.Self.kit==1 && authoritative.credits==guest.Self.credits && authoritative.kit==1 && m.host.Self.credits==250 && m.host.Self.kit==0,"shop debited the wrong hand or snapshot drifted");
            m.Leave(12); var replacement=m.Join(13,-1);
            Check(replacement.Self.kit==0 && replacement.Self.credits==250 && replacement.Self.contract==0,"unrelated arrival inherited an old wallet");
        });
        Test("remote-miner-has-exclusive-claim",()=>{
            var m=new Match(); var g=m.Join(8,0); var host=m.host; var n=host.State.nodes[0]; var rival=host.State.Find(g.Self.ship);
            host.Vessel.p=n.p; rival.p=n.p+host.Vessel.Right()*38; m.Advance(3);
            var helm=new Instruments(g); helm.Press("ore"); helm.Press("mine");
            Check(n.owner==rival.id && !host.Input(new Order{op="mine",n=n.id}),"host overrode a guest's live claim");
            m.Advance(150); var hud=helm.View();
            Check(hud.activity=="Extract iron" && Math.Abs(hud.fraction-.5f)<.001f && g.State.nodes.Single(x=>x.id==n.id).owner==rival.id,"guest saw wrong extraction or progress");
            m.Advance(150); Check(g.Vessel.cargo==n.worth && rival.cargo==n.worth && host.Vessel.cargo==0 && g.Self.credits==250 && g.Self.mine==0,"host and guest cargo disagree");
            helm.Press("home"); m.Advance(30*30); helm.Press("dock"); m.Advance(3);
            Check(g.Vessel.docked && g.Self.credits==250+n.worth && host.Self.credits==250 && g.Vessel.cargo==0,"guest banked into wrong wallet");
        });
        Test("armourer-discloses-rank-gate",()=>{
            var (_,guest)=DeckhandAtArmourer(); var ui=new Instruments(guest); ui.Press("use");
            var view=ui.View(); Setup(view.items.Any(x=>x.key=="buy:4"),"armourer not visible");
            var listing=view.items.FirstOrDefault(x=>x.key=="buy:6");
            bool offered=listing!=null && listing.sub==World.Prices[6]+" cr" && listing.tone==0;
            int before=guest.NoticeId; ui.Press("buy:6");
            Check(!offered || guest.NoticeId==before,
                $"deckhand sees a live {listing?.key} '{listing?.text}' for {listing?.sub}, but host refuses the sale even with {guest.Self.credits} cr");
        });
    }
}
