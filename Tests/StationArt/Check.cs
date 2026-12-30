using System;
using System.Linq;
using Solar;
using UnityEngine;

static partial class Check {
    static readonly StageKit kit=new StageKit();
    static readonly GameObject lower=new GameObject(),upper=new GameObject();
    static Stations stations;
    static GameObject Low=>lower.transform.children.Single();
    static GameObject High=>upper.transform.children.Single();
    static void Capture(){
        stations=new Stations(kit,lower,upper);
        var mat=Low.mat;
        Require(kit.kept.Count==4&&kit.kept.Contains(mat)&&kit.kept.Contains(mat.map),"palette and material must be stage-owned");
        Require(mat.validated&&mat.name=="SolarRendering/UnlitEmissive"&&mat.map.filterMode==FilterMode.Point,"wrong HDRP template / palette");
        Require(mat.gain.r==2&&mat.gain.g==2&&mat.gain.b==2,"palette exposure");
        var meshes=new[]{Low,High}.Select(o=>{
            Require(o.mat==mat && kit.kept.Contains(o.mesh),"mesh lifetime");
            Require(!o.renderer.enabled&&!o.renderer.receiveShadows&&o.renderer.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.Off,"visible on boot / casts shadows");
            var xyz=o.mesh.vertices.SelectMany(v=>new[]{v.x,v.y,v.z}).ToArray();
            var uv=o.mesh.uv.SelectMany(v=>new[]{v.x,v.y}).ToArray();return new {xyz,uv};
        }).ToArray();
        var rgba=mat.map.pixels.SelectMany(c=>new int[]{c.r,c.g,c.b,c.a}).ToArray();
        Console.WriteLine(Codec.Print(new{meshes,rgba,cabin=Compartment.Layout(),deck=Compartment.Deck()}));
    }
    static void Require(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static GameSession Start(){
        var game=new GameSession();game.Begin(new Passage{design=5,name="Mate",crew=3});return game;
    }
    static void Witness(GameSession game,string name,int show,int focus){
        var w=game.State;var h=game.Self;var ship=w.Find(World.On(h));var ui=new Instruments(game).View();
        var before=Codec.Print(w);var result=Stations.Select(w,ship,h);
        Require(result.show==show && result.focus==focus,$"{name}: got {result}; wanted {show} / {focus}");
        stations.Draw(w,ship,h);
        var current=h.room==Room.Cabin?Low:High;
        Require(current.renderer.enabled==(show!=0)&&!(current==Low?High:Low).renderer.enabled,name+": wrong room visibility");
        int writes=current.mesh.writes;stations.Draw(w,ship,h);Require(current.mesh.writes==writes,name+": idle upload");
        Require(before==Codec.Print(w),name+": renderer mutated the simulation");
        var indices=current.renderer.enabled?current.mesh.indices:null;var site=w.Nearby(h,game.Vessel).at;
        Console.WriteLine(Codec.Print(new {name,h,ship,ui.useLabel,w.people,w.ships,show,focus,indices,site}));
    }
    static void Landing(string name,Room room,Touch use,int slot,float x,float z){
        var game=Start();var h=game.Self;var controls=new Instruments(game);
        controls.Press(room==Room.Cabin?"cabin":"deck");h.x=x;h.z=z;
        var prompt=game.State.Nearby(h,game.Vessel);
        Require(prompt.type==use&&prompt.slot==slot&&prompt.at.x==x&&prompt.at.z==z,name+": not the walk-up position");
        var hatch=use==Touch.Up||use==Touch.Down;
        Witness(game,name,room==Room.Cabin?511:31,hatch?1:2<<slot);
        // A player who walks onto the actual bronze plaque, not the pedestal,
        // must also be able to use the advertised control.
        var mesh=(room==Room.Cabin?Low:High).mesh;
        var rim=mesh.indices.Where(i=>(int)(mesh.uv[i].x*8)==1).Distinct().Skip((hatch?0:slot+1)*8)
            .Take(8).Select(i=>mesh.vertices[i]).ToArray();
        Require(rim.Length==8,name+": missing backplate");
        h.x=rim.Average(p=>p.x);h.z=rim.Average(p=>p.z);game.State.Walk(h,game.Vessel);
        var mark=game.State.Nearby(h,game.Vessel);
        Require(mark.type==use&&mark.slot==slot,$"{name}: plaque ({h.x}, {h.z}) activates {mark.type} / {mark.slot}");
        Witness(game,name+" plate",room==Room.Cabin?511:31,hatch?1:2<<slot);
        h.x=x;h.z=z;controls.Press("use");
        var expected=use==Touch.Up?Room.Deck:use==Touch.Down?Room.Cabin:use==Touch.Battery?Room.Gun:Room.Lookout;
        Require(h.room==expected&&h.slot==slot,name+": E took a different station");
        if(!hatch){controls.Press("use");Require(h.room==room&&h.x==x&&h.z==z,name+": wrong exit");}
    }
    static void Reach(){
        var g=Start();var h=g.Self;var w=g.State;var s=g.Vessel;
        h.room=Room.Deck;
        h.z=-3;Witness(g,"approachDeck",31,0);
        h.z=-7.50f;Witness(g,"windscreen wins overlap",31,16);
        h.z=-7.55f;Witness(g,"stern wins overlap",31,4);
        h.z=0;h.x=1.45f;Witness(g,"hatch nearer",31,1);
        h.x=1.55f;Witness(g,"starboard nearer",31,8);
        h.x=0;h.z=1.7f;Witness(g,"outside strict reach",31,0);
        h.z=1.69f;Witness(g,"inside strict reach",31,1);
        h.z=0;
        foreach(Room room in new[]{Room.Helm,Room.Gun,Room.Lookout,Room.Underbelly,Room.Market}){
            h.room=room;Witness(g,room.ToString(),0,0);
        }
        h.room=Room.Cabin;
        h.z=2;Witness(g,"approachCabin",511,0);h.z=0;
        foreach(var mode in new[]{Mode.Split,Mode.Suffocated,Mode.Surrendered}){s.mode=mode;Witness(g,mode.ToString(),0,0);}
        s.mode=Mode.Drifting;Witness(g,"drifting",511,1);s.mode=Mode.Sailing;
        h.hp=0;Witness(g,"medbay",0,0);h.hp=h.MaxHealth();
        h.exiled=true;Witness(g,"exile",0,0);h.exiled=false;
        h.job=41;Witness(g,"install",0,0);h.job=0;
        h.walk=42;Witness(g,"repair route",0,0);h.walk=0;
        h.x=-2.55f;h.z=10;
        var seated=w.people.Single(p=>p.ship==h.ship&&p.room==Room.Gun&&p.slot==0);
        seated.bot=false;Witness(g,"human occupied",509,0);
        seated.hp=0;Witness(g,"vacated",511,2);seated.hp=100;seated.bot=true;
        Witness(g,"can relieve bot",511,2);
        var hole=w.Hit(s,Area.Hull,3,contact:new V(h.x,0,h.z));
        Witness(g,"wound beats battery",0,0);hole.worker=99;Witness(g,"repair spoken for",511,2);
        var other=w.Launch(92,"Rival",24);h.aboard=other.id;
        Witness(g,"no foreign guns",1,0);h.x=h.z=0;Witness(g,"foreign ladder",1,1);
        new Instruments(g).Press("use");Require(h.room==Room.Boarding,"climb foreign airlock");
        h.z=-8.55f;Witness(g,"no foreign lookout",1,0);h.z=0;Witness(g,"foreign hatch",1,1);
        s.mode=Mode.Surrendered;Witness(g,"home struck",0,0);
    }
    static void Main(){
        Capture();
        Landing("up",Room.Cabin,Touch.Up,0,0,0);Landing("down",Room.Deck,Touch.Down,0,0,0);
        for(int k=0;k<8;k++){
            var site=World.Seat(Room.Gun,k);Landing("gun"+k,Room.Cabin,Touch.Battery,k,site.x,site.z);
        }
        var deck=Compartment.Deck().Where(f=>f.tag=="lookout pedestal").ToArray();
        Require(deck.Length==4,"lookout count");
        for(int k=0;k<deck.Length;k++)Landing("watch"+k,Room.Deck,Touch.Watch,k,deck[k].x,deck[k].z);
        Reach();
        var g=Start();var h=g.Self;var ship=g.Vessel;h.room=Room.Deck;stations.Draw(g.State,ship,h);
        for(int i=0;i<100;i++)stations.Draw(g.State,ship,h);
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<1000;i++)stations.Draw(g.State,ship,h);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Require(bytes==0,"managed churn: "+bytes);Console.Error.WriteLine($"1,000 steady station draws: {bytes} managed bytes");
        stations.Reset();Require(!Low.renderer.enabled&&!High.renderer.enabled,"reset");
        stations.Draw(g.State,g.Vessel,g.Self);Require(High.renderer.enabled,"reset did not recover");
        stations.Dispose();stations.Dispose();stations.Draw(g.State,g.Vessel,g.Self);
        Require(!Low.renderer.enabled&&!High.renderer.enabled&&kit.kept.Count==4,"teardown before StageKit");kit.Dispose();
    }
}
