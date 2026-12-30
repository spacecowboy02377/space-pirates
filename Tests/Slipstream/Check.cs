using System;
using System.IO;
using Solar;
using UnityEngine;
using static Solar.StageKit;

static class Check {
    static void Require(bool test,string reason){if(!test)throw new Exception(reason);}
    static void StageApi(){
        // Construction allocates native objects; verify the contract without booting Unity.
        var api=typeof(Slipstream);
        Require(api.GetConstructor(new[]{typeof(StageKit)})!=null,"Slipstream(StageKit)");
        Require(typeof(IDisposable).IsAssignableFrom(api),"stage teardown");
        void Method(string name,params Type[] args){
            var method=api.GetMethod(name,args);
            Require(method!=null&&!method.IsStatic&&method.ReturnType==typeof(void),"stage method: "+name);
        }
        Method("Draw",typeof(World),typeof(Ship),typeof(Hand),typeof(float));Method("Reset");Method("Dispose");
        Console.WriteLine("Unity stage API: Slipstream(StageKit), Draw(World, Ship, Hand, float), Reset(), Dispose()");
    }
    static GameSession Voyage(int design=2){
        var game=new GameSession();game.Begin(new Passage{design=design,name="Navigator",crew=4});
        for(int i=0;i<240;i++){
            if(i%8==0)Require(game.Input(new Order{op="move",z=1}),"take sail");
            game.Tick();
        }
        return game;
    }
    static void OpenSpace(GameSession g){
        var w=g.State;var s=g.Vessel;var h=g.Self;var b=new Slipstream.Batch();
        bool Visible(){b.Compose(w,s,h,0,P(s.At(62,40,-2)),P(s.Right())*-1);return b.count!=0;}
        Require(Visible(),"open space");
        foreach(Room room in Enum.GetValues(typeof(Room))){h.room=room;Require(Visible()==(room==Room.Helm),"room "+room);}
        h.room=Room.Helm;
        foreach(Mode mode in Enum.GetValues(typeof(Mode))){s.mode=mode;Require(Visible()==(mode==Mode.Sailing),"state "+mode);}
        s.mode=Mode.Sailing;s.docked=true;Require(!Visible(),"docked");s.docked=false;
        h.rank=1;Require(!Visible(),"officer at helm");h.rank=2;
        h.ship=s.id+1;Require(!Visible(),"foreign helm");h.ship=s.id;
        h.exiled=true;Require(!Visible(),"exiled");h.exiled=false;
        h.hp=0;Require(!Visible(),"medbay");h.hp=h.MaxHealth();
        h.mine=4;Require(!Visible(),"cutting");h.mine=0;
        h.aboard=4;Require(!Visible(),"boarding");h.aboard=0;
        s.p=Orbit.Port()+new V(98,0,0);Require(!Visible(),"approaching the pier");
        s.p=w.nodes[0].p+new V(0,53,0);Require(!Visible(),"in mining range");
        w.nodes[0].cool=10;Require(Visible(),"depleted seam is open space");
        Console.WriteLine("All rooms, vessel states, berth and mining exclusions OK");
    }
    static float Alpha(Slipstream.Batch b,int j){var v=4*b.vertices[j].uv.y-.5f;return v%2;}
    static void VisibilityAndMotion(GameSession g){
        var b=new Slipstream.Batch();var w=g.State;var s=g.Vessel;var h=g.Self;
        var eye=P(s.At(-62,40,-2));var fwd=(P(s.p)-eye).normalized;
        void Draw(float dt){b.Compose(w,s,h,dt,eye,fwd);}
        Draw(0);int j=4;
        for(int i=12;i<b.count;i+=8)if(Alpha(b,i)>Alpha(b,j))j=i;
        Require(Alpha(b,j)>.1f,"no glints at the normal helm distance");
        Vector3 Head()=>(b.vertices[j].point+b.vertices[j+1].point)*.5f;
        var head=Head();
        float Probe(float distance,float offset){
            var camera=P(s.p)+head-(Vector3.forward+offset*Vector3.right)*distance;
            b.Compose(w,s,h,0,camera,Vector3.forward);
            return Alpha(b,j);
        }
        float open=Probe(65,.33f);
        Require(open>.1f&&Probe(14,.33f)==0,"camera close pass away from aim");
        Require(Probe(65,0)==0,"centre of sight line");
        Require(Math.Abs(Probe(37,.33f)/open-.5f)<.001f&&Math.Abs(Probe(65,.175f)/open-.5f)<.001f,"lens and aim half fades");
        float Diameter(float distance){
            var camera=P(s.p)+head-(Vector3.forward+.4f*Vector3.right)*distance;
            b.Compose(w,s,h,0,camera,Vector3.forward);
            return (b.vertices[j].point-b.vertices[j+1].point).magnitude/distance*850;
        }
        float near=Diameter(52),far=Diameter(122);
        Require(far>2.2f&&near<4.5f&&Math.Abs(near-far)<.1f,"glint vanishes at zoom or gets too thick in foreground");
        Draw(1f/60);
        var advected=Head()-head;
        Require(advected.magnitude>.08f&&advected.magnitude<.25f&&Vector3.Dot(advected.normalized,P(Orbit.Wind(s.p,w.Time())))>.9999f,"smooth sub-tick travel along true wind");
        for(int i=0;i<12;i++)Draw(1f/60);var held=Head();Draw(2);
        Require(held.Equals(Head()),"stalled snapshot drift");
        w.frame+=15;Draw(0);w.frame-=15;Draw(0);
        Require(head.Equals(Head()),"rewind must start a new phase");
        Draw(1f/60);b.Clear();Require(b.count==0,"clear batch");Draw(0);
        Require(head.Equals(Head()),"reset must start a new phase");
        var before=Codec.Print(w);for(int i=0;i<100;i++)Draw(0);
        long start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++)Draw(0);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Require(bytes==0&&before==Codec.Print(w),"managed allocations or data mutation");
        Console.WriteLine($"Camera, aim centre and stalled snapshots clear; 1000 managed batches: {bytes} B; simulation unchanged");
    }
    // Export the managed pair centres, widths and attenuated ink from actual
    // snapshot round trips, so the renderer test has no substitute wind model.
    static void Trace(string path){
        using var file=new StreamWriter(path);int samples=0;
        foreach(int design in new[]{2,5,10,24}){
            var g=new GameSession();g.Begin(new Passage{design=design,name="Rook",crew=4});
            var panel=new Instruments(g);var b=new Slipstream.Batch();
            for(int i=0;i<=2700;i++){
                if(i%90==0||design==2&&i>=225&&i<=255&&i%3==0){
                    var w=Codec.Decode(Codec.Snapshot(g.State));var h=w.Player(g.Id);var s=w.Find(h.ship);
                    var ui=panel.View();float y=design==2?3.9f:6.1f;
                    var eye=s.At(-66,y+14,-32);var at=s.At(0,y,0);
                    b.Clear(); // independent, precisely positioned camera cuts
                    b.Compose(w,s,h,0,P(eye),(P(at)-P(eye)).normalized);
                    var pairs=new float[b.count/2*5];
                    for(int j=0,k=0;j<b.count;j+=2){
                        var p=b.vertices[j].point;var q=b.vertices[j+1].point;
                        var center=(p+q)*.5f;
                        pairs[k++]=center.x;pairs[k++]=center.y;pairs[k++]=center.z;
                        pairs[k++]=(p-q).magnitude*.5f;pairs[k++]=b.vertices[j].uv.y;
                    }
                    file.WriteLine(Codec.Print(new{w,eye,at,pairs,ui.wind,ui.windX,ui.windZ,ui.moon,ui.port}));samples++;
                }
                if(i%8==0)Require(g.Input(new Order{op="move",z=1,x=i>=600&&i<696?1:0}),"trace helm");
                g.Tick();
            }
        }
        Console.WriteLine($"Session: {samples} wire snapshots across four hulls");
    }
    static void Main(string[] args){
        StageApi();
        var g=Voyage();var w=g.State;var s=g.Vessel;var h=g.Self;
        var b=new Slipstream.Batch();var eye=P(s.At(-62,40,-2));
        b.Compose(w,s,h,0,eye,(P(s.p)-eye).normalized);
        Require(b.count>0,"no dust during a live voyage");
        var current=P(new Instruments(g).View().wind);
        for(int i=0;i<b.count;i+=8){
            Vector3 Center(int j)=>(b.vertices[i+j].point+b.vertices[i+j+1].point)*.5f;
            var d=Center(6)-Center(0);
            Require(Vector3.Dot(d.normalized,current)>.99999f,"each glint must lead its tail downwind");
        }
        Console.WriteLine($"Managed: {b.count/8} ribbons aligned with Instruments wind at tick {w.frame}");
        VisibilityAndMotion(g);OpenSpace(g);
        if(args.Length!=0)Trace(args[0]);
    }
}
