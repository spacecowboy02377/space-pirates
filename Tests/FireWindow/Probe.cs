using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using Solar;

// Only placement, launch phase and input time are fixtures. No shot state, timer or
// collision changes. Keep the actual peer, snapshot and human input paths in the probe.
readonly record struct Case(int design, int k, int metres, int phase) {
    public int start => 510-phase;
    public string kind => new[]{"cannon","missile","bullet","laser","lance"}[k];
    public override string ToString() => $"{design:00}/{kind}/{metres}m/+{phase}";
}

sealed class Trial {
    const int Lookout=2, Shooter=91, Peer=17;
    readonly Case c;
    readonly GameSession host, peer;
    readonly Instruments panel;
    readonly World w;
    readonly Ship own, other;
    readonly Queue<byte[]> outgoing=new();
    int frames;
    public readonly bool launched;
    public readonly float muzzle;
    public int Age => w.frame-c.start;
    public bool Live => w.shots.Count>0;
    public bool Deflected => w.events.Any(e=>e.who==Shooter && e.kind=="flare" && e.ship==other.id && e.text=="Shot deflected");
    public bool Hit => w.holes.Any(b=>b.ship==own.id);
    public void Need(bool ok,string msg) { if(!ok) throw new Exception($"{c} +{Age}: {msg}"); }

    public Trial(Case shot, bool wire=false) {
        c=shot;
        if(wire) {
            host=new GameSession(); peer=new GameSession();
            host.Begin(new Passage{name="Harbour",design=c.design,crew=3});
            w=host.State; own=host.Vessel;
            // Remove only unrelated ore and decisions from this two-ship range.
            w.nodes.Clear();w.automated=false;
        } else {
            w=new World();own=w.Launch(1,"Harbour",c.design,3);
        }
        other=w.Launch(Shooter,"Cutter",c.design,3);
        own.p=new V(0,Orbit.Radius,c.metres);own.f=new V(1,0,0);
        other.p=Orbit.Point(0);other.f=c.k==4?new V(0,0,1):new V(1,0,0);
        w.frame=c.start;
        var watch=new Order{op="room",n=(int)Room.Lookout,m=2};
        if(wire) {
            host.Send=(id,bytes)=>{
                Need(id==Peer && bytes[0]!=Codec.Denied,"unexpected peer/refusal");
                peer.Receive(0,bytes); if(bytes[0]==Codec.Frame) frames++;
            };
            peer.Send=(_,b)=>host.Receive(Peer,b);
            peer.Request(new Passage{name="Beacon",join=-1,crew=3,design=c.design});
            Need(peer.Id==Lookout && frames==1 && peer.Input(watch),"crew sign-on");
            peer.Send=(_,b)=>outgoing.Enqueue(b);
            panel=new Instruments(peer); frames=0;
        } else {
            w.Enlist(Lookout,"Beacon",own.id);
            Need(w.Act(Lookout,watch),"watch");
        }
        Need(w.Player(Lookout).room==Room.Lookout && !w.Player(Lookout).bot,"not human watch");
        if(c.k!=4) Need(w.Act(Shooter,new Order{op="room",n=(int)Room.Gun,m=4}),"port 3");
        var mount=World.Muzzle(c.design,c.k==4?-1:4);
        muzzle=V.Distance(other.At(mount.x,mount.y,mount.z),World.Aim(own,(int)Area.Hull));
        launched=w.Act(Shooter,new Order{op=c.k==4?"special":"fire",n=own.id,k=c.k,m=(int)Area.Hull});
        if(launched) Need(w.shots.Count==1 && w.shots[0].kind==c.k && w.shots[0].target==own.id,"wrong ordnance");
        else Need(muzzle>510 && !Live,"unexpected launch refusal");
    }

    public static object Cue(GameSession peer,Readout ui) {
        var s=peer.State;
        return new {s.frame,s.shots,s.events,ships=s.ships.Select(t=>new {t.id,t.design,t.p,t.f}).ToArray(),
            hand=new {room=(int)peer.Self.room,peer.Self.slot},ui=new {ui.mount,ui.locked,ui.aimPoint,ui.sightNote}};
    }
    // Capture what a peer can actually present. The first packet may have only a flash.
    public object Sample(int packet) {
        int due=c.phase+3*(packet-1);
        while(Age<due) {
            Need(frames==packet-1,"unexpected intervening packet");host.Tick();
        }
        Need(frames==packet && peer.State.frame==w.frame && peer.Self.room==Room.Lookout,"snapshot phase");
        var ui=panel.View(); var s=peer.State;
        Need(ui.locked==other.id && !ui.defending && ui.sightNote=="" && MathF.Abs(ui.distance-c.metres)<.02f,"untracked shooter");
        Need(s.events.Any(e=>e.ship==other.id && e.who==Shooter && e.frame==c.start),"absent launch signal");
        Need(s.shots.Count==w.shots.Count && s.shots.All(b=>b.owner==other.id && b.kind==c.k),"snapshot shot");
        return Cue(peer,ui);
    }
    public void Finish() {
        while(Live && Age<200) w.Step();
        Need(!Live,"shot unresolved");
        Need(Hit==w.events.Any(e=>e.who==Shooter && e.kind=="impact"),"damage vs gunner receipt");
        Need((Hit?1:0)+(Deflected?1:0)+(w.events.Any(e=>e.who==Shooter && e.kind=="miss")?1:0)==1,"ambiguous result");
    }
    public int End => w.events.Single(e=>e.who==Shooter && e.kind is "impact" or "flare" or "miss").frame-c.start;
    public int Screen(int after) {
        while(Age<after) w.Step();
        Need(w.Act(Lookout,new Order{op="flare"}) && own.flares==5,"screen not spent");
        Finish();Need(Hit!=Deflected,"control changed"); return Deflected?End:-1;
    }

    public (int first,int last,int catchTick) Window() {
        // A screen can expire before arrival. Probe the actual command, not the
        // rounded HUD duration or distance / initial speed. Never assume a miss is a save.
        var checks=new Dictionary<int,int>();
        bool Protects(int age) {
            if(!checks.TryGetValue(age,out int tick)) checks[age]=tick=new Trial(c).Screen(age);
            return tick>=0;
        }
        int last=End-1;
        while(last>=0 && !Protects(last)) last--;
        Need(last>=0 && !Protects(last+1),"last safe boundary");
        int first=0;
        if(!Protects(0)) {
            int lo=0, hi=last;
            while(hi-lo>1) {int mid=(lo+hi)/2;if(Protects(mid))hi=mid;else lo=mid;}
            first=hi;
        }
        Need(Protects(first) && (first==0 || !Protects(first-1)),"first safe boundary");
        // Exhaustively challenge the one-window assumption at short, middle and long ranges.
        if(c.metres is 40 or 100 or 150 or 300 or 450 or 500 or 510)
            for(int i=0;i<=End;i++) Need(Protects(i)==(first<=i && i<=last),$"gap at {i}");
        return (first,last,checks[first]);
    }
    public object Measure() {
        int first=-1,last=-1,catchTick=-1,end=-1; string result="refused";
        object cue1=null,cue2=null;
        if(launched) {
            cue1=Sample(1);if(Live)cue2=Sample(2);
            Finish();end=End;result=Hit?"hit":"miss";
            if(Hit) (first,last,catchTick)=Window();
        }
        return new {c.design,c.kind,c.metres,c.phase,speed=World.RoundData(c.k).speed,muzzle=MathF.Round(muzzle,3),
            result,end,first,last,catchTick,testedFirst=first>=0,testedLast=last>=0,cue1,cue2};
    }
    public object Replay(int after,string key,int packet) {
        Sample(1);if(packet==2)Sample(2);
        string primary=panel.View().primary;panel.Press(key);
        var bytes=outgoing.Dequeue();var order=Codec.Unpack<Order>(bytes);
        Need(outgoing.Count==0 && bytes[0]==Codec.Run && order.op==(key=="primary"?"fire":"flare"),"wrong intent");
        Need(after>=Age,"press before receiving cue");
        while(Age<after)host.Tick();
        host.Receive(Peer,bytes);
        bool firedBack=w.shots.Any(b=>b.owner==own.id && b.target==other.id && b.kind==2);
        if(key=="primary") Need(firedBack && own.flares==6 && own.shield==0,"Space is not a repeater");
        else Need(!firedBack && own.flares==5 && own.shield>0,"L not active");
        while(Live && Age<200)host.Tick();Finish();
        while(w.frame%3!=0)host.Tick();
        panel.Press("tab:3");var view=panel.View();
        string field=view.items.FirstOrDefault(i=>i.text.StartsWith("Intercept"))?.text;
        Need(peer.Vessel.flares==own.flares && (key=="primary" || field?.Contains("recharging")==true),"peer field panel");
        return new {c.design,c.kind,c.metres,c.phase,packet,after,key,primary,order.op,firedBack,own.flares,Hit,Deflected,End,field,
            log=peer.State.events.Where(e=>e.ship==own.id).Select(e=>e.text).ToArray()};
    }
}

static class Program {
    static void Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(args[0]=="raid") {
            foreach(int design in new[]{2,5,10,24})foreach(string delay in args.Skip(1))
                Console.WriteLine(Codec.Print(Raid.First(design,int.Parse(delay))));
            return;
        }
        if(args[0]=="replay") {
            foreach(string line in File.ReadLines("orders.txt")) {
                var v=line.Split(' ');
                int N(int n)=>int.Parse(v[n]);
                var c=new Case(N(0),N(1),N(2),N(3));
                Console.WriteLine(Codec.Print(new Trial(c,true).Replay(N(4),v[5],N(6))));
            }
            return;
        }
        int step=int.Parse(args[0]);
        using var writer=new StreamWriter("samples.jsonl");
        foreach(int design in new[]{2,5,10,24})foreach(int round in new[]{0,1,2,4,3})
        for(int d=40;d<=540;d+=step)for(int a=1;a<=3;a++) {
            var c=new Case(design,round,d,a);
            writer.WriteLine(Codec.Print(new Trial(c,true).Measure()));
        }
    }
}
