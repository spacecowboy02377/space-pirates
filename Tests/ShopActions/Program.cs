using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Solar;

// Shared panel contract. Peers are synchronous callbacks in this process; no transport or saves.
static class ShopActions {
    const string Earn="earn|wage|sign.on|starter|income|share|port pay";
    const string Short="short|need|not enough|insufficient|afford|missing|more cr";
    const string Full="max|fitted|limit|installed|highest|fully";
    const string Rank="officer|captain";
    static readonly List<(string reason,string example)> issues=new List<(string,string)>();
    static int accepted,refused;
    static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static void Expect(bool ok,string why,string example=""){if(!ok)issues.Add((why,example));}
    static bool Mentions(string text,string reason)=>Regex.IsMatch(text??"",reason,RegexOptions.IgnoreCase);

    sealed class Table {
        public readonly GameSession host=new GameSession();
        readonly Dictionary<int,GameSession> peers=new Dictionary<int,GameSession>();
        public Table(int cash=250){
            host.Begin(new Passage{design=2,crew=4,name="Port"},cash==250?null:new Ledger{design=2,credits=cash});
            host.Send=(id,bytes)=>peers[id].Receive(0,bytes);
        }
        public GameSession Join(int peer,int ship){
            var g=peers[peer]=new GameSession();g.Send=(_,bytes)=>host.Receive(peer,bytes);
            g.Request(new Passage{design=2,crew=4,name="Hand"+peer,join=ship});
            Require(g.Self!=null,"join: "+g.Notice);return g;
        }
        public void Tick(int frames=3){while(frames-->0)host.Tick();}
        public void Visit(GameSession g,Instruments ui,int stall){
            ui.Press("market");Tick();
            Require(g.Self.room==Room.Market&&World.Vendor(g.Self)==-1,$"{g.Self.name} market entrance: {g.Notice}");
            Require(!ui.View().items.Any(c=>c.key.StartsWith("buy:")||c.key.StartsWith("quest:")),"remote offer");
            for(int i=0;i<3;i++){g.Input(new Order{op="move",x=stall-1,z=1});Tick(12);}
            ui.Press("use");Require(World.Vendor(g.Self)==stall&&ui.View().tab==6,"walk to stall "+stall);
        }
        public void Buy(GameSession g,Instruments ui,int item,string block=null){
            var h=g.Self;var s=g.Vessel;int level=World.Level(h,s,item),cash=h.credits,notice=g.NoticeId;
            string key="buy:"+item,name=World.Goods[item],tag=$"{h.name} {name} L{level} {cash}cr";
            bool allowed=block==null;
            // Funding is deliberately independent of the tier cap and excludes all personal gear.
            bool funded=item<4&&(allowed||block==Full);
            var owner=host.State.Player(g.Id);var hull=host.State.Find(owner.ship);
            Require(World.CanFundRefit(g.State,h,s,item)==funded&&World.CanFundRefit(host.State,owner,hull,item)==funded,tag+" funding");
            var rows=ui.View().items;var row=rows.SingleOrDefault(r=>r.text.Contains(name));
            Expect(allowed?row?.key==key:!rows.Any(r=>r.key==key)&&string.IsNullOrEmpty(row?.key),
                allowed?"missing offer":"enabled despite refusal",$"{tag} [{row?.sub}]");
            if(!allowed&&row!=null)Expect(Mentions(row.text.Replace(name,"")+" "+row.sub,block),"unclear row",$"{tag} [{row.sub}]");
            // Replay even a disabled key: a stale click must be harmless and explain the refusal.
            ui.Press(key);Tick();
            int balance=cash-(allowed?World.Prices[item]:0),tier=level+(allowed?1:0);
            Require(owner.credits==balance&&World.Level(owner,hull,item)==tier&&g.Self.credits==balance&&World.Level(g.Self,g.Vessel,item)==tier,tag+" transaction");
            if(allowed){accepted++;Require(g.NoticeId==notice,tag+" spurious denial");}
            else {refused++;Expect(g.NoticeId>notice&&Mentions(g.Notice,block),"unclear denial",tag+" ["+(g.NoticeId>notice?g.Notice:"none")+"]");}
        }
    }

    static void Voyage(){
        var t=new Table();var cap=t.host;var helm=new Instruments(cap);
        helm.Press("dock");t.Visit(cap,helm,0);t.Buy(cap,helm,0);t.Buy(cap,helm,1,Short);
        var crew=t.Join(4,cap.Vessel.id);var ui=new Instruments(crew);
        t.Visit(crew,ui,0);t.Buy(crew,ui,3,Earn);
        t.Visit(crew,ui,1);t.Buy(crew,ui,4);Require(cap.Self.kit==0,"kit crossed wallets");
        t.Visit(crew,ui,0);t.Buy(crew,ui,3,Earn);
        t.Visit(crew,ui,2);Require(ui.View().items.Any(r=>r.key=="quest:1"),"iron not offered");
        ui.Press("quest:1");t.Tick();Require(crew.Self.contract==1,"iron not signed");
        var keys=ui.View().items.Where(r=>r.key.StartsWith("quest:")).Select(r=>r.key).ToArray();
        Expect(keys.Length==0,"active contract still offers "+string.Join(",",keys));
        int n=crew.NoticeId;ui.Press("quest:2");t.Tick();
        Require(crew.Self.contract==1&&crew.NoticeId>n&&Mentions(crew.Notice,"contract|finish|pending"),"contract overwritten or silent");
        helm.Press("dock");var iron=cap.State.nodes.First(d=>!d.gold);
        helm.Press("target:"+iron.id);helm.Press("course");t.Tick(30*30);
        ui.Press("target:"+iron.id);ui.Press("mine");t.Tick(30*iron.duration);
        Require(crew.Self.progress==1&&crew.Self.credits==165&&cap.Vessel.cargo==iron.worth,"unbanked iron");
        helm.Press("home");t.Tick(30*30);helm.Press("dock");t.Tick();
        Require(crew.Self.contract==0&&crew.Self.credits==165+175+iron.worth/2,"docked payout");
        t.Visit(crew,ui,0);int paid=crew.Self.credits;t.Buy(crew,ui,3);t.Buy(crew,ui,1,Earn);
        t.Visit(crew,ui,2);Expect(ui.View().items.Any(r=>r.key=="quest:2"),"paid contract still blocks offers");
        Console.WriteLine($"Crew: 250 -> suit 165 -> iron + contract {paid} -> coils {crew.Self.credits}; plates refused (reserved pay)");
    }
    static void Limits(){
        var t=new Table(10000);var g=t.host;var ui=new Instruments(g);ui.Press("dock");
        for(int i=0;i<World.Goods.Length;i++){
            if(i==0||i==4)t.Visit(g,ui,i==0?0:1);
            for(int j=0;j<(i==0?1:3);j++)t.Buy(g,ui,i);
            t.Buy(g,ui,i,Full);
        }
    }
    static void Succession(){
        var t=new Table();var cap=t.Join(1,0);var helm=new Instruments(cap);int ship=cap.Vessel.id;
        helm.Press("home");t.Tick(30*30);helm.Press("dock");t.Tick();
        var first=t.Join(2,ship);var officer=new Instruments(first);
        t.Visit(first,officer,0);t.Buy(first,officer,1);t.Buy(first,officer,2);
        t.Visit(cap,helm,0);t.Buy(cap,helm,1);
        var mate=t.Join(3,ship);var armour=new Instruments(mate);
        Require(mate.Self.rank==1,"need officer");t.Visit(mate,armour,1);t.Buy(mate,armour,6);
        var hand=t.Join(4,ship);var ui=new Instruments(hand);
        Require(hand.Self.rank==0,"need deckhand");t.Visit(hand,ui,1);t.Buy(hand,ui,6,Rank);
        foreach(int id in new[]{2,3,1})t.host.Disconnect(id);t.Tick();
        Require(hand.Self.rank==2,"handover");t.Visit(hand,ui,0);t.Buy(hand,ui,1,Earn);
        t.Visit(hand,ui,1);t.Buy(hand,ui,6);t.Buy(hand,ui,6);t.Buy(hand,ui,6,Short);
    }
    static int Main(){
        foreach(Action test in new Action[]{Voyage,Limits,Succession}){
            try{test();}catch(Exception e){issues.Add((test.Method.Name,e.Message));}
        }
        foreach(var group in issues.GroupBy(i=>i.reason))Console.WriteLine($"FAIL x{group.Count()} {group.Key}  {group.First().example}".Trim());
        Console.WriteLine($"Purchases: {accepted} accepted, {refused} refused; {issues.Count} contract failures");
        return issues.Count==0?0:1;
    }
}
