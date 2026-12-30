using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Solar;

// Run the staged Soundings.Danger method in the harness, not an imitation of its logic.
// Extra threshold fixtures are for this method only; never substitute them for session packets.
static partial class Levels {
    static readonly Dictionary<string,int> samples=new();
    static readonly List<object> boundaries=new();
    public static void Capture(string name,GameSession g){
        var w=g.State;var h=g.Self;var hull=w.Find(World.On(h));
        samples.Add(name,Danger(w,h,hull));
    }
    public static void Finish(){
        var w=new World();var s=w.Launch(1,"Probe",2);var h=w.Player(1);
        void Case(string label,int expected,Room room=Room.Cabin,float tank=20,float air=100,float pressure=100,
                  bool leak=false,float hp=100,bool docked=false,Mode mode=Mode.Sailing){
            h.hp=hp;h.room=room;h.tank=tank;s.air=air;s.pressure=pressure;s.docked=docked;s.mode=mode;
            w.holes.Clear();if(leak)w.holes.Add(new Breach{ship=s.id,open=true});
            int actual=Danger(w,h,s);if(actual!=expected)throw new Exception($"{label} got {actual}, wanted {expected}");
            boundaries.Add(new{label,expected,room,tank,air,pressure,leak,hp,docked,mode});
        }
        Case("normal",0);Case("leak",1,leak:true);Case("leak and low",2,air:20,leak:true);
        Case("pressure clear",0,pressure:28.01f);Case("pressure caution",2,pressure:28);
        Case("pressure above critical",2,pressure:12.01f);Case("pressure critical",3,pressure:12);
        Case("reserve clear",0,air:20.01f);Case("reserve caution",2,air:20);
        Case("reserve above critical",2,air:10.01f);Case("reserve critical",3,air:10);
        Case("outside overrides hull",0,Room.Deck,211/30f,5,0,true);
        Case("seven seconds",2,Room.Boarding,7);Case("above three",2,Room.Underbelly,91/30f);
        Case("three seconds",3,Room.Deck,3);Case("empty",3,Room.Boarding,0);
        Case("protected empty suit",0,Room.Gun,0);Case("inside pressure over suit",3,Room.Lookout,30,42,0);
        Case("fallen",0,Room.Boarding,0,hp:0);Case("docked",0,Room.Deck,0,docked:true);
        Case("split",0,Room.Deck,0,mode:Mode.Split);Case("air gone",0,air:0,mode:Mode.Suffocated);
        File.WriteAllText("levels.json",JsonSerializer.Serialize(new{samples,boundaries},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Soundings: {samples.Count} session levels and {boundaries.Count} boundary cases");
    }
}
