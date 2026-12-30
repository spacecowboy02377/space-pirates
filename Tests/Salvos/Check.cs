// Run the actual World, linked with the managed part of the Unity effect. No saves or Editor.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using static System.MathF;

static class Check {
    static readonly JsonSerializerOptions Json=new JsonSerializerOptions{IncludeFields=true};
    static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
    static V Vec(JsonElement a)=>new V(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle());
    static World Duel(int design,int side,float range=320){
        var w=new World();var s=w.Launch(11,"Gale",design);var t=w.Launch(12,"Rival",5);
        s.p=Orbit.Point(.19f,1260,.27f);s.f=new V(.32f,.1f,1).Plane(s.Up()).Unit();
        t.p=s.p+(s.Right()*side+s.f*(side==0?1:.24f)).Unit()*range;t.f=s.f.Plane(t.Up()).Unit();
        return w;
    }
    static Bolt Fire(World w,int slot,int kind,bool lookout=false){
        var target=w.ships[1];var h=w.Player(11);
        if(kind!=4)Need(w.Act(11,new Order{op="room",n=(int)(lookout?Room.Lookout:Room.Gun),m=slot}),"man station");
        Need(w.Act(11,new Order{op=kind==4?"special":"fire",k=kind,n=target.id,m=1,x=.13f,y=-.09f}),"real fire order");
        return w.shots.Last();
    }
    static void Mounts(){
        using var file=JsonDocument.Parse(File.ReadAllBytes("Art/Anchors/fleet.json"));
        var batch=new Salvos.Batch();float error=0;int count=0;
        using var log=new StreamWriter("Tests/Salvos/obj/mounts.jsonl");
        foreach(var hull in file.RootElement.EnumerateObject())for(int slot=-1;slot<12;slot++){
            bool lookout=slot>=8;int design=int.Parse(hull.Name),side=slot<0?0:slot%2==0?-1:1;
            var w=Duel(design,side,lookout?96:320);var s=w.ships[0];var h=w.Player(11);
            int kind=slot<0?4:lookout?2:slot/2;
            var b=Fire(w,lookout?slot-8:slot,kind,lookout);
            var m=lookout?World.Seat(Room.Lookout,slot-8):Vec((slot<0?hull.Value.GetProperty("lance"):hull.Value.GetProperty("guns")[slot]).GetProperty("center"));
            V origin=s.At(m.x,m.y,m.z);Need(V.Distance(origin,b.p)<.0003f,"Bolt must start at measured face");
            s.throttle=.8f;w.events.Clear(); // rolling event list may have discarded this shot
            var path=new[]{b.p,default,default,default};
            for(int tick=1;tick<=3;tick++){w.Step();path[tick]=b.p;}
            batch.Clear();batch.Compose(w,s,h,World.Dt);
            Need(batch.live==1,"live round");var track=batch.shots[0];
            Need(track.age==3,"age comes from Bolt.life, including the first late snapshot");
            for(int i=0;i<=3;i++)error=Max(error,V.Distance(path[3-i],track.p[i]));
            Need(error<.001f,"wind reconstruction >1mm");
            log.WriteLine(JsonSerializer.Serialize(new{w.frame,w.shots,w.events,w.ships,h,path},Json));count++;
        }
        Console.WriteLine($"{count} real shots, all measured guns/lances and lookout seats; max path error {1000*error:F4} mm");
    }
    static V Center(Salvos.Batch b,int i)=>(b.vertices[i].point+b.vertices[i+1].point+b.vertices[i+2].point+b.vertices[i+3].point)*.25f;
    static void Projectiles(){
        using var log=new StreamWriter("Tests/Salvos/obj/sparse.jsonl");
        var batch=new Salvos.Batch();int samples=0;float maxError=0,drift=0;
        for(int kind=0;kind<5;kind++){
            var w=Duel(24,kind==4?0:1,400);var s=w.ships[0];var h=new Hand{room=Room.Helm,ship=s.id};
            var shot=Fire(w,3,kind);w.events.Clear();var path=new V[160];batch.Clear();
            w.ships[1].throttle=.85f;
            for(int age=0;w.shots.Count>0;age++){
                path[age]=shot.p;
                if(age%3==0){
                    samples++;batch.Compose(w,s,h,.1f);
                    var recent=Enumerable.Range(0,Math.Min(age,7)+1).Select(i=>path[age-i]).ToArray();
                    log.WriteLine(Codec.Print(new{kind,age,path=recent,batch.count,w=new{w.frame,w.events,w.shots,w.ships,h}}));
                    if(V.Distance(s.p,shot.p)>=550){Need(batch.count==0,"range culling");w.Step();continue;}
                    Need(batch.count>=12&&batch.count%4==0,$"core quads for kind {kind} age {age} distance {V.Distance(s.p,shot.p)} sight {World.Sight(s.p,shot.p)} count {batch.count}");
                    Need(V.Distance(shot.p,Center(batch,0))<.0003f,"glowing core centered on Bolt");
                    var track=batch.shots[0];
                    for(int i=0;i<=track.steps;i++)maxError=Max(maxError,V.Distance(path[age-i],track.p[i]));
                    if(age>=9){
                        int segments=new[]{5,7,2,2,5}[kind];int last=20+16*segments; // three core, two dart, then two split ribbons
                        Need(V.Distance(batch.vertices[last-1].point,path[age-segments])<.01f,"finite trail clipped to recent motion");
                        Need(V.Distance(batch.vertices[last-2].point,batch.vertices[last-1].point)<.25f*V.Distance(batch.vertices[last-4].point,batch.vertices[last-3].point),"pointed taper");
                        drift=Max(drift,V.Distance(path[age-segments],shot.p-shot.v*(World.Dt*segments)));
                        if(kind>=3)for(int i=last+8;i<batch.count;i+=4){
                            Need(V.Distance(batch.vertices[i].point,batch.vertices[i-5].point)<.0005f&&
                                V.Distance(batch.vertices[i+1].point,batch.vertices[i-6].point)<.0005f,"open seam in spectral filament");
                        }
                    }
                }
                w.Step();
            }
            batch.Compose(w,s,h,World.Dt);Need(batch.count==0,"no lingering beam or core after impact or expiry");
            log.WriteLine(Codec.Print(new{kind,age=w.frame,batch.count,w=new{w.frame,w.events,w.shots,w.ships,h}}));
        }
        Need(drift>.03f&&maxError<.02f,"curvature and sparse trajectory accuracy");
        Console.WriteLine($"{samples} snapshots at 10 Hz, five ammunition types: max path error {maxError*1000:F3} mm, max bend from straight {drift:F3} m");
    }
    static void Lifecycle(){
        var batch=new Salvos.Batch();var w=Duel(10,1);var s=w.ships[0];var h=new Hand{room=Room.Helm,ship=s.id};
        var b=Fire(w,1,0);V muzzle=b.p;
        for(int i=0;i<3;i++)w.Step();
        batch.Compose(w,s,h,0);
        Need(batch.count>20+8*3,"cinders and flash");
        Need(V.Distance(batch.vertices[21].point,b.p)<.0005f,"tapered strip must interpolate through the axis at the hot spine");
        Need(Enumerable.Range(0,batch.count/4).Any(i=>V.Distance(muzzle,Center(batch,4*i))<.0005f),"detached flash at true muzzle");
        int initial=batch.count;
        var signal=w.events.Last();w.events.Clear();batch.Compose(w,s,h,0);Need(batch.count==initial,"no double flash");
        w.events.Add(signal);batch.Compose(w,s,h,World.Dt/2);
        Need(V.Distance(Center(batch,0),b.p+b.v*(World.Dt/2))<.011f,"subtick travel");
        batch.Compose(w,s,h,.23f);Need(batch.count==0,"stale snapshot quiescent");
        batch.Clear();Need(batch.count==0&&batch.live==0,"reset");
        batch.Compose(w,s,h,0);Need(batch.count==initial,"pool reuse");
        h.room=Room.Cabin;batch.Compose(w,s,h,0);Need(batch.count==0,"cabin");
        h.room=Room.Market;batch.Compose(w,s,h,0);Need(batch.count==0,"market");
        h.room=Room.Helm;
        var close=Duel(2,1,28);var source=close.ships[0];var bolt=Fire(close,3,3);var from=bolt.p;
        for(int i=0;i<3;i++)close.Step();Need(close.shots.Count==0,"hit occurred between snapshots");
        batch.Clear();batch.Compose(close,source,h,0);
        Need(batch.count>0&&V.Distance(Center(batch,0),from)<.0005f,"point-blank event retains muzzle, not a phantom bolt");
        batch.Compose(close,source,close.Player(11),0);Need(batch.count==0,"own scope stays clear");
        close.events.Clear();close.Say(source,"bullet","sidearm",11,from,12);
        batch.Compose(close,source,h,0);Need(batch.count==0,"fencing owns sidearms");
        for(int i=0;i<8;i++)close.Step();batch.Compose(close,source,h,0);Need(batch.count==0,"old events");
        batch.Compose(w,s,h,0);Need(batch.count==initial,"rewind clears previous tracks");
        Console.WriteLine("Shot, subframe, stale, reset/reuse, cabin, market, point-blank, sight, sidearm, rewind OK");
    }
    static World Volley(int design,int side){
        var w=new World();var s=w.Launch(11,"Gale",design,6);
        var t=w.Launch(12,"Port",5);var bow=w.Launch(13,"Bow",10);
        s.p=Orbit.Point(.08f,1280,.13f);s.f=new V(.2f,.07f,1).Plane(s.Up()).Unit();
        t.p=s.p+s.Right()*(292*side)+s.f*38;t.f=s.f.Plane(t.Up()).Unit();
        bow.p=s.p+s.f*360;bow.f=s.Right().Plane(bow.Up()).Unit();
        for(int i=0;i<4;i++){
            int slot=i*2+(side==1?1:0),id=w.people[i+1].id;
            Need(w.Act(id,new Order{op="room",n=(int)Room.Gun,m=slot}),"battery");
            Need(w.Act(id,new Order{op="fire",k=i,m=1,n=t.id,x=(i-1)*.19f,y=(i%2==0?.18f:-.18f)}),"salvo");
        }
        Need(w.Act(11,new Order{op="special",m=1,n=bow.id,y=.15f}),"lance");
        return w;
    }
    static void Trace(){
        const string dir="Tests/Salvos/obj/";
        var batch=new Salvos.Batch();
        using var records=new StreamWriter(dir+"volley.jsonl");using var geo=new BinaryWriter(File.Create(dir+"vertices.bin"));
        using var atlas=new BinaryWriter(File.Create(dir+"atlas.bin"));
        foreach(var c in Salvos.Atlas()){atlas.Write(c.r);atlas.Write(c.g);atlas.Write(c.b);atlas.Write(c.a);}
        foreach(int design in new[]{2,5,10,24}){
            int side=design==2||design==10?-1:1;var w=Volley(design,side);var s=w.ships[0];var h=w.Player(11);batch.Clear();
            for(int tick=0;tick<=12;tick++){
                for(int step=0;step<4;step++){
                    float dt=World.Dt/4;batch.Compose(w,s,h,dt);
                    records.WriteLine(JsonSerializer.Serialize(new{design,side,step,dt,w.frame,w.shots,w.events,ship=s,h,batch.count},Json));
                    for(int v=0;v<batch.count;v++){
                        var a=batch.vertices[v];geo.Write(a.point.x);geo.Write(a.point.y);geo.Write(a.point.z);geo.Write(a.uv.x);geo.Write(a.uv.y);
                    }
                }
                w.Step();
            }
        }
    }
    static void Stress(){
        var w=Duel(24,1);var s=w.ships[0];var h=new Hand{room=Room.Helm,ship=s.id};var gun=w.Player(11);
        // Accelerate only cooldowns/ammo for a single-tick cap burst; all Bolt fields,
        // spawn transforms, IDs, event eviction and subsequent steps are the actual sim.
        for(int i=0;i<96;i++){
            int k=i%5,slot=1+i%4*2;gun.delay=s.special=0;s.ammo=70;
            Need(w.Act(11,new Order{op="room",n=(int)(k==4?Room.Helm:Room.Gun),m=k==4?0:slot}),"station");
            Need(w.Act(11,new Order{op=k==4?"special":"fire",k=k,n=w.ships[1].id,m=1,x=Sin(i*1.8f),y=Cos(i*.79f)}),"cap fire");
        }
        Need(w.shots.Count==96&&w.events.Count==24,"real shot/event caps");
        for(int i=0;i<3;i++)w.Step();
        var batch=new Salvos.Batch();batch.Compose(w,s,h,.1f);int count=batch.count;
        Need(batch.live==96&&count>0&&count<=batch.vertices.Length,"pool capacity");
        File.WriteAllText("Tests/Salvos/obj/cap.json",JsonSerializer.Serialize(new{w.frame,w.shots,w.events,w.ships,h,count},Json));
        var watch=new System.Diagnostics.Stopwatch();const int reps=1000;
        for(int i=0;i<300;i++){batch.Clear();batch.Compose(w,s,h,0);}
        long start=GC.GetAllocatedBytesForCurrentThread();watch.Start();
        for(int i=0;i<reps;i++)batch.Compose(w,s,h,0);
        watch.Stop();double steady=watch.Elapsed.TotalMilliseconds/reps;watch.Restart();
        for(int i=0;i<reps;i++){batch.Clear();batch.Compose(w,s,h,0);}
        watch.Stop();long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Need(bytes==0,"managed batch allocated after warmup");
        Console.WriteLine($"96 rounds: {count} vertices / {count/2} triangles / {count*20} upload bytes; managed compose {steady:F4} ms, cold snapshot {watch.Elapsed.TotalMilliseconds/reps:F4} ms; {bytes} managed B in {reps*2} draws");
        w.shots.Reverse();w.Step();batch.Compose(w,s,h,World.Dt);
        for(int i=0;i<96;i++)Need(batch.shots[i].id==w.shots[i].id&&V.Distance(batch.shots[i].p[1],w.shots[i].p-w.shots[i].v*World.Dt)<.001f,"match by opaque ID, not array order");
    }
    // Command both helms first, then launch *between* two 10 Hz wire packets.
    // Only the independent reference path is allowed to see every 30 Hz step.
    static void Moving(){
        using var log=new StreamWriter("Tests/Salvos/obj/moving.jsonl");
        var batch=new Salvos.Batch();
        for(int kind=0;kind<5;kind++){
            int design=new[]{2,5,10,24,24}[kind],side=kind==4?0:kind%2==0?-1:1;
            var w=Duel(design,side,165);var s=w.ships[0];var t=w.ships[1];
            if(side==0)t.f=s.Right().Plane(t.Up()).Unit();
            for(int i=0;i<36;i++){
                if(i==0||i==12){
                    Need(w.Act(11,new Order{op="move",z=.24f}),"advance shooter");
                    Need(w.Act(12,new Order{op="move",z=.52f}),"advance target");
                }
                w.Step();
            }
            batch.Clear();batch.Compose(w,s,w.Player(11),0);Need(batch.count==0,"pre-fire quiet");
            w.Step();var start=t.p;float speed=t.v.Length();int launch=w.frame;
            Need(speed>10&&s.v.Length()>3,"ships must be underway before launch");
            var gunner=w.people[1];var lookout=w.people[2];
            Need(w.Act(lookout.id,new Order{op="room",n=(int)Room.Lookout,m=0})&&w.Act(lookout.id,new Order{op="spot",n=t.id}),"rangefinder");
            if(kind!=4)Need(w.Act(gunner.id,new Order{op="room",n=(int)Room.Gun,m=side>0?3:2}),"crew station");
            Need(w.Act(kind==4?11:gunner.id,new Order{op=kind==4?"special":"fire",n=t.id,m=(int)Area.Hull,k=kind}),"moving fire order");
            var bolt=w.shots.Single();var muzzle=bolt.p;
            Need(bolt.target==t.id&&bolt.kind==kind&&V.Cross(t.v,bolt.v.Unit()).Length()>8,"crossing target");
            var snapshots=new System.Collections.Generic.List<World>();var counts=new System.Collections.Generic.List<int>();
            var path=new System.Collections.Generic.List<V>();
            float worst=0;int frames=0;World packet=null;V atHit=default;
            while(w.frame-launch<160){
                if(w.shots.Count!=0)path.Add(bolt.p);
                else if(w.frame-launch==path.Count)atHit=t.p;
                if(w.frame%3==0){
                    packet=Codec.Decode(Codec.Snapshot(w));
                    Need(packet!=null&&packet.frame==w.frame,"wire round trip");snapshots.Add(packet);
                }
                if(packet!=null)for(int sub=0;sub<2;sub++){
                    batch.Compose(packet,packet.Find(s.id),packet.Player(11),World.Dt/2);
                    counts.Add(batch.count);
                    if(packet.shots.Count==0){Need(batch.live==0&&batch.count==0,"post-impact idle");continue;}
                    Need(batch.count>0&&batch.live==1,"only the observed bolt");
                    if(sub==0&&w.shots.Count==1){
                        float miss=V.Distance(Center(batch,0),bolt.p);frames++;
                        if(w.frame%3==0)Need(miss<.0003f,"sampled moving head");
                        worst=Max(worst,miss);
                    }
                }
                if(packet!=null&&packet.shots.Count==0&&w.frame%3==2)break;
                w.Step();
            }
            var impact=w.events.SingleOrDefault(e=>e.ship==s.id&&e.kind=="impact");
            Need(impact!=null&&t.lastHit==s.id&&t.hull<100&&V.Distance(impact.at,bolt.p)<.001f,$"kind {kind} real swept impact");
            Need(impact.frame-launch==path.Count&&snapshots.Last().shots.Count==0&&frames>=5&&worst<.1f,"moving playback");
            float travelled=V.Distance(start,atHit);
            Need(travelled>3,"target changed position during flight");
            if(kind==1)Dropout(batch,snapshots.ToArray());
            log.WriteLine(Codec.Print(new{kind,design,speed,start,launch,muzzle,path,snapshots,counts,impact,travelled,atHit,worst,frames}));
            Console.WriteLine($"Moving {kind}: {speed:F2} m/s at launch, {travelled:F2} m to impact, impact +{path.Count} ticks, {frames} comparisons, max predicted error {worst*1000:F2} mm");
        }
    }
    static void Dropout(Salvos.Batch batch,World[] packets){
        void Draw(int index,float dt){var w=packets[index];batch.Compose(w,w.ships[0],w.Player(11),dt);}
        batch.Clear();Draw(4,0);Draw(4,.1f);V predicted=Center(batch,0);
        Draw(4,.09f);Need(batch.count>0&&V.Distance(predicted,Center(batch,0))<.0003f,"freeze after 100 ms");
        Draw(4,.04f);Need(batch.count==0,"stale guided packet");
        // Two packets lost. No old steering is known; rebuild only from observations.
        Draw(7,0);Need(batch.shots[0].steps==1&&V.Distance(Center(batch,0),packets[7].shots[0].p)<.0003f,"guided restart");
        Draw(8,0);Need(batch.shots[0].steps==4,"recover three ticks");
        Draw(9,0);Need(batch.shots[0].steps==7,"recover full guided history");
        Console.WriteLine("Guided dropout: 100 ms prediction cap, stale hidden, 1/4/7 observed history ticks on recovery");
    }
    public static void Main(){Mounts();Projectiles();Lifecycle();Trace();Stress();Moving();}
}
