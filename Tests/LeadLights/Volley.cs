using Solar;

// Live remote gunner, host and second captain. Keep the original ImpactFix camera
// trials but record fresh wire data: local aim and station intent are now explicit.
using var file=new StreamWriter(args[0]);
Probe("near-laser",186,3,5);
Probe("shield",189,3,5,screen:true);
Probe("wide",246,2,24,140);
Probe("round0",186,0,5,106);

void Probe(string test,int frame,int kind,int design,float metres=0,bool screen=false){
    var host=new GameSession();var gun=new GameSession();var other=new GameSession();
    host.Begin(new Passage{name="Pilot",design=2,crew=3});
    var w=host.State;var peers=new[]{host,gun,other};
    host.Send=(id,p)=>peers[id].Receive(0,p);
    gun.Send=(_,p)=>host.Receive(1,p);other.Send=(_,p)=>host.Receive(2,p);
    gun.Request(new Passage{name="Watch1",design=2,crew=3,join=-1});
    other.Request(new Passage{name="Watch2",design=design,crew=3});
    var bridge=new Instruments(host);var scope=new Instruments(gun);var rival=new Instruments(other);
    var target=w.Find(other.Vessel.id);
    if(metres>0)target.p=Orbit.Point(0,Orbit.Radius,-metres/Orbit.Radius);
    rival.Press("assist");bridge.Press("assist");scope.Press("gun:0");
    for(int i=0;i<183;i++) host.Tick();
    scope.Press("target:"+target.id);bridge.Press("target:"+target.id);
    rival.Press("target:"+host.Vessel.id);
    if(screen){rival.Press("look:2");rival.Press("flare");}
    bool wide=test=="wide";
    scope.Press("area:"+(int)(wide?Area.Keel:Area.Hull));scope.Press("kind:"+kind);
    scope.Press("primary",wide?1:0,wide?-1:0);
    if(w.shots.Single().kind!=kind||host.Vessel.ammo!=69||screen&&target.shield<=0)throw new Exception(test+": launch");
    for(int i=0;i<3;i++)scope.Press("round");
    scope.Press("sector");scope.Press("primary");
    if(w.shots.Count!=1||host.Vessel.ammo!=69)throw new Exception(test+": extra shot");
    for(int i=183;i<frame;i++)host.Tick();
    var u=scope.View();
    if(gun.Self.room!=Room.Gun||gun.Vessel.combat<=0||gun.State.frame!=frame||u.locked!=target.id||
        Codec.Print(gun.State)!=Codec.Print(other.State)||host.Self.room!=Room.Helm)throw new Exception(test+": clock, crew or lock");
    file.WriteLine(Codec.Print(new{test,w=gun.State,gun=gun.Id,u,captain=host.Id,helm=bridge.View()}));
    Console.WriteLine($"{test}: {u.zoneName}, {gun.State.frame}, locks={u.locked}, combat={gun.Vessel.combat:F1}");
}
