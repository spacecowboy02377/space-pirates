using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Solar;
using UnityEngine;

namespace Solar {
    public sealed partial class OrbitalStage {
        // Alter only the rendered transform. The packet and combat selection remain unchanged.
        internal void BehindLens(int id){people[id].transform.position=camera.transform.position-camera.transform.forward*5;}
    }
}

// Compiled with the game rules + HUD, and only the CPU lens and draw recorder from NativeLayout.
static class Probe {
    static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static object Pack(Placards.Pin p)=>new{p.id,p.rank,p.text,frame=p.frame.Coords(),box=p.box.Coords(),stem=p.stem.Coords()};
    static void RailFit(){
        // 960x600 defending a boarding: the unscaled label misses the scaled log by 1/7 px.
        foreach(int sign in new[]{1,-1}){
            var d=new Placards();d.Begin(960,600);
            d.Avoid(16.761906f,182.85715f,230.85715f,66.28571f);
            d.Avoid(16.761906f,292.1905f,144.7619f,146.28572f);
            d.Avoid(sign==1?5:150,254,sign==1?126:110,30);
            d.Add(2,0,new Vector2(187,295),new Vector2(209,331),"› P2 Rook  240 HP",136,default);
            d.Add(8,4,new Vector2(141,263),null,"FILLING  3 s",84,default);
            var marks=d.Layout();Need(marks.Count==2,"lost robot beside the scaled log");
            var p=marks[1];Need(p.box.y==254&&p.box.x==(sign==1?154:26)&&p.stem.y==262,"repair slide disconnected");
        }
    }
    static void Vectors(){
        using var log=new StreamWriter("parity.jsonl");
        var rng=new Random(731);var d=new Placards();
        string[] labels={"› Rook  240 HP","DEPLOYING","Latch  160 HP","AIR LEAK","FILLING  3 s","Vale  160 HP","TORN SAIL"};
        for(int n=0;n<320;n++){
            int w=n%2==0?800:960,h=w==800?520:600;
            d.Begin(w,h);
            int[][] masks={new[]{12,12,222,145},new[]{8,h-284,124,148},new[]{w-330,160,212,180},new[]{w/2-194,h-135,388,129}};
            foreach(var m in masks)d.Avoid(m[0],m[1],m[2],m[3]);
            var inputs=new List<object>();
            for(int i=0;i<36;i++){
                int rank=i==35?0:rng.Next(1,7),id=i-20;
                int x=rng.Next(-16,w+16),y=rng.Next(-16,h+16),dx=rng.Next(-26,27),dy=rng.Next(9,53);
                if(i==35||n%4==0){x=w/2+rng.Next(-40,41);y=h/2+rng.Next(-40,41);}
                bool body=rank==0||rank==2||rank==5;
                string text=i==0?null:labels[rank];int width=text==null?0:text.Length*(rank==0?8:7);
                d.Add(id,rank,new Vector2(x,y),body?new Vector2(x+dx,y+dy):(Vector2?)null,text,width,default);
                inputs.Add(new{id,rank,x,y,dx,dy,text,width,body});
            }
            var marks=d.Layout();Need(marks.Count<=6&&marks[0].rank==0,"selected fighter displaced");
            log.WriteLine(Codec.Print(new{w,h,masks,inputs,output=marks.Select(Pack)}));
        }
    }
    static readonly List<string> captures=new();
    // NativeLayout keeps a single logical screen for intersections, including 1:1 placards.
    static Rect Pixels(Rect r)=>new Rect(r.x*GUI.Scale,r.y*GUI.Scale,r.width*GUI.Scale,r.height*GUI.Scale);
    static object Replay(Op o){
        var raw=o.DrawScale==1?Pixels(o.Raw):o.Raw;
        return new{kind=o.Kind,scale=o.DrawScale,rect=raw.Coords(),text=o.Text,font=o.Font,size=o.Size,anchor=o.Anchor,
            visible=o.Full?null:o.Visible.Coords(),rgba=new[]{o.Tint.r,o.Tint.g,o.Tint.b,o.Tint.a}};
    }
    static void Capture(GameSession g,Instruments ui,string tag,bool visible=true){
        var r=ui.View();var w=g.State;var opponent=w.Player(r.foe);
        string target=opponent==null?null:$"› {Callsigns.Pirate(opponent,16)}  {Math.Ceiling(opponent.hp)} HP";
        foreach(var (width,height) in new[]{(800,520),(960,600),(1280,800)}){
            Screen.width=width;Screen.height=height;
            var f=new Flight{Session=g,Info=r};
            f.Stage=new OrbitalStage(f.Lens,g,r,-88,30,false);
            using var hud=new CanvasHud(f);GUI.Begin(0);hud.Paint();
            Need(GUI.Scale!=1,"test size does not distinguish unscaled pins");
            var pins=GUI.Ops.Where(o=>o.DrawScale==1).ToArray();
            var labels=pins.Where(o=>o.Kind=="text").Select(o=>o.Text).ToList();
            var reserve=$"{Math.Ceiling(g.Vessel.air)}%  {Math.Ceiling(g.Vessel.pressure)} kPa";
            Need(GUI.Ops.Any(o=>o.Kind=="text"&&o.Full&&o.Text==reserve),"missing cabin pressure: "+reserve);
            if(visible)Need(r.duel.StartsWith(Callsigns.Pirate(opponent,16)+"  /  "+Math.Ceiling(opponent.hp)+" HP"),"strip/lock mismatch");
            if(visible&&!labels.Contains(target)){
                foreach(var hand in w.people.Where(a=>World.On(a)==World.On(g.Self)&&World.Layer(a)==World.Layer(g.Self))){
                    f.Stage.TryLabel(hand.id,false,default,out var pos);var h=f.Lens.WorldToViewportPoint(pos+StageKit.P(w.Find(World.On(hand)).Up())*2.12f);var b=f.Lens.WorldToViewportPoint(pos);
                    Console.WriteLine($"{width}: {hand.name} ({h.x*width:F0},{(1-h.y)*Screen.height:F0}) to ({b.x*width:F0},{(1-b.y)*Screen.height:F0})");
                }
                Console.WriteLine($"{pins.Length} draw ops: "+string.Join(" / ", pins.Take(4).Select(o=>string.Join(",",o.Raw.Coords()))));
            }
            Need(visible?labels.Contains(target):!labels.Any(s=>s.StartsWith("›")),tag+": bad target "+target+" / "+string.Join(",",labels));
            if(tag=="board")Need(labels.Contains("FILLING  3 s"),$"robot landmark absent at {width}: "+string.Join(" / ",labels));
            if(tag=="repair")Need(labels.Contains("DEPLOYING"),"own repair missing");
            foreach(var p in pins){
                Need(p.Full,"off-screen mark");
                foreach(var item in GUI.Ops.Where(o=>o.DrawScale!=1&&o.Visible.area>0)){
                    Need(p.Raw.Intersect(item.Visible).area<.001f,tag+": mark intersects "+item.Owner+" / "+item.Text);
                }
            }
            var nativeProjection=new List<float[]>();
            if(visible){
                var up=StageKit.P(w.Find(World.On(g.Self)).Up())*(g.Self.room==Room.Underbelly?-1:1);
                Need(f.Stage.TryLabel(r.foe,false,default,out var feet),"missing visual");
                foreach(float lift in new[]{0,1.06f,2.12f}){
                    var a=f.Lens.WorldToViewportPoint(feet+up*lift);
                    nativeProjection.Add(new[]{a.x*width,(1-a.y)*Screen.height});
                }
                // Check the actual corner draws, not a second layout of the test inputs.
                var corners=pins.Where(o=>o.Kind=="fill"&&o.Tint.r>.95f&&o.Tint.g>.7f).Select(o=>Pixels(o.Raw))
                    .Where(b=>Math.Round(b.width)==8&&Math.Round(b.height)==2||Math.Round(b.width)==2&&Math.Round(b.height)==8).ToArray();
                Need(corners.Length==8,"expected one four-corner focus");
                var mid=nativeProjection[1];
                Need(corners.Min(o=>o.x)<mid[0]&&corners.Max(o=>o.right)>mid[0]&&
                     corners.Min(o=>o.y)<mid[1]&&corners.Max(o=>o.bottom)>mid[1],"unbound focus");
            }
            captures.Add(Codec.Print(new{tag,width,height=Screen.height,target,visible,labels,nativeProjection,ops=GUI.Ops.Select(Replay),
                packet=new{world=w,ui=r,id=g.Id,online=false,host=g.Hosting,channels=0,notice="",signal=0,version=0,status="",paused=false}}));
            if(tag=="board"){
                f.Stage.BehindLens(r.foe);GUI.Begin(0);hud.Paint();
                Need(!GUI.Ops.Any(o=>o.Text==target),"mirrored off-camera name");
                f.Hidden=true;GUI.Begin(0);hud.Paint();Need(GUI.Ops.Count==0,"lost hidden HUD guard");
            }
        }
    }
    static GameSession Start(string name,int design){
        var g=new GameSession();g.Begin(new Passage{name=name,design=design,raid=false,crew=4});g.State.automated=false;return g;
    }
    static void Walk(GameSession g,int id,int ticks,int x,int z){
        for(int i=0;i<ticks;i++){
            if(i%10==0)Need(g.State.Act(id,new Order{op="move",x=x,z=z}),"walk");
            g.Tick();
        }
        Need(g.State.Act(id,new Order{op="move"}),"stop");
    }
    static void Mutiny(){
        var g=Start("Gale",2);var w=g.State;var s=g.Vessel;var ui=new Instruments(g);
        var a=w.Enlist(2,"Rook",s.id);var b=w.Enlist(3,"Rook",s.id);
        Need(w.Act(a.id,new Order{op="mutiny"})&&w.Act(b.id,new Order{op="mutiny"}),"declare mutinies");
        ui.Press("deck");ui.Press("tab:5");ui.Press("pick:2");
        Need(w.Act(b.id,new Order{op="room",n=2}),"second mutineer topside");
        Walk(g,b.id,14,1,-1);
        Need(ui.View().foe==a.id&&World.Layer(a)!=World.Layer(g.Self),"wrong off-deck selection");
        Capture(g,ui,"hatch",false);
        Need(w.Act(a.id,new Order{op="room",n=2}),"first mutineer topside");
        Walk(g,a.id,22,-1,1);
        w.Hit(s,Area.Hull,4,0,new V(4.6f,0,3));w.Hit(s,Area.Hull,4,0,new V(-4.6f,0,-3));
        Need(ui.View().foe==a.id&&w.Opposed(g.Self,a),"first rebel lock");Capture(g,ui,"mutiny");
        ui.Press("pick:3");ui.Press("sidearm");
        Need(ui.View().foe==b.id&&b.hp<160&&a.hp==160,"namesake hit");Capture(g,ui,"redflag");
        ui.Press("belly");Need(w.Act(b.id,new Order{op="room",n=7}),"mutineer under keel");
        Walk(g,b.id,16,1,1);w.Hit(s,Area.Keel,3);
        Capture(g,ui,"keel");
    }
    static void Pressure(){
        var g=Start("Gale",2);var w=g.State;var s=g.Vessel;var ui=new Instruments(g);
        ui.Press("cabin");Walk(g,g.Id,75,0,1);Capture(g,ui,"pressure",false);
        var port=w.Hit(s,Area.Hull,6,0,new V(-4.6f,0,14));
        var starboard=w.Hit(s,Area.Hull,6,0,new V(4.6f,0,12));
        for(int n=0;n<900&&s.pressure>23;n++)g.Tick();
        Need(s.pressure<=23&&s.air>50&&w.Leaks(s)==2,"real decompression");
        Capture(g,ui,"low",false);
        var rebel=w.Enlist(2,"Rook",s.id);Walk(g,rebel.id,66,0,1);Walk(g,rebel.id,10,-1,0);
        Need(w.Act(rebel.id,new Order{op="mutiny"}),"cabin mutiny");
        ui.Press("tab:5");ui.Press("pick:2");
        var latch=w.people.Single(p=>p.ship==s.id&&p.name=="Latch");
        Need(w.Patch(latch,starboard.id)&&port.open,"robot versus leak");
        Capture(g,ui,"cabin");
    }
    static void Voyage(){
        var g=Start("Beacon",2);var w=g.State;var s=g.Vessel;var ui=new Instruments(g);
        var enemy=w.Launch(2,"Rook",24);ui.Press("look:0");ui.Press("target:"+enemy.id);
        // The JPEG records a marker, not the 3-D contact. Cast back to the port hull plane.
        var hit=w.Hit(s,Area.Hull,24,enemy.id,new V(-4.6f,.43f,1.8f));
        var latch=w.people.Single(p=>p.ship==s.id&&p.name=="Latch");
        Need(w.Patch(latch,hit.id),"cabinside robot");for(int i=0;i<468;i++)g.Tick();
        w.Hit(s,Area.Drive,40,enemy.id);Need(w.Act(2,new Order{op="board",n=s.id}),"Rook board");
        ui.Press("tab:3");Need(ui.View().defending&&ui.View().foe==2,"watch defence");Capture(g,ui,"board");
        ui.Press("sidearm");Need(Math.Ceiling(w.Player(2).hp)==191,"first shot");Capture(g,ui,"sidearm");
        for(int i=0;i<22;i++)g.Tick();ui.Press("primary");ui.Press("tab:0");
        Need(Math.Ceiling(w.Player(2).hp)==141,"second shot");Capture(g,ui,"repel");
        ui.Press("tab:5");ui.Press("pick:2");Capture(g,ui,"crew");
        Need(w.Act(2,new Order{op="room",n=0}),"rival below deck");Capture(g,ui,"below",false);
        Need(w.Act(2,new Order{op="room",n=2}),"rival returns");
        foreach(var (name,id,x,z) in new[]{("Quartermaster Rook",3,-1.6f,8f),("Mara",4,2.4f,10f)}){
            var p=w.Enlist(id,name,enemy.id);Need(w.Act(id,new Order{op="board",n=s.id}),name+" board");p.x=x;p.z=z;
        }
        ui.Press("pick:3");Need(ui.View().foe==3,"crew swap");Capture(g,ui,"switch");
        ui.Press("pick:1");Need(ui.View().foe!=1&&ui.View().pick==1,"fallback");Capture(g,ui,"fallback");
        g=Start("Rook",24);w=g.State;s=g.Vessel;ui=new Instruments(g);enemy=w.Launch(2,"Beacon",2);
        Need(w.Act(2,new Order{op="room",n=4,k=0}),"defender watch");
        w.Hit(enemy,Area.Drive,40,s.id);ui.Press("target:"+enemy.id);ui.Press("board");
        ui.Press("tab:5");ui.Press("pick:2");Need(g.Self.room==Room.Boarding&&ui.View().foe==2,"attacking captain");Capture(g,ui,"attack");
        g=Start("Beacon",2);w=g.State;s=g.Vessel;ui=new Instruments(g);
        hit=w.Hit(s,Area.Hull,3);w.Hit(s,Area.Bow,6);w.Hit(s,Area.Stern,4);w.Hit(s,Area.Keel,2);
        ui.Press("repair:"+hit.id);ui.Press("tab:4");
        for(int i=0;i<150&&g.Self.job==0;i++)g.Tick();Need(g.Self.job==hit.id,"deployment");Capture(g,ui,"repair",false);
        Mutiny();Pressure();File.WriteAllLines("frames.jsonl",captures);
    }
    static void Main(){RailFit();Vectors();Voyage();Console.WriteLine($"320 native placement vectors; {captures.Count} HUD repaints");}
}
