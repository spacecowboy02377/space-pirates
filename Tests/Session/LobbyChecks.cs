using System;
using System.Collections.Generic;
using Solar;
using System.Linq;

static class LobbyChecks {
    static void Check(bool test,string msg){if(!test)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
    static void Main(){
        DeckChecks.Run();
        var host=new GameSession();var mate=new GameSession();var foe=new GameSession();
        var clients=new Dictionary<int,GameSession>{{6,mate},{8,foe}};
        host.Begin(new Passage{name="Keel",design=24,crew=4,raid=false});
        Entry(host,6,mate,new Passage{name="Sailor<test>",join=-1});
        Entry(host,8,foe,new Passage{name="Rival",design=10,crew=5});
        host.Send=(k,p)=>clients[k].Receive(0,p);
        for(int i=0;i<12;i++)host.Tick();
        Check(host.Id==1&&mate.Id>1&&foe.Id>1&&foe.Id!=mate.Id&&foe.State.ships.Count==2,"Handshake assigns independent identities and distinguishes crew vs rival");
        var s=host.State.Find(host.Self.ship);
        Check(mate.Self.ship==s.id && mate.Self.rank==1&&!mate.Self.name.Contains("<"),"New hand inherits officer berth and sanitized name");
        mate.Input(new Order{op="room",n=1});mate.Input(new Order{op="move",z=1});
        for(int i=0;i<15;i++)host.Tick();
        Check(host.State.Player(mate.Id).room!=Room.Helm&&s.throttle==0&&mate.Notice.Length>0,"Host rejects noncaptain helm input and explains why");
        host.Input(new Order{op="move",z=1});for(int i=0;i<30;i++)host.Tick();
        Check(foe.State.Find(s.id).p.z>1&&foe.State.frame==host.State.frame,"Snapshots contain authoritative motion");
        int voice=0;host.GotVoice=(id,p,g,pan)=>{if(id==mate.Id&&g>.3)voice++;};foe.GotVoice=(id,p,g,pan)=>voice+=10;
        var tick=new byte[]{250,0,0,0};host.ValidVoice=p=>p.Length==4&&p[0]==250;
        host.State.Find(foe.Self.ship).p=Orbit.Point(.7f);mate.Talk(tick);mate.Talk(new byte[]{250,1});
        Check(voice==1,"Proximity: hear nearby crew, reject invalid and exclude distant peer");
        int was=mate.Id;var key=mate.Resume;host.Disconnect(6);var resumed=new GameSession();clients[13]=resumed;Entry(host,13,resumed,new Passage{name="Back",resume=key});
        for(int i=0;i<3;i++)host.Tick();
        Check(resumed.Id==was&&!host.State.Player(was).bot&&host.State.Count(s.id)==4,"Reconnect restores identity and replaces bridge bot");
        for(int i=0;i<200;i++){host.Receive(13,new byte[]{1,2,3});host.Receive(13,new byte[]{4,5});host.Receive(13,new byte[1]);}
        host.Tick();Check(host.Self.hp>0&&host.State.ships.Count==2,"Malformed command packets cannot corrupt the host");
        host.State.Hit(s,Area.Hull,5);host.State.Hit(s,Area.Keel,13);for(int i=0;i<12;i++)host.Tick();
        Check(foe.State.holes.Count==2&&foe.State.people.Count==host.State.people.Count,"Breach state is shared");
        var b=Codec.Snapshot(host.State);Console.WriteLine("deflated packet: "+b.Length+" bytes");
        Check(b.Length<16384 && Codec.Decode(b).frame==host.State.frame,"Bounded roundtrip");
        s.volley=791;s.awake=715;host.Self.axes=new V(.4f,.2f,.1f);host.Self.rescue=77;
        var copy=Codec.Decode(Codec.Snapshot(host.State));
        Check(copy.Find(s.id).volley==0 && copy.Find(s.id).awake==0 && copy.Player(host.Id).axes.Length()==0 && copy.Player(host.Id).rescue==0,"Host-only intent, AI clocks and rescue state never reach a client");
        mate.Disconnect(0);Check(mate.State==null && mate.Resume.Length>0 && mate.Notice.Contains("Disconnected"),"Lost connection leaves the game without erasing the reconnect ticket");
        var mark=Ledger.Capture(host.Self,s);var w=new World();var d=w.Launch(1,"A",s.design);Ledger.Load(mark,w.Player(1),d);
        Check(w.Player(1).credits==host.Self.credits&&d.hull==100,"Loadout does not restore live combat state");
    }
    static void Entry(GameSession h,int n,GameSession c,Passage p){
        var send=h.Send;h.Send=(k,b)=>{if(k==n)c.Receive(0,b);else send?.Invoke(k,b);};
        c.Send=(k,b)=>h.Receive(n,b);c.Request(p);
    }
}