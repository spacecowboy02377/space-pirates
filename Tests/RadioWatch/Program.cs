using Solar;
using UnityEngine;

static partial class Watch {
    const string Code="radio-lab";
    static Flight CreateFlight(int mode){
        var flight=new GameObject().AddComponent<Flight>();
        flight.ModeIndex=mode;flight.Size=12;flight.Raid=false;flight.Code=Code;
        flight.InvokeEvent("Awake");flight.StartGame();
        return flight;
    }
    static Flight Start(int mode=1){
        var flight=CreateFlight(mode);
        Check(flight.Online && flight.Playing,"Flight not in match: "+flight.Error);
        return flight;
    }
    sealed class Peer : IDisposable {
        public readonly GameSession Game=new();
        readonly Direct link;
        public readonly List<int> Heard=new();
        public Peer(int join=-1,string resume=null){
            var hello=new Passage{design=10,name="Hand",crew=3,join=join,resume=resume};
            Game.GotVoice=(id,p,g,pan)=>Heard.Add(id);
            link=new Direct(Game,hello,"lab",Direct.Port,Code);
            Check(Game.Self!=null,"peer join failed: "+Game.Notice);
        }
        public void Dispose()=>link.Dispose();
    }
    static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static void Advance(double seconds){
        Time.realtimeSinceStartupAsDouble+=seconds;
        if(!AudioListener.pause)AudioSettings.dspTime+=seconds;
        if(Microphone.Active)Microphone.Write(seconds);
    }
    static void Key(ProximityVoice radio,bool held,double seconds=0){
        Advance(seconds);Input.Pressed=held&&!Input.Held;Input.Held=held;
        if(radio.isActiveAndEnabled)radio.InvokeEvent("Update");
        Input.Pressed=false;
    }
    static void MutedHold(Flight f,ProximityVoice v){
        using var mate=new Peer();
        Key(v,true);Key(v,true,.02);
        Check(v.Talking&&mate.Heard.SequenceEqual(new[]{f.Session.Id}),"positive control: host not heard");
        f.Mute();Key(v,true,.04);
        Check(!Microphone.Active&&!v.Talking&&mate.Heard.Count==1,$"mute while V held: capture={Microphone.Active}, extra frames={mate.Heard.Count-1}");
        int starts=Microphone.Starts;
        Key(v,false);Key(v,true);Key(v,true,.02);
        Check(Microphone.Starts==starts&&mate.Heard.Count==1,"V opened capture while muted");
        f.Mute();Key(v,true,.02);
        Check(Microphone.Starts==starts&&!v.Talking,"unmute restarted held V");
        Key(v,false);Key(v,true);Key(v,true,.02);Key(v,false,.04);
        Check(!Microphone.Active&&!v.Talking&&mate.Heard.Count==2,"release transmitted pending frames or blocked a fresh press");
    }
    static readonly byte[] Pulse=VoicePacket.Encode(Enumerable.Repeat((short)8192,VoicePacket.SamplesPerPacket).ToArray());
    static int Starts(Flight f)=>f.gameObject.Sources.Sum(s=>s.Starts);
    static int Pending(Flight f)=>f.gameObject.Sources.Count(s=>s.isPlaying);
    static void Flush(Flight f,ProximityVoice v,string gate){
        using var mate=new Peer();
        for(int round=0;round<4;round++){
            Key(v,true);Key(v,true,.02);
            for(int i=0;i<3;i++)mate.Game.Talk(Pulse);
            Advance(.05);int before=Starts(f);
            Check(v.Talking&&Pending(f)==3&&f.gameObject.Sources.Any(s=>s.isPlaying&&s.Start<AudioSettings.dspTime),"need active and future audio");
            if(gate=="mute")f.Mute();
            else if(gate=="listener")AudioListener.pause=true;
            else v.InvokeEvent("OnApplicationPause",true);
            mate.Game.Talk(Pulse);
            if(gate!="app")Key(v,true,.005); // listener pause freezes DSP time
            Check(!v.Talking&&!Microphone.Active&&Pending(f)==0&&Starts(f)==before,
                $"{gate}: {Pending(f)} active/queued, {Starts(f)-before} newly scheduled, capture={Microphone.Active}");
            if(gate=="mute")f.Mute();
            else if(gate=="listener")AudioListener.pause=false;
            else v.InvokeEvent("OnApplicationPause",false);
            Key(v,true,.01);Check(!Microphone.Active&&Pending(f)==0,"replayed after resume");
            Key(v,false);mate.Game.Talk(Pulse);
            var src=f.gameObject.Sources.Single(s=>s.isPlaying);
            Check(Math.Abs(src.Start-AudioSettings.dspTime-.04)<1e-6,"old schedule delayed fresh speech");
            Advance(.13);
        }
    }
    static int Main(string[] args){
        if(args.Contains("--bridge")){
            if(!Console.IsOutputRedirected)return 2;
            var flight=Start();
            try{
                var lost=BridgeLoss(flight).view;
                flight=Start();BridgeWatch(flight,flight.gameObject.GetComponent<ProximityVoice>(),lost);return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e.GetBaseException().Message);return 1;}
            finally{flight.EndGame();}
        }
        var cases=new (string name,Action<Flight,ProximityVoice> test)[]{
            ("mute-held",MutedHold),("mute-queue",(f,v)=>Flush(f,v,"mute")),("mute-between-updates",MuteBetweenUpdates),
            ("listener-pause",(f,v)=>Flush(f,v,"listener")),("app-pause",(f,v)=>Flush(f,v,"app")),
            ("focus",Focus),("market-x6",Market),("board-yield-accept",(f,v)=>Boarding(f,v,true)),
            ("board-yield-exile",(f,v)=>Boarding(f,v,false)),("12-hands-rejoin",Dense),("host-loss",Disconnect),
            ("12-hands-boarding",BoardingParty),("playtest-bridge",(f,v)=>BridgeWatch(f,v)),("berth-expiry",Expiry),
            ("bridge-loss-order",BridgeLossCheck),("bridge-queue-expiry",Backpressure),
            ("keyup-duplex",KeyUpDuplex),("quick-repress",QuickRepress),("stalled-partial",StalledPartial),
            ("controller-menu",Menu),("controller-join",JoinHeld)
        };
        int failures=0;
        foreach(var (name,test) in cases){
            Flight f=null;
            try{f=Start();test(f,f.gameObject.GetComponent<ProximityVoice>());Console.WriteLine("PASS "+name);}
            catch(ControllerFinding e){Console.WriteLine($"OPEN {name}: {e.Message}");if(args.Contains("--strict"))failures++;}
            catch(Exception e){Console.WriteLine($"FAIL {name}: {e.GetBaseException().Message}");failures++;}
            finally{f?.EndGame();Input.Held=false;AudioListener.pause=false;Application.isFocused=true;}
        }
        return failures==0?0:1;
    }
}
