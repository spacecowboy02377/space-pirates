using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using static Solar.Codec;
namespace Solar {
    // This is the only network boundary of the simulation. A spectator cannot submit a player id.
    public sealed class GameSession {
        public Action<int,byte[]> Send;
        public Action<int,byte[],float,float> GotVoice;
        public Func<byte[],bool> ValidVoice;
        public World State {get;private set;}
        public int Id {get;private set;}
        public bool Hosting {get;private set;}
        public string Notice {get;private set;}="";
        public int NoticeId {get;private set;}
        bool actionDenied;
        internal int RefusalFrame {get;private set;}=-1;
        // The guest must not promise an available mount before a host snapshot arrives.
        public bool WeaponPending {get;private set;}
        public string Resume {get;private set;}="";
        public string EntryNotice {get;private set;}="";
        int requestedShip,previousHand;
        Action<Welcome> remember;

        // Local to one tab or Unity client. Only acceptance can replace a ticket, never an
        // attempted address, denial, callsign edit, solo restart or new ship number.
        public sealed class ReturnTickets {
            readonly Dictionary<(string,int),(string key,int id)> tickets=new Dictionary<(string,int),(string,int)>();
            public void Offer(GameSession client,Passage p,string address,int port){
                if(string.Equals(address,"localhost",StringComparison.OrdinalIgnoreCase))address="127.0.0.1";
                if(System.Net.IPAddress.TryParse(address,out var ip))address=(ip.IsIPv4MappedToIPv6?ip.MapToIPv4():ip).ToString();
                var endpoint=(address,port);
                tickets.TryGetValue(endpoint,out var saved);
                p.resume=saved.key;client.previousHand=saved.id;
                client.remember=w=>tickets[endpoint]=(w.key,w.id);
            }
        }
        public Hand Self=>State?.Player(Id);
        public Ship Vessel=>Self==null?null:State.Find(Self.ship);
        public int Connections=>seats.Count;
        public long BytesSent {get;private set;}
        sealed class Seat {
            public int peer,id,until,received,window;
            public string pass,consumed;
            public Hand hand;
        }
        readonly Dictionary<int,Seat> seats=new Dictionary<int,Seat>();
        readonly Dictionary<string,Seat> vacancies=new Dictionary<string,Seat>();
        int identities=1;
        bool spawnRaiders;
        int emptyUntil;
        public bool Uncrewed=>Hosting&&Id==0;
        public static string Clean(string name){
            if(string.IsNullOrEmpty(name))return "Rook";
            var safe=new string(name.Where(c=>char.IsLetterOrDigit(c)||c==' '||c=='-'||c=='_').Take(18).ToArray()).Trim();
            return safe.Length==0?"Rook":safe;
        }
        public void Begin(Passage p,Ledger saved=null){
            if(State!=null||p==null)throw new InvalidOperationException("Create a fresh session");
            State=new World();Id=1;Hosting=true;
            var s=State.Launch(Id,Clean(p.name),p.design,p.crew);
            if(s==null)throw new ArgumentException("Select 02, 05, 10 or 24");
            Ledger.Load(saved,Self,s);State.Populate(p.raid);
        }
        // A stand-alone harbour is an authority, not a silent captain. Wait for the first
        // successful ship launch before seeding deposits or choosing the rival designs.
        public void BeginHarbour(bool raid){
            if(State!=null||Hosting||Id!=0)throw new InvalidOperationException("Create a fresh session");
            State=new World();Hosting=true;spawnRaiders=raid;
        }
        public void Request(Passage p){
            if(Hosting||p==null)return;
            requestedShip=!string.IsNullOrEmpty(p.resume)?p.join:0;
            EntryNotice="";
            Send?.Invoke(0,Pack(Hello,p.ForHello()));
        }
        // The first accepted snapshot is authoritative. A ticket alone proves neither
        // a live hold nor the hand's current ship (capture, succession and rescue can move it).
        void ConfirmBerth(){
            var h=Self;
            if(previousHand>0&&Id!=previousHand)
                EntryNotice=$"New hand on #{h.ship}. Previous hand not restored.";
            else if(requestedShip>0&&h.ship!=requestedShip){
                string role=h.exiled?"awaiting rescue":Vessel.Lost()?"wreck":h.rank==2?"Captain":h.rank==1?"Officer":"Deckhand";
                EntryNotice=$"90 s hold: resumed #{h.ship} ({role}), not #{requestedShip}.";
            }
            if(EntryNotice!="")Warn(EntryNotice);
        }
        public void Disconnect(int peer){
            if(!Hosting){State=null;Id=0;WeaponPending=false;Warn("Disconnected from captain • rejoin to resume");return;}
            if(!seats.TryGetValue(peer,out var seat))return;
            seats.Remove(peer);seat.until=State.frame+30*90;
            if(vacancies.Count<64&&State.people.Contains(seat.hand)){
                seat.hand.Reserve(seat.until+1);vacancies[seat.pass]=seat;
            }
            State.Leave(seat.id);
            if(Uncrewed&&seats.Count==0)emptyUntil=seat.until;
        }
        public void Tick(){
            if(!Hosting)return;
            if(Uncrewed&&seats.Count==0){
                if(emptyUntil==0)return;
                // The last reserved hand can still return at exactly 90 s. Don't reuse
                // their world, wallet or identity for the next group after that tick.
                if(State.frame>=emptyUntil){
                    State=new World();vacancies.Clear();emptyUntil=0;return;
                }
            }
            State.Step();ConfirmAction();ExpireReload();
            if(State.frame%90==0&&vacancies.Count>0)foreach(var key in vacancies.Where(k=>k.Value.until<State.frame).Select(k=>k.Key).ToArray())vacancies.Remove(key);
            if(State.frame%3!=0||seats.Count==0)return;
            var snapshot=Snapshot(State);
            foreach(int k in seats.Keys){Send(k,snapshot);BytesSent+=snapshot.Length;}
        }
        // A retry may succeed on the same tick as the refusal. Remember the host's
        // signal cursor, not the last (potentially much older) client snapshot.
        [Serializable] sealed class Refusal {
            public string reason,op;
            public int after,actor,hull,target;
            public bool Resolved(Signal e){
                if(e.id<=after||e.ship!=hull||e.text==null)return false;
                if(op=="dock")return e.kind=="dock";
                if(op=="flare")return e.kind=="flare"&&e.who==0&&e.text.StartsWith("Interception field",StringComparison.Ordinal);
                if(e.who!=actor)return false;
                if(op=="strike")return e.victim==target&&(e.kind=="bullet"||e.kind=="cutlass");
                if(e.kind!="buy")return false;
                if(op=="quest")return e.text=="Contract signed"||e.text.StartsWith("Prize exchanged for ",StringComparison.Ordinal);
                return op=="buy"&&target>=0&&target<World.Goods.Length&&e.text==World.Goods[target]+" fitted";
            }
        }
        Refusal outstanding;
        Refusal Track(Hand h,string op,int target,string reason){
            if(op!="dock"&&op!="buy"&&op!="quest"&&op!="strike"&&op!="flare")return null;
            return new Refusal{actor=h.id,hull=World.On(h),op=op,target=target,reason=reason,after=State.events.LastOrDefault()?.id??0};
        }
        public void Warn(string message){Notice=message;NoticeId++;actionDenied=false;outstanding=null;}
        internal void AttackHint(int target,string reason){Warn(reason);outstanding=Track(Self,"strike",target,reason);}
        void Refused(string reason,Refusal refusal=null){
            Warn(reason);outstanding=refusal;actionDenied=true;RefusalFrame=State?.frame??-1;
        }
        void ConfirmAction(){
            // Succession can invalidate a crew-only refusal before the toast times out.
            // Never discard an unrelated receipt or predict the promotion on a guest.
            if(actionDenied&&Self is Hand actor&&Explain.RankClears(actor,Notice)){Warn("");return;}
            if(outstanding==null||Self==null||outstanding.actor!=Id||World.On(Self)!=outstanding.hull)return;
            // A denied approach expires on clearance, not on a different order or ship.
            if(outstanding.op=="dock"&&Vessel is Ship ship&&!ship.docked&&State.DockBlock(Self,ship)==""){
                Warn("");return;
            }
            for(int i=State.events.Count-1;i>=0;i--){
                var e=State.events[i];
                if(e==null)continue;
                if(e.id<=outstanding.after)break;
                if(outstanding.Resolved(e)){Warn("");break;}
            }
        }
        void ExpireReload(){
            if(!actionDenied||WeaponPending||!(Self is Hand h)||!(Vessel is Ship s))return;
            if(Notice==Explain.Reload&&((h.room!=Room.Gun&&h.room!=Room.Lookout)||State.PostDelay(s,h)<=0)||
               Notice==Explain.Charge&&(h.room!=Room.Helm||s.special<=0)||
               Notice==Explain.WaitForShot&&(!State.AtShotLimit||State.PostDelay(s,h)>0||
                   h.room!=Room.Gun&&h.room!=Room.Lookout&&h.room!=Room.Helm)||
               Notice==Explain.Recover&&h.delay<=0)Warn("");
        }
        // Only the helm turns axes into steering. Other stations can change between
        // snapshots (e.g. enter the market and walk, or take a gun while moving).
        static int MoveRole(Hand h)=>(h.rank<<1)|(h.room==Room.Helm?1:0);
        static bool StaleMove(Order o,Hand h){
            if(o.x==0&&o.y==0&&o.z==0)return false; // Always pass a release through.
            if(o.n==0&&o.m==0&&o.k==0)return false; // Untagged legacy move.
            return o.n!=h.ship||o.m!=h.aboard||o.k!=MoveRole(h);
        }
        // Both walking cameras roll under the keel. Resolve screen X at the host,
        // after ordered station changes, not against a guest's delayed snapshot.
        static Order ShipAxes(Hand h,Order o){
            if(o.op!="move"||o.x==0||h.room!=Room.Underbelly)return o;
            return new Order{op=o.op,at=o.at,n=o.n,m=o.m,k=o.k,x=-o.x,y=o.y,z=o.z};
        }
        public bool Input(Order o){
            var h=Self;
            if(o==null||h==null)return false;
            if(!Hosting){
                // Move has no target fields. Stamp a wire copy from the last received frame.
                if(o.op=="move")o=new Order{op=o.op,x=o.x,y=o.y,z=o.z,n=h.ship,m=h.aboard,k=MoveRole(h)};
                if(o.op=="room"||o.op=="use"||o.op=="fire"||o.op=="special"||o.op=="strike")WeaponPending=true;
                Send?.Invoke(0,Pack(Run,o));return true;
            }
            if(State.Act(Id,ShipAxes(h,o))){
                ConfirmAction();ExpireReload();
                return true;
            }
            if(o.op!="move"){
                var reason=Explain.Denied(State,h,o);
                Refused(reason,Track(h,o.op,o.n,reason));
            }
            return false;
        }
        void Reject(int peer,string text){
            var bytes=Encoding.UTF8.GetBytes("!"+text);bytes[0]=Denied;Send?.Invoke(peer,bytes);
        }
        const string VersionMismatch="Incompatible voyage version • use the same build as the host";
        string ClosedBerth(int id){
            if(id<=0)return "No open berth • choose another ship or launch your own";
            string where=$"No open berth #{id} • ";
            var s=State.Find(id);
            if(s==null)return where+"no such ship. Check the captain's HUD #.";
            if(s.Lost())return where+"ship lost. Ask for the relaunch #.";
            if(s.mode==Mode.Prize)return where+(s.rescueHull?"reserved for rescue.":"prize needs a captain.");
            if(s.mode==Mode.Surrendered)return where+"surrender in progress. Wait for terms.";
            if(s.ai)return where+"no human captain. Check the HUD #.";
            int held=State.people.Count(h=>h.ship==id&&!h.exiled&&h.relief);
            return where+(held>0?$"{held} held for reconnect. Try later.":"full (12/12). Ask for another #.");
        }
        void WelcomePeer(int peer,Passage p){
            if(peer<=0||seats.ContainsKey(peer))return;
            if(p==null){Reject(peer,"Invalid join request • check the game version and use the same build");return;}
            if(p.protocol!=Protocol){Reject(peer,VersionMismatch);return;}
            if(seats.Count>=(Uncrewed?32:31)){Reject(peer,"Too many connections");return;}
            // A retry can race disconnect or repeat a reclaim whose welcome was lost.
            // Remember only the immediately consumed key per seat, for refusal, never access.
            if(!string.IsNullOrEmpty(p.resume)){
                if(seats.Values.Any(s=>s.pass==p.resume)){
                    Reject(peer,"Hand still connected • retry after disconnect");return;
                }
                if(seats.Values.Any(s=>s.consumed==p.resume)||vacancies.Values.Any(s=>s.until>=State.frame&&s.consumed==p.resume)){
                    Reject(peer,"Hand already resumed • use that session or wait for its hold to expire");return;
                }
            }
            Hand h=null;string name=Clean(p.name);int id=++identities;
            if(!string.IsNullOrEmpty(p.resume)&&vacancies.TryGetValue(p.resume,out var former)){
                if(former.until>=State.frame&&former.hand.bot&&State.people.Contains(former.hand)){
                    h=former.hand;State.StopJob(h);
                    // Discard watch input once, before the new peer can send its first command.
                    h.axes=default;h.until=h.walk=h.decision=0;
                    id=former.id;h.id=id;h.name=name;h.bot=false;h.Reserve(0);
                    var a=State.Find(h.ship);
                    if(a.Lost()||h.exiled||h.hp<=0)h.rebel=false;
                    if(h.rank==2){a.ai=a.caretaker=false;a.focus=0;a.nav=a.order;}
                }
                vacancies.Remove(p.resume);
            }
            string used=h==null?null:p.resume;
            if(h==null&&Uncrewed&&p.join==-1){
                Reject(peer,"No host ship • captain a rival ship or join by HUD #");return;
            }
            if(h==null&&p.join!=0)h=State.Enlist(id,name,p.join==-1?Self.ship:p.join);
            if(h==null&&p.join==0){
                var ship=State.Launch(id,name,p.design,p.crew);
                if(ship!=null){ship.protection=6;h=State.Player(id);}
            }
            if(h==null){Reject(peer,ClosedBerth(p.join));return;}
            if(Uncrewed&&!State.automated)State.Populate(spawnRaiders);
            var seat=new Seat{peer=peer,id=id,hand=h,consumed=used,pass=Guid.NewGuid().ToString("N")};seats[peer]=seat;
            State.Say(State.Find(h.ship),"dock",name+" signed on");
            Send(peer,Pack(Accepted,new Welcome{id=id,key=seat.pass,protocol=Protocol}));
            Send(peer,Snapshot(State));
        }
        public void Receive(int peer,byte[] packet){
            if(packet==null||packet.Length==0)return;
            if(!Hosting){if(peer==0)ClientPacket(packet);return;}
            if(packet[0]==Hello){WelcomePeer(peer,Unpack<Passage>(packet));return;}
            if(packet.Length<2)return;
            if(!seats.TryGetValue(peer,out var seat))return;
            if(State.frame>seat.window){seat.window=State.frame+30;seat.received=0;}
            if(++seat.received>115)return;
            if(packet[0]==Voice){Route(seat.id,packet);return;}
            if(packet[0]!=Run)return;
            var o=Unpack<Order>(packet);if(o==null||string.IsNullOrEmpty(o.op))return;
            if(o.op=="move"&&StaleMove(o,seat.hand))return;
            if(State.Act(seat.id,ShipAxes(seat.hand,o))){ConfirmAction();return;}
            if(o.op=="move")return;
            var reason=Explain.Denied(State,seat.hand,o);
            var refusal=Track(seat.hand,o.op,o.n,reason);
            if(refusal==null)Reject(peer,reason);
            else Send?.Invoke(peer,Pack(Denied,refusal));
        }
        void ClientPacket(byte[] packet){
            switch(packet[0]){
                case Accepted:
                    var w=Unpack<Welcome>(packet);
                    if(w==null||w.id<=1){Warn("Invalid welcome from host • check that both players use the same build");return;}
                    if(w.protocol!=Protocol){Warn(VersionMismatch+". A berth or ship may already have been assigned.");return;}
                    Id=w.id;Resume=w.key;remember?.Invoke(w);remember=null;break;
                case Denied:
                    if(packet.Length<=1||packet.Length>=600)break;
                    if(packet[1]=='{'){
                        var refusal=Unpack<Refusal>(packet);
                        if(Id>0&&refusal!=null&&refusal.actor==Id&&!string.IsNullOrEmpty(refusal.reason))Refused(refusal.reason,refusal);
                    }else Refused(Encoding.UTF8.GetString(packet,1,packet.Length-1));
                    break;
                case Frame:
                    if(Id==0)return;
                    var state=Decode(packet);
                    if(state?.people==null||state.ships==null||state.nodes==null||state.holes==null||state.events==null||state.shots==null||state.Player(Id)==null)return;
                    if(State!=null&&state.frame<State.frame)return;
                    bool entering=State==null||Vessel==null;
                    State=state;WeaponPending=false;ConfirmAction();ExpireReload();
                    if(entering&&Vessel!=null)ConfirmBerth();
                    break;
                case Heard:
                    if(Id==0||packet.Length<9||packet.Length>4096)return;
                    var data=new byte[packet.Length-7];Buffer.BlockCopy(packet,7,data,0,data.Length);
                    if(ValidVoice!=null&&ValidVoice(data))GotVoice?.Invoke(BitConverter.ToInt32(packet,1),data,packet[5]/255f,packet[6]/127.5f-1);break;
            }
        }
        public void Talk(byte[] packet){
            if(packet==null||packet.Length<2||packet.Length>4000||packet[0]!=Voice||Self==null)return;
            if(Hosting)Route(Id,packet);else Send?.Invoke(0,packet);
        }
        void Route(int id,byte[] packet){
            if(ValidVoice==null||!ValidVoice(packet))return;
            var source=State.Player(id);if(source==null||source.hp<=0||State.Find(source.ship).Lost())return;
            if(id!=Id)Forward(source,Self,0,packet);
            foreach(var seat in seats.Values)if(seat.id!=id)Forward(source,seat.hand,seat.peer,packet);
        }
        void Forward(Hand talker,Hand listener,int peer,byte[] data){
            if(listener==null||listener.hp<=0||(talker.room==Room.Market)!=(listener.room==Room.Market))return;
            var dir=State.Position(talker)-State.Position(listener);float d=dir.Length();if(d>54)return;
            float gain=Orbit.Clamp((54-d)/48,.02f,1);float pan=V.Dot(dir.Unit(),State.Find(World.On(listener)).Right())*.72f;
            if(peer==0){GotVoice?.Invoke(talker.id,data,gain,pan);return;}
            var b=new byte[data.Length+7];b[0]=Heard;BitConverter.GetBytes(talker.id).CopyTo(b,1);b[5]=(byte)(gain*255);b[6]=(byte)((pan+1)*127.5f);
            Buffer.BlockCopy(data,0,b,7,data.Length);Send(peer,b);
        }
    }
}
