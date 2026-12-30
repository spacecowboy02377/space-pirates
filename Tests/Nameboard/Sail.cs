using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using Solar;

// Generate real hatch arrivals via 04.5 rules and the Bridge serializer. No save slot, transport or rendering.
static class Sail {
    static readonly Dictionary<string,JsonElement> tape=new Dictionary<string,JsonElement>();
    static void Voyage(int design,string captain,int crew=4,string suffix=""){
        var g=new GameSession();g.Begin(new Passage{design=design,crew=crew,name=captain,raid=false});
        var ui=new Instruments(g);
        void Save(string name,Room room){
            if(g.Self.room!=room||g.State.Captain(g.Vessel.id).name!=captain)throw new Exception("unexpected seat");
            tape.Add(design.ToString("00")+"-"+name+suffix, JsonSerializer.Deserialize<JsonElement>(Codec.Print(new {ui=ui.View(),world=g.State,id=g.Id})));
        }
        void Advance(int n){while(n-->0)g.Tick();}
        ui.Press("cabin");Advance(3);Save("hatch",Room.Cabin);
        if(suffix!="")return;
        if(design==24){
            if(!g.Input(new Order{op="move",x=1}))throw new Exception("walk refused");
            Advance(10);g.Input(new Order{op="move"});Advance(2);Save("offset",Room.Cabin);
            ui.Press("deck");Advance(3);Save("deck",Room.Deck);
            ui.Press("helm");Advance(3);Save("helm",Room.Helm);
            if(!g.Input(new Order{op="room",n=(int)Room.Gun,m=1}))throw new Exception("battery refused");
            Advance(3);Save("gun",Room.Gun);
        }
    }
    static void Main(string[] args){
        Voyage(2,"Rook");Voyage(5,"Flint");Voyage(10,"Skylark");Voyage(24,"Cinder");
        Voyage(24,"Quinn-Wake_19 West",3,"-long");Voyage(24,"Cinder",3,"-quiet");
        File.WriteAllText(args[0],JsonSerializer.Serialize(tape));
        Console.WriteLine($"PASS {tape.Count} recorded 04.5 frames via game orders");
    }
}
