using Solar;
using UnityEngine;

static partial class Watch {
    // Each probe crosses the real host in both directions. Count only new starts:
    // a previously routed 20 ms block may still be finishing on a listener.
    static void Exchange(Flight f,ProximityVoice v,Peer peer,bool near,string phase){
        int inbound=Starts(f),outbound=peer.Heard.Count;
        peer.Game.Talk(Pulse);Key(v,true,.02);
        int expected=near?1:0;
        Check(Starts(f)-inbound==expected && peer.Heard.Count-outbound==expected && (!near||peer.Heard[^1]==f.Session.Id),
            $"{phase}: expected {expected}, RX {Starts(f)-inbound}, TX {peer.Heard.Count-outbound}");
    }
    static void Release(Flight f,ProximityVoice v){
        Key(v,false,.001);Advance(.121);
        Check(!v.Talking&&!Microphone.Active&&Pending(f)==0,"capture or queued sound outlived release/remote playout horizon");
    }
    static void Market(Flight f,ProximityVoice v){
        using var mate=new Peer();var host=f.Session;
        for(int pass=0;pass<6;pass++){
            f.Press("dock");Check(host.Vessel.docked,"dock failed");
            Key(v,true);Exchange(f,v,mate,true,"dock");
            f.Press("market");Check(host.Self.room==Room.Market,"ashore failed");
            Exchange(f,v,mate,false,"ashore vs cabin");
            mate.Game.Input(new Order{op="room",n=(int)Room.Market});
            Check(host.State.Player(mate.Game.Id).room==Room.Market,"remote ashore failed");
            Exchange(f,v,mate,true,"same market");
            f.Press("cabin");Exchange(f,v,mate,false,"cabin vs ashore");
            f.Press("dock");Check(!host.Vessel.docked&&host.State.Player(mate.Game.Id).room==Room.Cabin,"cast off");
            Exchange(f,v,mate,true,"cast off");Release(f,v);
            for(int tick=0;tick<6;tick++)host.Tick();
        }
    }
    static Ship DisableRival(GameSession host,GameSession rival){
        var target=host.State.Find(rival.Self.ship);
        // Outside the speaking radius, inside grappling range. No AI repairs in this fixture.
        target.protection=0;target.hold=true;target.p=host.Vessel.p+host.Vessel.Right()*59;
        host.State.Hit(target,Area.Drive,42,host.Vessel.id);
        Check(target.mode==Mode.Drifting&&host.State.CanBoard(host.Vessel,target),"grapple fixture");
        return target;
    }
    static void Boarding(Flight f,ProximityVoice v,bool accept){
        using var rival=new Peer(0);var host=f.Session;
        var target=DisableRival(host,rival.Game);
        f.Press("target:"+target.id);
        for(int pass=0;pass<5;pass++){
            Key(v,true);Exchange(f,v,rival,false,"beyond 54 m");
            f.Press("board");Check(host.Self.aboard==target.id,"boarding denied");
            Exchange(f,v,rival,true,"boarding");
            rival.Game.Input(new Order{op="yield"});Check(target.mode==Mode.Surrendered,"yield rejected");
            Exchange(f,v,rival,true,"live surrender negotiations");
            if(pass<4){
                f.Press("board");Check(host.Self.aboard==0,"no return");
                Exchange(f,v,rival,false,"withdrawal");Release(f,v);
                for(int tick=0;tick<6;tick++)host.Tick();
                Check(target.mode==Mode.Drifting,"surrender not rescinded");
            }
        }
        f.Press(accept?"accept":"execute");var former=host.State.Player(rival.Game.Id);
        Check(target.mode==Mode.Prize && host.Self.aboard==0 && (accept?former.ship==host.Vessel.id:former.exiled),"settlement");
        Exchange(f,v,rival,accept,accept?"recruited":"exiled");Release(f,v);
    }
    static void Dense(Flight f,ProximityVoice v){
        var host=f.Session;var crew=Enumerable.Range(0,11).Select(_=>new Peer()).ToArray();
        try{
            Check(host.State.people.Count(h=>!h.bot&&h.ship==host.Self.ship)==12,"need 12 human seats");
            var tags=crew.Select((_,i)=>VoicePacket.Encode(Enumerable.Repeat((short)(1024*(i+1)),320).ToArray())).ToArray();
            for(int round=0;round<4;round++){
                Key(v,true);
                for(int frame=0;frame<25;frame++){
                    int before=Starts(f);Key(v,true,.02);
                    for(int i=0;i<crew.Length;i++)crew[i].Game.Talk(tags[i]);
                    Check(Starts(f)-before==crew.Length,"dropped a live talker");
                    foreach(var p in crew){
                        Check(p.Heard.Count==11&&!p.Heard.Contains(p.Game.Id)&&p.Heard.Distinct().Count()==11,"echo or missing talker");
                        p.Heard.Clear();
                    }
                    if(frame%5==4)for(int tick=0;tick<3;tick++)host.Tick();
                }
                Check(f.gameObject.Sources.Count()<=48&&f.gameObject.Sources.Where(s=>s.isPlaying).Select(s=>s.clip.First).Distinct().Count()==11,"slot growth or sample collision");
                var outgoing=crew[round];string ticket=outgoing.Game.Resume;int id=outgoing.Game.Id;
                outgoing.Dispose();int beforeLeave=Starts(f);outgoing.Game.Talk(Pulse);
                Check(host.Connections==10&&Starts(f)==beforeLeave&&host.State.Player(id)==null,"left peer still talking");
                Release(f,v);
                crew[round]=new Peer(resume:ticket);Check(crew[round].Game.Id==id,"wrong resumed identity");
            }
        }finally{foreach(var p in crew)p.Dispose();}
    }
    static void Disconnect(Flight host,ProximityVoice _){
        var guest=Start(2);var v=guest.gameObject.GetComponent<ProximityVoice>();
        try{
            Key(v,true);Key(v,true,.02);host.Session.Talk(Pulse);host.Session.Talk(Pulse);
            Check(v.Talking&&Pending(guest)==2,"need duplex audio");
            var stale=guest.Session.GotVoice;int id=host.Session.Id;
            host.EndGame();guest.InvokeEvent("Update");
            Check(!guest.Playing&&!guest.Online&&!Microphone.Active&&!v.Talking&&Pending(guest)==0,"host loss left live capture or playback");
            stale(id,Pulse,1,0);Check(Pending(guest)==0,"late callback reopened radio");
        }finally{guest.EndGame();}
    }
    static void Focus(Flight f,ProximityVoice v){
        using var p=new Peer();
        for(int i=0;i<8;i++){
            Key(v,true);Key(v,true,.02);Key(v,true,.01);int sent=p.Heard.Count;
            Application.isFocused=false;v.InvokeEvent("OnApplicationFocus",false);Key(v,true,.08);
            Application.isFocused=true;v.InvokeEvent("OnApplicationFocus",true);Key(v,true,.02);
            Check(sent==i+1&&sent==p.Heard.Count&&!Microphone.Active&&!v.Talking,"refocus sent stale speech or reopened capture");
            Key(v,false);
        }
    }
    static void KeyUpDuplex(Flight f,ProximityVoice v){
        using var mate=new Peer();var markers=new List<short>();
        mate.Game.GotVoice=(id,block,gain,pan)=>markers.Add(VoicePacket.Decode(block)[0]);
        try{
            Key(v,true);Key(v,true,.03);mate.Game.Talk(Pulse);
            Key(v,false,.045); // microphone has more than two pending packets; RX is playing
            Check(!v.Talking&&!Microphone.Active&&markers.SequenceEqual(new short[]{8192}),"keyup drained old capture");
            Check(Pending(f)==1&&f.gameObject.Sources.Single(s=>s.isPlaying).Start<AudioSettings.dspTime,"keyup cut another speaker off");
            Microphone.Sample=-.25f;Key(v,true);Key(v,true,.01);
            Check(markers.Count==1,"partial audio crossed keyup");
            Key(v,true,.01);Key(v,false);
            Check(markers.SequenceEqual(new short[]{8192,-8192})&&Pending(f)==0,"old speech survived fresh press");
        }finally{Microphone.Sample=.25f;}
    }
    static void QuickRepress(Flight f,ProximityVoice v){
        using var mate=new Peer();Key(v,true);Key(v,true,.02);
        Check(v.Talking&&mate.Heard.Count==1,"need one open press");
        // Both edges between two Updates: V is held again, but GetKeyDown is fresh.
        // The old device has continued writing across the key-up gap during the hitch.
        Advance(.08);Input.Pressed=true;v.InvokeEvent("Update");Input.Pressed=false;
        Check(!v.Talking&&mate.Heard.Count==1,$"repress sent {mate.Heard.Count-1} stale blocks from the old capture");
        Key(v,true,.02);Key(v,false);
        Check(!Microphone.Active&&mate.Heard.Count==2,"fresh press did not start cleanly");
    }
    static void MuteBetweenUpdates(Flight f,ProximityVoice v){
        using var mate=new Peer();
        Key(v,true);Key(v,true,.02);mate.Game.Talk(Pulse);mate.Game.Talk(Pulse);
        Check(mate.Heard.Count==1&&Pending(f)==2,"need duplex audio");
        // The network poll can observe mute before the radio's own next Update.
        f.Mute();Advance(.03);mate.Game.Talk(Pulse);f.Mute();Key(v,true,.015);
        Check(!Microphone.Active&&!v.Talking&&Pending(f)==0&&mate.Heard.Count==1,
            $"mute observed in Receive only: {Pending(f)} prior sources, {mate.Heard.Count-1} extra TX");
        Key(v,false);Key(v,true);Exchange(f,v,mate,true,"post-mute fresh press");Release(f,v);
    }
    static void StalledPartial(Flight f,ProximityVoice v){
        using var mate=new Peer();var first=new List<short>();
        mate.Game.GotVoice=(id,data,gain,pan)=>first.Add(VoicePacket.Decode(data)[0]);
        try{
            Key(v,true);Key(v,true,.03); // one packet and half of the next one
            Check(first.SequenceEqual(new short[]{8192}),"need a positive marker");
            Microphone.Frozen=true;
            for(int i=0;i<25;i++)Key(v,true,.02);
            Microphone.Sample=-.25f;Microphone.Frozen=false;
            Key(v,true,.01);
            Check(first.Count==1,$"sent {first.Count-1} block(s) before 20 ms of fresh input");
            Key(v,true,.01);
            Check(first.SequenceEqual(new short[]{8192,-8192}),
                "old half-packet survived a 500 ms cursor stall: "+string.Join(",",first));
            Microphone.Frozen=true;Key(v,true,2.01);Microphone.Frozen=false;Key(v,true,.04);
            Check(!Microphone.Active&&!v.Talking&&first.Count==2,"device timeout leaked speech or reopened held V");
            Key(v,false);Key(v,true);Key(v,true,.5);
            Check(first.Skip(2).SequenceEqual(new short[]{-8192,-8192,-8192}),"ordinary hitch lost its three fresh blocks or flooded");
            Key(v,false);
        }finally{Microphone.Frozen=false;Microphone.Sample=.25f;}
    }
    static void Expiry(Flight f,ProximityVoice v){
        var host=f.Session;using var prior=new Peer();int id=prior.Game.Id;
        void DisconnectAtDeadline(Peer peer,bool expire){
            int staleWire=Wire.LatestPeer;var hand=host.State.Player(peer.Game.Id);
            for(int i=0;i<8;i++)peer.Game.Talk(Pulse);
            Check(Pending(f)>=3,"missing burst");peer.Dispose();
            Check(hand.relief&&hand.bot&&host.Connections==0,"missing reserved berth");
            int before=Starts(f);Release(f,v);
            for(int tick=0;tick<90*30;tick++){host.Tick();Advance(World.Dt);}
            Check(hand.relief,"berth expired before the inclusive 90 s deadline");
            if(expire){host.Tick();Advance(World.Dt);Check(!hand.relief,"berth survived expiry");}
            host.Receive(staleWire,Pulse);
            Check(Starts(f)==before&&Pending(f)==0,"old route delivered speech after disconnect");
        }
        DisconnectAtDeadline(prior,false);
        using var resumed=new Peer(resume:prior.Game.Resume);
        Check(resumed.Game.Id==id,"ticket invalid at deadline");
        Key(v,true);Exchange(f,v,resumed,true,"return at deadline");Release(f,v);
        DisconnectAtDeadline(resumed,true);
        using var fresh=new Peer(resume:resumed.Game.Resume);Check(fresh.Game.Id!=id,"old identity retained");
        Key(v,true);Exchange(f,v,fresh,true,"fresh after expiry");Release(f,v);
    }
    sealed class ControllerFinding(string message) : Exception(message);
    static void JoinHeld(Flight host,ProximityVoice _){
        Flight guest=null;
        try{
            Wire.WaitForPoll=true;guest=CreateFlight(2);
            Check(guest.Online&&!guest.Playing,"need an unconfirmed join");
            var radio=guest.gameObject.GetComponent<ProximityVoice>();
            if(radio!=null){Key(radio,true);Key(radio,true,.01);}else Input.Held=true;
            bool before=Microphone.Active;
            guest.InvokeEvent("Update");Check(guest.Playing,"join not confirmed");
            radio=guest.gameObject.GetComponent<ProximityVoice>();
            Key(radio,true,.01);
            if(before||Microphone.Active||Pending(host)!=0)
                throw new ControllerFinding($"capture before admission={before}, frames across join={Pending(host)}");
            Key(radio,false);Key(radio,true);Key(radio,true,.02);Key(radio,false);
            Check(Pending(host)==1&&!Microphone.Active,"fresh press after admission failed");
        }finally{Wire.WaitForPoll=false;guest?.EndGame();}
    }
    static void Menu(Flight f,ProximityVoice v){
        using var mate=new Peer();Key(v,true);Key(v,true,.02);
        Check(mate.Heard.Count==1,"need active transmitter");
        f.Pause();Key(v,true,.04);
        Check(f.PauseMenu,"did not enter online menu");
        if(v.Talking||Microphone.Active||mate.Heard.Count!=1)
            throw new ControllerFinding($"Flight online pause menu: capture={Microphone.Active}, extra frames={mate.Heard.Count-1}");
        Key(v,false);Key(v,true);Key(v,true,.02);f.Pause();Key(v,true,.02);
        Check(!Microphone.Active&&mate.Heard.Count==1,"held press resumed across menu");
        Key(v,false);Key(v,true);Key(v,true,.02);Key(v,false);
        Check(!Microphone.Active&&mate.Heard.Count==2,"fresh press after menu failed");
    }
}
