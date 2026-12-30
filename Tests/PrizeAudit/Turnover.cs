using System.Linq;
using Solar;

static partial class Audit {
    // In-memory GameSession pair: use the normal join and host disconnect paths, no sockets or saves.
    static GameSession Join(GameSession host,int peer,int ship=0) {
        var client=new GameSession(); var forward=host.Send;
        host.Send=(to,bytes)=>{ if(to==peer) client.Receive(0,bytes); else forward?.Invoke(to,bytes); };
        client.Send=(_,bytes)=>host.Receive(peer,bytes);
        client.Request(new Passage {name="Peer"+peer,design=10,crew=3,join=ship});
        Setup(client.Self!=null,"peer join failed: "+client.Notice);
        return client;
    }
    static void Turnover() {
        Test("mutiny-by-combat",()=>{
            var w=new World(); var a=w.Launch(1,"Flag",2,3);
            w.Enlist(2,"Rebel",a.id); w.Enlist(3,"Second",a.id);
            Do(w,2,"room",(int)Room.Deck); // rebels must reach the helm deck first
            Check(!Try(w,2,"strike",1,k:1),"officer shot captain without declaring");
            Do(w,2,"mutiny"); Do(w,3,"mutiny");
            for(int i=0;i<9 && w.Player(1).hp>0;i++) { Do(w,2,"strike",1,k:1); Ticks(w,22); }
            Check(w.Captain(a.id)?.id==2 && w.Player(1).hp==0 && w.Player(1).rank==0 && w.people.All(p=>!p.rebel),"wrong mutiny outcome");
            Ticks(w,12*30);
            Check(w.Player(1).hp==w.Player(1).MaxHealth() && !Try(w,1,"room",(int)Room.Helm) && Try(w,2,"course",-1),"former captain retained authority or failed to recover");
        });
        Test("rebel-succession",()=>{
            var host=new GameSession(); host.Begin(new Passage {name="Flag",design=2,crew=3});
            var captain=Join(host,10); int vessel=captain.Self.ship;
            var rebel=Join(host,11,vessel); var loyal=Join(host,12,vessel);
            rebel.Input(new Order {op="mutiny"}); var w=host.State;
            Setup(w.Player(rebel.Id).rebel && w.Player(loyal.Id).rank==1,"need one rebel and one loyal officer");
            host.Disconnect(10); var next=w.Captain(vessel);
            Check(next?.id==loyal.Id,$"disconnect promoted {next?.name} instead of {loyal.Self.name}; rebel kills={w.Player(rebel.Id).kills}, rebel now captain={next?.id==rebel.Id}");
        });
        Test("dead-succession",()=>{
            var w=new World(); var a=w.Launch(2,"Captain",10,3);
            var lost=w.Enlist(3,"Fallen",a.id); var loyal=w.Enlist(4,"Living",a.id);
            Do(w,lost.id,"room",(int)Room.Deck); Ticks(w,37*30);
            Setup(lost.hp==0 && loyal.hp>0,"need one deceased and one living officer");
            w.Leave(2); var next=w.Captain(a.id);
            Check(next==loyal && Try(w,loyal.id,"course",-1),$"captain={next?.name}, HP={next?.hp}, respawn={next?.respawn:F1}s despite living officer");
        });
        Test("newcomer-dead-berth",()=>{
            var w=new World(); var a=w.Launch(1,"Captain",2,3);
            w.Enlist(2,"Departing",a.id); Do(w,2,"room",(int)Room.Deck); Ticks(w,37*30);
            Setup(w.Player(2).hp==0 && w.people.Any(p=>p.bot && p.hp>0),"one dead and one available officer");
            w.Leave(2);
            var fresh=w.Enlist(3,"New arrival",a.id);
            Check(fresh!=null && fresh.hp>0,$"new hand entered medbay with {fresh?.respawn:F1}s left despite a free living berth");
        });
        Test("newcomer-wallet",()=>{
            var host=new GameSession(); host.Begin(new Passage {name="Flag",design=2,crew=3});
            var w=host.State; var a=host.Vessel; var b=Nearby(w,a,90);
            int start=host.Self.credits;
            Surrender(w,a,b); Do(w,1,"execute",b.id); int loot=a.cargo;
            Ticks(w,33*30); Do(w,1,"dock");
            Setup(loot>0 && host.Self.credits==start+loot && a.cargo==0,"need one paid human and an empty hold");
            var mate=Join(host,10,a.id); var other=Join(host,11,a.id);
            Check(mate.Self.credits==start && other.Self.credits==start,$"one {loot} payout: captain {host.Self.credits}, two late arrivals {mate.Self.credits} and {other.Self.credits} (start {start})");
        });
        Test("vacated-wallet",()=>{
            var host=new GameSession(); host.Begin(new Passage {name="Flag",design=2,crew=3}); var w=host.State;
            var old=Join(host,10,host.Vessel.id); int start=old.Self.credits;
            Do(w,1,"dock"); Do(w,old.Id,"room",(int)Room.Market);
            Setup(w.Act(old.Id,new Order {op="move",z=1}),"market movement"); Ticks(w,12); Do(w,old.Id,"buy",4);
            host.Disconnect(10); var fresh=Join(host,11,host.Vessel.id);
            Check(fresh.Self.kit==0 && fresh.Self.credits==start,$"unrelated new player received departed officer's kit={fresh.Self.kit}, credits={fresh.Self.credits}, start={start}");
        });
    }
}
