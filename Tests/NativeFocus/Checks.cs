// Extra controller contracts. The original HelmPause input and private RadioWatch lab
// stand in for Unity callbacks, audio hardware, rendering and byte delivery only.
using Solar;
using UnityEngine;
using static UnityEngine.KeyCode;
using Keys = Solar.Input;

static class FocusChecks {
    static readonly List<Flight> ships=new();
    static int passed,failed;
    static Flight Start(int mode=1,int hull=0){
        var f=new Flight{ModeIndex=mode,ShipIndex=hull,Size=8,Raid=false,Code="native-focus"};
        ships.Add(f);f.InvokeEvent("Awake");
        if(mode==0){
            // No save slot, including for dock/undock commands.
            var g=new GameSession();g.Begin(new Passage{name="Solo",design=Flight.Designs[hull],crew=8});
            typeof(Flight).GetProperty("Session").SetValue(f,g);
            typeof(Flight).GetProperty("Panel").SetValue(f,new Instruments(g,true));
            f.InvokeEvent("Show");
        }else f.StartGame();
        Check(mode==2?f.Online:f.Playing&&f.Info!=null,"setup: "+f.Error);
        return f;
    }
    static ProximityVoice Radio(Flight f)=>f.GetComponent<ProximityVoice>();
    static void Step(Flight f,double seconds,bool radioFirst,params KeyCode[] keys){
        Keys.Next(keys);Time.unscaledDeltaTime=(float)seconds;Time.realtimeSinceStartupAsDouble+=seconds;
        AudioSettings.dspTime+=seconds;if(Microphone.Active)Microphone.Write(seconds);
        void Pump(){if(Radio(f) is {isActiveAndEnabled:true} radio)radio.InvokeEvent("Update");}
        if(radioFirst)Pump();f.InvokeEvent("Update");if(!radioFirst)Pump();
    }
    static void Frame(Flight f,double seconds,params KeyCode[] keys)=>Step(f,seconds,false,keys);
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static int Heard(Flight f)=>f.gameObject.Sources.Sum(s=>s.Starts);
    static void MenuOrder(bool first){
        var h=Start();var p=Start(2);
        Step(h,0,first,KeyCode.V);Step(h,.03,first,KeyCode.V);
        Check(Microphone.Active&&Heard(p)==1,"positive control: one block plus partial required");
        Step(h,.01,first,KeyCode.V,Escape);
        Check(!Microphone.Active&&!Radio(h).Talking&&Heard(p)==1,"partial speech crossed Esc; received="+Heard(p));
        Step(h,.01,first);Step(h,.01,first,KeyCode.V);Step(h,.03,first,KeyCode.V);
        Check(!Microphone.Active&&Heard(p)==1,"V in menu");
        p.Session.Talk(VoicePacket.Encode(new short[VoicePacket.SamplesPerPacket]));
        Check(Heard(h)==1,"transmit gate also blocked incoming speech in online options");
        Step(h,.01,first);Step(h,.01,first,Escape,KeyCode.V);Step(h,.03,first,KeyCode.V);
        Check(!Microphone.Active&&Heard(p)==1,"V down on resume belongs to the menu");
        Step(h,0,first);Step(h,0,first,KeyCode.V);Step(h,.02,first,KeyCode.V);
        Check(Heard(p)==2,"fresh V did not transmit");
    }
    static void InstantStop(bool mute){
        var h=Start();var p=Start(2);Frame(h,0,KeyCode.V);Frame(h,.01,KeyCode.V);
        Check(Microphone.Active,"no initial capture");
        if(mute)h.Mute();else h.Pause();
        Check(!Microphone.Active&&!Radio(h).Talking,"did not close the device synchronously");
        if(mute)h.Mute();else h.Pause();
        Frame(h,.04,KeyCode.V);Check(!Microphone.Active&&Heard(p)==0,"same-update toggle replayed speech");
        Frame(h,0);Frame(h,0,KeyCode.V);Frame(h,.02,KeyCode.V);Check(Heard(p)==1,"fresh press blocked");
    }
    static void JoinEdge(){
        var h=Start();Wire.WaitForPoll=true;var p=Start(2);
        Check(!p.Playing,"need a pending request");
        Frame(p,.01,KeyCode.V,W,F2,RightArrow);Frame(p,.1,KeyCode.V,W,F2,RightArrow);
        var hand=h.Session.State.Player(p.Session.Id);
        Check(p.Playing&&p.Info!=null,"not admitted");
        Check(!Microphone.Active&&Heard(h)==0&&!p.Hidden&&hand.axes.Length()==0&&p.Trim.x==0,
              "admission frame inherited title controls");
        Frame(p,0);Frame(p,0,KeyCode.V,W,F2,RightArrow);Frame(p,.02,KeyCode.V,W,F2,RightArrow);
        Check(Heard(h)==1&&hand.axes.z==1&&p.Hidden&&p.Trim.x>0,"fresh post-admission controls");
    }
    static void Incomplete(){
        var h=Start();var p=Start(2);var hand=h.Session.State.Player(p.Session.Id);
        Frame(p,0,KeyCode.V,W,RightArrow);Frame(p,.01,KeyCode.V,W,RightArrow);
        Check(hand.axes.z==1&&Microphone.Active,"need live guest input");
        var good=Codec.Snapshot(h.Session.State);var bad=Codec.Decode(good);bad.ships.Remove(bad.Find(hand.ship));
        p.Session.Receive(0,Codec.Snapshot(bad));Step(p,.01,true,KeyCode.V,W,F,RightArrow);
        Check(!p.Playing&&p.Info==null&&hand.axes.Length()==0&&!Microphone.Active&&Heard(h)==0,
              "invalid replacement frame kept helm, stale UI or speech");
        p.Session.Receive(0,good);Frame(p,.04,KeyCode.V,W,RightArrow);
        Check(p.Playing&&p.Info!=null&&!Microphone.Active&&hand.axes.Length()==0&&p.Trim.x==0,
              "same-number replacement did not restore a clean UI");
        Frame(p,0);Frame(p,0,W,KeyCode.V);Frame(p,.02,W,KeyCode.V);
        Check(Heard(h)==1&&hand.axes.z==1,"no live controls after recovery");
    }
    static void Callback(Flight f,string name,params object[] values){
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(Flight).GetMethod(name,flags)?.Invoke(f,values);
    }
    static void Overlap(bool focusFirst){
        var h=Start();var p=Start(2);Frame(h,0,W,RightArrow,KeyCode.V,Y);Frame(h,.01,W,RightArrow,KeyCode.V,Y);
        Check(h.InFocus&&h.Session.Self.axes.z==1&&Microphone.Active,"active helm required");
        void Focus(bool value){Application.isFocused=value;Callback(h,"OnApplicationFocus",value);}
        void Suspend(bool value)=>Callback(h,"OnApplicationPause",value);
        if(focusFirst)Focus(false);else Suspend(true);
        Check(!Microphone.Active&&h.Session.Self.axes.Length()==0&&h.Trim.x==0,"loss callback did not immediately clear helm and capture");
        if(focusFirst){Suspend(true);Focus(true);}else{Focus(false);Suspend(false);}
        Frame(h,.1);h.Press("dock");Frame(h,.1,S,F2,Y,UpArrow,KeyCode.V,Escape);
        Check(!h.Session.Vessel.docked&&!h.Hidden&&h.InFocus&&!h.PauseMenu&&!h.Paused&&!Microphone.Active,
              "one callback re-enabled commands before the other");
        Check(p.Session.State.frame>0,"background host stopped sending");
        if(focusFirst)Suspend(false);else Focus(true);
        Frame(h,.01,S,F2,Y,UpArrow,KeyCode.V);Frame(h,.1,S,F2,Y,UpArrow,KeyCode.V,D,LeftArrow);
        var a=h.Session.Self.axes;
        Check(a.x==1&&a.z==0&&h.Trim.x<0&&h.Trim.y==0&&h.InFocus&&!h.Hidden&&!Microphone.Active,
              "per-key rearm failed; blocked keys must not suppress fresh axes");
        Frame(h,0);Frame(h,.01,S,F2,Y,UpArrow,KeyCode.V);Frame(h,.02,S,F2,Y,UpArrow,KeyCode.V);
        Check(h.Session.Self.axes.z==-1&&h.Trim.y>0&&!h.InFocus&&h.Hidden&&Heard(p)==1,"failed to re-arm after release");
    }
    static void BackgroundGuest(){
        var h=Start();var p=Start(2);var hand=h.Session.State.Player(p.Session.Id);
        int moves=0;var send=p.Session.Send;
        p.Session.Send=(peer,payload)=>{if(payload[0]==Codec.Run)moves++;send(peer,payload);};
        Frame(p,.01,W);Check(moves==1&&hand.axes.z==1,"no initial guest order");
        Application.isFocused=false;Frame(p,.01,W);Check(moves==2&&hand.axes.Length()==0,"missed focus fallback neutral");
        Callback(p,"OnApplicationFocus",false);Callback(p,"OnApplicationPause",true);
        for(int i=0;i<10;i++)Frame(p,.1,W,D,RightArrow,F2,KeyCode.V);
        Check(moves==2&&!p.Hidden&&p.Trim.x==0&&!Microphone.Active,"non-neutral traffic or repeated neutral flood in background");
        bool polled=false;Wire.NextPoll=()=>polled=true;Frame(p,.01,W);Check(polled,"background guest stopped polling");
        Application.isFocused=true;Callback(p,"OnApplicationFocus",true);Callback(p,"OnApplicationPause",false);
        Frame(p,.01,W);Frame(p,.01);Frame(p,.01,W);
        Check(hand.axes.z==1&&moves==3,"guest replayed W or missed fresh press");
    }
    static void Disabled(){
        var h=Start();Frame(h,0,KeyCode.V,W);Frame(h,.01,KeyCode.V,W);
        h.enabled=false;Callback(h,"OnDisable");
        Check(!Microphone.Active&&h.Session.Self.axes.Length()==0,"disabled controller left radio or movement alive");
        h.enabled=true;Callback(h,"OnEnable");Frame(h,.1,KeyCode.V,W);
        Check(!Microphone.Active&&h.Session.Self.axes.Length()==0,"re-enabled controller replayed held input");
        Frame(h,0);Frame(h,0,KeyCode.V,W);Check(Microphone.Active&&h.Session.Self.axes.z==1,"did not re-arm");
    }
    static void Pump(Flight f,double seconds,params KeyCode[] keys){
        int before=f.Session.State.frame;Frame(f,seconds,keys);
        int ticks=f.Session.State.frame-before;Check(ticks>=0&&ticks<=8,"unbounded Update: "+ticks+" ticks");
    }
    static void Clock(bool solo){
        var f=Start(solo?0:1);var p=solo?null:Start(2);
        Pump(f,.02);Pump(f,1);int first=f.Session.State.frame;
        Check(first>0&&first<30,"need a bounded first repayment");
        f.Pause();for(int i=0;i<5;i++)Pump(f,.25,W,RightArrow);
        if(solo)Check(f.Paused&&f.Session.State.frame==first,"solo repaid debt under pause");
        else Check(!f.Paused&&p.Session.State.frame>first,"online menu stopped simulation or delivery");
        f.Pause();for(int i=0;i<10;i++)Pump(f,0,W,RightArrow);
        int expected=solo?30:68;
        Check(f.Session.State.frame==expected,$"lost active time or charged pause: {f.Session.State.frame} ticks; expected {expected}");
        Check(f.Session.Self.axes.Length()==0&&f.Trim.x==0,"catch-up replayed menu input");
        if(!solo)Check(p.Session.State.frame==66,"10 Hz peer delivery lagged behind catch-up");
        Pump(f,solo?.015:.035);Check(f.Session.State.frame==expected+1,"lost fractional debt");
    }
    static void ResumeTime(){
        var f=Start(0);Pump(f,.02);Pump(f,0,Escape);Pump(f,.7);Pump(f,4,Escape);
        Check(!f.Paused&&f.Session.State.frame==0,"charged a paused interval on the Esc resume frame");
        Pump(f,.015);Check(f.Session.State.frame==1,"fraction lost on Esc resume");
    }
    static void RestartDebt(){
        var f=Start();Pump(f,7,W,RightArrow);f.EndGame();f.StartGame();
        for(int i=0;i<10;i++)Pump(f,0,W,RightArrow);
        Check(f.Session.State.frame==0&&f.Session.Self.axes.Length()==0&&f.Trim.x==0,"new voyage inherited debt or controls");
    }
    static void Turn(int hull){
        var normal=Start(0,hull);var hitch=Start(0,hull);
        for(int i=0;i<360;i++)Pump(normal,1.0/60,W,D);
        Keys.Next();
        for(int i=0;i<6;i++){
            Pump(hitch,1,W,D);for(int j=0;j<3;j++)Pump(hitch,0,W,D);
        }
        var a=normal.Session;var b=hitch.Session;
        Check(a.State.frame==180&&b.State.frame==180,"different clocks");
        float drift=Solar.V.Distance(a.Vessel.p,b.Vessel.p);
        Check(drift==0&&Solar.V.Distance(a.Vessel.f,b.Vessel.f)==0,$"steering lease expired in catch-up: drift {drift:F3} m");
    }
    static void GuestRenewal(){
        var h=Start();var p=Start(2);var hand=h.Session.State.Player(p.Session.Id);
        Frame(p,0,W);Check(hand.axes.z==1,"guest must be walking");
        for(int i=0;i<4;i++){
            Pump(h,i==0?1:0);Frame(p,.001,W);
            Check(hand.until>=h.Session.State.frame,"guest lease expired while host caught up");
        }
        Check(Math.Abs(hand.z-6)<.001,"lost guest steps during catch-up: "+hand.z);
        Frame(p,0);Check(hand.axes.Length()==0,"release must be immediate");
    }
    static void ContextLift(){
        var h=Start();Frame(h,.01,E);Check(h.Session.Self.axes.y==1,"initial lift failed");
        Frame(h,.01,Alpha2,E);Check(h.Session.Self.room==Room.Cabin,"cabin");
        Frame(h,.01);Frame(h,.01,E,Q);Frame(h,.01,Alpha1,E,Q);Frame(h,.1,E);
        Check(h.Session.Self.room==Room.Helm&&h.Session.Self.axes.y==0,"foot interaction inherited as climb");
        Frame(h,0);Frame(h,.01,Q);Check(h.Session.Self.axes.y==-1,"fresh descend failed");
    }
    static void FireTrim(){
        var h=Start();var p=Start(2);p.Press("gun");Frame(h,.11);Frame(p,0);
        Check(p.Session.Self.room==Room.Gun,"expected gun station");
        var send=p.Session.Send;Order shot=null;
        p.Session.Send=(id,bytes)=>{
            if(bytes[0]==Codec.Run&&Codec.Unpack<Order>(bytes) is {op:"fire"} o)shot=o;
            send(id,bytes);
        };
        Frame(p,0,RightArrow);Frame(p,.63,RightArrow,Space);
        Check(shot!=null,"expected a shot");
        Check(Math.Abs(shot.x-.63)<.0001&&shot.x==p.Trim.x,$"stale or draw-capped trim: order={shot.x}, HUD={p.Trim.x}");
    }
    static void Wreck(bool button){
        var h=Start();var p=Start(2);Frame(h,.01,W,RightArrow,KeyCode.V,F2);
        Check(Microphone.Active&&h.Hidden,"need hidden HUD and partial speech");
        var ship=h.Session.Vessel;
        h.Session.State.Hit(ship,Area.Hull,20);ship.air=.01f; // next real tick loses pressure
        Frame(h,.03,W,RightArrow,KeyCode.V);
        Check(ship.Lost()&&h.Playing,"need a wreck, not a disconnect");
        Check(!Microphone.Active&&h.Trim.x==0&&!h.Hidden&&h.Info.recovering,"loss did not close the microphone, reset trim and reveal rescue");
        for(int i=0;i<26;i++)Frame(h,.2,W,RightArrow,KeyCode.V);
        Check(h.Session.Vessel.Lost()&&ship.wreck<25&&!Microphone.Active,"unrequested relaunch or resumed capture");
        if(button)h.Press("relaunch");else Frame(h,.01,W,RightArrow,KeyCode.V,Space);
        Frame(h,.1,W,RightArrow,KeyCode.V);
        Check(!h.Session.Vessel.Lost()&&!Microphone.Active&&Heard(p)==0&&h.Session.Self.axes.Length()==0&&h.Trim.x==0,
              "did not relaunch cleanly");
        Frame(h,0);Frame(h,0,W,KeyCode.V);Frame(h,.02,W,KeyCode.V);
        Check(Heard(p)==1&&h.Session.Self.axes.z==1,"no controls after rescue");
    }
    static void Medbay(){
        var h=Start();var p=Start(2);h.Press("deck");var hand=h.Session.Self;
        Frame(h,.01,W,KeyCode.V,F2);Check(h.Hidden,"need hidden HUD");hand.tank=0;hand.hp=.01f;
        Frame(h,.03,W,KeyCode.V);Check(hand.hp==0,"expected suit depletion");
        Check(!Microphone.Active&&hand.axes.Length()==0,"capture continued in medbay");
        Check(!h.Hidden&&h.Info.recovering&&h.Info.warning.Contains("Medbay"),"medbay not shown on the first frame");
        for(int i=0;i<56;i++)Frame(h,.2,W,KeyCode.V);
        Check(hand.hp>0&&!Microphone.Active&&Heard(p)==0&&hand.axes.Length()==0,"respawn replayed mic or movement");
        Frame(h,0);Frame(h,0,W,KeyCode.V);Frame(h,.02,W,KeyCode.V);
        Check(Heard(p)==1&&hand.axes.z==1,"no fresh controls after respawn");
    }
    static void FocusReset(bool startedActive){
        var h=Start();var p=Start(2);
        if(startedActive){
            Frame(h,.01,W,F2,Y,KeyCode.V,RightArrow);
            Check(h.Hidden&&h.InFocus&&Microphone.Active,"positive control");
        }
        Application.isFocused=false;Callback(h,"OnApplicationFocus",false);
        if(!startedActive)Frame(h,.01,W,F2,Y,KeyCode.V,RightArrow);
        Frame(h,.1); // The OS returned no input while the window was inactive, not a real key-up.
        Application.isFocused=true;Callback(h,"OnApplicationFocus",true);
        Frame(h,.01,W,F2,Y,KeyCode.V,RightArrow,D);Frame(h,.03,W,F2,Y,KeyCode.V,RightArrow,D);
        var a=h.Session.Self.axes;
        Check(!Microphone.Active&&Heard(p)==0&&h.Hidden==startedActive&&h.InFocus==startedActive&&h.Trim.x==0&&a.z==0&&a.x==1,
              $"recreated down edges replayed held controls: mic={Microphone.Active}, z={a.z}, x={a.x}, trim={h.Trim.x}");
        Frame(h,0);Frame(h,.01,W,F2,Y,KeyCode.V,RightArrow);Frame(h,.02,W,KeyCode.V,RightArrow);
        Check(Heard(p)==1&&h.Hidden!=startedActive&&h.InFocus!=startedActive&&h.Trim.x>0&&h.Session.Self.axes.z==1,"foreground release did not re-arm");
    }
    static void ClockRates(){
        var mismatches=new List<string>();
        foreach(int hz in new[]{25,30,50,60,100,120,144,165,240}){
            var f=Start(0);
            for(int i=0;i<hz*6;i++)Pump(f,1.0/hz);
            if(f.Session.State.frame!=180)mismatches.Add($"{hz} Hz: {f.Session.State.frame}");
            Pump(f,.0333);Check(f.Session.State.frame==180,"short interval granted an extra tick");
        }
        Check(mismatches.Count==0,"six-second boundary mismatch: "+string.Join(", ",mismatches));
    }
    static void Run(string label,Action test){
        Keys.Next();Application.isFocused=true;Wire.WaitForPoll=false;
        try{test();Console.WriteLine("PASS "+label);passed++;}
        catch(Exception e){Console.WriteLine($"FAIL {label}: {e.GetBaseException().Message}");failed++;}
        finally{
            foreach(var f in ships.AsEnumerable().Reverse())f.EndGame();ships.Clear();
            Check(!Microphone.Active,"leaked synthetic capture");
        }
    }
    static int Main(){
        Run("controller first, menu and fresh V",()=>MenuOrder(false));
        Run("radio first, menu and fresh V",()=>MenuOrder(true));
        Run("immediate pause/resume",()=>InstantStop(false));
        Run("immediate mute/unmute",()=>InstantStop(true));
        Run("join and key-down during the same poll",JoinEdge);
        Run("missing vessel after valid admission",Incomplete);
        Run("focus loss, suspend, refocus, then resume",()=>Overlap(true));
        Run("suspend, focus loss, resume, then refocus",()=>Overlap(false));
        Run("background guest polls and sends one neutral",BackgroundGuest);
        Run("disabled controller closes its radio and helm",Disabled);
        Run("bounded active solo debt survives pause",()=>Clock(true));
        Run("host repays hitches and sends menu snapshots",()=>Clock(false));
        Run("Esc resume excludes previous paused interval",ResumeTime);
        Run("no carry-over of a seven-second backlog",RestartDebt);
        for(int i=0;i<Flight.Designs.Length;i++)Run($"hull {Flight.Designs[i]:00} held W+D versus 60 Hz",()=>Turn(i));
        Run("guest movement through host catch-up",GuestRenewal);
        Run("context E cannot become inherited lift",ContextLift);
        Run("gun order includes hitch-time trim",FireTrim);
        Run("fresh controls after explicit rescue button",()=>Wreck(true));
        Run("fresh controls after Space rescue",()=>Wreck(false));
        Run("no held speech or movement across medbay",Medbay);
        Run("OS input reset cannot manufacture fresh edges on refocus",()=>FocusReset(true));
        Run("OS input reset cannot re-arm background presses",()=>FocusReset(false));
        Run("six seconds at nine common refresh rates",ClockRates);
        Console.WriteLine($"{passed} passed; {failed} failed");return failed==0?0:1;
    }
}
