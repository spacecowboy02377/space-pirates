using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Solar;
using UnityEngine;

// Same Party entry point and camera/surface as Sextant. Inspect only what Paint actually drew.
static partial class Party {
    public static void Replay()=>Main(new[]{"party.json"});
    static partial void Inspect(string name,GameSession client,Readout readout)=>Bell.Capture(name,client,readout);
}

static partial class Bell {
    static readonly List<object> trace=new();
    static readonly Dictionary<string,JsonElement> packets=new();
    static bool before;
    static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static readonly (int,int)[] sizes={(800,520),(960,600),(1280,720),(1920,1080)};
    public static string[] Capture(string name,GameSession game,Readout view){
        var w=game.State;string snapshot=Codec.Print(w);
        packets.Add(name,JsonSerializer.Deserialize<JsonElement>(Codec.Print(new {ui=view,world=w,id=game.Id,online=true,
            host=game.Hosting,channels=game.Connections,notice=game.Notice,signal=game.NoticeId})));
        var f=new Flight{Session=game,Info=view,Online=true,Radio="V • Silent"};
        using var hud=new CanvasHud(f);
        string[] text=null;
        foreach(var (width,height) in sizes){
            Screen.width=width;Screen.height=height;f.Stage=new OrbitalStage(f.Lens,game,view,-88,30,false);
            GUI.Begin(0);hud.Paint();
            var rail=GUI.Ops.Where(o=>o.Kind=="text"&&!o.Scroll&&o.Raw.x==32&&o.Raw.width==293&&o.Raw.height==28).ToArray();
            var lines=rail.Select(o=>o.Text).ToArray();
            Need(rail.Length<=4&&rail.Select((o,i)=>o.Full&&o.Raw.y==240+29*i).All(ok=>ok),"rail clipping or shift");
            Need(text==null||lines.SequenceEqual(text),"size changed text");text=lines;
            trace.Add(new { name,width,height,game.Id,w.frame,view.warning,view.rankName,view.primaryKey,
                rail=rail.Select(o=>o.Pack()).ToArray(),buttons=GUI.Ops.Where(o=>o.Kind=="button"&&o.Full).Select(o=>o.Raw.Coords()).ToArray() });
        }
        Need(Codec.Print(w)==snapshot,"Paint changed world");
        if(name=="24-deck"){
            Console.WriteLine("24 deck: "+string.Join(" | ",text));
            Need(w.events.Count(e=>e.ship==game.Self.ship&&e.text.EndsWith(" boarded Secondhand Ghost",StringComparison.Ordinal))==12,"lost raw arrivals");
            if(before)Need(text.Length==4&&text.All(t=>t.EndsWith(" boarded Secondhand Ghost",StringComparison.Ordinal)),"not the 04.5 failure");
            else Need(text[0].Contains("12")&&text.Any(t=>t=="Disabled • boarding possible")&&text.Any(t=>t=="Drive damaged"),
                "12 same-frame arrivals must take one row and preserve both disablement notices");
        }
        return text;
    }
    static void Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;before=args[1]=="before";
        if(args[1]=="pipe"){pipe=true;Battle();return;}
        Party.Replay();
        Battle();
        Boundaries();
        File.WriteAllText(Path.Combine(args[0],"draw.json"),JsonSerializer.Serialize(trace));
        File.WriteAllText(Path.Combine(args[0],"frames.json"),JsonSerializer.Serialize(packets));
        Console.WriteLine($"PASS {packets.Count} views, {trace.Count} managed HUD paints");
    }
}
