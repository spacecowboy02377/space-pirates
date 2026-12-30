using System;
using System.Collections.Generic;
using UnityEngine;
namespace Solar {
    /// <summary>Boot scene entry. Rendering never writes to the authoritative world.</summary>
#if UNITY_5_3_OR_NEWER
    [DefaultExecutionOrder(-100)] // Close the helm before ProximityVoice samples V on an Esc edge.
#endif
    public sealed class Flight : MonoBehaviour {
        public static readonly int[] Designs={2,5,10,24};
        public Camera Lens {get;private set;}
        public GameSession Session {get;private set;}
        public Instruments Panel {get;private set;}
        Readout info;World shown;
        internal string PaintedFire;
        public Readout Info {
            // The guest receives a replacement world at 10 Hz. Never resolve a key
            // or draw Trade against a readout from the preceding snapshot.
            get{if(info!=null&&Session?.Hosting==false&&shown!=Session.State)Info=Panel.View();return info;}
            private set{info=value;shown=Session?.State;if(value==null||value.recovering||!Panel.HelmInput)PaintedFire=null;}
        }
        public bool Playing=>Session?.Vessel!=null;
        public bool Online=>link!=null;
        public bool Paused {get;private set;}
        public bool PauseMenu {get;private set;}
        public bool Hidden {get;private set;}
        public int Quality {get;private set;}=1;
        public string Error {get;private set;}="";
        public string Toast {get;private set;}="";
        public string Radio=>voice!=null?voice.Status:"Offline";
        public Vector2 Trim {get;private set;}
        public bool Muted {get;private set;}
        public bool InFocus {get;private set;}
        public float Fps {get;private set;}
        public string Callsign="Rook",Address="127.0.0.1",Code="",PortText="28777";
        string joinId="";
        public string JoinId {
            get=>joinId;
            set{
                if(value!=joinId&&Session==null&&(Error.StartsWith("No open berth")||Error.StartsWith("Enter the HUD")))Error="";
                joinId=value;
            }
        }
        public int ShipIndex,Size=4,ModeIndex,JoinType;
        public bool Raid=true;
        Direct link;
        ProximityVoice voice;
        CanvasHud hud;
        OrbitalStage stage;
        internal OrbitalStage Stage=>stage;
        Soundings audioBus;
        const int TickBudget=8;
        static readonly double TickRate=Math.Round(1.0/World.Dt);
        double owedTicks,nextMove;
        float nextUI,hideAt,frameAccum;
        int nextMoveFrame,lastNotice,frames,stamp=-1;
        readonly GameSession.ReturnTickets tickets=new GameSession.ReturnTickets();
        V lastMove;
        readonly HashSet<KeyCode> held=new HashSet<KeyCode>();
        readonly HashSet<KeyCode> interrupted=new HashSet<KeyCode>();
        static readonly Predicate<KeyCode> Released=key=>!Input.GetKey(key);
        bool controls,unfocused,suspended;
        bool Foreground=>isActiveAndEnabled&&!unfocused&&!suspended&&Application.isFocused;
        bool AtControls=>Foreground&&!PauseMenu&&Info!=null;
        bool Recovering=>Session?.Self is Hand p&&(p.hp<=0||p.exiled||Session.Vessel?.Lost()==true);
        bool CanControl=>AtControls&&Playing&&!Recovering;
        SoloSlot slot;
        float nextSave;
        bool saveFailed;
        static string SaveName(int design)=>"solar.flight.ledger."+design;
        void Awake(){
            Application.runInBackground=true;Application.targetFrameRate=120;
            Lens=Camera.main;
            if(Lens==null){Lens=new GameObject("Navigator").AddComponent<Camera>();Lens.tag="MainCamera";}
            if(Lens.GetComponent<AudioListener>()==null&&FindObjectOfType<AudioListener>()==null)Lens.gameObject.AddComponent<AudioListener>();
            Lens.nearClipPlane=.1f;Lens.farClipPlane=12000;Lens.fieldOfView=51;Lens.allowHDR=true;
            LightRig.Setup(Lens);Quality=Mathf.Clamp(PlayerPrefs.GetInt("solar.flight.quality",1),0,2);LightRig.SetQuality(Quality);
            Muted=PlayerPrefs.GetInt("solar.flight.mute",0)!=0;AudioListener.volume=Muted?0:.83f;
            Callsign=GameSession.Clean(PlayerPrefs.GetString("solar.flight.callsign","Rook"));
            hud=new CanvasHud(this);audioBus=new Soundings(transform);Lens.enabled=true;
        }
        public void StartGame(){
            int join=-1;
            if(ModeIndex==2){
                if(JoinType==1)join=0;
                else if(JoinType==2){
                    if(string.IsNullOrEmpty(JoinId)||JoinId.Length>10||
                        !int.TryParse(JoinId,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out join)||join<1){
                        Error="Enter the HUD ship number: 1–2147483647, digits only.";return;
                    }
                }else if(JoinType!=0){Error="Choose a berth.";return;}
            }
            EndGame();var p=new Passage{name=Callsign,design=Designs[ShipIndex],crew=Size,raid=Raid,join=join};
            try{
                Session=new GameSession();Panel=new Instruments(Session,ModeIndex==0);
                if(ModeIndex==0){
                    slot=new SoloSlot(System.IO.Path.Combine(Application.persistentDataPath,"Saves"),p.design);
                    string old=SaveName(p.design);
                    var saved=slot.Load(false,out bool recovered,()=>PlayerPrefs.HasKey(old)?PlayerPrefs.GetString(old):null);
                    Session.Begin(p,saved);
                    if(recovered)Session.Warn($"Recovered solo design {p.design:00} from backup.");
                    else if(saved!=null)Session.Warn($"Hull {p.design:00} · Port save loaded.");
                    else Session.Warn($"Hull {p.design:00} · No port save yet. Dock to save.");
                }else{
                    if(!int.TryParse(PortText,out int port))throw new ArgumentException("Enter a port number");
                    if(ModeIndex==1)Session.Begin(p);
                    else tickets.Offer(Session,p,Address,port);
                    link=new Direct(Session,p,Address,port,Code);
                }
                PlayerPrefs.SetString("solar.flight.callsign",GameSession.Clean(Callsign));
                if(Playing)Show();else Error="Waiting for your captain…";
            }catch(Exception e){Debug.LogException(e);EndGame();Error=e.Message;}
        }
        void Show(){
            Error="";Lens.enabled=true;Info=Panel.View();stage=new OrbitalStage(Lens);audioBus.Start();
            if(Online){voice=gameObject.AddComponent<ProximityVoice>();Session.GotVoice=voice.Receive;}
            SyncControls();
            if(Session.EntryNotice!="")Announce(Session.EntryNotice);
            else Announce("T   target     F   volley     Space   lance     F1   field guide");
        }
        void Transmit(byte[] packet){
            // The radio can run first if script execution order is overridden.
            if(CanControl&&!Muted&&!Input.GetKeyDown(KeyCode.Escape))Session.Talk(packet);
        }
        void StopRadio(){
            if(voice==null)return;
            voice.Transmit=null;
            // OnDisable drops partial samples immediately. Keep receiving in online options.
            voice.enabled=false;voice.enabled=true;
        }
        void SyncControls(){
            bool active=CanControl;
            if(!active&&Hidden&&Recovering)Hidden=false;
            if(controls&&!active){
                StopRadio();
                Session.Input(new Order{op="move"});
                ResetHelm();
            }
            controls=active;
            // ProximityVoice only starts on a down edge. Never hand it the edge that
            // coincided with admission or resume, even if Update has not run yet.
            if(active&&!Muted&&voice!=null&&voice.Transmit==null&&!interrupted.Contains(KeyCode.V)&&!Input.GetKeyDown(KeyCode.V))voice.Transmit=Transmit;
        }
        void ResetHelm(){
            foreach(var key in held)interrupted.Add(key);
            held.Clear();Trim=default;lastMove=default;nextMove=0;nextMoveFrame=0;
        }
        void Save(bool final=false){
            if(slot==null||!Playing||Online||!Session.Vessel.docked||(!final&&Time.unscaledTime<nextSave))return;
            if(!slot.SaveAtPort(Session.Self,Session.Vessel)){
                saveFailed=true;nextSave=Time.unscaledTime+3;
                Announce("Loadout not saved • check the Saves folder");
            }else if(saveFailed){
                saveFailed=false;nextSave=0;Announce("Loadout saved at port");
            }
        }
        public void EndGame(){
            try{Save(true);}finally{slot?.Dispose();slot=null;}
            if(voice!=null){voice.Transmit=null;voice.enabled=false;Destroy(voice);voice=null;}
            link?.Dispose();link=null;
            stage?.Dispose();stage=null;audioBus?.Stop();if(Lens!=null)Lens.enabled=false;
            Session=null;Panel=null;Info=null;Toast="";Paused=Hidden=PauseMenu=InFocus=false;
            Error=saveFailed?"Last loadout not saved • check the Saves folder":"";saveFailed=false;nextSave=0;
            controls=false;ResetHelm();lastNotice=0;stamp=-1;nextUI=0;owedTicks=0;
        }
        // Focus, suspension and options can overlap and unwind in any order. None
        // of the platform callbacks changes the player's menu or solo-pause choice.
        void OnApplicationFocus(bool focused){unfocused=!focused;SyncControls();}
        void OnApplicationPause(bool paused){suspended=paused;SyncControls();}
        void OnDisable(){SyncControls();}
        void OnEnable(){SyncControls();}
        void OnDestroy(){EndGame();audioBus?.Dispose();hud?.Dispose();}
        void SyncNotice(){
            if(Session.NoticeId==lastNotice)return;
            lastNotice=Session.NoticeId;
            if(Playing)Announce(Session.Notice);else Error=Session.Notice;
        }
        public void Announce(string text){Toast=text;hideAt=Time.unscaledTime+3.5f;}
        public void Mute(){
            Muted=!Muted;AudioListener.volume=Muted?0:.83f;
            if(Muted)StopRadio();else SyncControls();
            PlayerPrefs.SetInt("solar.flight.mute",Muted?1:0);
        }
        public void Settings(){Quality=(Quality+1)%3;LightRig.SetQuality(Quality);PlayerPrefs.SetInt("solar.flight.quality",Quality);}
        public void Pause(){
            if(!Foreground||!Playing||Info==null)return;
            PauseMenu=!PauseMenu;Paused=PauseMenu&&!Online;SyncControls();
        }
        public void Press(string key){
            if(!AtControls||!Playing||string.IsNullOrEmpty(key))return;
            if(key=="secondary")key=Info.secondaryKey;
            // A fresh snapshot can arrive before a painted Hold or Confirm is replaced.
            if(key=="volley"&&!Hidden&&PaintedFire!=null)key=PaintedFire;
            // Retry a failed port transaction before the next action can cast off
            // or change the paid record. Idle Update retries remain rate limited.
            if(saveFailed)Save(true);
            Panel.Press(key,Trim.x,Trim.y);Save();Info=Panel.View();
            if(key=="next"||key=="ore"||key.StartsWith("target:",StringComparison.Ordinal)){Trim=default;PaintedFire=null;}
            if(key.StartsWith("tab:",StringComparison.Ordinal))audioBus.Click();
        }
        void AdvanceClock(){
            // Unity supplies float deltas. Allow a microsecond at tick boundaries,
            // carrying the signed remainder so rounding cannot grant time each frame.
            int ticks=(int)Math.Min(TickBudget,owedTicks+TickRate*1e-6);
            if(ticks<=0)return;
            for(int i=0;i<ticks;i++)Session.Tick();
            owedTicks-=ticks;
            SyncControls(); // A tick can remove the local hand from duty before radio Update.
        }
        void Update(){
            float elapsed=Time.unscaledDeltaTime,dt=Mathf.Min(.24f,elapsed);frames++;frameAccum+=elapsed;
            if(frameAccum>.5f){Fps=frames/frameAccum;frameAccum=0;frames=0;}
            // A background input reset is not a release. The OS can recreate down
            // edges for these same keys on refocus, including a live V press.
            if(Foreground){held.RemoveWhere(Released);interrupted.RemoveWhere(Released);}
            if(Session==null)return;
            if(!Foreground)BlockBackgroundKeys();
            link?.Poll();
            if(link!=null&&!Session.Hosting&&Session.State==null&&(stage!=null||!string.IsNullOrEmpty(link.Error))){
                string reason=stage!=null?"Disconnected • join again to reclaim your berth":link.Error;
                EndGame();Error=reason;return;
            }
            if(link!=null&&!Session.Hosting&&Session.State==null&&Session.Notice!=""){
                string reason=Session.Notice;EndGame();Error=reason;return;
            }
            SyncNotice();
            if(link!=null&&link.Error!=""&&link.Error!=Error){Error=link.Error;if(Playing)Announce(Error);}
            if(!Playing){Info=null;SyncControls();return;}
            bool entering=Info==null;
            if(stage==null)Show();else if(entering)Info=Panel.View();
            SyncControls();
            // The elapsed interval precedes this frame's Esc edge. Keep active time
            // (including fractions) and bound work per poll, not the host clock.
            if(Session.Hosting&&!Paused)owedTicks+=elapsed*TickRate;
            if(!entering&&Foreground){
                if(Down(KeyCode.Escape))Pause();
                else if(controls)Keys(elapsed);
                else if(!PauseMenu&&Down(KeyCode.Space)&&Session.Vessel.Lost()&&Session.Vessel.wreck<=25)Press("relaunch");
            }
            if(!Paused){
                if(Session.Hosting)AdvanceClock();
                SyncNotice();
                // A mount can become ready and a recovering hand can revive between HUD refreshes.
                if(Session.Hosting&&(Info.recovering!=Recovering||stamp!=Session.State.frame&&(nextUI<=Time.unscaledTime||Info.cooling))){
                    Info=Panel.View();nextUI=Time.unscaledTime+.065f;stamp=Session.State.frame;
                }
                stage.Draw(Session.State,Session.Self,Info,dt,controls&&!entering,InFocus,Quality);
                audioBus.Draw(Session.State,Session.Self);Save();
            }
            if(hideAt<Time.unscaledTime)Toast="";
        }
        static readonly (KeyCode code,string key)[] Binds={
            (KeyCode.Alpha1,"helm"),(KeyCode.Alpha2,"cabin"),(KeyCode.Alpha3,"deck"),(KeyCode.Alpha4,"gun"),(KeyCode.Alpha5,"look"),(KeyCode.Alpha6,"belly"),
            (KeyCode.T,"next"),(KeyCode.Z,"sector"),(KeyCode.X,"round"),(KeyCode.C,"brake"),(KeyCode.F,"secondary"),(KeyCode.Space,"primary"),(KeyCode.B,"board"),(KeyCode.R,"repair"),
            (KeyCode.L,"flare"),(KeyCode.N,"ore"),(KeyCode.M,"mine"),(KeyCode.P,"home"),(KeyCode.O,"dock"),(KeyCode.G,"market"),(KeyCode.Return,"course"),
            (KeyCode.Tab,"tab:1"),(KeyCode.I,"tab:2"),(KeyCode.K,"tab:3"),(KeyCode.H,"tab:4"),(KeyCode.J,"tab:5"),(KeyCode.U,"tab:6"),(KeyCode.F1,"tab:7")
        };
        static readonly KeyCode[] LocalKeys={
            KeyCode.A,KeyCode.D,KeyCode.Q,KeyCode.E,KeyCode.W,KeyCode.S,KeyCode.V,KeyCode.Y,KeyCode.F2,KeyCode.Escape,
            KeyCode.LeftArrow,KeyCode.RightArrow,KeyCode.UpArrow,KeyCode.DownArrow,KeyCode.Backspace
        };
        void BlockBackgroundKeys(){
            foreach(var b in Binds)if(Input.GetKey(b.code))interrupted.Add(b.code);
            foreach(var key in LocalKeys)if(Input.GetKey(key))interrupted.Add(key);
        }
        // Only a press observed at an active helm owns a held axis, never a level
        // inherited from the title, a menu, another voyage or a background window.
        bool Down(KeyCode key){
            if(!Input.GetKeyDown(key)||interrupted.Contains(key))return false;
            held.Add(key);return true;
        }
        bool Held(KeyCode key)=>held.Contains(key)||Down(key);
        float Axis(KeyCode a,KeyCode b)=>(Held(b)?1:0)-(Held(a)?1:0);
        void Keys(float dt){
            if(Input.GetKey(KeyCode.V))held.Add(KeyCode.V);
            Trim=Vector2.ClampMagnitude(Trim+new Vector2(Axis(KeyCode.LeftArrow,KeyCode.RightArrow),Axis(KeyCode.DownArrow,KeyCode.UpArrow))*dt,1);
            if(Down(KeyCode.Backspace))Trim=default;
            foreach(var b in Binds)if(Down(b.code))Press(b.key);
            if(Down(KeyCode.F2))Hidden=!Hidden;
            if(Down(KeyCode.Y))InFocus=!InFocus;
            bool helm=Panel.HelmInput;
            if(!helm){
                if(Down(KeyCode.E))Press("use");
                held.Remove(KeyCode.Q);held.Remove(KeyCode.E);
            }
            var move=new V(Axis(KeyCode.A,KeyCode.D),helm?Axis(KeyCode.Q,KeyCode.E):0,Axis(KeyCode.S,KeyCode.W));
            // A catch-up batch can consume most of the 12-tick lease before the
            // wall-clock resend. Renew on snapshot progress too, but only while held.
            double now=Time.realtimeSinceStartupAsDouble;
            if(V.Distance(move,lastMove)>0||move.Length()>0&&(now>=nextMove||Session.State.frame>=nextMoveFrame)){
                Session.Input(new Order{op="move",x=move.x,y=move.y,z=move.z});
                nextMove=now+.08;nextMoveFrame=Session.State.frame+3;lastMove=move;
            }
        }
        void OnGUI(){if(hud!=null)hud.Paint();}
    }
}
