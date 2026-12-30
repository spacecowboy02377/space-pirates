using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;

// Supplemental direct Paint calls, not a substitute for NativeLayout. Exercise
// the actual two Sail labels; the stock pass owns projections and interactions.
static class Matrix {
    static readonly (int,int)[] sizes={(800,600),(1024,768),(1260,780),(1280,720),(1280,800),
        (1366,768),(1920,1080),(2560,1080),(1280,1024),(1080,1920)};
    static readonly JsonSerializerOptions json=new(){DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull};
    static StreamWriter trace;
    static int frames,roles,events,boards,receipts,centres,hiddenCentres;
    static void Need(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static GameSession Start(string name){
        var g=new GameSession();g.Begin(new Passage{name=name,design=5,crew=4});return g;
    }
    static void Capture(Flight f,CanvasHud hud,string scenario,string subject,int slot=-1){
        var g=f.Session;var s=g.Vessel;var u=f.Info;
        var expected=g.State.events.AsEnumerable().Reverse().Where(e=>(e.ship==s.id||e.ship==g.Self.aboard)&&g.State.frame-e.frame<=200)
            .Take(4).Select(Callsigns.SignalText).ToArray();
        foreach(var (w,h) in sizes){
            Screen.width=w;Screen.height=h;GUI.Begin(0);hud.Paint();
            var role=GUI.Ops.Single(o=>o.Kind=="text"&&o.Owner=="Sail"&&o.Raw.x==39&&o.Raw.y==68);
            var rail=GUI.Ops.Where(o=>o.Kind=="text"&&o.Owner=="Sail"&&o.Raw.height==28&&
                (o.Raw.x==32&&o.Raw.width==293||o.Raw.x==22&&o.Raw.width==303)).ToArray();
            Need(role.Full&&role.Text=="#"+s.id+"   /   "+u.rankName+"   /   "+u.roomName,"role content");
            Need(rail.Select(o=>o.Text).SequenceEqual(expected),"rail lost, reordered or changed a signal");
            for(int j=0;j<rail.Length;j++)Need(rail[j].Full&&rail[j].Raw.y==240+29*j&&rail[j].Raw.height==28,"rail layout");
            if(slot>=0)Need(rail[slot].Text==subject,"stale event cache");
            var view=w+"x"+h;var id=scenario+"/"+view;
            var buttons=GUI.Ops.Where(o=>o.Kind=="button"&&o.Full).ToArray();
            foreach(var b in buttons){
                GUI.Begin(0,b.Raw.centre);hud.Paint();b.Key=GUI.Pressed.Single();centres++;
                f.Hidden=true;GUI.Begin(0,b.Raw.centre);hud.Paint();Need(GUI.Pressed.Count==0,"F2");hiddenCentres++;f.Hidden=false;
            }
            trace.WriteLine(JsonSerializer.Serialize(new{id,view,subject,slot,scale=GUI.Scale,ops=new[]{role}.Concat(rail).Select(o=>o.Pack()),
                hits=buttons.Select(b=>new{b.Key,b.Text,rect=b.Raw.Coords()})},json));
            frames++;roles++;events+=rail.Length;
        }
    }
    static void Ranks(){
        // Controlled presentation states include uncommon long public ship IDs;
        // neither a claim these ranks can occupy every seat nor a permission test.
        foreach(int id in new[]{1,88,888,8888,88888,888888,8888888,88888888,888888888,2000000000,int.MaxValue}){
            var g=Start("Rook");var s=g.Vessel;var h=g.Self;
            foreach(var p in g.State.people.Where(p=>p.ship==s.id))p.ship=id;
            s.id=id;var ui=new Instruments(g,true);var f=new Flight{Session=g};using var hud=new CanvasHud(f);
            for(int rank=0;rank<Instruments.Ranks.Length;rank++)foreach(Room room in Enum.GetValues(typeof(Room))){
                int n=room==Room.Lookout?Instruments.Posts.Length:room==Room.Gun?8:1;
                for(int post=0;post<n;post++){
                    h.rank=rank;h.room=room;h.slot=post;f.Info=ui.View();
                    Capture(f,hud,$"rank/{id}/{rank}/{room}/{post}",f.Info.roomName);
                }
            }
        }
    }
    static IEnumerable<string> Names(){
        yield return "Quartermaster Rook";yield return "Rook";yield return "Rook boarded Lee";
        yield return "  Dee  Gale  ";yield return "A-B_6";yield return "Admiral Ivy";
        foreach(char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_-ÅЖ船")yield return new string(c,18);
        foreach(char c in "WUO船")for(int n=1;n<18;n++)yield return new string(c,n);
    }
    static void Boarding(){
        foreach(int hull in Flight.Designs)foreach(string name in Names()){
            var g=Start(name);var w=g.State;var s=g.Vessel;var h=g.Self;var ui=new Instruments(g,true);
            var t=w.Launch(101,"Defender",hull);t.p=s.At(45,0,3);t.f=s.f;
            w.Hit(t,Area.Drive,45,s.id);ui.Press("target:"+t.id);ui.Press("board");
            Need(h.aboard==t.id&&w.events.Last().text==h.name+" boarded "+t.name,"boarding");
            var signal=w.events.Last();var f=new Flight{Session=g,Info=ui.View()};using var hud=new CanvasHud(f);
            string key="board/"+hull+"/"+boards++;
            Capture(f,hud,key+"/0",signal.text,0);
            if(name=="Quartermaster Rook"||name==new string('W',18)||name==new string('船',18)){
                Need(w.Act(101,new Order{op="yield"}),"terms");f.Info=ui.View();
                Capture(f,hud,key+"/1",signal.text,1);
                // Push the same real boarding event down the cached rail on the same HUD.
                for(int slot=2;slot<=3;slot++){
                    w.Say(t,"click","Watch on • crew repairs");Capture(f,hud,key+"/"+slot,signal.text,slot);
                }
                Need(w.Act(h.id,new Order{op="accept",n=t.id}),"accept");f.Info=ui.View();
                Need(w.events.Last().text.Contains(" captured • appoint"),"prize receipt");
                Capture(f,hud,"receipt/"+receipts++,w.events.Last().text,0);
            }
        }
    }
    static void Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using(trace=new StreamWriter(new GZipStream(File.Create("draws.jsonl.gz"),CompressionLevel.Fastest))){Ranks();Boarding();}
        File.WriteAllText("summary.json",JsonSerializer.Serialize(new{frames,centres,hiddenCentres,problems=new{},roles,events,boards,receipts}));
    }
}
