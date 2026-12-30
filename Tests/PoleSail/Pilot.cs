// Two independent, lockstep games: managed Flight.Update and browser commands via Bridge.Dispatch.
// The second captain joins through real in-memory GameSession packets. No poses are assigned.
using System.Reflection;
using System.Text;
using System.Text.Json;
using Solar;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

sealed class Request {
    public int design {get;set;}
    public int crew {get;set;}
    public int sign {get;set;}
    public int hz {get;set;}
    public int turn {get;set;}
    public bool emit {get;set;}
    public string mode {get;set;}
    public string[] keys {get;set;}
    public JsonElement[] commands {get;set;}
}
sealed class Sailing {
    public readonly GameSession local=new GameSession(),other;
    public readonly Instruments panel;
    public readonly int sign,turn,yawTicks;
    public Sailing(Request r){
        sign=r.sign;turn=r.turn;yawTicks=r.mode=="watch-miss"?42:48;
        local.Begin(new Passage{name="Pilot",design=r.design,crew=r.crew});
        bool solo=r.mode.StartsWith("port");
        panel=new Instruments(local,solo);
        if(solo)return;
        other=new GameSession();
        local.Send=(_,data)=>other.Receive(0,data);
        other.Send=(_,data)=>local.Receive(1,data);
        other.Request(new Passage{design=5,crew=4,name="Crossing",join=0});
        Check(other.Self?.rank==2&&other.Vessel.design==5,"second captain");
        Check(local.Input(new Order{op="assist"})&&other.Input(new Order{op="assist"}),"standby");
    }
    public static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    public void Rival(){
        if(other==null)return;
        int n=local.State.frame-turn;
        if(n<0)return;
        // D for 48 ticks with Q/E for 135; coast 55; then tap W for eight ticks.
        if(n%3==0||n==190||n==198)Check(other.Input(new Order{op="move",x=n<yawTicks?1:0,y=n<135?sign:0,z=n>=190&&n<198?1:0}),"rival input");
    }
}
sealed class Pair {
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    readonly Sailing native,web;
    readonly Flight player=new Flight();
    readonly FrameSink sink=new FrameSink();
    readonly Action<byte[]> post;
    readonly Func<CancellationToken,Task> publish;
    readonly Action update;
    readonly OrbitalStage settled;
    readonly int hz;
    int step;
    bool focus;
    static void Set(object o,string key,object value)=>o.GetType().GetField(key,Private).SetValue(o,value);
    static Action Invoke(object o,string key)=>o.GetType().GetMethod(key,Private).CreateDelegate<Action>(o);
    public Pair(Request c){
        hz=c.hz;native=new Sailing(c);web=new Sailing(c);
        Solar.Input.Next();Solar.Input.Next();Time.unscaledDeltaTime=0;Time.realtimeSinceStartupAsDouble=0;
        Camera.main=null;Invoke(player,"Awake")();
        typeof(Flight).GetProperty("Session").SetValue(player,native.local);
        typeof(Flight).GetProperty("Panel").SetValue(player,native.panel);
        Invoke(player,"Show")();update=Invoke(player,"Update");
        var lens=new GameObject("settled").AddComponent<Camera>();Boot.Apply(lens);settled=new OrbitalStage(lens);
        var bridge=new Bridge(sink,null);
        Set(bridge,"game",web.local);Set(bridge,"panel",web.panel);Set(bridge,"solo",web.other==null);
        post=typeof(Bridge).GetMethod("Dispatch",Private).CreateDelegate<Action<byte[]>>(bridge);
        publish=typeof(Bridge).GetMethod("Frame",Private).CreateDelegate<Func<CancellationToken,Task>>(bridge);
        publish(default).GetAwaiter().GetResult();
        Volume.last.profile.TryGet(out MotionBlur blur);
        Sailing.Check(blur.cameraMotionBlur.value is false,"HDRP camera blur expected off");
        Console.WriteLine(sink.Text);
    }
    public void Next(Request q){
        int k=hz/30;
        var g=web.local;var w=g.State;
        if(step%k==0){native.Rival();web.Rival();}
        foreach(var cmd in q.commands){
            Sailing.Check(cmd.GetProperty("op").GetString() is "move" or "lift" or "press","unexpected controller packet");
            post(Encoding.UTF8.GetBytes(cmd.GetRawText()));
        }
        Solar.Input.Next(q.keys.Select(Enum.Parse<KeyCode>).ToArray());
        Time.unscaledDeltaTime=1f/hz;Time.realtimeSinceStartupAsDouble=(++step)/(double)hz;
        update();if(step%k==0)g.Tick();
        Sailing.Check(w.frame==step/k&&native.local.State.frame==w.frame,"host clock");
        var s=g.Vessel;var h=g.Self;
        Sailing.Check(Codec.Print(w)==Codec.Print(native.local.State),$"native / web gameplay differs: {w.frame}");
        Sailing.Check(V.Distance(h.axes,native.local.Self.axes)==0,"axis disagreement");
        Sailing.Check(s.mode==Mode.Sailing&&!s.docked&&h.hp>0,"interrupted observer");
        if(web.other!=null)Sailing.Check(w.ships.All(a=>a.hold&&a.p.Length()>Orbit.Floor&&a.p.Length()<Orbit.Ceiling),"standby / shell");
        focus=player.InFocus;
        if(q.emit)publish(default).GetAwaiter().GetResult();
        var ui=sink.LastShown;
        object still=null;
        var mount=ui.mount;
        var pivot=h.room==Room.Helm?s.At(0,s.design==2?3.9f:6.1f,0):s.At(mount.x,mount.y,mount.z);
        var goal=h.room==Room.Helm?ui.point:w.Find(ui.locked) is Ship marked?World.Aim(marked,ui.zone):ui.aimPoint;
        var ray=goal-pivot;
        var rel=World.Local(s,ray);
        var natural=World.Local(s,V.Cross(s.Up(),ray.Unit()).Unit());
        if(q.emit){
            settled.Snap(w,h,ui,focus);still=settled.Basis();
            var again=web.panel.View();
            Sailing.Check(Codec.Print(ui)==Codec.Print(again),$"repeated view changed {w.frame}");
        }
        bool gun=h.room==Room.Gun;
        bool arc=gun&&World.InBatteryArc(s,mount,ray);
        bool ready=w.Find(ui.locked) is Ship target&&World.Enemy(s,target)&&World.Sight(pivot,goal)&&ui.distance<World.WatchRange;
        var lens=player.Stage.Basis();var trim=new[]{player.Trim.x,player.Trim.y};
        var result=Codec.Print(new {step,w.frame,focus,trim,h.axes,lens,still,rel,natural,arc,ready,nativeRight=player.Info.rollRight,
            nativeRoom=(int)player.Session.Self.room,nativePark=player.Info.sightNote!="",nativeSlot=player.Session.Self.slot});
        Console.WriteLine(q.emit?result.Substring(0,result.Length-1)+",\"packet\":"+sink.Text+"}":result);
    }
    public static void Main(string[] args){
        Resources.root=Resources.cubes=args[0];Pair game=null;string line;
        while((line=Console.ReadLine())!=null){var r=Codec.Read<Request>(line);if(r.design!=0)game=new Pair(r);else game.Next(r);}
    }
}
