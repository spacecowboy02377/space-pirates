using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Solar;

// Only normal commands can create charges, rounds, wounds, signals or servicing.
// Transport is GameSession's own byte callbacks; no sockets or game host process.
sealed class Fire {
    readonly GameSession host = new(), gun = new(), foe = new();
    readonly Dictionary<int,GameSession> peers = new();
    readonly Instruments scope, bridge, opposite;
    readonly Native a = new(), b = new();
    readonly string test;
    readonly int spacing;
    int packets, start, last = -1;
    bool listening;
    World W => host.State;
    Ship Target => W.Find(foe.Vessel.id);
    static void Check(bool yes, string why) { if (!yes) throw new Exception(why); }
    static void Emit(object row) => Console.WriteLine(Codec.Print(row));

    Fire(string name, int cadence=3, int design=5, float metres=0) {
        test=name; spacing=cadence;
        host.Begin(new Passage{name="Pilot",design=2,crew=3});
        host.Send=(id,p)=>{
            if(p[0]==Codec.Frame){
                if(listening && id==1) packets++;
                if(listening && (W.frame-start)%spacing!=0) return;
            }
            peers[id].Receive(0,p);
            // Duplicate delivery is intentional. The interest here is renderer idempotence.
            if(listening && p[0]==Codec.Frame) peers[id].Receive(0,p);
        };
        Join(gun,-1,2); Join(foe,0,design);
        bridge=new Instruments(host);scope=new Instruments(gun);opposite=new Instruments(foe);
        if(metres!=0) Target.p=Orbit.Point(0,Orbit.Radius,-metres/Orbit.Radius); // initial separation only
        opposite.Press("assist"); bridge.Press("assist");scope.Press("gun:0");
        for(int i=0;i<183;i++)host.Tick();
        Check(gun.Self.room==Room.Gun && World.Enemy(host.Vessel,Target),"gun or launch grace");
        scope.Press("target:"+Target.id);bridge.Press("target:"+Target.id);
        opposite.Press("target:"+host.Vessel.id);
        listening=true;start=W.frame;
    }
    void Join(GameSession g,int join,int design) {
        int id=peers.Count+1;peers.Add(id,g);g.Send=(_,p)=>host.Receive(id,p);
        g.Request(new Passage{name="Watch"+id,join=join,design=design,crew=3});
        Check(g.Self!=null,"join");
    }
    void Capture() {
        Check(gun.State.frame==W.frame && foe.State.frame==W.frame,"missing packet");
        Check(Codec.Print(gun.State)==Codec.Print(foe.State),"peer divergence");
        var w=gun.State;var u=scope.View();var v=opposite.View();var prior=Codec.Print(w);
        var own=a.Draw(gun,u);var enemy=b.Draw(foe,v);
        Check(Codec.Print(w)==prior && Codec.Print(foe.State)==prior,"native presentation mutated state");
        Emit(new{test,type="view",spacing,packets,w,gun=gun.Id,foe=foe.Id,u,v,notice=gun.Notice,own,enemy});
        last=W.frame;
    }
    void Tick(int frames=1, bool show=true) {
        for(int f=0;f<frames;f++){
            var before=W.shots.ToArray();int tail=W.events.LastOrDefault()?.id??0;
            host.Tick();
            foreach(var q in before.Where(x=>!W.shots.Contains(x))){
                Emit(new{test,type="end",frame=W.frame,q.id,q.kind,q.area,q.owner,q.target,q.p,q.life,
                    news=W.events.Where(x=>x.id>tail).ToArray(),zones=W.holes.Select(x=>x.zone).ToArray()});
            }
            if(show && gun.State.frame==W.frame && last!=W.frame) Capture();
        }
    }
    void Drain(){
        int stop=W.frame+170;
        while(W.shots.Count>0 && W.frame<stop) Tick();
        Check(W.shots.Count==0,"bolt lifetime");
        while((W.frame-start)%spacing!=0) Tick();
        Tick(spacing); // retained event history must not re-emit
    }
    void Launch(Instruments keys,int kind,Area area,float y=0,float x=0,int? armed=null) {
        keys.Press("area:"+(int)area); keys.Press("kind:"+(armed??kind%4));
        int before=W.shots.Count,ammo=host.Vessel.ammo;
        keys.Press("primary",x,y);
        Check(W.shots.Count==before+1,test+": no shot "+gun.Notice+" / "+host.Notice);
        var q=W.shots.Last();var fire=W.events.Last();
        Check(q.kind==kind && fire.ship==q.owner && fire.who!=0 && fire.victim==0 && fire.frame==W.frame,"bad launch");
        Check(host.Vessel.ammo==ammo-(kind==4?0:1),"magazine");
        // Change both selectors before the projectile can reach a render snapshot.
        keys.Press("round");keys.Press("round");keys.Press("round");keys.Press("sector");
        var after=keys.View();
        Emit(new{test,type="fire",frame=W.frame,q.id,q.kind,q.area,q.owner,q.target,q.p,fire,ammo,armed,
            next=after.kind,now=after.primary,zone=after.zoneName});
    }
    void Solo(int kind,Area area,float y=0,float x=0,bool screen=false){
        Capture();
        if(screen){opposite.Press("look:2");opposite.Press("flare");Check(Target.shield>0,"screen");}
        Launch(kind==4?bridge:scope,kind,area,y,x);
        if(kind!=4){
            int serial=W.events.Last().id;scope.Press("primary");
            Check(W.events.Last().id==serial && W.shots.Count==1 && gun.Notice=="Reloading","rejected second edge");
        }
        Drain();
    }
    void Switch(){
        opposite.Press("gun:1");Tick(spacing,false);Capture();
        Launch(scope,2,Area.Keel,-1,1);
        while(gun.Self.delay>0 || W.frame==start+spacing){Tick(spacing);Check(W.shots.Count==1,"repeater expired too early");}
        Launch(scope,3,Area.Hull);Check(W.shots.Count==2,"same hand overlap");Drain();
    }
    void Watch(){
        scope.Press("look:2");Tick(spacing,false);Capture();
        Check(gun.Self.room==Room.Lookout,"lookout post");
        Launch(scope,2,Area.Hull,armed:1);Drain();
    }
    void Rollover(){
        Capture();opposite.Press("look:2");Launch(scope,3,Area.Hull);Tick(3);
        Check(W.holes.Count==1,"close contact");int report=W.events.Last().id;
        for(int mark=0;mark<23;mark++)opposite.Press("spot");
        Check(W.events.Count==24 && W.events[0].id==report,"ring boundary");Drain();
    }
    void Mixed(bool coincident=false,Area zone=Area.Hull) {
        var extra=new List<Instruments>();
        for(int i=1;i<(coincident?2:4);i++){
            var g=new GameSession();Join(g,-1,2);var keys=new Instruments(g);
            keys.Press("gun:"+2*i);
            keys.Press("target:"+Target.id);extra.Add(keys);
        }
        Tick(spacing,false);Capture();
        Launch(scope,0,zone);
        if(coincident){
            scope.Press("cabin"); extra[0].Press("gun:0");
            // Both operators were gunners at the prior snapshot. Hand off a
            // physical barrel in this tick to get distinct but identical hits.
            Launch(extra[0],0,zone);
            scope.Press("gun:2");
        } else {
            Launch(extra[0],1,Area.Bow);Launch(extra[1],2,Area.Stern);Launch(extra[2],3,Area.ForeSail);
            Launch(bridge,4,Area.Drive);
        }
        Drain();
    }
    void Service(){
        Capture();bridge.Press("look:0");bridge.Press("flare");bridge.Press("helm");
        Check(host.Vessel.flares==5,"flare charge");
        Launch(scope,2,Area.Hull,-1);Drain();
        // Let combat lock and field decay. Keep a pre-dock snapshot close enough for sound deltas.
        while(host.Vessel.combat>0 || (W.frame-start)%spacing!=0){Check(W.frame<1800,"combat lock");Tick(1,false);}
        Capture();bridge.Press("dock");Check(host.Vessel.docked,"dock "+host.Notice);Tick(spacing);
        Check(gun.Vessel.ammo==70&&gun.Vessel.flares==6,"resupply");
        bridge.Press("dock");Tick(spacing);Check(!gun.Vessel.docked,"cast off");
        Launch(scope,1,Area.Bow);Drain();
    }
    static void Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        Emit(new{type="spectra",rgb=Native.Spectra()});
        for(int k=0;k<=4;k++)new Fire("round"+k,3,5,106).Solo(k,Area.Hull);
        foreach(Area z in Enum.GetValues<Area>())new Fire("part-"+z).Solo(3,z);
        new Fire("near-laser").Solo(3,Area.Hull);
        new Fire("disable").Solo(4,Area.Drive);
        new Fire("shield",6).Solo(3,Area.Hull,screen:true);
        new Fire("late-shield",15).Solo(3,Area.Hull,screen:true);
        new Fire("watch").Watch();
        new Fire("wide",9,24,140).Solo(2,Area.Keel,-1,1);
        new Fire("switch",3,5,106).Switch();
        new Fire("ring-edge",6).Rollover();
        new Fire("mixed",3,5,106).Mixed();
        new Fire("relay",3,5,106).Mixed(true);
        new Fire("twin-drive",3,5,52).Mixed(true,Area.Drive);
        new Fire("service").Service();
    }
}
