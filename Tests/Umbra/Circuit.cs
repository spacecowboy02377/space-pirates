using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using Solar;

// Real Free voyages. All steering and room transitions go through normal player inputs.
static class Circuit {
    static readonly V Sun=new V(-.41f,.84f,-.37f).Unit();
    static readonly Dictionary<string,JsonElement> frames=new Dictionary<string,JsonElement>();
    static void Run(int design){
        var game=new GameSession();game.Begin(new Passage{design=design,crew=4,name="Tern",raid=false});
        var w=game.State;var ship=game.Vessel;var ui=new Instruments(game);
        void Save(string name,Room room=Room.Helm){
            if(game.Self.room!=room||ship.Lost()||w.ships.Count!=1)throw new Exception(name+" wrong view");
            frames.Add(design.ToString("00")+"-"+name,JsonSerializer.Deserialize<JsonElement>(Codec.Print(new {ui=ui.View(),world=w,id=game.Id})));
        }
        var order=new Order{op="move",z=1};
        double travel=0,last=0;int dawn=-1,dusk=-1;bool middle=false;
        Save("port");
        while(travel<2*Math.PI){
            if(w.frame>9000)throw new Exception("no full lap in five minutes");
            if(!World.Helm(game.Self,ship))throw new Exception("helm lost");
            if(w.frame%3==0&&!game.Input(order))throw new Exception("forward denied");
            game.Tick();
            var p=ship.p;double angle=Math.Atan2(p.z,p.y);
            travel+=Math.Atan2(Math.Sin(angle-last),Math.Cos(angle-last));last=angle;
            var depth=-V.Dot(p,Sun);var gap=(p+Sun*depth).Length()-Orbit.Earth;
            bool shaded=depth>0&&gap<0;
            if(dusk<0&&shaded){Save("dusk");dusk=w.frame;}
            if(dusk>=0&&dawn<0&&!shaded){Save("dawn");dawn=w.frame;}
            if(middle||!shaded||travel<Math.PI+Math.Atan2(Sun.z,Sun.y))continue;
            middle=true;
            if(gap> -75)throw new Exception("not wholly in umbra");
            Save("night");ui.Press("cabin");Save("cabin",Room.Cabin);
            ui.Press("deck");Save("deck",Room.Deck);ui.Press("cabin");ui.Press("helm");
        }
        if(w.frame<3600||w.frame>9000||!middle||dusk<=0||dawn<=dusk||V.Distance(ship.p,Orbit.Point(0))>3)
            throw new Exception($"{design} did not circle: {w.frame} {travel} {dusk} {dawn}");
        Save("return");
        Console.WriteLine($"PASS {design:00}: {w.frame} ticks, {w.Time():F2} s around Earth; {dusk} to {dawn}, {(dawn-dusk)*World.Dt:F2} s behind Earth");
    }
    // A deterministic second pass records the actual frames around the two eclipses.
    // No UI/crew intervention during filming; the orbit stays on forward input throughout.
    static void Transit(string location){
        var cuts=new Dictionary<string,List<JsonElement>>();
        foreach(int design in new[]{2,24,5,10}){
            var game=new GameSession();game.Begin(new Passage{design=design,crew=4,name="Tern",raid=false});
            var w=game.State;var ui=new Instruments(game);var order=new Order{op="move",z=1};
            var name=design.ToString("00")+((design==2||design==5)?"-dusk":"-dawn");
            var pivot=frames[name].GetProperty("world").GetProperty("frame").GetInt32();
            var clip=cuts[name]=new List<JsonElement>();
            while(w.frame<pivot+59){
                if(w.frame%3==0&&!game.Input(order))throw new Exception("forward denied");
                game.Tick();if(w.frame<pivot-76)continue;
                var packet=JsonSerializer.Deserialize<JsonElement>(Codec.Print(new {ui=ui.View(),world=w,id=game.Id}));
                if(w.frame==pivot){
                    var pose=packet.GetProperty("world").GetProperty("ships")[0].GetProperty("p");
                    var compare=frames[name].GetProperty("world").GetProperty("ships")[0].GetProperty("p");
                    if(pose.GetRawText()!=compare.GetRawText())throw new Exception("lap drift at "+name);
                }
                clip.Add(packet);
            }
            if(clip.Count!=136)throw new Exception("incomplete "+name);
        }
        using var movie=File.Open(location,FileMode.CreateNew);JsonSerializer.Serialize(movie,cuts);
    }
    static void Main(string[] args){
        foreach(int design in new[]{2,5,10,24})Run(design);
        if(args.Length==2)Transit(args[1]);
        using var stream=File.Open(args[0],FileMode.CreateNew);
        JsonSerializer.Serialize(stream,frames);
        Console.WriteLine($"PASS {frames.Count} Bridge snapshots from Free; no AI opponent, no save file");
    }
}
