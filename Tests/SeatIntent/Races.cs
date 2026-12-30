using System;
using System.Linq;
using System.Text.Json.Nodes;
using Solar;

static partial class Probe {
    static void Mount(Pair p,Room role,int slot){p.Act("room",(int)role,slot);p.Sync();}
    static void Blocked(Room from,Room to){
        var p=new Pair();int slot=from==Room.Helm?0:3;
        Mount(p,from,slot);
        p.holdUp=p.holdDown=true;
        p.Press(to==Room.Gun?"gun:1":"look:1");p.Press("F");p.Press("primary");p.Press("use");
        var winner=p.Fill(to,1); // Another human wins after this guest saw the empty post.
        while(p.Uplink.Count>0)p.Up();
        Need(p.Downlink.Count>0&&p.Downlink[0][0]==Codec.Denied,"host did not refuse contested claim");
        Need(p.H.room==from&&p.H.slot==slot&&winner.room==to&&winner.slot==1,"wrong seat after rejected transition");
        p.NoCombat();Need(!p.Sent.Any(o=>o.op=="special"||o.op=="focus"||o.op=="room"&&o.n==0),"submitted a fallback from origin");
        while(p.Downlink.Count>0)p.Down();
        p.Press("F");p.Press("primary");p.Press("use");Need(p.Uplink.Count==0,"denial fell back to the previous station");
        p.holdUp=p.holdDown=false;p.Sync();Need(p.UI.kind==0,"refused ammunition preview persisted");
        Need(p.W.Act(winner.id,new Order{op="room",n=0}),"release contested seat");
        p.Step(15);Need(p.H.room==from&&p.H.slot==slot,"deferred auto-grant");p.NoCombat();
    }
    static void Stale(string how){
        var p=new Pair();Mount(p,Room.Gun,1);p.holdUp=true;
        p.Press(how=="exit"?"use":"primary");
        if(how=="slot")p.Act("room",3,3);
        else {p.Act("room",4,1);if(how=="aba")p.Act("room",3,1);}
        var room=p.H.room;int slot=p.H.slot,notice=p.Guest.NoticeId;
        p.Up();p.NoCombat();Need(p.H.room==room&&p.H.slot==slot&&p.Guest.NoticeId>notice,"stale action not explicitly rejected");
    }
    static void CastOff(){
        var p=new Pair();p.S.p=Orbit.Port();p.Sync();
        p.Press("dock");Need(p.S.docked&&p.UI.tab==0,"premature dock UI or no dock");
        p.Sync();Need(p.UI.tab==6,"dock never opened Trade");
        p.Press("market");p.Sync();Need(p.H.room==Room.Market&&p.UI.tab==6,"market visit");
        p.Press("cabin");p.Sync();Need(p.H.room==Room.Cabin&&p.UI.tab==0,"Trade persisted after leaving market");
        p.Press("market");p.Sync();Need(p.UI.tab==6,"return to market");
        p.Press("dock");Need(!p.S.docked&&p.UI.tab==6,"cast-off staged incorrectly");
        p.Sync();Need(!p.Guest.Vessel.docked&&p.H.room==Room.Helm&&p.UI.tab==0,"Trade persisted at sea");
        p.Press("tab:6");p.Sync();Need(p.UI.tab==6,"explicit Trade tab closed repeatedly at sea");
    }
    static void Rejoin(){
        var p=new Pair();int id=p.Guest.Id;string ticket=p.Guest.Resume;
        p.Press("gun");p.Press("F");p.holdUp=true;p.Press("primary");
        Need(p.Uplink.Count==1,"missing captured shot");var stale=p.Uplink.Single();
        p.Host.Disconnect(p.peer);p.Guest.Disconnect(0);Need(p.UI==null,"view survived departure");
        p.Host.Receive(p.peer,stale);p.peer++;p.holdUp=false;
        p.Guest.Request(new Passage{name="Back",resume=ticket});
        Need(p.Guest.Id==id&&p.Guest.Resume!=ticket&&p.H.room==Room.Helm,"reconnect failed");
        Need(p.UI.kind==0&&p.UI.secondaryKey=="volley"&&p.UI.tab==0,"old request survived reconnect");
        p.Press("gun:1");p.Host.Receive(p.peer,stale);p.NoCombat();p.Sync();
        p.Press("primary");p.FireAt(1,0);
    }
    static partial void Negatives(){
        foreach(var from in new[]{Room.Helm,Room.Gun,Room.Lookout})foreach(var to in new[]{Room.Gun,Room.Lookout})
            Case("refused post "+from+" -> "+to,()=>Blocked(from,to));
        foreach(var how in new[]{"role","slot","aba","exit"})Case("stale "+how,()=>Stale(how));
        foreach(Room origin in new[]{Room.Gun,Room.Lookout})Case("pending E cannot dismount another role from "+origin,()=>{
            var p=new Pair();Mount(p,origin,1);bool watch=origin==Room.Gun;
            p.Press(watch?"look:1":"gun:1");int n=p.Sent.Count;p.Press("use");
            Need(p.Sent.Count==n&&p.H.room==(watch?Room.Lookout:Room.Gun),"old E dismounted a replacement");
            p.Sync();p.Press("use");Need(p.H.room==(watch?Room.Deck:Room.Cabin)&&p.Sent.Last().n==(int)Touch.Unmount,"fresh E ignored");
        });
        Case("synchronous refusal fences context edges",()=>{
            var p=new Pair();p.Fill(Room.Gun,1);p.Sync();p.Press("gun:1");
            Need(p.Guest.Notice.Contains("occupied"),"seat denial missing");p.Press("F");p.Press("primary");p.Press("use");
            Need(p.H.room==Room.Helm&&p.UI.kind==0,"refused changed loadout or seat");p.NoCombat();
            p.Sync();Need(p.UI.secondaryKey=="volley","ack did not rearm confirmed helm");p.Press("F");Need(p.S.focus==p.Rival.id,"fresh volley blocked");
        });
        Case("skip crewed seats in one pending broadside",()=>{
            var p=new Pair();var a=p.Fill(Room.Gun,1);var b=p.Fill(Room.Gun,5,202);p.Sync();
            foreach(var k in new[]{3,7,3,7}){p.Press("gun");Need(p.H.room==Room.Gun&&p.H.slot==k,"blocked battery rotation");}
            Need(a.slot==1&&b.slot==5&&a.room==Room.Gun&&b.room==Room.Gun,"stole a battery");p.Press("primary");p.FireAt(7,0);
        });
        Case("skip crewed lookouts while cycling",()=>{
            var p=new Pair();p.Fill(Room.Lookout,0);p.Fill(Room.Lookout,2,202);p.Sync();
            foreach(var k in new[]{1,3,1}){p.Press("look");Need(p.H.room==Room.Lookout&&p.H.slot==k,"blocked lookout rotation");}
            p.Press("F");Need(p.Rival.spot==14,"no mark following cycle");
        });
        Case("full broadside no fallback or requeue",()=>{
            var p=new Pair();foreach(int k in new[]{1,3,5,7})p.Fill(Room.Gun,k,210+k);p.Sync();
            p.Press("gun");p.Press("F");p.Press("primary");p.NoCombat();
            Need(p.Guest.Notice.Length>0&&p.H.room==Room.Helm,"saturation needs feedback");p.Sync();Need(p.UI.secondaryKey=="volley","stuck after full post");
        });
        Case("old secondary label is not a different post's command",()=>{
            var p=new Pair();p.Press("gun");string stale=p.UI.secondaryKey;p.Press("look");p.Press(stale);p.NoCombat();
            p.Press("F");Need(p.Rival.spot==14,"fresh lookout F not delivered");
        });
        Case("in-flight target change is not a substitution",()=>{
            var p=new Pair();p.Press("gun");p.Press("target:"+p.Other.id);p.Press("F");p.Press("primary");
            p.NoCombat();Need(p.UI.kind==0,"stale F after lock change");p.Sync();
            p.Press("primary");Need(p.W.shots.Single().target==p.Other.id,"fresh retarget did not fire");
        });
        Case("lost target at confirmation is never silently replaced",()=>{
            var p=new Pair();p.Press("gun");p.Rival.docked=true;p.Sync();p.Press("primary");
            p.NoCombat();Need(p.UI.locked!=p.Rival.id,"invalid lock remained armed");
        });
        Case("lookout F cannot mark an automatic substitute on acknowledgement",()=>{
            var p=new Pair(0);p.Press("look");p.Rival.docked=true;p.Sync();p.Press("F");p.NoCombat();
            p.Sync();p.Press("F");Need(p.Other.spot==14,"fresh mark never rearmed");
        });
        Case("acknowledgement at another post does not repurpose primary",()=>{
            var p=new Pair();p.Press("gun");p.Act("room",4,1);p.Sync();p.Press("primary");p.NoCombat();
            p.Sync();p.Press("primary");Need(p.W.shots.Single().kind==2,"fresh point defence blocked");
        });
        Case("target protected during transit",()=>{
            var p=new Pair();p.Press("look");p.holdUp=true;p.Press("F");p.Press("primary");p.Rival.protection=6;
            while(p.Uplink.Count>0)p.Up();p.NoCombat();Need(p.Guest.NoticeId>0,"authority did not revalidate");
        });
        foreach(int delay in new[]{0,3,6,9,10,30})Case("command age "+delay,()=>{
            var p=new Pair{holdUp=true};p.Press("gun");p.Press("primary");Need(p.Uplink.Count==2,"not a pair of serialized orders");
            p.Step(delay);p.Up();p.Up();
            if(delay<=9)p.FireAt(1,0);
            else{p.NoCombat();Need(p.H.room==Room.Helm&&p.Guest.NoticeId>0,"expired claim accepted");}
        });
        Case("last valid tick gets its next confirmation snapshot",()=>{
            var p=new Pair{holdUp=true};p.Press("gun");p.Press("F");p.Press("primary");
            p.Step(9);Need(p.Guest.Self.room==Room.Helm&&p.UI.kind==1,"claim expired at legal boundary");
            p.Up();p.Up();p.FireAt(1,1);p.holdUp=false;p.Sync();
            Need(p.UI.kind==1&&p.UI.secondaryKey=="round"&&p.Guest.Vessel.ammo==69,"valid round rolled back on next snapshot");
        });
        Case("old action expires even on the correct post",()=>{
            var p=new Pair();p.Press("gun");p.holdUp=true;p.Press("primary");p.Step(10);p.Up();p.NoCombat();
            Need(p.H.room==Room.Gun&&p.Guest.NoticeId>0,"expired fire accepted");
        });
        Case("abandoned click expires without submission or replay",()=>{
            var p=new Pair{holdUp=true};p.Press("gun");p.Press("F");Need(p.UI.kind==1,"no preview");
            p.Step(12);p.Press("primary");Need(p.Uplink.Count==1&&p.UI.kind==0,"key retained after expiry");
            p.Up();p.holdUp=false;p.Sync();p.NoCombat();Need(p.UI.secondaryKey=="volley","helm did not recover");
        });
        foreach(int delta in new[]{-4,1})Case("invalid input timestamp "+delta,()=>{
            var p=new Pair{holdUp=true};p.Press("gun");var claim=JsonNode.Parse(p.Uplink.Single().AsSpan(1));
            Need(claim["at"]!=null,"no stamp");claim["at"]["frame"]=p.W.frame+delta;
            p.Host.Receive(p.peer,Codec.Pack(Codec.Run,claim));Need(p.Guest.NoticeId>0&&p.H.room==Room.Helm,"invalid timestamp accepted");
        });
        Case("old use cannot patch a new breach",()=>{
            var p=new Pair(1);p.Press("cabin");p.holdUp=true;p.Press("use");
            var tear=p.W.Hit(p.S,Area.Hull,10,0,default(V));Need(tear!=null&&p.W.Nearby(p.H,p.S).type==Touch.Patch,"new breach missing");p.Up();
            Need(p.H.room==Room.Cabin&&p.H.job==0&&tear.worker==0&&p.Guest.NoticeId>0,"wrong walk-up interaction");
        });
        Case("real refusal: wrong arc",()=>{
            var p=new Pair();p.Press("gun:0");p.Press("primary");p.NoCombat();Need(p.H.room==Room.Gun&&p.Guest.NoticeId>0,"unearned shot");
        });
        Case("authority, not optimistic UI, opens and closes Trade",CastOff);
        Case("no shot or volley after denied dock",()=>{
            var p=new Pair();p.S.combat=8;p.Sync();p.Press("dock");p.Press("F");p.Press("primary");
            Need(!p.S.docked&&p.UI.tab==0&&p.Guest.NoticeId>0,"dock failed without explanation");p.NoCombat();
        });
        Case("no held action after in-flight denial",()=>{
            var p=new Pair{holdDown=true,holdUp=true};p.Step(3);p.Press("gun");p.Fill(Room.Gun,1);p.Up();
            p.Down();p.Down();p.holdUp=p.holdDown=false;p.Press("F");p.Press("primary");p.NoCombat();
            p.Sync();Need(p.UI.kind==0&&p.UI.secondaryKey=="volley","no recovery at authoritative snapshot");
        });
        Case("refused G never opens remote Trade",()=>{
            var p=new Pair(1);p.Press("market");Need(p.H.room==Room.Cabin&&p.Guest.NoticeId>0&&p.UI.tab==0,"phantom Trade");
        });
        Case("crew forced out of Trade when host casts off",()=>{
            var p=new Pair(1);Need(p.Host.Input(new Order{op="dock"}),"host dock");p.Sync();p.Press("market");p.Sync();
            Need(p.UI.tab==6&&p.H.room==Room.Market,"crew entry");Need(p.Host.Input(new Order{op="dock"}),"host undock");
            p.Sync();Need(p.UI.tab==0&&p.H.room==Room.Cabin,"crew retained Trade");
        });
        foreach(string key in new[]{"market","primary"})Case("stale dock snapshot cannot open Trade via "+key,()=>{
            var p=new Pair(1);Need(p.Host.Input(new Order{op="dock"}),"host dock");p.Sync();Need(p.UI.tab==0,"crew menu forced");
            Need(p.Host.Input(new Order{op="dock"}),"host undock");p.Press(key);
            Need(p.Guest.NoticeId>0&&p.H.room==Room.Cabin&&p.UI.tab==0,"refused market opened Trade");p.Sync();Need(p.UI.tab==0,"Trade leaked");
        });
        Case("a delayed market refusal restores the previous tab",()=>{
            var p=new Pair(1);Need(p.Host.Input(new Order{op="dock"}),"host dock");p.Sync();p.Press("tab:1");
            Need(p.Host.Input(new Order{op="dock"}),"host undock");p.holdDown=true;p.Press("market");
            Need(p.UI.tab==6&&p.H.room==Room.Cabin,"docked G affordance");p.Down();Need(p.UI.tab==1,"denied market kept provisional Trade");
            p.holdDown=false;p.Sync();Need(p.UI.tab==1,"manual tab lost");
        });
        Case("previous confirmed post cannot fire after rejoining the same post",()=>{
            var p=new Pair();Mount(p,Room.Gun,1);var resume=p.Guest.Resume;
            p.holdUp=true;p.Press("primary");Need(p.Sent.Last().op=="fire","did not intercept a real shot");
            p.Host.Disconnect(p.peer);p.Guest.Disconnect(0);p.peer++;p.holdUp=false;
            p.Guest.Request(new Passage{name="Back",resume=resume});p.Press("gun:1");
            int notice=p.Guest.NoticeId;p.Up();p.NoCombat();Need(p.Guest.NoticeId>notice,"old shot not denied");
            p.Sync();p.Press("primary");p.FireAt(1,0);
        });
        Case("same ID and same post after reconnect",Rejoin);
    }
}
