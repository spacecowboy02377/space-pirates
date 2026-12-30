// Device-free packet trace. No authored events, bolt injections, hit helpers or cooldown resets.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Solar;
using UnityEngine;

sealed class Ear : IDisposable {
    readonly Cues requests = new(); // selection-only twin of the current Draw
    readonly Soundings bus = new(new Transform()); // unmodified, including its real voice pool
    static readonly List<object> starts = new();
    static readonly List<AudioSource> sources = new();
    int last = -1;
    public Ear(){bus.Start();}
    public static void Started(AudioSource source) {
        if(source.loop)return;
        starts.Add(source.State());sources.Remove(source);sources.Add(source);
    }
    public object Listen(GameSession g, Instruments keys) {
        var w=g.State;var h=g.Self;var ui=keys.View();
        AudioSettings.dspTime=w.frame/30.0;
        Time.unscaledDeltaTime=last<0?0:(w.frame-last)*World.Dt;last=w.frame;
        var before=Codec.Print(w);
        starts.Clear();sources.Clear();requests.calls.Clear();
        requests.Draw(w,h);bus.Draw(w,h);
        var row=new { id=g.Id, h.room, ui.speed,ui.leaks,ui.kind,ear=w.Position(h),right=w.Find(World.On(h)).Right(),
            calls=requests.calls.ToArray(),starts=starts.ToArray(),
            retained=sources.Where(a=>a.isPlaying).Select(a=>a.State()).ToArray() };
        starts.Clear();requests.calls.Clear();Time.unscaledDeltaTime=0;
        requests.Draw(w,h);bus.Draw(w,h);
        if(starts.Count!=0||requests.calls.Count!=0||Codec.Print(w)!=before)throw new Exception("repeat or state mutation");
        return row;
    }
    public void Dispose(){bus.Dispose();}
}

sealed class Trace {
    sealed class Seat {
        public readonly GameSession g;
        public readonly Instruments keys;
        public Seat(GameSession session=null){g=session??new();keys=new Instruments(g);}
        public int Ship=>g.Self.ship;
        public void Press(string key,float x=0,float y=0)=>keys.Press(key,x,y);
        public void Target(Seat other)=>Press("target:"+other.Ship);
    }
    readonly GameSession host=new();
    readonly Dictionary<int,Seat> peers=new();
    readonly Dictionary<string,(Seat seat,Ear ear)> ears=new();
    readonly Dictionary<int,(Signal fire,int gunner,int next)> launches=new();
    readonly Seat gun,foe;
    readonly List<Seat> volley=new();
    readonly string test;
    readonly int stride;
    int origin;
    World W=>host.State;
    void Check(bool ok,string msg){if(!ok)throw new Exception(test+" @"+W.frame+": "+msg);}
    static void Emit(object row)=>Console.WriteLine(Codec.Print(row));
    Seat Join(int ship,int design,string station,float x=0,float z=0) {
        var seat=new Seat();int id=peers.Count+1;peers.Add(id,seat);
        seat.g.Send=(_,p)=>host.Receive(id,p);
        seat.g.Request(new Passage{join=ship,name="Mate "+id,design=design,crew=3});
        Check(seat.g.Self!=null,"recruit");
        if(ship==0){
            W.Find(seat.Ship).p=Orbit.Point(z/Orbit.Radius,Orbit.Radius,x/Orbit.Radius);
            seat.Press("assist");
        }
        seat.Press(station);return seat;
    }
    void Hear(string name,Seat seat)=>ears.Add(name,(seat,new Ear()));
    Trace(string name,int interval=3,float metres=106) {
        test=name;stride=interval;
        host.Begin(new Passage{name="Pilot",design=2,crew=3});
        host.Send=(id,p)=>{
            if(origin!=0 && p[0]==Codec.Frame && (W.frame-origin)%stride!=0)return;
            peers[id].g.Receive(0,p);
            if(origin!=0 && p[0]==Codec.Frame)peers[id].g.Receive(0,p);
        };
        new Instruments(host).Press("assist");
        gun=Join(-1,2,name=="lookout"?"look:2":"gun:0");
        string station=name switch {"screen" or "receipt-only" or "bolt-only" or "miss-ring"=>"look:2", "wreck"=>"helm",_=>"gun:1"};
        foe=Join(0,5,station,-metres);
        Hear("gun",gun);Hear("defender",foe);
        if(name=="range"||name=="low-air")Hear("cabin",Join(foe.Ship,5,"cabin"));
        if(name=="range"){
            Hear("far",Join(0,24,"gun:1",380));Hear("outside",Join(0,10,"gun:1",640));
        }
        if(name=="crossfire")Hear("observer",Join(0,10,"gun:1",-metres/2,93));
        if(name=="wreck")for(int i=1;i<8;i+=2)Join(foe.Ship,5,"gun:"+i);
        if(name.StartsWith("broadside")){
            var port=Join(0,2,"gun:0",132);
            var starboard=Join(0,5,"gun:1",80);
            volley.Add(port);volley.Add(starboard);
            for(int i=2;i<8;i+=2)volley.Add(Join(port.Ship,2,"gun:"+i));
            for(int i=3;i<7;i+=2)volley.Add(Join(starboard.Ship,5,"gun:"+i));
        }
        for(int i=0;i<183;i++)host.Tick();
        foreach(var s in peers.Values)s.Target(s.Ship==gun.Ship?foe:gun);
        foreach(var s in volley)s.Target(s.Ship==volley[0].Ship?volley[1]:volley[0]);
        Check(World.Enemy(host.Vessel,W.Find(foe.Ship)),"grace");
        origin=W.frame;Capture();
    }
    void Capture() {
        var w=gun.g.State;string raw=Codec.Print(w);
        Check(w.frame==W.frame && raw==Codec.Print(W),"snapshot drift");
        var views=new Dictionary<string,object>();
        foreach(var (name,(seat,ear)) in ears){
            Check(Codec.Print(seat.g.State)==raw,"listener divergence");
            views.Add(name,ear.Listen(seat.g,seat.keys));
        }
        Emit(new{test,stride,w,ears=views});
    }
    Bolt Fire(Seat seat,int kind,Area area=Area.Hull,float x=0,float y=0) {
        seat.Press("area:"+(int)area);seat.Press("kind:"+(test=="lookout"?1:kind%4));
        int count=W.shots.Count;seat.Press("primary",x,y);
        Check(W.shots.Count==count+1,"no launch: "+seat.g.Notice);
        var b=W.shots.Last();var signal=W.events.Last();
        Check(b.owner==seat.Ship && b.kind==kind && signal.who==seat.g.Id,"wrong post");
        seat.Press("round");if(test=="lookout")seat.Press("round");seat.Press("sector");
        launches.Add(b.id,(signal,seat.g.Id,seat.keys.View().kind));
        return b;
    }
    void Tick(int n=1){
        for(int i=0;i<n;i++){
            var old=W.shots.ToArray();int tail=W.events.Last().id;host.Tick();
            foreach(var b in old.Where(q=>!W.shots.Contains(q))){
                var (fire,gunner,next)=launches[b.id];
                var receipt=W.events.SingleOrDefault(e=>e.id>tail && e.ship==b.owner &&
                    (e.kind=="impact"||e.kind=="flare"||e.kind=="miss") && V.Distance(e.at,b.p)<.002f);
                Emit(new{test,b.id,b.kind,b.owner,b.target,b.area,gunner,fire,next,end=W.frame,
                    at=b.p,b.life,receipt,lost=W.Find(b.owner).Lost()});
            }
            if((W.frame-origin)%stride==0)Capture();
        }
    }
    void Marks(int count){
        for(int i=0;i<count;i++){
            var old=W.events.Last().id;foe.Press("spot");Check(W.events.Last().id>old,"spot rejected");
        }
    }
    void Drain(){
        int end=W.frame+165;
        while(W.shots.Count>0 || (W.frame-origin)%stride!=0){Check(W.frame<end,"bolt did not resolve");Tick();}
        Tick(stride);foreach(var (_,ear) in ears.Values)ear.Dispose();
        AudioSource.All.Clear();
    }
    void Trial(int kind,Area area=Area.Hull){
        switch(test){
            case "round4":Lance();break;
            case "screen":foe.Press("flare");Fire(gun,kind);break;
            case "receipt-only":Fire(gun,kind);Tick(3);Check(W.holes.Count==1,"no impact yet");Marks(23);break;
            case "bolt-only":Fire(gun,kind);Marks(24);break;
            case "crossfire":Fire(gun,0);Fire(foe,1);break;
            case "wreck":
                Fire(gun,1);Fire(foe,4);
                foreach(var s in peers.Values.Skip(2))Fire(s,3);
                break;
            case "switch":
                Fire(gun,2,Area.Keel,1,-1);
                do Tick(3);while(gun.g.Self.delay>0);
                Fire(gun,3);Check(W.shots.Count==2,"no overlap");break;
            case "low-air":
                Fire(gun,0);Tick(30);
                Check(W.Leaks(W.Find(foe.Ship))==1,"need an open hull");
                // Keep simulating the actual leak, omit the idle wait from the tape.
                while(W.Find(foe.Ship).pressure>16||W.frame%3!=0){Check(W.frame<2300,"no air loss");host.Tick();}
                Capture();Fire(gun,0);break;
            case "broadside-fast":case "broadside":
                // Four hulls, overlapping flights and no filler events. The left-hand
                // contact precedes a separate exchange on the listener's right.
                Fire(gun,2,Area.Keel,1,-1);Tick(45);Fire(gun,3);Tick(7);
                Check(W.holes.Count==1,"first contact");
                Fire(foe,1);Lance();foreach(var s in volley)Fire(s,3);break;
            case "miss-ring":case "miss-quiet":
                var b=Fire(gun,2,Area.Keel,1,-1);
                // Send the next launch in the last remote interval of the previous shot.
                while(b.life>3*World.Dt){Tick(3);Check(W.shots.Contains(b),"unexpected hit");}
                Fire(gun,0);if(test=="miss-ring")Marks(23);break;
            default:Fire(gun,kind,area);break;
        }
        Drain();
    }
    void Lance(){var helm=new Seat(host);helm.Target(foe);Fire(helm,4);}
    static void Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        for(int k=0;k<5;k++)new Trace("round"+k,new[]{3,6,9,3,12}[k]).Trial(k);
        new Trace("near",3,52).Trial(3);new Trace("limit",12,52).Trial(3);new Trace("stale",18,52).Trial(3);
        new Trace("edge",15,52).Trial(3);
        new Trace("lookout",3,52).Trial(2);new Trace("sail",3,52).Trial(3,Area.ForeSail);
        new Trace("drive",3,52).Trial(3,Area.Drive);new Trace("screen",6,52).Trial(3);
        new Trace("receipt-only",6,52).Trial(3);new Trace("bolt-only",6).Trial(1);
        new Trace("range").Trial(0);new Trace("switch").Trial(2);new Trace("crossfire",6).Trial(0);
        new Trace("wreck").Trial(1);new Trace("miss-quiet").Trial(2);new Trace("miss-ring").Trial(2);
        new Trace("broadside",12).Trial(2);new Trace("broadside-fast",3).Trial(2);
        new Trace("low-air").Trial(0);
    }
}
