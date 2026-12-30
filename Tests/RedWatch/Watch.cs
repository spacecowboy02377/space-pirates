using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;

// The browser receives the exact local Bridge payload. The network still carries World only.
static class Watch {
    const int Warm=0xffc382,Amber=0xff8429,Red=0xff3b24,Blue=0x42ddff;
    static int checks;
    static readonly Dictionary<string,JsonElement> frames=new Dictionary<string,JsonElement>();
    static void Need(bool ok,string check){if(!ok)throw new Exception(check);checks++;}
    static void Voyage(int design){
        var game=new GameSession();game.Begin(new Passage{design=design,crew=4,name="Flint",raid=true});
        var w=game.State;var ship=game.Vessel;var ui=new Instruments(game);var rival=w.ships[1];
        ship.hold=true;
        void Advance(int n){while(n-->0)game.Tick();}
        JsonElement Capture(string name){
            var packet=JsonSerializer.Deserialize<JsonElement>(Codec.Print(new {ui=ui.View(),world=w,id=game.Id}));
            if(design==2)frames.Add(name,packet);
            var view=packet.GetProperty("ui");
            Need(view.TryGetProperty("lamps",out var lamps),"missing damage lighting on the local presentation bridge");
            Need(!packet.GetProperty("world").TryGetProperty("lamps",out _),"cabin graphics must stay off the world wire");
            return lamps;
        }
        float Value(JsonElement item,string prop)=>item.GetProperty(prop).GetSingle();
        JsonElement Cabin(string name,int a,int b,int c,int d){
            var bank=Capture(name);var colors=new[]{a,b,c,d};
            Need(bank.GetArrayLength()==4,name+" light budget");
            for(int i=0;i<4;i++){
                var lamp=bank[i];float power=Value(lamp,"power"),x=Value(lamp,"x"),y=Value(lamp,"y"),z=Value(lamp,"z");
                Need(lamp.GetProperty("tint").GetInt32()==colors[i],name+" bay "+i+" spectrum");
                Need(Math.Abs(x)<=3.2f&&y>=2&&y<=4.7f&&Math.Abs(z-(-12+i*8))<=4&&power>=30&&power<=110,name+" bay "+i+" position/power");
                if(colors[i]==Warm)Need(x==0&&y==4.7f&&z==-12+i*8&&power==55,name+" neutral lighting changed");
            }
            return bank;
        }
        ui.Press("cabin");Advance(3);Need(game.Self.room==Room.Cabin,"enter cabin");
        Cabin("sound",Warm,Warm,Warm,Warm);
        Need(w.Hit(rival,Area.Hull,8)!=null&&w.Hit(ship,Area.ForeSail,7)!=null,"other vessel and rig hit");
        Cabin("remote",Warm,Warm,Warm,Warm);
        var wound=w.Hit(ship,Area.Hull,11,0,new V(-4.3f,.1f,3));Need(wound!=null,"hull impact");
        var hot=Cabin("breach",Warm,Warm,Red,Warm);
        Need(Value(hot[2],"x")< -2&&Math.Abs(Value(hot[2],"z")-3)<1,"draw attention to the port leak, not the other rail");
        ui.Press("repair:"+wound.id);for(int i=0;i<80&&wound.worker==0;i++)Advance(1);
        Need(wound.worker==game.Id,"player at work");Advance(wound.install-w.frame-1);
        Cabin("placing",Warm,Warm,Red,Warm);Advance(1);
        Need(wound.open&&wound.done-w.frame==450,"still venting while robot is scanning");
        Cabin("weaving",Warm,Warm,Blue,Warm);ui.Press("deck");
        Need(game.Self.room==Room.Deck&&Capture("deck").ValueKind==JsonValueKind.Null,"no light bank on deck");
        ui.Press("cabin");Advance(wound.done-w.frame-1);Cabin("lastTick",Warm,Warm,Blue,Warm);
        Advance(1);Need(!wound.open&&wound.skin&&w.Leaks(ship)==0,"interior seal leaves plating");
        Cabin("sealed",Warm,Warm,Warm,Warm);
        ship.air=20;Cabin("reserve",Amber,Amber,Amber,Amber);
        ship.air=40;ship.pressure=28;Cabin("pressure",Amber,Amber,Amber,Amber);
        ship.pressure=80;var stbd=w.Hit(ship,Area.Hull,7,0,new V(4.7f,0,2));
        Need(w.Patch(game.Self,stbd.id),"start second repair");Advance(90);
        var st=Cabin("starboard",Warm,Warm,Blue,Warm);Need(Value(st[2],"x")>2,"turn to other rail");
        var port=w.Hit(ship,Area.Hull,9,0,new V(-4.7f,0,3.9f));
        w.Hit(ship,Area.Bow,7,0,new V(3.2f,0,18));w.Hit(ship,Area.Stern,7,0,new V(-3.2f,0,-20));
        w.Hit(ship,Area.Keel,5,0,new V(0,-4,-5));
        var multi=Cabin("salvo",Red,Red,Red,Red);
        Need(Value(multi[2],"x")< -2&&Value(multi[1],"x")==0,"unattended leak outranks robot; keel in centre");
        w.holes.Reverse();Need(multi.GetRawText()==Cabin("reverse",Red,Red,Red,Red).GetRawText(),"order-independent lights");
        Need(port.open&&stbd.done>0,"display cannot change repairs");
        Console.WriteLine($"PASS {design:00} | warm, foreign/rig, breach, placement, 450t robot, deck, seal, reserve, pressure, both rails, keel, simultaneous leaks");
    }
    static void Main(string[] args){
        foreach(int hull in new[]{2,5,10,24})Voyage(hull);
        if(args.Length==1)File.WriteAllText(args[0],JsonSerializer.Serialize(frames));
        Console.WriteLine($"PASS {checks} cabin checks; {frames.Count} full game snapshots");
    }
}
