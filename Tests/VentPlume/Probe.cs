using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using Solar;
using static System.MathF;

// Offline fixture: two player-controlled vessels, no socket, audio or bank.
// Only spatial formation and standby watch are fixtures. Broadside, collision and repair
// all use the same orders, advancing clock, serialization and visibility as Flight.
class Probe {
    static void Need(bool b,string message){if(!b)throw new InvalidOperationException(message);}
    readonly GameSession game=new GameSession();
    readonly Instruments panel;
    World W=>game.State;
    Ship S=>game.Vessel;
    Ship T=>W.ships[1];
    readonly Order fire;
    Probe(int design,float distance,float az,float yaw,Area zone,float trimX,float trimY,float rise){
        game.Begin(new Passage{name="Receiver",design=5,crew=3});
        panel=new Instruments(game);
        W.Launch(2,"Quarter",design,3);
        foreach(int id in new[]{1,2})Need(W.Act(id,new Order{op="assist"}),"crew to standby");
        S.p=Orbit.Point(az,rise<-.6f?1340:1250);S.f=V.Cross(new V(1,0,0),S.Up()).Unit();
        T.p=S.p+(S.Right()*Cos(rise)+S.Up()*Sin(rise))*distance;
        T.f=(S.f*Cos(yaw)+V.Cross(T.Up(),S.f)*Sin(yaw)).Unit();
        Need(W.Act(game.Id,new Order{op="room",n=(int)Room.Gun,m=3}),"take battery");
        fire=new Order{op="fire",n=T.id,k=3,m=(int)zone,x=trimX,y=trimY};
        Need(W.Act(game.Id,fire),"shot refused");
        for(int i=0;i<42&&W.shots.Count!=0;i++)W.Step();
    }
    static Probe Shot(int design,float distance,float az,float yaw,Area zone,float rise=0){
        // Search legal trim for an actual impact in this area, not on a curtain.
        float[] trim={0,.025f,-.025f,.05f,-.05f,.075f,-.075f,.10f,-.10f,.125f,-.125f,.15f,-.15f,.175f,-.175f,.20f,-.20f};
        foreach(float y in trim)foreach(float x in trim){
            var p=new Probe(design,distance,az,yaw,zone,x,y,rise);
            var hole=p.W.holes.SingleOrDefault();
            if(hole!=null&&hole.zone==zone&&hole.skin==(zone<=Area.Keel)&&hole.open==hole.skin&&hole.ship==p.T.id)return p;
        }
        throw new Exception($"No {design} {zone} shot at {distance}");
    }
    void Steps(int count){for(int i=0;i<count;i++)W.Step();}
    void Write(StreamWriter stream,string name,bool active=true){
        var b=W.holes.FirstOrDefault();
        var ui=panel.View();
        var packet=new{ui,world=W,id=game.Id};
        var batch=new BreachFX.Batch();
        batch.time=.37f;batch.Compose(W,S,game.Self,0);
        var vertices=Convert.ToBase64String(MemoryMarshal.AsBytes(batch.vertices.AsSpan(0,batch.count)));
        Need(batch.count==(trial&&active?48:0),$"{name} compact pressure stream expected {trial&&active} got {batch.count}");
        stream.WriteLine(Codec.Print(new{name,packet,fire,vertices,active}));
        Console.WriteLine($"{name} @{W.frame} {V.Distance(S.p,T.p):F2}m, lock {ui.locked} {ui.sightNote} {b?.zone} ({b?.at.x:F2},{b?.at.y:F2},{b?.at.z:F2}) {T.pressure:F3} kPa, {batch.count/4} quads");
    }
    static bool trial;
    void Repair(StreamWriter stream){
        var b=W.holes.Single();
        void Patch(Room room){
            Need(W.Act(2,new Order{op="room",n=(int)room})&&W.Act(2,new Order{op="patch",n=b.id}),"assign "+room);
            for(int i=0;i<300&&b.worker==0;i++)W.Step();
            Need(b.worker==2,"no worker "+room);
        }
        Patch(Room.Cabin);Write(stream,"deploy");
        Steps(b.install-W.frame);Need(b.done-W.frame==450,"robot clock");Write(stream,"weave");
        Steps(b.done-W.frame-1);Need(b.open,"premature seal");Write(stream,"lastOpen");
        Steps(1);Need(!b.open&&b.inside&&b.skin,"seal without plating");Write(stream,"insideSeal",false);
        Patch(Room.Deck);Write(stream,"replaceSkin",false);
        Steps(b.install-W.frame);Steps(b.done-W.frame);
        Need(W.holes.Count==0&&T.hull==100,"missing plating");Write(stream,"restored",false);
    }
    void Loss(StreamWriter stream){
        W.Hit(T,Area.Hull,180);Need(T.mode==Mode.Split,"not split");Write(stream,"split",false);
        int old=T.id;Steps(161);Need(W.Act(2,new Order{op="relaunch"})&&T.id!=old,"no fresh hull");
        Write(stream,"relaunch",false);
    }
    void Exhaust(StreamWriter stream){
        for(int i=0;i<4000&&T.pressure>10;i++)W.Step();
        Need(T.pressure>0&&T.pressure<=10,"weak still live");Write(stream,"weak");
        for(int i=0;i<300&&T.pressure>0;i++)W.Step();
        Need(T.pressure==0&&T.air>0&&!T.Lost(),"zero pressure before reserve");Write(stream,"vacuum",false);
        for(int i=0;i<2100&&!T.Lost();i++)W.Step();
        Need(T.mode==Mode.Suffocated,"no loss");Write(stream,"spent",false);
    }
    void Boundaries(){
        var b=W.holes.Single();var batch=new BreachFX.Batch();
        int checks=0;
        void Want(int quads){batch.Compose(W,S,game.Self,0);checks++;Need(batch.count==4*quads,$"guard {checks}: {batch.count} vertices");}
        void Place(float x){T.p=S.p+new V(x,0,0);T.f=S.f;}
        Place(160);Want(48);Place(189);Want(56);Place(220);Want(12);Place(350);Want(12);
        b.skin=false;Want(0);b.skin=true;b.open=false;Want(0);b.open=true;
        foreach(var z in new[]{Area.Drive,Area.ForeSail,Area.AftSail}){b.zone=z;Want(0);}
        b.zone=Area.Hull;T.pressure=0;Want(0);T.pressure=100;
        T.docked=true;Want(0);T.docked=false;
        foreach(var z in new[]{Mode.Split,Mode.Suffocated}){T.mode=z;Want(0);}
        T.mode=Mode.Sailing;T.pressure=100;
        Place(439.99f);Want(12);Place(440);Want(0);Place(500);Want(0);
        Place(350);var second=W.Hit(T,Area.Keel,1);Want(12);
        var first=batch.vertices[0].point;b.open=false;Want(12);
        Need((batch.vertices[0].point-first).sqrMagnitude>1,"not using second contact");
        second.open=false;Want(0);b.open=true;second.open=true;
        Place(200);Want(104);Place(220);Want(12);Place(220.001f);Want(12);
        Console.WriteLine($"PASS {checks} managed boundary, secondary, eligibility and transfer checks");
    }
    void Budget(){
        var batch=new BreachFX.Batch();
        for(int k=0;k<10;k++){
            var ship=W.Launch(3+k,"Fleet",2);ship.p=S.p+S.Right()*(250+k*15);
            for(int i=0;i<12;i++)W.Hit(ship,Area.Hull,1);
        }
        // Cache the inputs: GameSession.Vessel and Self perform capturing Find lookups.
        var viewer=S;var hand=game.Self;
        for(int i=0;i<1500;i++)batch.Compose(W,viewer,hand,1f/60);
        long start=GC.GetAllocatedBytesForCurrentThread();
        long then=System.Diagnostics.Stopwatch.GetTimestamp();
        for(int i=0;i<5000;i++)batch.Compose(W,viewer,hand,1f/60);
        var span=System.Diagnostics.Stopwatch.GetElapsedTime(then);
        long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
        Console.WriteLine($"{W.ships.Count} ships / {W.holes.Count} holes: {batch.count/4} quads, {allocated} B allocated / 5000 managed composes, {span.TotalMicroseconds/5000:F3} us/compose");
        Need(allocated==0&&batch.count==(trial?48*11:0),"allocation or far density");
        batch.Clear();Need(batch.count==0&&batch.time==0,"reset");
    }
    static void Main(string[] args){
        trial=args[1]=="trial";
        Console.OutputEncoding=Encoding.UTF8;
        Check.Main(Array.Empty<string>());
        using var stream=new StreamWriter(Path.Combine(args[0],"tape.jsonl"),false,new UTF8Encoding(false));
        var a=Shot(2,270,-1.1f,.75f,Area.Hull);a.Steps(36);a.Write(stream,"quarter02");
        var b=Shot(5,308,.96f,-.9f,Area.Bow);b.Steps(36);b.Write(stream,"bow05");
        var c=Shot(10,347,1.91f,.28f,Area.Keel);c.Steps(36);c.Write(stream,"keel10");
        var d=Shot(24,375,-2.55f,.88f,Area.Stern);d.Steps(36);d.Write(stream,"stern24");
        var e=Shot(24,318,1.7f,0,Area.Hull);e.Steps(36);e.Write(stream,"face24");
        var f=Shot(2,335,1.1f,-.76f,Area.Hull,-.84f);f.Steps(36);f.Write(stream,"earth02");
        var g=Shot(10,321,.51f,-.57f,Area.Hull,-.56f);g.Steps(36);g.Write(stream,"steep10");
        Need(c.W.Act(1,new Order{op="room",n=(int)Room.Helm}),"watch helm");c.Write(stream,"helm10");
        foreach(var design in new[]{2,5,10,24}){
            var cloth=Shot(design,111,.3f,.23f,Area.ForeSail);cloth.Steps(36);cloth.Write(stream,"sail"+design,false);
        }
        a.Repair(stream);b.Loss(stream);d.Exhaust(stream);e.Budget();
        if(trial)g.Boundaries();
        var batch=new BreachFX.Batch();batch.Compose(c.W,c.S,c.game.Self,.05f);
        bool flows=batch.count>0&&batch.count<=16*4;
        Console.WriteLine($"347 m managed pressure sheet: {batch.count} vertices");
        Need(flows==(args[1]=="trial"),"expected a compact, contact-based pressure vent at 347 m on trial only");
    }
}
