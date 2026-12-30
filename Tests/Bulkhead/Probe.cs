// Two real crews on standby, launch attitude as a fixture. No save, host or player.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Solar;
using UnityEngine;
using static System.MathF;

class Probe {
    readonly GameSession game=new GameSession();
    readonly Instruments panel;
    World W=>game.State;
    Hand H=>game.Self;
    Ship S=>game.Vessel;
    Ship T=>W.ships[1];
    Breach B=>W.holes.Single();
    readonly BreachFX.Batch batch=new BreachFX.Batch();
    readonly Order fire;
    readonly int launch;
    int contact;
    string before;
    static StreamWriter tape;
    static bool trial;
    static void Need(bool b,string hint){if(!b)throw new InvalidOperationException(hint);}
    void Act(int id,Order o){Need(W.Act(id,o),"refused "+o.op+" for "+id+" @"+W.frame);}
    void Room(Room r)=>Act(1,new Order{op="room",n=(int)r});
    void Steps(int count){Need(count>=0,"negative time");while(count-->0)W.Step();}
    Probe(int design,float yaw,Area zone,int walk,float trimX,float trimY,float rise=0){
        game.Begin(new Passage{name="Reef",design=design,crew=3});panel=new Instruments(game);
        W.Launch(2,"Quarter",5,3);
        foreach(int id in new[]{1,2})Act(id,new Order{op="assist"});
        T.p=Orbit.Point(.37f,1250);T.f=V.Cross(new V(1,0,0),T.Up()).Unit();
        S.p=T.p+(T.Right()*Cos(rise)+T.Up()*Sin(rise))*124;
        S.f=(T.f*Cos(yaw)+V.Cross(S.Up(),T.f)*Sin(yaw)).Unit();
        Room(Solar.Room.Cabin);
        for(int j=0;j<Math.Abs(walk);j++){
            if(j%10==0)Act(1,new Order{op="move",z=Sign(walk)});W.Step();
        }
        Act(1,new Order{op="move"});
        Act(2,new Order{op="room",n=(int)Solar.Room.Gun,m=3});
        fire=new Order{op="fire",n=S.id,k=3,m=(int)zone,x=trimX,y=trimY};
        launch=W.frame;Act(2,fire);
        for(int k=0;k<24&&W.shots.Count!=0;k++){
            before=Codec.Print(new{ui=panel.View(),world=W,id=game.Id});W.Step();
        }
        contact=W.frame;
    }
    static Probe Shot(int design,float yaw,Area zone,int walk,Func<Breach,bool> where,float rise=0){
        float[] trim={0,.035f,-.035f,.07f,-.07f,.105f,-.105f,.14f,-.14f,.175f,-.175f,.21f,-.21f};
        foreach(float y in trim)foreach(float x in trim){
            var p=new Probe(design,yaw,zone,walk,x,y,rise);
            if(p.W.holes.Count==1&&p.B.ship==p.S.id&&p.B.zone==zone&&where(p.B)){
                var b=p.B;var e=p.W.events[^2];var r=p.W.events[^1];
                float error=V.Distance(e.at,r.at);
                Console.WriteLine($"{design:00} {zone} {(b.at.x,b.at.y,b.at.z)}, age {p.contact-p.launch}, trim {(x,y)}, player z={p.H.z:F2}, b#{b.id} -> {e.kind}#{e.id} -> {r.kind}#{r.id} err {error:F6}");
                Need(r.kind=="impact"&&r.who==2&&r.frame==p.contact&&e.ship==p.S.id&&error<.01f,"receipt mismatch");
                return p;
            }
        }
        throw new Exception($"No {design} {zone} hit at yaw {yaw}");
    }
    void Write(string name){
        int age=W.frame-contact;var packet=new{ui=panel.View(),world=W,id=game.Id};
        batch.time=.4f+age*World.Dt;batch.Compose(W,S,H,0);
        var vertices=Convert.ToBase64String(MemoryMarshal.AsBytes(batch.vertices.AsSpan(0,batch.count)));
        tape.WriteLine(Codec.Print(new{name,packet,fire,launch,contact,age,vertices,phase=batch.time}));
    }
    void CheckEnd(){
        var q=batch.vertices;
        var axis=(q[2].point+q[3].point-q[0].point-q[1].point).normalized;
        var inward=new Vector3(-S.f.x,-S.f.y,-S.f.z)*Sign(B.at.z);
        float alignment=Vector3.Dot(axis,inward);
        Console.WriteLine($"{S.design:00} cap incidence against inward axis: {alignment:F5}");
        Need((alignment>.97f)==trial,"cabin jet must point along the end-wall normal, not across the room");
    }
    void Sample(string name){
        tape.WriteLine("{\"name\":\""+name+"-before\",\"age\":-1,\"phase\":0.36666667,\"vertices\":\"\",\"packet\":"+before+"}");
        for(int j=0;j<=18;j++){
            if(j>0)Steps(1);Write(name+"-"+j);
            var muted=new BreachFX.Batch{time=batch.time};var receipt=W.events[^1];
            Need(receipt.kind=="impact","unexpected signal");W.events.RemoveAt(W.events.Count-1);
            muted.Compose(W,S,H,0);W.events.Add(receipt);
            Need(muted.count==batch.count&&batch.count==48*4,"unexpected extra geometry");
            int changed=0;
            for(int i=0;i<batch.count;i+=4)if(batch.vertices[i].uv!=muted.vertices[i].uv)changed++;
            Need(trial&&j<15?changed>=8&&changed<=15:changed==0,"impact-only lit chips at "+j+"; saw "+changed);
        }
        if(Abs(B.at.z)>19.99f)CheckEnd();
    }
    void Repair(string name){
        var b=B;
        void Patch(Solar.Room r){
            if(H.room!=r)Room(r);Act(1,new Order{op="patch",n=b.id});
            for(int i=0;i<260&&b.worker==0;i++)W.Step();
            Need(b.worker==1&&b.install-W.frame==90,"installation");
        }
        Patch(Solar.Room.Cabin);Write(name+"-place");
        Steps(b.install-W.frame);Need(b.done-W.frame==450,"robot clock");Steps(340);Write(name+"-robot");
        Steps(b.done-W.frame-1);Need(b.open,"premature closure");Write(name+"-last");
        Steps(1);Need(!b.open&&b.skin&&b.inside&&W.Leaks(S)==0,"inside seal");Write(name+"-seal");
        float p=S.pressure;Steps(32);Need(S.pressure>p,"refill");Write(name+"-quiet");
        Patch(Solar.Room.Deck);Write(name+"-deck");Steps(b.install-W.frame);Steps(b.done-W.frame);
        Need(W.holes.Count==0&&S.hull==100,"plating");Room(Solar.Room.Cabin);Write(name+"-clean");
        Console.WriteLine($"{name}: sealed, recovered, replaced at {W.frame}");
    }
    static void Main(string[] args){
        trial=args[1]=="trial";Console.OutputEncoding=Encoding.UTF8;
        Check.Main(Array.Empty<string>());
        using var writer=new StreamWriter(Path.Combine(args[0],"tape.jsonl"),false,new UTF8Encoding(false));tape=writer;
        var a=Shot(2,0,Area.Hull,0,b=>b.at.x< -4.99f&&Abs(b.at.z)<3);
        var b=Shot(5,-PI/2,Area.Bow,51,b=>b.at.z>19.99f&&Abs(b.at.x)<2.8f);
        var c=Shot(10,PI,Area.Hull,-10,b=>b.at.x>4.99f&&Abs(b.at.z)<3);
        var d=Shot(24,PI/2,Area.Stern,-75,b=>b.at.z< -19.99f&&Abs(b.at.x)<2.8f);
        var k=Shot(10,.2f,Area.Keel,0,b=>Abs(b.at.z)<3,-.23f);
        var e=Shot(5,.15f,Area.Bow,40,b=>b.at.x< -4.99f&&b.at.z<15);
        foreach(var p in new[]{a,b,c,d}){var label=p.S.design.ToString("00");p.Sample(label);p.Repair(label);}
        k.Sample("keel");e.Sample("quarter");
    }
}
