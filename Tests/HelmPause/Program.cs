// Managed boundary tests: actual native controller, session, simulation and radio.
// RadioWatch/Lab.cs supplies synthetic device, stage, transport and Unity callbacks.
using System.Reflection;
using Solar;
using UnityEngine;
using static UnityEngine.KeyCode;
using Keys = Solar.Input;

namespace Solar {
    // Both native components are in Solar. Feed them the same frame's level and edges,
    // without modifying RadioWatch's V-only fixture or the production files.
    internal static class Input {
        static HashSet<KeyCode> held=new(), previous=new();
        public static void Next(params KeyCode[] keys){previous=held;held=new(keys);}
        public static bool GetKey(KeyCode key)=>held.Contains(key);
        public static bool GetKeyDown(KeyCode key)=>held.Contains(key)&&!previous.Contains(key);
        public static bool GetKeyUp(KeyCode key)=>previous.Contains(key)&&!held.Contains(key);
    }
}

static class CheckHelm {
    static readonly List<Flight> ships=new();
    static int passed,failed;
    static void Expect(string label,bool ok,string observed){
        Console.WriteLine($"{(ok?"PASS":"FAIL")} {label} | {observed}");
        if(ok)passed++;else failed++;
    }
    static void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    static ProximityVoice Radio(Flight f)=>f.GetComponent<ProximityVoice>();
    static float Axes(Flight f)=>f.Session.Self.axes.Length();
    static bool Trimmed(Flight f)=>f.Trim.x!=0||f.Trim.y!=0;
    static Flight Start(int mode=1){
        var f=new Flight{ModeIndex=mode,Size=8,Raid=false,Code="fixture-only"};
        ships.Add(f);f.InvokeEvent("Awake");
        if(mode==0){
            // Enter a solo session without ever constructing a save slot.
            var game=new GameSession();game.Begin(new Passage{name="Solo",design=2,crew=4,raid=false});
            typeof(Flight).GetProperty("Session").SetValue(f,game);
            typeof(Flight).GetProperty("Panel").SetValue(f,new Instruments(game,true));
            f.InvokeEvent("Show");
        }else f.StartGame();
        Require(mode==2?f.Online:f.Playing&&f.Info!=null,"setup failed: "+f.Error);
        return f;
    }
    static void Frame(Flight f,double dt,params KeyCode[] keys){
        Keys.Next(keys);Time.unscaledDeltaTime=(float)dt;Time.realtimeSinceStartupAsDouble+=dt;
        AudioSettings.dspTime+=dt;
        if(Microphone.Active)Microphone.Write(dt);
        f.InvokeEvent("Update");
        if(Radio(f) is {isActiveAndEnabled:true} v)v.InvokeEvent("Update");
    }
    static void Notify(Flight f,string name,bool value){
        if(name=="OnApplicationFocus")Application.isFocused=value;
        foreach(var component in new MonoBehaviour[]{f,Radio(f)})
            component?.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)?.Invoke(component,new object[]{value});
    }
    static void Menu(bool solo){
        var f=Start(solo?0:1);string label=solo?"solo":"host";
        Frame(f,.01,W,E,D,RightArrow);Require(Axes(f)>0&&Trimmed(f),"expected active helm and trim");
        int before=f.Session.State.frame;
        Frame(f,.04,W,E,D,RightArrow,Escape);Frame(f,.08,W,E,D,RightArrow,F2,Y);
        int ticks=f.Session.State.frame-before;
        Expect(label+" Esc neutralizes axes, blocks keys, respects clock",f.PauseMenu&&f.Paused==solo&&Axes(f)==0&&!f.Hidden&&!f.InFocus&&(solo?ticks==0:ticks>0),$"menu={f.PauseMenu} paused={f.Paused} axes={Axes(f)} ticks={ticks}");
        Expect(label+" menu clears trim",!Trimmed(f),$"trim.x={f.Trim.x}");
        Frame(f,.01,Escape,W,E,D,RightArrow);Frame(f,.1,W,E,D,RightArrow);
        Expect(label+" Esc resume requires fresh held input",!f.PauseMenu&&!f.Paused&&Axes(f)==0&&!Trimmed(f),$"axes={Axes(f)} trim.x={f.Trim.x}");
        Frame(f,.01);Frame(f,.01,W);
        Expect(label+" fresh W works",f.Session.Self.axes.z==1,$"z={f.Session.Self.axes.z}");
    }
    static void Button(){
        var f=Start();Frame(f,.01,W);f.Pause();Frame(f,.01);f.Pause();Frame(f,.01,W);
        Expect("button resume accepts fresh W within previous resend interval",f.Session.Self.axes.z==1,$"z={f.Session.Self.axes.z}");
        Frame(f,.1,W);Require(Axes(f)>0,"expected movement after resend");
        f.Pause();Frame(f,.1,S,UpArrow);f.Pause();Frame(f,.1,S,UpArrow);
        Expect("button resume ignores controls first held in menu",Axes(f)==0&&!Trimmed(f),$"z={f.Session.Self.axes.z} trim.y={f.Trim.y}");
    }
    static int Heard(Flight f)=>f.gameObject.Sources.Sum(x=>x.Starts);
    static void MenuVoice(){
        var host=Start();var mate=Start(2);Require(mate.Playing,"mate did not join");
        Frame(host,0,KeyCode.V);Frame(host,.02,KeyCode.V);Frame(host,.01,KeyCode.V);
        Require(Heard(mate)==1&&Radio(host).Talking,"expected one transmitted block");
        Frame(host,.01,KeyCode.V,Escape);Frame(host,.04,KeyCode.V);
        Expect("menu drops partial audio and stops held V",!Microphone.Active&&!Radio(host).Talking&&Heard(mate)==1,$"capture={Microphone.Active} status={host.Radio} extra packets={Heard(mate)-1}");
        Frame(host,.01);int n=Heard(mate);Frame(host,.01,KeyCode.V);Frame(host,.02,KeyCode.V);
        Expect("fresh V inside menu cannot transmit",!Microphone.Active&&Heard(mate)==n,$"capture={Microphone.Active} extra packets={Heard(mate)-n}");
        host.Pause();n=Heard(mate);Frame(host,.04,KeyCode.V);
        Expect("resume cannot inherit menu V",!Microphone.Active&&Heard(mate)==n,$"capture={Microphone.Active} extra packets={Heard(mate)-n}");
        Frame(host,.01);n=Heard(mate);Frame(host,.01,KeyCode.V);Frame(host,.02,KeyCode.V);
        Expect("fresh V after resume reaches peer",Heard(mate)==n+1,$"new packets={Heard(mate)-n}");
    }
    static void Suspend(bool focus){
        string name=focus?"OnApplicationFocus":"OnApplicationPause";
        var f=Start();var mate=Start(2);Frame(f,.01,W,KeyCode.V,RightArrow);Frame(f,.01,W,KeyCode.V,RightArrow);
        Require(Microphone.Active&&Axes(f)>0,"test needs active controls");
        Notify(f,name,!focus);
        Expect(name+" immediate neutralization without another Update",Axes(f)==0&&!Trimmed(f),$"axes={Axes(f)} trim.x={f.Trim.x}");
        Frame(f,.1,W,KeyCode.V,RightArrow,F2);
        Expect(name+" continued updates ignore input",Axes(f)==0&&!Trimmed(f)&&!f.Hidden,$"axes={Axes(f)} trim.x={f.Trim.x} hidden={f.Hidden}");
        Notify(f,name,focus);Frame(f,.1,W,KeyCode.V,RightArrow);
        Expect(name+" return needs fresh controls",Axes(f)==0&&!Trimmed(f),$"axes={Axes(f)} trim.x={f.Trim.x}");
        Expect(name+" drops incomplete audio, no auto-reopen",!Microphone.Active&&!Radio(f).Talking&&Heard(mate)==0,$"capture={Microphone.Active} packets={Heard(mate)}");
        Frame(f,.01);Frame(f,.01,KeyCode.V,D);Frame(f,.02,KeyCode.V,D);
        Expect(name+" fresh movement and V work",Heard(mate)==1&&f.Session.Self.axes.x==1,$"x={f.Session.Self.axes.x} packets={Heard(mate)}");
    }
    static void NextVoyage(){
        var f=Start();Frame(f,.01,W,KeyCode.V,RightArrow,F2,Y);Frame(f,.01,W,KeyCode.V,RightArrow);var old=Radio(f);
        Require(Microphone.Active&&Axes(f)>0,"need first voyage input");f.Pause();f.EndGame();
        Expect("EndGame releases radio and clears flags",!Microphone.Active&&old.Transmit==null&&!old.Talking&&!f.Playing&&!f.PauseMenu&&!f.Paused&&!f.InFocus&&!f.Hidden&&!Trimmed(f),$"capture={Microphone.Active} menu={f.PauseMenu} trim.x={f.Trim.x}");
        f.StartGame();Require(f.Playing,"restart failed");Frame(f,.02,W,KeyCode.V,RightArrow);
        Expect("new voyage discards prior fractional tick and V",f.Session.State.frame==0&&!Microphone.Active,$"frame={f.Session.State.frame} capture={Microphone.Active}");
        Expect("new voyage ignores inherited movement and arrows",Axes(f)==0&&!Trimmed(f),$"axes={Axes(f)} trim.x={f.Trim.x}");
        Frame(f,.01);Frame(f,.01,W,KeyCode.V);Expect("new voyage accepts fresh W and V",Axes(f)>0&&Microphone.Active,$"axes={Axes(f)} capture={Microphone.Active}");
    }
    static void Join(bool missingShip){
        var host=Start();var send=host.Session.Send;byte[] initial=null;
        host.Session.Send=(id,bytes)=>{if(bytes[0]==Codec.Frame)initial=bytes;else send(id,bytes);};
        var guest=Start(2);Require(initial!=null&&!guest.Playing&&guest.Session.Id>0,"expected welcome without frame");
        var world=Codec.Decode(initial);var self=world.Player(guest.Session.Id);
        if(missingShip)world.ships.Remove(world.Find(self.ship));else world.people.Remove(self);
        guest.Session.Receive(0,Codec.Snapshot(world));
        if(missingShip){
            Frame(guest,.01,W,KeyCode.V);bool fault=false;
            try{Frame(guest,.01,W,KeyCode.V,F);}catch(TargetInvocationException e) when(e.InnerException is NullReferenceException ex){
                fault=true;Console.WriteLine("  "+ex.StackTrace.Split('\n')[0].Trim());
            }
            Expect("snapshot lacking local vessel stays non-interactive",!guest.Playing&&guest.Info==null&&!Microphone.Active&&!fault&&host.Session.State.Player(guest.Session.Id).axes.Length()==0,$"playing={guest.Playing} ui={guest.Info!=null} capture={Microphone.Active} F exception={fault}");
            guest.Session.Receive(0,initial);Frame(guest,.1);Frame(guest,.1);
            Expect("same-number complete snapshot restores UI",guest.Playing&&guest.Session.Vessel!=null&&guest.Info!=null,$"playing={guest.Playing} ship={guest.Session.Vessel!=null} ui={guest.Info!=null}");
            host.Session.Send=send;Frame(host,.11);Frame(guest,.10);
            Expect("newer complete snapshot restores UI",guest.Playing&&guest.Info!=null,$"frame={guest.Session.State.frame} ui={guest.Info!=null}");
            return;
        }
        Frame(guest,.01,KeyCode.V,W);Frame(guest,.01,KeyCode.V,W);
        Expect("incomplete snapshot without self rejected",!guest.Playing&&guest.Info==null,$"playing={guest.Playing}");
        Expect("no capture while waiting for valid snapshot",!Microphone.Active,$"capture={Microphone.Active}");
        Microphone.Sample=-.25f; // opposite polarity after admission identifies pre-join samples
        guest.Session.Receive(0,initial);Frame(guest,.01,KeyCode.V,W);
        Require(guest.Playing&&guest.Info!=null,"valid snapshot did not admit");
        Expect("admission excludes pre-join speech and keys",Heard(host)==0&&host.Session.State.Player(guest.Session.Id).axes.Length()==0,$"packets={Heard(host)} firstSample={host.gameObject.Sources.FirstOrDefault()?.clip.First} axes={host.Session.State.Player(guest.Session.Id).axes.Length()}");
    }
    static void ClientMenu(){
        var host=Start();var guest=Start(2);var hand=host.Session.State.Player(guest.Session.Id);
        Frame(guest,.01,W);Require(hand.axes.z==1,"no remote helm order");
        Frame(guest,.01,W,Escape);Frame(host,.11);Frame(guest,.11,W);
        Expect("guest menu zeros remote input and keeps polling",hand.axes.Length()==0&&guest.PauseMenu&&!guest.Paused&&guest.Session.State.frame>0,$"remote z={hand.axes.z} guest frame={guest.Session.State.frame}");
        Frame(guest,.01,Escape,W);Frame(guest,.10,W);
        Expect("guest resume does not replay W remotely",hand.axes.Length()==0,$"remote z={hand.axes.z}");
        Frame(guest,.01);Frame(guest,.01,W);Require(hand.axes.z==1,"guest needs fresh input");
        Notify(guest,"OnApplicationFocus",false);
        Expect("guest blur immediately neutralizes remote axes",hand.axes.Length()==0,$"remote z={hand.axes.z}");
    }
    static void FractionalTick(){
        var solo=Start(0);Frame(solo,.02);solo.Pause();Frame(solo,.20);solo.Pause();Frame(solo,.015);
        Expect("solo pause preserves fractional tick but adds no paused time",solo.Session.State.frame==1,$"frame={solo.Session.State.frame}");
    }
    static int Main(){
        foreach(var test in new Action[]{()=>Menu(true),()=>Menu(false),Button,MenuVoice,()=>Suspend(true),()=>Suspend(false),NextVoyage,ClientMenu,FractionalTick,()=>Join(false),()=>Join(true)}){
            Keys.Next();Application.isFocused=true;Wire.WaitForPoll=false;Microphone.Sample=.25f;
            try{test();}finally{
                foreach(var f in ships.AsEnumerable().Reverse())f.EndGame();ships.Clear();
                Require(!Microphone.Active,"leaked synthetic capture between tests");
            }
        }
        Console.WriteLine($"{passed} passed; {failed} failed");return failed==0?0:1;
    }
}
