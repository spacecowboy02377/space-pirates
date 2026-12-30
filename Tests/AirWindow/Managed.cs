using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Solar;
using UnityEngine;

// The unmodified Unity HUD on NativeLayout's managed command recorder. No player or editor.
static class AirPaint {
    static int paints,hits,alarms,dials,foreign,boxes;
    static readonly Dictionary<(string,string,int,float,float),object> cells=new();
    static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Sample(string name,GameSession g,Readout r){
        using var dial=new Dial();dial.Paint(g);
        var hull=g.State.Find(World.On(g.Self));
        bool cabinNow=g.Self.room==Room.Cabin;
        Need(dial.Inside==cabinNow&&dial.Visible==(cabinNow&&!hull.Lost()),name+": mistaken cabin");
        if(dial.Visible){
            dials++;if(dial.Alarm)alarms++;if(g.Self.aboard!=0)foreign++;
            Need(dial.Alarm==(hull.pressure<=28)&&Math.Abs(dial.Degrees-(125-2.5f*hull.pressure))<.001f,name+": wrong pressure dial");
        }
        foreach(var size in new[]{(800,500),(1024,768),(1280,720),(1920,1080)}){
            (Screen.width,Screen.height)=size;
            var f=new Flight{Session=g,Info=r,Online=!g.Hosting};
            f.Stage=new OrbitalStage(f.Lens,g,r,-88,30,false);
            using var hud=new CanvasHud(f);
            GUI.Begin(0);hud.Paint();paints++;
            foreach(var text in new[]{r.warning,r.advice,r.triage,r.activity}){
                if(string.IsNullOrEmpty(text))continue;
                var labels=GUI.Ops.Where(o=>o.Kind=="text"&&o.Text==text).ToArray();
                if(text==r.warning||text==r.advice||text==r.activity)
                    Need(labels.Any(o=>!o.Scroll&&o.Full),$"{name}: missing or clipped HUD {text}");
                if(r.tab==4&&text==r.triage)Need(labels.Any(o=>o.Scroll&&o.Full),$"{name}: missing H {text}");
                foreach(var cell in labels){
                    cells.TryAdd((cell.Text,cell.Font,cell.Size,cell.Raw.width,cell.Raw.height),cell.Pack());
                    if(cell.Scroll)continue;
                    boxes++;
                    foreach(var other in GUI.Ops.Skip(GUI.Ops.IndexOf(cell)+1)){
                        // The percentage is intentionally right-aligned in its gauge's own rectangle.
                        if(cell.Owner=="Gauge"&&other.Owner=="Gauge"&&other.Anchor=="MiddleRight"&&other.Raw.Full(cell.Raw))continue;
                        if(other.Kind=="fill"&&other.Tint.a<.7f||other.Kind=="text"&&string.IsNullOrEmpty(other.Text))continue;
                        var overlap=cell.Visible.Intersect(other.Visible);
                        Need(overlap.width<.01f||overlap.height<.01f,$"{name} {size}: {other.Owner}/{other.Text} covers {cell.Text}");
                    }
                }
            }
            if(r.recovering)continue;
            var cabin=GUI.Ops.Single(o=>o.Kind=="button"&&!o.Scroll&&o.Text.StartsWith("2 "));
            GUI.Begin(0,cabin.Raw.centre);hud.Paint();hits++;
            cabin.Key=GUI.Pressed.SingleOrDefault();
            Need(cabin.Key=="cabin",name+": 2 did not dispatch cabin");
        }
    }
    public static void Finish(){
        Need(alarms>0&&dials>alarms&&foreign>0,"need normal, low and foreign cabin dials");
        File.WriteAllText("managed.json",JsonSerializer.Serialize(new{paints,hits,boxes,dials,alarms,foreign,cells=cells.Values},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Managed HUD: {paints} paints; {hits} cabin button centres; {boxes} protected boxes; {dials} dials ({alarms} alarm / {foreign} foreign)");
    }
}
