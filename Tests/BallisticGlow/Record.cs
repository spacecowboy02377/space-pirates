using Solar;

// In-memory peer and real orders. Only the firing range fixes formation and clock;
// Raid uses its original spawn, weather, AI and opening shot. Never touch the wire.
using var stream = new StreamWriter(args[0]);
if(args.Skip(1).SingleOrDefault()=="--planet"){
    foreach(int kind in new[]{2,0})foreach(int side in new[]{1,-1})
        Take((side==1?"day-":"night-")+kind,2,266,kind,planet:side);
    return;
}
foreach (int design in new[] {2,5,10,24}) Take($"raid-{design:00}", design, 0, 2);
foreach (int lag in new[] {1,2,3}) Take($"watch-{lag}", 2, 102, 2, lag, true);
foreach (int kind in new[] {2,0}) {
    Take($"close-{kind}", 2, 100, kind);
    Take($"mid-{kind}", 2, 200, kind);
    Take($"long-{kind}", 2, 400, kind);
}
Take("limit-2", 2, 510, 2);

void Take(string key, int design, int metres, int kind, int lag=3, bool fromWatch=false,int planet=0) {
    void Need(bool condition, string message) {
        if (!condition) throw new Exception(key+": "+message);
    }
    bool raid=metres==0;
    var host=new GameSession();var guest=new GameSession();
    host.Begin(new Passage{name="Harbour",design=design,crew=4,raid=raid});
    var w=host.State;var own=host.Vessel;
    const int gunner=91;
    if(!raid){
        w.automated=false;w.nodes.Clear();w.frame=498;
        var source=w.Launch(gunner,"Cutter",design,3);
        own.p=new V(0,Orbit.Radius,metres);own.f=new V(1,0,0);
        source.p=Orbit.Point(0);source.f=new V(1,0,0);
        if(planet!=0){
            // Same Sun axis as SalvoSight; a passing broadside below the local horizon line.
            own.p=new V(-.41f,.84f,-.37f).Unit()*(1360*planet);
            own.f=new V(0,0,1).Plane(own.Up()).Unit();
            source.p=own.At(170,-205,-12);source.f=own.f.Plane(source.Up()).Unit();
            source.v=source.f*40;source.throttle=1;
        }
        Need(w.Act(gunner,new Order{op="room",n=(int)(fromWatch?Room.Lookout:Room.Gun),m=fromWatch?0:4}),"post");
    }
    host.Send=(_,data)=>guest.Receive(0,data);guest.Send=(_,data)=>host.Receive(17,data);
    guest.Request(new Passage{name="Beacon",design=design,crew=4,join=-1});
    var panel=new Instruments(guest);panel.Press("look:2");
    var batch=new Salvos.Batch();var rows=new Queue<string>();
    Bolt round=null;int first=0,hit=0;
    while(w.frame<(raid?1200:630)) {
        host.Tick();
        if(raid && w.frame<630)continue;
        if(guest.State.frame<1 || guest.Self.room!=Room.Lookout)continue;
        int tick=w.frame;
        // A send on the fire tick must precede the order (+3 first-seen case).
        if(!raid && tick==510-lag)Need(w.Act(gunner,new Order{op="fire",n=own.id,m=(int)Area.Hull,k=kind}),"launch");
        if(round==null){
            round=w.shots.FirstOrDefault(b=>b.target==own.id);
            if(round!=null){first=tick;Need(round.kind==kind,"unexpected ammunition");}
        }
        if(round!=null && !w.shots.Contains(round) && hit==0){
            hit=tick;
            Need(w.events.Any(e=>e.frame==tick && e.ship==round.owner && e.kind=="impact") && w.holes.Any(h=>h.ship==own.id),"no swept hit");
        }
        var packet=tick%3==0 ? new {world=guest.State,ui=panel.View(),id=guest.Id} : null;
        if(packet!=null){
            Need(packet.world.frame==tick && packet.ui.room==4 && packet.ui.sightNote=="","lookout clock or lock");
            if(round!=null) Need(packet.ui.locked==round.owner,"watch bearing");
        }
        batch.Compose(guest.State,guest.Vessel,guest.Self,World.Dt);
        var vertices=Enumerable.Range(0,batch.count).SelectMany(i=>{
            var v=batch.vertices[i];return new[]{v.point.x,v.point.y,v.point.z,v.uv.x,v.uv.y};
        }).ToArray();
        rows.Enqueue(Codec.Print(new {key,tick,packet,vertices,at=hit==0?round?.p:null}));
        if(round==null && rows.Count>10)rows.Dequeue();
        if(hit>0 && tick%3==0)break;
    }
    Need(hit>0,"no resolution");
    Console.WriteLine($"{key}: {first} to {hit}; {round.id}, {rows.Count} draws");
    stream.WriteLine(Codec.Print(new {key,design,metres,kind,first,hit,id=round.id,owner=round.owner,fromWatch}));
    foreach(string row in rows)stream.WriteLine(row);
}
