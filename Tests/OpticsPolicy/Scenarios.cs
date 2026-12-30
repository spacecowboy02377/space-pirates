using System;
using System.Globalization;

namespace Solar {
    static class Scenarios {
        const string Key="solar.flight.quality";
        static readonly string[] labels={"Graphics: Lean","Graphics: High","Graphics: Cinema"};
        static Flight flight;
        static int selected;
        static bool changed;
        public static string Seed {get;private set;}
        public static string Preference => PlayerPrefs.numbers.TryGetValue(Key,out int tier)?tier.ToString():"absent";
        static void Event(string method,params object[] args) =>
            typeof(Flight).GetMethod(method,Managed.Private).Invoke(flight,args);
        static void Require(bool ok,string what) { if(!ok) throw new InvalidOperationException(what); }
        static void Tick(bool escape=false) {
            var stage=flight.Stage;
            int before=stage.draws;
            Time.unscaledTime+=Time.unscaledDeltaTime;
            Input.escape=escape; Event("Update"); Input.escape=false;
            if(flight.Paused) Require(stage.draws==before,"solo drew while paused");
            else Require(stage.draws==before+1 && stage.lastTier==selected,"wrong tier at stage.Draw");
        }
        static void Check(string phase) {
            Require(selected==flight.Quality,phase+": selected tier changed");
            Require(flight.Paused==(flight.PauseMenu && !flight.Online),phase+": pause contract");
            if(phase=="suspend" || phase=="refocus" || phase=="options")
                Require(flight.PauseMenu,phase+": menu unexpectedly closed");
            if(!flight.Playing || flight.PauseMenu) { GUI.Paint(flight); GUI.Require(labels[selected]); }
            if(changed)
                Require(PlayerPrefs.numbers.TryGetValue(Key,out var n) && n==selected,phase+": preference");
            else Require(Preference==Seed || Preference==selected.ToString(),phase+": changed seed");
            if(flight.Playing) Require(flight.Lens.enabled && flight.Stage!=null,phase+": no live camera/stage");
            Policy.Check(flight,phase,selected);
        }
        static void Change(string phase) {
            GUI.Paint(flight,labels[selected]);
            changed=true;
            selected=selected switch { 0=>1, 1=>2, _=>0 };
            Check(phase);
        }
        static void Boot(int tier,string phase) {
            typeof(LightRig).GetMethod("Reset",Managed.Static).Invoke(null,null);
            flight=new Flight(); selected=tier; Event("Awake"); Check(phase);
        }
        static void Start(bool online,int hull) {
            GUI.Paint(flight,online?"Host match":"Solo");
            GUI.Paint(flight,Flight.Designs[hull].ToString("00"));
            GUI.Paint(flight,"SET SAIL     ›");
            Require(flight.Playing && flight.Online==online && flight.Session.Vessel.design==Flight.Designs[hull],"start");
            Tick();Check("start");
        }
        static void Menu() {
            Tick(true); Require(flight.PauseMenu,"Esc did not enter menu");
            Tick();Check("pause");
        }
        static void Leave() {
            GUI.Paint(flight,flight.Online?"End hosted match":"Leave voyage");
            Require(!flight.Playing&&!flight.PauseMenu&&!flight.Lens.enabled&&flight.Stage==null,"return to title");
            Check("title");
        }
        public static void Main(string[] args) {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            Managed.Install(); Policy.Init(args[0]);
            foreach(var seed in new (int? value,int tier)[]{ (null,1),(-7,0),(0,0),(1,1),(2,2),(99,2) }) {
                PlayerPrefs.numbers.Clear();
                changed=false;
                Seed=seed.value?.ToString()??"absent";
                if(seed.value.HasValue) PlayerPrefs.numbers.Add(Key,seed.value.Value);
                Boot(seed.tier,"awake");
                // First sail without writing a graphics preference; resume on Esc this time.
                Start(false,0); Menu(); Tick(true); Require(!flight.PauseMenu,"Esc resume failed");
                Tick(); Check("esc-resume"); Menu(); Leave();
                for(int i=0;i<3;i++) Change("title-cycle");
                for(int voyage=0;voyage<4;voyage++) {
                    bool host=voyage==2;
                    if(host) {
                        Require(!flight.Lens.enabled,"title lens");
                        Change("disabled-lens-cycle");
                        Require(!flight.Lens.enabled,"changing graphics enabled the dormant lens");
                    }
                    Start(host,voyage);Menu();
                    if(voyage!=1) Change("pause-cycle");
                    Event("OnApplicationPause",true); Event("OnApplicationFocus",false); Check("suspend");
                    Event("OnApplicationPause",false); Event("OnApplicationFocus",true); Check("refocus");
                    Tick();Check("options");
                    GUI.Paint(flight,"Resume   /   Esc");Require(!flight.PauseMenu,"resume failed");
                    Tick(); Check("resume");Menu();
                    if(voyage==1) Change("pause-before-leave");
                    Leave();
                }
                Event("OnDestroy"); Boot(selected,"restart");
                Require(flight.Lens.enabled,"first title lens");
                Change("active-lens-cycle");
                if(seed.value==99) Policy.Controls();
                Event("OnDestroy");
            }
        }
    }
}
