using System.Reflection;
using System.Text;
using System.Text.Json;
using Solar;
using UnityEngine;
using static UnityEngine.KeyCode;

// Actual Unity controller, key map, pause clock, CanvasHud menu and readout. No engine.
static class Clients {
    static void Need(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Paint(Flight f){GUI.Begin(0);f.InvokeEvent("OnGUI");}
    static void Click(Flight f,string title){
        Paint(f);
        var hit=GUI.Ops.SingleOrDefault(o=>o.Kind=="button"&&o.Text==title);
        Need(hit!=null&&hit.Full,"missing or clipped button: "+title);
        var p=hit.Raw.centre;
        GUI.Begin(0);Event.current.type=EventType.MouseDown;Event.current.mousePosition=p;f.InvokeEvent("OnGUI");
        Paint(f);GUI.Begin(0,p);f.InvokeEvent("OnGUI");
    }
    static void Frame(Flight f,float dt,params KeyCode[] keys){
        Solar.Input.Next(keys);Time.unscaledDeltaTime=dt;Time.realtimeSinceStartupAsDouble+=dt;f.InvokeEvent("Update");
    }
    static void Tap(Flight f,KeyCode key){Frame(f,0,key);Frame(f,0);}
    static void Fly(Flight f,int count){while(count-->0)Frame(f,World.Dt);}
    static void Native(int width,int height,int design){
        Screen.width=width;Screen.height=height;
        var f=new GameObject().AddComponent<Flight>();f.InvokeEvent("Awake");
        Click(f,design.ToString("00"));Click(f,"Drill");Paint(f);
        Need(GUI.Ops.Any(o=>o.Full&&o.Kind=="text"&&o.Text.Contains("No save")),"No Drill isolation notice");
        Need(!GUI.Ops.Any(o=>o.Text!=null&&(o.Text.Contains("PRIVATE CODE")||o.Text.Contains("Auto-loads"))),"host/ledger fields in Drill");
        Click(f,"START DRILL");
        Need(f.Playing&&!f.Online&&f.Info.advice.Contains("cabin"),"drill did not start: "+f.Error);
        var g=f.Session;var w=g.State;var h=g.Self;var b=w.holes.Single();
        Need(g.Vessel.design==design&&w.ships.Count==1&&!w.raiders&&g.Vessel.hold,"wrong native hull or mode");
        Tap(f,Escape);Fly(f,30);Need(f.Paused&&w.frame==0,"native pause debt");Tap(f,Escape);
        Tap(f,Alpha2);Tap(f,H);Need(h.room==Room.Cabin&&f.Info.tab==4&&!f.Info.items.Any(i=>i.key=="assist"),"native H");Tap(f,H);
        Tap(f,R);Fly(f,120);Need(b.done>0&&b.inside&&b.open&&h.job==0,"native seal handoff");
        Tap(f,Alpha1);Fly(f,b.done-w.frame);Need(!b.open&&g.Vessel.hull==82&&g.Vessel.air<100,"native seal");
        Tap(f,Alpha3);Tap(f,R);Fly(f,120);Need(b.done>0&&!b.inside&&h.job==0&&h.tank<30,"native outer handoff");
        Tap(f,Alpha2);Fly(f,30);Need(h.tank==30&&g.Vessel.hull==82,"return must not repair");
        Tap(f,Alpha1);Fly(f,b.done-w.frame+3);Paint(f);
        Need(w.holes.Count==0&&g.Vessel.hull==100&&GUI.Ops.Any(o=>o.Kind=="text"&&o.Full&&o.Text.Contains("Drill complete")),"no earned native result");
        Tap(f,Escape);Click(f,"Leave voyage");Need(!f.Playing&&f.Session==null,"native stop");
        Click(f,"Solo");Paint(f);Need(GUI.Ops.Any(o=>o.Text?.Contains("Auto-loads")==true),"Drill leaked into Solo");
        Click(f,"Drill");Click(f,"START DRILL");Need(f.Session!=g&&f.Session.State.frame==0&&f.Info.leaks==1,"native restart");f.EndGame();
        Need(Debug.Exceptions==0,"unexpected native exception");
        Console.WriteLine($"PASS managed Unity {design:00} @ {width}x{height}: menu click, pause, 2 H R 1 3 R 2 1, real HUD result, leave/restart");
    }
    // stdin/out only. Reuse KeyParity's RAM-only WebSocket to collect real Bridge.Frame bytes.
    static void Pipe(){
        var sink=new FrameSink();var bridge=new Bridge(sink,null);
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var dispatch=typeof(Bridge).GetMethod("Dispatch",flags).CreateDelegate<Action<byte[]>>(bridge);
        var frame=typeof(Bridge).GetMethod("Frame",flags).CreateDelegate<Func<CancellationToken,Task>>(bridge);
        while(Console.ReadLine() is string line){
            using var doc=JsonDocument.Parse(line);var v=doc.RootElement;
            foreach(var input in v.GetProperty("inputs").EnumerateArray())dispatch(Encoding.UTF8.GetBytes(input.GetRawText()));
            var game=(GameSession)typeof(Bridge).GetField("game",flags).GetValue(bridge);
            bool paused=(bool)typeof(Bridge).GetField("paused",flags).GetValue(bridge);
            if(!paused)for(int i=v.GetProperty("ticks").GetInt32();i>0;i--)game.Tick();
            frame(default).GetAwaiter().GetResult();Console.WriteLine(sink.Text);
        }
    }
    static int Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        try{
            if(args.Length>0)Pipe();else{
                Native(800,500,2);Native(1280,720,5);Native(1920,1080,10);Native(1024,768,24);
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine("FAIL "+e);return 1;}
    }
}
