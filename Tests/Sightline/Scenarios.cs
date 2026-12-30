using System;
using System.Globalization;
using System.Runtime.Loader;
using Solar;
using static System.MathF;

sealed class Sample {
    public string tag;
    public float az,el,zoom,dt,dx,dy,wheel,tx,ty;
    public int width,height;
    public bool reset,focus,beginDrag;
}

static class Scenarios {
    static GameSession g;
    static Instruments panel;
    static Capture capture;
    static Ship rival;
    static World W=>g.State;
    static Ship S=>g.Vessel;
    static Hand H=>g.Self;
    static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static void Begin(int design,bool inclined=false){
        g=new GameSession();g.Begin(new Passage{design=design,crew=4,name="Sightline"});
        W.automated=false;
        if(inclined){
            S.p=Orbit.Point(.73f,1270,-.55f);
            S.f=new V(.37f,.2f,1).Plane(S.Up()).Unit();
        }
        panel=new Instruments(g);capture=new Capture();
        rival=W.Launch(233,"Target",design);Lock(rival);
    }
    static void Place(Ship other,float x,float y,float z){
        other.p=S.At(x,y,z);other.f=S.f.Plane(other.Up()).Unit();other.v=default;
    }
    static void Lock(Ship t){panel.Press("target:"+t.id);Need(panel.Target==t.id,"target command");}
    static void Post(Room room,int slot=0){
        panel.Press(room==Room.Gun?"gun:"+slot:room==Room.Lookout?"look:"+slot:"helm");
        Need(H.room==room&&H.slot==slot,"station command");
    }
    static void Record(string tag,float az=0,float el=0,float zoom=72,bool focus=false,bool reset=true,
                       float dt=1f/60,int width=1600,int height=900,bool beginDrag=false,float dx=0,float dy=0,
                       float wheel=0,float tx=0,float ty=0){
        var sample=new Sample{tag=tag,az=az,el=el,zoom=zoom,focus=focus,reset=reset,dt=dt,width=width,height=height,
                              beginDrag=beginDrag,dx=dx,dy=dy,wheel=wheel,tx=tx,ty=ty};
        var ui=panel.View();var other=W.Find(ui.locked);
        Need(H.hp>0&&!ui.defending&&ui.tab==0&&World.Sight(S.p,ui.point),tag+": not a clear orbit lock");
        bool station=H.room==Room.Gun||H.room==Room.Lookout;
        var mount=ui.mount;var from=S.At(mount.x,mount.y,mount.z);
        Need(!station||World.Sight(from,ui.point),tag+": obstructed from station");
        bool? accepted=null;Bolt bolt=null;float? trimVelocityDelta=null;
        if(station){
            // Exercise the authoritative fire order on an independent snapshot. Never reset cooldowns between trials.
            var copy=Codec.Read<World>(Codec.Print(W));
            accepted=copy.Act(g.Id,new Order{op="fire",n=ui.locked,k=ui.kind,m=ui.zone,x=tx,y=ty});
            Need(copy.shots.Count==W.shots.Count+(accepted.Value?1:0),tag+": shot count");
            if(accepted.Value)bolt=copy.shots[copy.shots.Count-1];
            if(tag.StartsWith("pole/")){
                var neutral=Codec.Read<World>(Codec.Print(W));
                Need(accepted.Value&&neutral.Act(g.Id,new Order{op="fire",n=ui.locked,k=ui.kind,m=ui.zone}),tag+": neutral control");
                trimVelocityDelta=V.Distance(bolt.v,neutral.shots[neutral.shots.Count-1].v);
                Need(tag.StartsWith("pole/lookout-")?trimVelocityDelta==0:trimVelocityDelta>1,tag+": axial vs near-pole trim");
            }
        }
        var native=capture.Record(g,ui,sample);
        var aim=other==null?ui.point:World.Aim(other,ui.zone);
        Console.WriteLine(Codec.Print(new {id=g.Id,sample,ui,world=W,native,accepted,bolt,aim,from,trimVelocityDelta}));
    }
    static void OrbitSamples(int design){
        Begin(design);
        float roof=design==2?3.9f:6.1f;
        foreach(var (key,x,y,z) in new (string,float,float,float)[]{
            ("front",66,0,176),("behind-player",19,0,-49),("rear-port",-54,roof,-238),("rear-starboard",54,roof,-238),
            ("dead-aft",0,roof,-235),("up",0,144,0),("down",0,-113,0),("high-forward",0,177,84),
            ("low-forward",0,-135,64),("beam",200,roof,0),("near-left",-67,0,-71.95f),("near-right",67,0,-72.05f)}){
            Place(rival,x,y,z);
            foreach(float az in new[]{0,90,179.9f,180.1f,270,359.9f,360.1f,-.1f})
                Record("axis/"+key,az);
            foreach(float zoom in new[]{32,72,152}){
                Record("focus/"+key,zoom:zoom,focus:true,width:1280,height:960);
                foreach(float el in new[]{-53,78})Record("pitch/"+key,az:27,el:el,zoom:zoom,width:2560,height:1080);
            }
        }
        Place(rival,105,5,197);
        Record("drag/start",az:357,beginDrag:true);
        foreach(int dx in new[]{88,88,-88,-88})Record("drag/right-left",reset:false,dx:dx,dt:1);
        foreach(int sign in new[]{-1,1})Record("drag/limit",reset:false,dy:sign*1400,wheel:sign*3000,dt:1);
        Begin(design,true);
        foreach(float x in new[]{-.03f,0,.03f})foreach(float y in new[]{127,-103}){
            Place(rival,x,y,0);Record("inclined/pole");Record("inclined/focus",focus:true,zoom:32);
        }
        foreach(float a in new[]{-179.9f,-135,-90,-63.5f,-.1f,0,.1f,63.5f,90,135,179.9f}){
            Place(rival,208*Sin(a*PI/180),-12,208*Cos(a*PI/180));
            Record("inclined/compass",az:359.95f,el:17);
        }
    }
    static void Sailing(int design){
        Begin(design,true);Place(rival,16,2,203);
        for(int frame=0;frame<=264;frame++){
            if(frame%8==0)Need(g.Input(new Order{op="move",x=1}),"yaw");
            g.Tick();
            if(frame%3==0)Record("yaw/turn",el:12,reset:frame==0,dt:.1f);
        }
        Begin(design);Place(rival,-99,0,-205);rival.f=S.Right().Plane(rival.Up()).Unit();
        for(int frame=0;frame<=240;frame++){
            if(frame%8==0)Need(W.Act(233,new Order{op="move",z=1}),"crossing helm");
            g.Tick();
            if(frame%3==0)Record("crossing/astern",reset:frame==0,dt:.1f);
        }
        Need(V.Dot(rival.p-S.p,S.Right())>20,"stern crossing did not complete");
    }
    static void Stations(int design){
        Begin(design,true);
        for(int slot=0;slot<8;slot++){
            Post(Room.Gun,slot);
            int side=slot%2==0?-1:1;
            Place(rival,side*134,24,117);
            for(int area=0;area<7;area++){
                panel.Press("area:"+area);Record("battery/section-"+slot+"-"+area);
            }
            panel.Press("area:1");
            foreach(int sign in new[]{-1,1})Record("battery/trim",tx:sign*.33f,ty:sign*.23f);
            Place(rival,-side*150,13,16);Record("park/opposite");
            Place(rival,0,15,190);Record("park/axial");
            Place(rival,side*165,5,20);rival.leader=S.id;Record("park/friendly");rival.leader=0;
            panel.Press("target:-1");Record("park/port");Lock(rival);
        }
        Begin(design);Post(Room.Gun,1);
        var m=World.Muzzle(design,1);
        foreach(float d in new[]{509.8f,510,510.2f,522}){
            Place(rival,m.x+d,m.y,m.z);Record("range/muzzle-"+d);
        }
        Place(rival,145,0,30);rival.protection=3;Record("range/grace");rival.protection=0;
        Place(rival,146,0,22);S.ammo=0;Record("range/empty");S.ammo=70;
        panel.Press("primary");Need(W.shots.Count==1&&H.delay>0,"live fire command");Record("range/reload");
        foreach(var station in new[]{Room.Gun,Room.Lookout}){
            Begin(design);Place(rival,81,0,22);
            var crew=W.Enlist(344,"Other",S.id);
            Need(crew!=null&&W.Act(crew.id,new Order{op="room",n=(int)station,m=1}),"crew transfer");
            Need(W.Act(crew.id,new Order{op="fire",n=rival.id,k=0,m=1}),"previous gunner fires");
            Need(W.Act(crew.id,new Order{op="room",n=(int)Room.Cabin}),"previous gunner leaves");
            Post(station,1);Need(H.delay==0&&W.shots.Count==1,"fresh hand, cooling station");
            Record($"range/relief-{station}-reload");
        }
        Begin(design);Post(Room.Gun,1);
        for(int kind=0;kind<4;kind++){
            panel.Press("kind:"+kind);
            Place(rival,m.x+36,m.y,m.z+196);rival.v=S.Right()*-30;
            Record("lead/crossing-"+kind);Record("lead/countertrim-"+kind,tx:1);
            Place(rival,m.x+42,m.y,m.z+196);Record("lead/inward-"+kind,tx:-1);
        }
        Begin(design);Post(Room.Lookout,2);
        foreach(float d in new[]{90,109.99f,110,110.01f,212,520}){
            Place(rival,d,0,0);Record("watch/range-"+d);
        }
        foreach(int sign in new[]{-1,1}){
            // Deliberately axial sight: horizontal trim cannot define a tangent.
            var seat=World.Seat(Room.Lookout,2);
            Place(rival,seat.x,seat.y+sign*86,seat.z);
            Record("pole/lookout-"+sign,tx:.45f);
            Place(rival,seat.x+1,seat.y+sign*86,seat.z);
            Record("pole/near-"+sign,tx:.45f);
        }
        Place(rival,82,0,0);rival.protection=4;Record("watch/grace");rival.protection=0;
        for(int k=0;k<4;k++){
            Post(Room.Lookout,k);panel.Press("target:-1");Record("park/lookout-"+k);Lock(rival);
        }
    }
    static void Traverse(int design){
        Begin(design,true);
        foreach(int slot in new[]{0,7})foreach(int fore in new[]{-1,1}){
            int side=slot==0?-1:1;
            var m=World.Muzzle(design,slot);
            Post(Room.Lookout,1);Place(rival,side*130,5,80);panel.Press("spot");
            Need(rival.spot>0,"real mark from watch");
            Post(Room.Gun,slot);
            foreach(float dot in new[]{.1199f,.12f,.1201f,.16f}){
                Place(rival,m.x+side*dot*145,m.y,m.z+fore*Sqrt(1-dot*dot)*145);
                foreach(float tx in new[]{-1f,0f,1f})Record($"lead/limit-{slot}-{fore}-{dot}",tx:tx);
                if(dot==.1201f)foreach(float ty in new[]{-.55f,.55f})Record($"lead/elevated-{slot}-{fore}",ty:ty);
            }
            Place(rival,m.x+side*36,m.y,m.z+196);rival.v=S.Right()*(-side*30);
            Record("lead/marked");Record("lead/countertrim-marked",tx:side);
        }
    }
    static void Reacquire(int design){
        foreach(var room in new[]{Room.Gun,Room.Lookout}){
            Begin(design);Post(room,1);
            var second=W.Launch(234,"Second",design);
            Place(rival,42,3,78);Place(second,room==Room.Gun?42:-41,-6,-78);
            Record("swap/initial");Lock(second);
            for(int k=0;k<20;k++)Record("swap/"+room+"-"+k,reset:false);
        }
        Begin(design);Post(Room.Gun,1);Place(rival,110,0,-30);panel.Press("area:4");
        for(int tick=0;tick<=90;tick++){
            if(tick%8==0)Need(W.Act(233,new Order{op="move",z=1,x=.92f}),"turning target");
            g.Tick();
            Record("tracking/turning-drive",reset:tick==0,dt:1f/30);
        }
        Begin(design);Place(rival,-150,5,-225);Record("trim/helm-offscreen",tx:.2f);
        Place(rival,45,0,160);rival.leader=S.id;Record("trim/helm-friendly",tx:.2f);
        panel.Press("target:-1");Record("trim/helm-port",tx:.2f,focus:true,zoom:132);
    }
    static void Main(string[] args){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        AssemblyLoadContext.Default.Resolving+=(ctx,id)=>id.Name.StartsWith("UnityEngine.",StringComparison.Ordinal)?
            ctx.LoadFromAssemblyPath(System.IO.Path.Combine(args[0],id.Name+".dll")):null;
        foreach(int design in new[]{2,5,10,24}){OrbitSamples(design);Sailing(design);Stations(design);Traverse(design);Reacquire(design);}
    }
}
