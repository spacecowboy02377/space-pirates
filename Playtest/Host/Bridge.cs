using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Solar;

// Loopback UI only. Network membership and all simulation commands go through GameSession.
sealed class Bridge {
    readonly WebSocket ws;
    readonly string saves;
    readonly Channel<byte[]> input=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(200){SingleWriter=true,SingleReader=true});
    readonly Queue<byte[]> voice=new();
    GameSession game;
    Instruments panel;
    SoloSlot slot;
    bool solo,paused;
    string status="";
    const string InvalidShip="Choose a berth or enter a ship number from 1 to 2147483647.";
#if DIRECT
    string lastError="";
    readonly GameSession.ReturnTickets tickets=new();
#endif
    int version,dirty;
    bool climb,descend;
#if DIRECT
    Direct net;
#endif
    sealed class Start {
        public string mode{get;set;}
        public string name{get;set;}
        public string code{get;set;}
        public string address{get;set;}
        public int design{get;set;}
        public int crew{get;set;}
        public int? join{get;set;}
        public int port{get;set;}
        public bool raid{get;set;}
        public bool fresh{get;set;}
    }
    public Bridge(WebSocket ws,string saves){this.ws=ws;this.saves=saves;}
    async Task Read(PeriodicTimer timer,CancellationToken ct){
        const int limit=4096;
        var b=new byte[limit+1];int count=0;
        try{
            while(ws.State==WebSocketState.Open){
                // A partial receive isn't a new command. Bound the entire message, not each fragment.
                var packet=await ws.ReceiveAsync(b.AsMemory(count),ct);
                count+=packet.Count;
                if(packet.MessageType==WebSocketMessageType.Close||count>limit)break;
                if(!packet.EndOfMessage)continue;
                // Binary input is PCM only, never a second path for control commands.
                if(count>0&&(packet.MessageType==WebSocketMessageType.Binary)==(b[0]==Codec.Voice))
                    await input.Writer.WriteAsync(b[..count],ct);
                count=0;
            }
        }finally{
            input.Writer.TryComplete();
            timer.Dispose(); // Wake the pump on close/reset instead of waiting an extra tick to free the slot.
        }
    }
    void Save(){
        if(slot==null||game?.Vessel?.docked!=true)return;
        const string failure="Unable to save loadout at port";
        if(!slot.SaveAtPort(game.Self,game.Vessel))Note(failure);
        else if(status==failure)Note("Loadout saved at port");
    }
    void Note(string text){status=text;version++;dirty=1;}
    void Close(){
        try{Save();}finally{slot?.Dispose();slot=null;}
#if DIRECT
        net?.Dispose();net=null;lastError="";
#endif
        voice.Clear();panel=null;game=null;paused=false;solo=false;climb=descend=false;Note("");
    }
    void StartRun(Start cfg){
        if(cfg==null||cfg.mode is not ("solo" or "host" or "join")){Note("Choose a voyage");return;}
        if(cfg.mode=="join"&&cfg.join is null or < -1){Note(InvalidShip);return;}
        Close();
        if(cfg.design is not (2 or 5 or 10 or 24)){Note("Choose a vessel");return;}
        var p=new Passage{name=cfg.name,design=cfg.design,join=cfg.join??-1,crew=Math.Clamp(cfg.crew,3,12),raid=cfg.raid};
        try{
            game=new GameSession();solo=cfg.mode=="solo";panel=new Instruments(game,solo);
            if(solo){
                slot=new SoloSlot(saves,p.design);
                var entry=slot.Load(cfg.fresh,out bool recovered);
                game.Begin(p,entry);
                // The first in-game frame resets the HUD. Its notice signal survives that reset.
                if(recovered&&!cfg.fresh)game.Warn($"Recovered solo design {p.design:00} from backup.");
                else if(cfg.fresh)game.Warn($"Hull {p.design:00} · Fresh start. Docking replaces any port save.");
                else if(entry!=null)game.Warn($"Hull {p.design:00} · Port save loaded.");
                else game.Warn($"Hull {p.design:00} · No port save yet. Dock to save.");
            }else{
#if DIRECT
                string address=(cfg.address??"").Trim();int port=cfg.port==0?Direct.Port:cfg.port;
                if(cfg.mode=="host")game.Begin(p);
                else{
                    if(address.Length==0||address.Length>200)throw new ArgumentException("Enter the captain's address");
                    tickets.Offer(game,p,address,port); // fresh is a solo-save choice only.
                    Note("Joining the crew…");
                }
                net=new Direct(game,p,address,port,cfg.code);game.GotVoice=Hear;
#else
                throw new InvalidOperationException("Offline test player");
#endif
            }
        }catch(Exception e)when(e is ArgumentException or InvalidOperationException or IOException or System.Net.Sockets.SocketException){Close();Note(e.Message);}
    }
#if DIRECT
    void Hear(int id,byte[] data,float gain,float pan){
        if(!VoicePacket.Valid(data)||voice.Count>12)return;
        var raw=VoicePacket.Decode(data);var body=new byte[raw.Length*2+12];
        BitConverter.GetBytes(id).CopyTo(body,0);BitConverter.GetBytes(gain).CopyTo(body,4);BitConverter.GetBytes(pan).CopyTo(body,8);
        Buffer.BlockCopy(raw,0,body,12,raw.Length*2);voice.Enqueue(body);
    }
#endif
    void Press(string key,float x=0,float y=0){
        // The UI can be several commands behind this dispatch, even in solo play.
        if(key=="secondary")key=panel.View()?.secondaryKey;
        panel.Press(key,x,y);if(game.Vessel?.docked==true)Save();dirty=1;
    }
    void Lift(Order o){
        // Local only: n is the down edge (+E, -Q, 0 on renewal); y=0 means both held.
        // A key can only arm at the helm, and leaving that seat revokes it immediately.
        if(game.Hosting?game.Self?.room==Room.Helm:panel.HelmInput){
            climb=o.y>=0&&(climb||o.n==1);
            descend=o.y<=0&&(descend||o.n==-1);
        }else if(o.n!=0){
            if(o.n==1)Press("use");
            return; // Q has no action on foot.
        }
        game.Input(new Order{op="move",x=o.x,y=(climb?1:0)-(descend?1:0),z=o.z});
    }
    void Dispatch(byte[] bytes){
        if(bytes[0]==Codec.Voice){
#if DIRECT
            if(net==null||bytes.Length!=1+VoicePacket.SamplesPerPacket*2)return;
            var pcm=new short[(bytes.Length-1)/2];Buffer.BlockCopy(bytes,1,pcm,0,bytes.Length-1);
            try{game.Talk(VoicePacket.Encode(pcm));}catch(ArgumentException){Note("Voice sample format mismatch");}
#endif
            return;
        }
        try{
            var text=Encoding.UTF8.GetString(bytes);var o=Codec.Read<Order>(text);if(o==null)return;
            // Revoke before a command can put the hand back at the helm, even between views.
            if((climb||descend)&&(o.op=="move"||paused||game?.Self?.room!=Room.Helm))climb=descend=false;
            switch(o.op){
                case "start":StartRun(Codec.Read<Start>(text));break;
                case "stop":Close();break;
                case "pause":if(solo){paused=!paused;dirty=1;}break;
                case "ping":dirty=1;break;
                case "lift":if(!paused&&game?.Self!=null)Lift(o);break;
                case "press":
                    if(!paused&&panel!=null){
                        var act=Codec.Read<PanelPress>(text);
                        Press(act.key,act.x,act.y);
                    }
                    break;
                default:if(!paused&&game!=null){game.Input(o);if(o.op=="dock"||o.op=="quest"||o.op=="buy")Save();}break;
            }
        }catch(JsonException e){Note(e.Path=="$.join"?InvalidShip:"Invalid control message");}
    }
    Task Frame(CancellationToken ct){
        var data=new {ui=panel?.View(),world=game?.State,id=game?.Id??0,online=game!=null&&!solo,host=game?.Hosting??false,channels=game?.Connections??0,
            status,version,notice=game?.Notice??"",signal=game?.NoticeId??0,paused};
        // Only immutable bytes leave the pump. A later command can dirty the next view immediately.
        dirty=0;
        return ws.SendAsync(Encoding.UTF8.GetBytes(Codec.Print(data)),WebSocketMessageType.Text,true,ct);
    }
    public async Task Serve(CancellationToken cancelled){
        using var cancel=CancellationTokenSource.CreateLinkedTokenSource(cancelled);var ct=cancel.Token;
        using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(10));var receiving=Read(timer,ct);
        var watch=Stopwatch.StartNew();double at=0,owed=0,frame=-1,voiceSince=0;int sent=-1,notice=-1;
        Task pending=Task.CompletedTask;bool lastView=false,orderly=false;
        try{
            while(await timer.WaitForNextTickAsync(ct)&&!receiving.IsCompleted&&ws.State==WebSocketState.Open){
                if(pending.IsFaulted||pending.IsCanceled)break; // Observed with the reader in finally.
                var previous=game;bool wasPaused=paused;
                for(int i=0;i<60&&input.Reader.TryRead(out var packet);i++)Dispatch(packet);
                if(voice.Count==0)voiceSince=at;
#if DIRECT
                net?.Poll();
                if(net!=null&&net.Error!=""&&net.Error!=lastError){lastError=net.Error;Note(lastError);}
#endif
                var now=watch.Elapsed.TotalSeconds;
                // Expire the batch even if individual writes finish but speech keeps falling behind.
                if(voice.Count>0&&(game?.State==null||now-voiceSince>.25))voice.Clear();
                if(game!=previous){owed=0;lastView=false;}
                else if(game?.Hosting==true&&!wasPaused)owed+=now-at;
                at=now;
                // Bound catch-up work per poll, not elapsed active time. Never tick a paused voyage.
                for(int step=0;!paused&&step<8&&owed>=World.Dt;step++){game.Tick();owed-=World.Dt;}
                if(game!=null&&game.NoticeId!=notice){notice=game.NoticeId;dirty=1;}
                if(game?.Self!=null&&status=="Joining the crew…")Note("");
                // One writer, no view queue. Alternate if both streams are ready after a slow send.
                if(!pending.IsCompletedSuccessfully)continue;
                bool due=(dirty==1||game?.State!=null&&sent!=game.State.frame||now-frame>1)&&now-frame>.025;
                while(pending.IsCompletedSuccessfully&&ws.State==WebSocketState.Open&&(due||voice.Count>0)){
                    lastView=due&&(!lastView||voice.Count==0);
                    if(lastView){
                        pending=Frame(ct);sent=game?.State?.frame??-1;frame=now;due=false;
                    }else pending=ws.SendAsync(voice.Dequeue(),WebSocketMessageType.Binary,true,ct);
                }
            }
            // Complete commands queued before an orderly close, never after a transport reset.
            if(ws.State==WebSocketState.CloseReceived&&!ct.IsCancellationRequested){
                await receiving;
                while(input.Reader.TryRead(out var packet))Dispatch(packet);
                orderly=true;
            }
        }finally{
            // Cancelling an active send aborts ManagedWebSocket and loses the close acknowledgement.
            // Release the lease now; give only an orderly peer a bounded window to drain that write.
            if(orderly&&!pending.IsCompleted)cancel.CancelAfter(1000);else cancel.Cancel();
            try{Close();}finally{
                try{await Task.WhenAll(receiving,pending);}catch(OperationCanceledException)when(ct.IsCancellationRequested){}
            }
        }
    }
}
