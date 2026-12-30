// Draw the managed client against the same two crews as the Flight replay. No Editor necessary.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;

static partial class Party {
    static partial void Inspect(string name, GameSession client, Readout readout){
        foreach(var (width,height) in new[]{(800,520),(960,600),(1280,720),(1920,1080)}){
            Screen.width=width;Screen.height=height;
            var f=new Flight{Session=client,Info=readout,Online=true,Radio="V • Silent"};
            f.Stage=new OrbitalStage(f.Lens,client,readout,-88,30,false);
            using var hud=new CanvasHud(f);GUI.Begin(0);hud.Paint();
            var pins=GUI.Ops.Where(o=>o.DrawScale==1).ToArray();
            var glyph=pins.Where(o=>o.Kind=="fill"&&o.Tint.g>.985f&&o.Tint.r<.5f&&o.Tint.b>.93f).ToArray();
            var gold=pins.Where(o=>o.Kind=="fill"&&o.Tint.r>.95f&&o.Tint.g>.7f&&o.Tint.b<.8f).ToArray();
            var up=StageKit.P(client.State.Find(World.On(client.Self)).Up());
            bool present=f.Stage.TryLabel(client.Id,false,default,out var own);
            float[] Point(Vector3 point){var a=f.Lens.WorldToViewportPoint(point);return new[]{a.x*width,(1-a.y)*height};}
            float[] Bounds(Op op){var r=op.Raw;float k=GUI.Scale;return new[]{k*r.x,k*r.y,k*r.width,k*r.height};}
            int hits=glyph.Count(op=>!op.Full||GUI.Ops.Any(m=>m.DrawScale!=1&&op.Raw.Intersect(m.Visible).area>.001f));
            var row=new { name,width,height,present,client.Id,readout.foe,
                head=present?Point(own+up*2.12f):null,foot=present?Point(own):null,
                bars=glyph.Select(Bounds),hits,gold=gold.Select(Bounds),
                labels=pins.Where(o=>o.Kind=="text").Select(o=>o.Text)};
            File.AppendAllText("draw.jsonl",JsonSerializer.Serialize(row)+"\n");
        }
    }
}
