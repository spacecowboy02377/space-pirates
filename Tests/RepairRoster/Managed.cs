using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Solar;
using UnityEngine;

// Exercise CanvasHud.Paint against NativeLayout's recording surface, not an Editor or player.
static class Managed {
    static int paints,hits;
    static readonly Dictionary<(string,string,int,float,float),object> labels=new();
    static void Need(bool condition,string why){if(!condition)throw new Exception(why);}
    public static void Sample(GameSession game,Readout view){
        foreach(var size in new[]{(800,500),(1024,768),(1280,720)}){
            (Screen.width,Screen.height)=size;
            var flight=new Flight{Session=game,Info=view,Online=true};
            flight.Stage=new OrbitalStage(flight.Lens,game,view,-88,30,false);
            using var hud=new CanvasHud(flight);
            var visited=new HashSet<int>();float top=0;
            for(int page=0;page<50;page++){
                GUI.Begin(top);hud.Paint();paints++;
                var cells=GUI.Ops.Where(op=>op.Scroll&&op.Kind=="text").ToArray();
                Need(cells.Length==2*view.items.Count,"tray row count");
                for(int i=0;i<view.items.Count;i++){
                    var a=cells[2*i];var b=cells[2*i+1];var row=view.items[i];
                    Need(a.Text==row.text&&b.Text==row.sub,"wrong managed row");
                    if(!a.Full||!b.Full||!visited.Add(i))continue;
                    GUI.Begin(top,a.Raw.centre);hud.Paint();hits++;
                    a.Key=GUI.Pressed.SingleOrDefault()??"";
                    Need(a.Key==row.key,"wrong managed command "+row.text);
                    foreach(var cell in new[]{a,b})if(cell.Text!="")
                        labels.TryAdd((cell.Text,cell.Font,cell.Size,cell.Raw.width,cell.Raw.height),cell.Pack());
                }
                if(GUI.Offset>=GUI.MaxOffset)break;
                top=Math.Min(GUI.MaxOffset,GUI.Offset+GUI.Page-94);
            }
            Need(visited.Count==view.items.Count,"unreachable tray item");
        }
    }
    public static void Finish(){
        File.WriteAllText("managed.json",JsonSerializer.Serialize(new{paints,hits,labels=labels.Values}));
        Console.WriteLine($"Managed H: {paints} repaints, {hits} row probes");
    }
}
