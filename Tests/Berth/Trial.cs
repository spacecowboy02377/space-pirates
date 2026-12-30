// Exercise the actual pilot, lockout timer and docking command, without Unity native calls.
using System;
using System.Collections.Generic;
using System.IO;
using Solar;

static class Trial {
    static void Need(bool ok,string message) { if(!ok) throw new Exception(message); }
    static void Main(string[] args) {
        var w=new World();var s=w.Launch(7,"Mara",2);var h=w.Captain(s.id);
        var samples=new List<object>();
        bool Act(string op,int n=0)=>w.Act(h.id,new Order{op=op,n=n});
        void Sample(string label,Berth.Signal expected) {
            var signal=Berth.Read(w,s,h);
            Need(signal==expected,label+": "+signal+" != "+expected);
            bool helm=h.rank==2&&h.room==Room.Helm;
            bool project=helm&&(expected==Berth.Signal.Clear||expected==Berth.Signal.Approach||expected==Berth.Signal.Barred);
            Need(Berth.ShowGate(signal,h,V.Distance(s.p,Orbit.Port()))==project,label+": gate visibility");
            Need(!Berth.ShowGate(signal,h,.99f)&&Berth.ShowGate(signal,h,1)==project,label+": minimum radius");
            samples.Add(new {label,signal=signal.ToString(),payload=Codec.Print(new {w,s,h,port=Orbit.Port()})});
        }
        Sample("launch",Berth.Signal.Clear);
        Need(Act("room",4)&&Act("flare")&&Act("room",1)&&s.combat==32,"flare at lookout");
        Sample("interception",Berth.Signal.Barred);
        foreach(var room in new[]{Room.Gun,Room.Lookout,Room.Deck,Room.Underbelly}) {
            Need(Act("room",(int)room)&&h.room==room,"change post to "+room);
            Sample("locked "+room,Berth.Signal.Barred);
            Need(!Act("dock")&&s.combat==32,"no docking away from the helm");
        }
        Need(Act("room",1),"back to helm");
        h.rank=1;Sample("locked demotion",Berth.Signal.Barred);h.rank=2;
        Sample("locked return",Berth.Signal.Barred);
        Need(!Act("dock"),"must reject docking during combat");
        while(s.combat>World.Dt && w.frame<1000)w.Step();
        Need(s.combat>0 && w.frame<1000,"last locked tick");
        Sample("last lockout tick",Berth.Signal.Barred);
        w.Step();Sample("timer cleared",Berth.Signal.Clear);
        Need(Act("dock"),"dock on first clear tick");Sample("moored",Berth.Signal.Moored);
        Need(Act("room",5),"visit market");Sample("market",Berth.Signal.Dark);
        Need(Act("dock"),"cast off");Sample("cast off",Berth.Signal.Clear);
        var port=Orbit.Port();var launch=s.p;
        s.p=port+new V(99.001f,0,0);Sample("outside boundary",Berth.Signal.Approach);
        Need(!Act("dock"),"outside 99 m");
        s.p=port+new V(99,0,0);Sample("at boundary",Berth.Signal.Clear);
        Need(Act("dock")&&Act("dock"),"exactly 99 m");
        s.p=port+new V(0,99.001f,0);Sample("radial high",Berth.Signal.Approach);
        s.p=port+new V(0,-99,0);Sample("radial low",Berth.Signal.Clear);
        s.p=launch;Need(Act("room",3),"gun seat");Sample("away from helm",Berth.Signal.Standby);
        Need(!Act("dock")&&Act("room",1),"must be at helm");
        var outsider=w.Launch(99,"Spare",10);var raider=w.Captain(outsider.id);
        raider.aboard=s.id;Sample("boarder",Berth.Signal.Barred);Need(!Act("dock"),"boarder");
        raider.aboard=0;w.people[1].aboard=outsider.id;Sample("crew away",Berth.Signal.Barred);Need(!Act("dock"),"away crew");
        w.people[1].aboard=0;raider.aboard=123;Sample("unrelated boarding",Berth.Signal.Clear);
        h.aboard=outsider.id;Sample("boarding",Berth.Signal.Dark);h.aboard=0;
        h.exiled=true;Sample("exiled",Berth.Signal.Dark);h.exiled=false;
        h.hp=0;Sample("fallen",Berth.Signal.Dark);h.hp=h.MaxHealth();
        h.rank=1;Sample("officer",Berth.Signal.Standby);h.rank=2;
        s.mode=Mode.Surrendered;Sample("surrendered",Berth.Signal.Barred);
        s.mode=Mode.Drifting;Sample("adrift",Berth.Signal.Barred);
        s.mode=Mode.Split;Sample("wrecked",Berth.Signal.Dark);
        s.mode=Mode.Sailing;raider.aboard=0;
        for(int i=0;i<6;i++) {
            var forward=new V(0,0,1).Plane(port.Unit()).Unit();float angle=i*MathF.PI/3;
            var axis=forward*MathF.Cos(angle)+new V(MathF.Sin(angle),0,0);
            s.p=port+axis*145;Sample("slip "+i,Berth.Signal.Approach);
            s.p=port+axis*96;Sample("clear "+i,Berth.Signal.Clear);
            s.combat=.001f;Sample("barred "+i,Berth.Signal.Barred);s.combat=0;
        }
        File.WriteAllText(Path.Combine(args[0],"samples.json"),Codec.Print(samples));
        var shapes=Berth.Furniture();
        var parts=new[]{shapes[0],shapes[1],shapes[2],Berth.Gate(false),Berth.Gate(true)};
        using var output=new BinaryWriter(File.Create(Path.Combine(args[0],"geometry.bin")));
        foreach(var batch in parts){
            output.Write(batch.pos.Count);output.Write(batch.indices.Count);
            foreach(var v in batch.pos){output.Write(v.x);output.Write(v.y);output.Write(v.z);}
            foreach(var t in batch.uv){output.Write(t.x);output.Write(t.y);}
            foreach(var index in batch.indices)output.Write(index);
        }
        foreach(var color in Berth.Ramp())output.Write(color.r);
        foreach(Berth.Signal state in Enum.GetValues(typeof(Berth.Signal))){
            if(state==Berth.Signal.Dark)continue;
            for(int frame=0;frame<120;frame++){
                var (c,offset)=Berth.Light(state,frame/60f);
                output.Write(c.x);output.Write(c.y);output.Write(c.z);output.Write(offset);
            }
        }
        foreach(var batch in new[]{parts[3],parts[4]}) {
            var rest=batch.pos.ToArray();var spread=new UnityEngine.Vector3[rest.Length];
            for(int i=-90;i<=90;i+=5) {
                var side=MathF.Abs(MathF.Sin(i*MathF.PI/180));
                Berth.Spread(rest,spread,Berth.Opening(side,96));
                foreach(var v in spread){output.Write(v.x);output.Write(v.z);}
            }
        }
        Console.WriteLine("PASS: "+samples.Count+" managed signals / real World.Act & Step");
    }
}
