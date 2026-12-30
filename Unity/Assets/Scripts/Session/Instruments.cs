using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;
namespace Solar {
    [Serializable] public sealed class Choice {public string key,text,sub;public int tone;}
    // Local presentation only. Four fixed-budget pools cover the cabin from stern to bow.
    [Serializable] public struct CabinLamp {
        public int tint,power;
        public float x,y,z;
        public static CabinLamp[] Bank(World w,Ship ship){
            bool caution=!ship.docked&&!ship.Lost()&&(ship.air<=20||ship.pressure<=28);
            var bank=new CabinLamp[4];
            for(int i=0;i<bank.Length;i++){
                Breach best=null;
                foreach(var b in w.holes){
                    if(!b.open||b.ship!=ship.id||ship.Lost()||ship.docked)continue;
                    int bay=b.at.z< -8?0:b.at.z<0?1:b.at.z<8?2:3;
                    if(bay!=i)continue;
                    // Hands must stay for the three-second placement. Blue only once the tool takes over.
                    if(best==null||(b.done==0&&best.done!=0)||((b.done==0)==(best.done==0)&&b.id<best.id))best=b;
                }
                if(best==null){
                    bank[i]=new CabinLamp{tint=caution?0xff8429:0xffc382,power=55,y=4.7f,z=-12+i*8};
                }else{
                    bool robot=best.done!=0;
                    bank[i]=new CabinLamp{tint=robot?0x42ddff:0xff3b24,power=robot?49:85,
                        x=Orbit.Clamp(best.at.x,-2.85f,2.85f),y=2.8f,z=Orbit.Clamp(best.at.z,-14.8f,14.8f)};
                }
            }
            return bank;
        }
    }
    [Serializable] public sealed class Readout {
        public CabinLamp[] lamps;
        public int locked,zone,kind,tab,leaks,rank,ship,room,pick,foe;
        public int targetChoice; // Explicit lock, including same-ID T/chart; zero for an automatic fallback.
        public float fraction;public bool friendly,spent,defending,canPilot,recovering,invalidHold;
        public string advice="",pilotHint="",courseKey="",primaryKey="primary",readiness="";
        internal bool cooling;
        public string bearingLabel="",sightWarning="",sightMetres="";
        public float arcStop;
        public bool verticalSight,rollReady;
        public V aimLocal,bore,trimRight,rollRight;
        internal string solution="",triage="",route="";
        public string activity="",duel="",useLabel="",sightNote="";
        public float speed,distance,altitude,sail,hpMax,tankMax,windX,windZ,bearing,height;
        public V point,aimPoint,moon,port,wind,mount,watchAxis;
        public string label,target,details,primary,secondary,secondaryKey,tip,warning,rankName,roomName,heading,zoneName,kindName;
        public List<Choice> items=new List<Choice>();
        public void Row(string key,string title,string info="",int tone=0)=>items.Add(new Choice{key=key,text=title,sub=info,tone=tone});
    }
    [Serializable] public sealed class PanelPress {public string key;public float x,y;}
    // Shared command presenter. No client owns a mutable ship or predicts economic outcomes.
    public sealed partial class Instruments {
        public static readonly string[] Ranks={"Deckhand","Officer","Captain"};
        public static readonly string[] Rooms={"Lower deck","Helm","Top deck","Battery","Lookout","Anchorage","Boarding","Keel EVA"};
        public static readonly string[] Areas={"Bow","Hull","Stern","Keel","Ion drive","Fore curtain","Aft curtain"};
        public static readonly string[] Weapons={"Cannon","Missile","Repeater","Solar laser"};
        public static readonly string[] Posts={"Bow","Stern","Starboard","Windscreen"};
        public static readonly string[] Modes={"Under sail","Disabled","Surrendered","Split","Air depleted","Prize"};
        public static readonly string[] Tabs={"Watch","Chart","Stations","Gunnery","Repairs","Crew","Trade","Guide","Voyage log"};
        public static readonly string[] Contracts={"No contract","Iron run","Gold run","Take a prize"};
        readonly GameSession game;
        World W=>game.State; Hand H=>game.Self; Ship S=>game.Vessel;
        int locked,zone=1,kind,pick,priorBoard,priorPrize,confirmVolley;
        public int Tab {get;private set;}
        public int Target=>locked;
        public Instruments(GameSession session):this(session,false){}
        public Instruments(GameSession session,bool solo){game=session;Solo=solo;}
        bool Solo {get;}
        bool mentorOn=true;
        readonly FirstWatch mentor=new FirstWatch();
        readonly ShipLog log=new ShipLog();
        // One conditional destination, never a queue of keys. Keep the actual hand,
        // camera and economy on the snapshot until the host confirms the revision.
        StationCheck pending;
        int requestedTarget,requestNotice,previousKind=-1,previousTab,blockedFrame=-1,lastShip,requestId;
        bool dockRequest,wasDocked,wasAshore;
        string passage,pendingKey="postF:0";
        bool Pending=>pending!=null||blockedFrame==W.frame;
        public bool HelmInput=>H?.room==Room.Helm&&!Pending;
        void ObserveStation(){
            bool changed=passage!=game.Resume||lastShip!=S.id;
            if(changed){blockedFrame=-1;if(lastShip!=0)Tab=0;}
            else if(S.docked&&(!wasDocked&&H.rank==2||!wasAshore&&H.room==Room.Market))Tab=6;
            else if(Tab==6&&(wasDocked&&!S.docked||wasAshore&&H.room!=Room.Market))Tab=0;
            passage=game.Resume;lastShip=S.id;wasDocked=S.docked;wasAshore=H.room==Room.Market;
            if(pending==null)return;
            // Age limits apply when the host accepts input, not when a late-rendered
            // HUD finally sees the exact station revision that the host accepted.
            bool confirmed=!changed&&pending.Occupies(H,S);
            if(!changed&&pending.aboard==H.aboard&&pending.docked==S.docked&&H.stationRevision<pending.revision&&
                requestNotice==game.NoticeId&&W.frame-pending.frame<=StationCheck.MaxAge)return;
            // A refusal can arrive behind an old snapshot. Do not reinterpret a key on that frame.
            if(!changed&&!confirmed&&(!dockRequest||pending.docked==S.docked)&&
                (requestNotice==game.NoticeId||game.RefusalFrame==W.frame))blockedFrame=W.frame;
            if(!confirmed&&previousKind>=0)kind=previousKind;
            if(!confirmed&&pending.room==Room.Market&&S.docked&&Tab==6)Tab=previousTab;
            previousKind=-1;pending=null;
        }
        bool Do(string op,int n=0,int m=0,int k=0,float x=0,float y=0){
            var o=new Order{op=op,n=n,m=m,k=k,x=x,y=y};
            if(!game.Hosting&&(op=="room"||op=="dock"||op=="use"||op=="fire"||op=="spot"||op=="special"||
                op=="focus"||op=="strike"||op=="patch"||op=="mine")){
                o.at=pending!=null&&!dockRequest?pending:new StationCheck{ship=H.ship,aboard=H.aboard,room=H.room,slot=H.slot,
                    revision=H.stationRevision,docked=S.docked,frame=W.frame};
                bool hatch=op=="use"&&(n==(int)Touch.Up||n==(int)Touch.Down);
                if(op=="room"||op=="dock"||hatch){
                    blockedFrame=-1;dockRequest=op=="dock";
                    Room next=hatch?(n==(int)Touch.Up?Room.Deck:Room.Cabin):(Room)n;
                    if(H.aboard!=0&&next==Room.Deck)next=Room.Boarding;
                    if(next==Room.Market)previousTab=Tab;
                    pending=new StationCheck{ship=H.ship,aboard=H.aboard,room=next,slot=m,
                        revision=o.at.revision+1,docked=S.docked,frame=o.at.frame};
                    requestedTarget=locked;requestNotice=game.NoticeId;pendingKey="postF:"+(++requestId);
                }
            }
            return game.Input(o);
        }
        bool CanFollow(Ship t)=>pending!=null&&!dockRequest&&blockedFrame!=W.frame&&locked==requestedTarget&&
            !S.docked&&H.aboard==0&&!H.exiled&&H.hp>0&&!S.Lost()&&S.mode!=Mode.Surrendered&&!Terms(t)&&!Prize(t);
        bool CanMark(Ship t)=>World.Enemy(S,t)&&Dist(t.p)<750&&World.Sight(S.p,t.p);
        bool Follow(string key,Ship target,bool common,float x,float y){
            if(!Pending)return false;
            if(key=="volley"||key=="spot"||key=="sidearm")return true;
            if(key!=pendingKey&&key!="primary"&&key!="use")return false;
            if(!CanFollow(target))return true;
            var room=pending.room;
            if(key=="use"){
                // Request this hatch only. Operate still checks the real touch and distance.
                if(room==Room.Cabin||room==Room.Deck)Do("use",(int)(room==Room.Cabin?Touch.Up:Touch.Down));
            }else if(room==Room.Gun||room==Room.Lookout&&!common){
                if(key=="primary")Do("fire",locked,zone,kind,x,y);
                else if(room==Room.Gun){if(previousKind<0)previousKind=kind;kind=(kind+1)%4;}
                else if(CanMark(target))Do("spot",locked);
            }
            return true;
        }
        float Dist(V point)=>V.Distance(S.p,point);
        string Range(V p)=>Dist(p).ToString("0")+" m";
        IEnumerable<Ship> Other()=>W.ships.Where(x=>x!=S&&!x.Lost()&&!x.docked).OrderBy(t=>Dist(t.p));
        IEnumerable<Ship> Targets()=>Other().Where(t=>t.Faction()!=S.Faction());
        IEnumerable<Deposit> Ore(bool includeClaimed=false)=>W.nodes.Where(n=>n.cool<=0&&(includeClaimed||!n.ClaimedByOther(S))).OrderBy(n=>Dist(n.p));
        IEnumerable<Breach> Damage()=>W.holes.Where(b=>b.ship==S.id).OrderByDescending(x=>x.open).ThenBy(b=>b.done);
        IEnumerable<Hand> Hands()=>W.people.Where(p=>!p.exiled&&(p.ship==S.id||World.On(p)==World.On(H)));
        bool BoardingTruce()=>H.aboard!=0&&W.Find(H.aboard)?.mode==Mode.Surrendered;
        bool PilotFree()=>World.Helm(H,S)&&!H.exiled&&(S.leader==0||S.order==0);
        IEnumerable<Hand> Enemies()=>S.mode==Mode.Surrendered||BoardingTruce()?Enumerable.Empty<Hand>():W.people.Where(q=>World.On(H)==World.On(q)&&q.hp>0&&W.Opposed(H,q)).OrderBy(q=>(q.x-H.x)*(q.x-H.x)+(q.z-H.z)*(q.z-H.z));
        Hand Opponent(){
            // A deliberate selection stays selected across deck changes. Never strike a stand-in.
            return Enemies().OrderBy(q=>q.id!=pick).ThenBy(q=>World.Layer(q)!=World.Layer(H)).FirstOrDefault();
        }
        bool Unattended(Breach b)=>b.worker==0&&b.done==0&&!W.people.Exists(p=>p.walk==b.id);
        // R follows list order (leaks first), not the nearest socket or Triage's safety advice.
        Breach RepairTarget(int id=0)=>Damage().FirstOrDefault(b=>(id==0||b.id==id)&&Unattended(b));
        Breach ReadyRepair()=>H.job==0&&H.walk==0&&H.hp>0&&!H.exiled&&H.aboard==0&&!S.docked&&!S.Lost()?RepairTarget():null;
        bool ReadyToPatch()=>ReadyRepair()!=null;
        bool Spent()=>W.nodes.Exists(n=>n.id==locked&&n.cool>0);
        int targetChoice;
        void SelectOre()=>targetChoice=locked=Ore().FirstOrDefault()?.id??-1;
        bool Terms(Ship t)=>H.rank==2&&t!=null&&t.mode==Mode.Surrendered&&W.CanBoard(S,t)&&W.people.Any(a=>a.ship==S.id&&a.aboard==t.id&&a.hp>0);
        bool Prize(Ship t)=>H.rank==2&&t!=null&&t.mode==Mode.Prize&&t.grantor==S.id&&!t.rescueHull;
        bool Eligible(Hand q)=>q!=null&&q.ship==S.id&&q.rank!=2&&!q.exiled&&!q.rebel&&q.hp>0;
        IEnumerable<Hand> Nominees()=>Hands().Where(Eligible).OrderByDescending(p=>p.rank).ThenBy(p=>p.bot);
        int FindPost(Room post,int start){
            int step=post==Room.Gun?2:1;
            int current=(pending?.room??H.room)==post?(pending?.slot??H.slot):-1;
            if(current>=0)start=current+step;
            for(int i=0;i<4;i++){
                int slot=(start+i*step)%(4*step);
                if(slot==current)continue;
                if(!World.CanRelieve(H,W.PostOwner(S.id,post,slot)))continue;
                return slot;
            }
            return -1;
        }
        void NextPost(Room post,int start){
            int slot=FindPost(post,start);
            if(slot>=0){Do("room",(int)post,slot);return;}
            if(!game.Hosting)blockedFrame=W.frame;
            game.Warn(post==Room.Gun?"Broadside occupied • I to choose another gun":"All other lookouts occupied");
        }
        static string Rock(Deposit n)=>(n.gold?"Gold":"Iron")+" · "+n.id;
        int Nearest()=>Targets().FirstOrDefault()?.id??Ore().FirstOrDefault()?.id??-1;
        bool Select(){
            if(H==null||S==null)return false;
            int previous=locked;bool awaiting=pending!=null;
            if(!game.Hosting)ObserveStation();
            if(H.aboard!=0&&H.aboard!=priorBoard){
                locked=H.aboard;pick=W.Captain(locked)?.id??0;Tab=0;
            }
            priorBoard=H.aboard;
            if(locked==0||locked==S.id||locked!=-1&&W.Find(locked)==null&&!W.nodes.Exists(n=>n.id==locked))locked=Nearest();
            var t=W.Find(locked);if(t!=null&&(t.Lost()||t.docked)){locked=Nearest();t=W.Find(locked);}
            // Auto-selecting a replacement is not consent to fire on it.
            if(previous>0&&previous!=locked&&H.aboard==0)confirmVolley=t!=null&&locked!=S.focus?locked:0;
            if(previous!=locked)targetChoice=0; // A later fallback can reuse a previously chosen ID.
            if(awaiting&&previous!=locked)blockedFrame=W.frame;
            if(H.exiled||H.hp<=0||S.Lost()){Tab=0;return true;}
            if(Prize(t)){
                // An officer leaving must not quietly transfer the captain's selection.
                if(priorPrize!=t.id){pick=Nominees().FirstOrDefault()?.id??0;Tab=5;}
                else if(!Eligible(W.Player(pick)))pick=0;
                priorPrize=t.id;
                return true;
            }
            if(t!=null&&t.id==priorPrize&&t.Faction()==S.Faction()&&Tab==5)Tab=0;
            priorPrize=0;
            if(pick==0||W.Player(pick)==null)pick=Opponent()?.id??Hands().FirstOrDefault(q=>q!=H)?.id??0;
            return true;
        }
        // A panel click orders the destination and operation that were painted, not
        // the ship Select() may have substituted in the meantime. Hotkeys stay contextual.
        string BoundKey(string action){
            if(action=="course")return action+":"+locked+":"+S.id+":"+(S.nav==locked?1:0);
            if(action=="board")return action+":"+locked+":"+S.id+":"+H.aboard;
            if(action.StartsWith("command:",StringComparison.Ordinal))return action+":"+locked+":"+S.id;
            return action;
        }
        // The ship carries the captain's frozen order. Each human still owns
        // their sight, ammunition, trim and trigger, even on the same broadside.
        bool LiveVolley(Ship t,bool fighting){
            if(S.focus<=0||(uint)S.aim>=Areas.Length||Pending||fighting||H.aboard!=0||H.rebel||
                H.room!=Room.Gun&&H.room!=Room.Lookout&&H.room!=Room.Helm||S.docked||
                S.mode!=Mode.Sailing&&S.mode!=Mode.Drifting||Terms(t)||Prize(t))return false;
            var rival=W.Find(S.focus);
            return World.Enemy(S,rival)&&rival.mode==Mode.Sailing&&World.Sight(S.p,rival.p);
        }
        bool Matched=>locked==S.focus&&zone==S.aim;
        string MatchKey()=>"match:"+S.id+":"+H.id+":"+H.stationRevision+":"+S.focus+":"+S.aim;
        public void Press(string key,float x=0,float y=0){
            int before=locked;
            if(string.IsNullOrEmpty(key)||!Select()||H.exiled)return;
            if(S.Lost()){
                if(S.wreck<=25&&(key=="relaunch"||key=="primary"))Do("relaunch");
                return;
            }
            if(H.hp<=0)return;
            if(!game.Hosting&&before!=0&&before!=locked&&(key=="primary"||key=="secondary"||key=="spot"||key=="volley"))return;
            // Physical Space is immediate and contextual. A button can be held while
            // Select changes rivals or a station acknowledgement changes the gun.
            if(key.StartsWith("primary:",StringComparison.Ordinal)){
                if(key!=View().primaryKey){game.Warn("Action changed • check the new selection");return;}
                key="primary";
            }
            if(key=="secondary")key=View().secondaryKey;
            var parts=key.Split(':');int n=0;if(parts.Length>1&&!int.TryParse(parts[1],out n))return;
            if(parts[0]=="course"||parts[0]=="board"||parts[0]=="command"){
                string action=parts[0]=="command"?"command:"+n:parts[0];
                if(key!=action?key!=BoundKey(action):before!=0&&before!=locked){
                    game.Warn("Target or order changed • check the new selection");return;
                }
            }
            var t=W.Find(locked);bool common=H.room==Room.Boarding||Enemies().Any();
            if(Follow(key,t,common,x,y))return;
            switch(parts[0]){
                case "tab":if(n>=0&&n<Tabs.Length)Tab=Tab==n?0:n;break;
                case "target":confirmVolley=0;locked=n;Select();if(locked==n)targetChoice=n;break;
                case "ore":SelectOre();break;
                case "mentor":if(Solo)mentorOn=!mentorOn;break;
                case "match":
                    if(Tab!=3||H.room==Room.Helm||!LiveVolley(t,common)||key!=MatchKey()){
                        game.Warn("Volley changed • check Gunnery");break;
                    }
                    confirmVolley=0;locked=targetChoice=S.focus;zone=S.aim;break;
                case "next":{
                    confirmVolley=0;
                    var ids=Targets().Select(q=>q.id).ToList();if(ids.Count==0)ids=Ore().Select(q=>q.id).ToList();
                    if(ids.Count>0)targetChoice=locked=ids[(ids.IndexOf(locked)+1)%ids.Count];break;}
                case "pick":pick=n;break;
                case "round":kind=(kind+1)%4;break;
                case "sector":zone=(zone+1)%7;break;
                case "kind":kind=Math.Max(0,Math.Min(n,3));break;
                case "area":zone=Math.Max(0,Math.Min(n,6));break;
                case "home":if(PilotFree()){if(Do("course",-1))targetChoice=locked=-1;}else game.Warn(Explain.Denied(W,H,new Order{op="course",n=-1}));break;
                case "course":
                    if(Spent())game.Warn(Explain.Recharging);
                    else Do("course",S.nav==locked?0:locked);
                    break;
                case "hold":
                    // A cached strip or Gunnery row can outlive the next snapshot.
                    if(HelmInput&&n>0)Do("focus",n,zone,World.HoldFire);
                    break;
                case "confirm":
                    if(n!=locked||confirmVolley!=n)break;
                    goto case "volley";
                case "volley":
                    if(!HelmInput)break;
                    if(confirmVolley==locked){
                        confirmVolley=0;
                        if(S.focus!=0&&!World.Enemy(S,W.Find(S.focus)))Do("focus",S.focus,zone,World.HoldFire);
                        game.Warn("Target changed • F again to order fire");break;
                    }
                    Do("focus",locked,zone,S.focus==locked?World.HoldFire:0);break;
                case "primary":
                    if(S.mode==Mode.Surrendered){Tab=5;break;}
                    if(S.docked){if(H.room!=Room.Market)Do("room",5);Tab=6;break;}
                    if(Terms(t)||Prize(t)||BoardingTruce()){Tab=5;break;}
                    if(common&&H.room!=Room.Gun){Attack(H.room==Room.Lookout&&World.Armed(H,Opponent()));break;}
                    if(H.room==Room.Helm&&t!=null&&S.Faction()==t.Faction()){Tab=5;break;}
                    if(H.room==Room.Helm){if(t!=null)Do("special",locked,zone,4,x,y);else if(H.mine!=0)Do("mine",locked);else if(locked==-1)Do("dock");else if(Spent())SelectOre();else Do("mine",locked);}
                    else if(H.room==Room.Gun||H.room==Room.Lookout)Do("fire",locked,zone,kind,x,y);
                    else if(H.room!=Room.Market){if(ReadyToPatch())Repair(0);else Tab=Tab==4?0:4;}break;
                case "use":{
                    var nearest=W.Nearby(H,S);
                    if(nearest.type==Touch.Vendor)Tab=6;
                    else if(nearest.type!=Touch.None)Do("use",(int)nearest.type,nearest.slot,nearest.type==Touch.Unmount?(int)H.room:0);
                    break;}
                case "terms":Tab=5;break;
                case "sword":Attack(false);break;
                case "sidearm":Attack(true);break;
                case "board":if(H.aboard!=0)Do("return");else Do("board",locked);break;
                case "helm":Do("room",(int)Room.Helm);break;
                case "cabin":Do("room",0);break;
                case "deck":Do("room",2);break;
                case "belly":Do("room",7);break;
                case "market":if(Do("room",5)&&S.docked)Tab=6;break;
                case "gun":{
                    int side=t!=null&&V.Dot(t.p-S.p,S.Right())>0?1:0;
                    if(parts.Length>1)Do("room",3,n);
                    else NextPost(Room.Gun,side);break;}
                case "look":
                    if(parts.Length>1)Do("room",4,n);
                    else NextPost(Room.Lookout,0);break;
                case "repair":Repair(n);break;
                case "spot":case "mine":case "accept":case "execute":Do(key,locked);break;
                case "appoint":
                    // Drawn actions bind both IDs; a delayed pointer-up is not fresh consent.
                    if(!Prize(t)||!Eligible(W.Player(pick))||parts.Length!=1&&key!="appoint:"+pick+":"+locked){
                        game.Warn("Crew or prize changed • select a captain again");break;
                    }
                    Do("appoint",locked,pick);break;
                case "command":Do("command",n,locked==n?S.id:locked);break;
                case "release":Do("command",n,0);break;
                case "buy":case "quest":Do(parts[0],n);break;
                case "dock":if(Do("dock")&&game.Hosting)Tab=S.docked?6:0;break;
                case "brake":case "assist":case "mutiny":case "yield":case "break":case "flare":Do(key);break;
            }
        }
        void Attack(bool gun){
            var p=Opponent();
            if(p==null){game.Warn("No hostile pirate aboard");return;}
            if(World.Layer(p)!=World.Layer(H)){game.AttackHint(p.id,"Target on another deck • 2 below / 3 above");return;}
            if(gun&&!World.Armed(H,p)){game.AttackHint(p.id,"Sidearms require officer rank or a boarder in sight");return;}
            if(!gun&&V.Distance(W.Position(p),W.Position(H))>4.8f){game.AttackHint(p.id,"Close to 4.8 m for the cutlass");return;}
            if(Do("strike",p.id,0,gun?1:0))pick=p.id;
        }
        void Repair(int id){
            if(H.job!=0||H.walk!=0){game.Warn("Finish deploying or move to interrupt");return;}
            var b=RepairTarget(id);
            if(b==null){game.Warn("No unattended damage");return;}
            Do("patch",b.id,1);
        }
        static string Clock(float seconds)=>seconds<=0?"Ready":
            (Max(1,Ceiling(seconds*10-.0001f))*.1f).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" s";
        string Readiness(Readout r){
            if(S.docked)return "Docked";
            if(S.mode==Mode.Surrendered||BoardingTruce())return "Stand down";
            // Sidearms recover with the hand. Batteries wait for both hand and mount.
            float wait=r.duel!=""?H.delay:W.PostDelay(S,H);
            r.cooling=game.WeaponPending||wait>0;
            // An unconfirmed shot may keep a post busy but never clears its known cooldown.
            if(game.WeaponPending&&wait<=0)return "Pending";
            if(r.duel!="")return Clock(wait);
            if(wait<=0&&W.AtShotLimit&&(r.sightWarning==Explain.FireLimit||World.Helm(H,S)&&World.Enemy(S,W.Find(locked)))){
                r.cooling=true;return Explain.FireLimit;
            }
            if(H.room==Room.Helm)return "Lance "+Clock(wait);
            if(H.room==Room.Gun||H.room==Room.Lookout||wait>0)return Clock(wait);
            return "On foot";
        }
        public Readout View(){
            if(!Select())return null;
            var t=W.Find(locked);var node=W.nodes.Find(k=>k.id==locked);
            var loc=t?.p??node?.p??Orbit.Port();var d=loc-S.p;var wind=Orbit.Wind(S.p,W.Time());
            var r=new Readout{locked=locked,tab=Tab,ship=S.id,room=(int)H.room,rank=H.rank,pick=pick,kind=kind,zone=zone,leaks=W.Leaks(S),
                mount=H.room==Room.Gun?World.Muzzle(S.design,H.slot):World.Seat(H.room,H.slot),
                kindName=Weapons[kind],zoneName=Areas[zone],rankName=Ranks[H.rank],roomName=Rooms[(int)H.room],speed=S.v.Length(),hpMax=H.MaxHealth(),tankMax=H.TankSize(),
                label=Callsigns.Vessel(S),heading=Tabs[Tab],moon=Orbit.Moon(W.Time()),point=loc,aimPoint=t!=null?World.Aim(t,zone):loc,port=Orbit.Port(),distance=d.Length(),height=loc.Length()-S.p.Length(),
                bearing=Atan2(V.Dot(d,S.Right()),V.Dot(d,S.f))*57.29578f,altitude=S.p.Length()-Orbit.Earth,sail=W.Rigging(S),
                wind=wind,windX=V.Dot(wind,S.Right()),windZ=V.Dot(wind,S.f),target=Callsigns.Vessel(t)??(node!=null?Rock(node):"Anchorage"),
                primary="Storm lance",secondary="Order volley",secondaryKey="volley",warning="",tip="W / S throttle   ·   A / D steer   ·   Q / E descend / climb"};
            if(H.room==Room.Cabin)r.lamps=CabinLamp.Bank(W,W.Find(World.On(H))??S);
            r.targetChoice=targetChoice;
            if(t!=null)r.aimLocal=World.Local(t,r.aimPoint-loc);
            // A vertical ray has no azimuth. Quantise once, before the .NET/JS split.
            float side=V.Dot(d,S.Right()),along=V.Dot(d,S.f);
            int degrees=(int)Math.Floor(Math.Abs((double)r.bearing)+.5);
            r.bearingLabel=side*side+along*along<.0001f
                ?(r.distance<.01f?"Here":r.height<0?"Below":"Above")
                :(Abs(side)<.001f?(along<0?"Astern":"Ahead"):side<0?"Port":"Starboard")+" "+degrees+"°";
            if(H.room==Room.Gun)r.roomName=(H.slot%2==0?"Port ":"Starboard ")+(1+H.slot/2);
            if(H.room==Room.Lookout)r.roomName=Posts[H.slot]+" watch";
            r.details=t!=null?Modes[(int)t.mode]+" · "+Ceiling(t.hull)+"% hull":node!=null?(node.cool>0?Ceiling(node.cool)+" s recharge":node.ClaimedByOther(S)?"Claimed · other crew":node.owner==S.id?"Our crew cutting":node.duration+" s · "+node.worth+" cr"):S.combat>0?"Lockout · "+Ceiling(S.combat)+" s":"Neutral port";
            r.spent=node!=null&&node.cool>0;
            r.canPilot=PilotFree()&&!r.spent&&(S.nav==locked||W.Destination(S,locked,out _,out _));
            if(r.canPilot)r.courseKey=BoundKey("course");
            if(!r.canPilot)r.pilotHint=r.spent?"Recharging":S.docked?"Docked":S.mode!=Mode.Sailing?"Unavailable":
                !World.Helm(H,S)?"Helm only":S.order!=0&&S.leader!=0?"Flagship orders":"No route";
            if(locked==-1&&S.combat<=0&&r.distance>99&&r.distance<99.5f)r.details="Outside 99 m";
            r.invalidHold=!W.SettlementReady(S,out _,out _);
            Context(r,t,node);
            if(r.recovering){log.Observe(W,S,H);return r;}
            Telemetry(r,t);r.readiness=Readiness(r);Advice(r,t);
            if(!S.docked&&H.rank==2&&(locked==-1||Tab==6&&V.Distance(S.p,Orbit.Port())<=99)){
                string gate=W.DockBlock(H,S);
                if(gate!=""&&r.primary=="Dock")r.primary="Dock info";
                if(r.warning==""&&gate!=""&&(S.combat>0||V.Distance(S.p,Orbit.Port())<=99))r.warning=gate;
            }
            if(r.invalidHold&&(S.docked||r.primary=="Dock"))r.advice="Payout deferred • cargo and contracts kept";
            if(Pending&&!S.docked&&S.mode!=Mode.Surrendered){
                r.readiness="Pending";
                r.secondaryKey=pendingKey;r.primary=r.secondary="Await station";r.useLabel="";r.tip="Awaiting station confirmation";
                if(CanFollow(t)){
                    if(pending.room==Room.Cabin||pending.room==Room.Deck)r.useLabel=pending.room==Room.Cabin?"Climb to deck":"Go below";
                    if(pending.room==Room.Gun){r.primary=Weapons[kind];r.secondary="Next round";}
                    if(pending.room==Room.Lookout&&!Enemies().Any()){r.primary="Point defence";if(CanMark(t))r.secondary="Mark target";}
                }
            }
            // Include the displayed verb and exact firing solution, not a frame number:
            // ordinary motion and reload ticks must not cancel a deliberate press.
            r.primaryKey=$"primary:{S.id}:{H.id}:{H.stationRevision}:{(int)H.room}:{H.slot}:{locked}:{zone}:{kind}:{r.foe}:{(Pending?pendingKey:"")}:{r.primary}";
            RepairGuide(r,t);Fill(r,t);return r;
        }
        void RepairGuide(Readout r,Ship t){
            if(Pending||H.walk!=0||H.job!=0||H.aboard!=0||S.docked||S.mode==Mode.Surrendered||
                H.room!=Room.Cabin&&H.room!=Room.Deck&&H.room!=Room.Underbelly||Terms(t)||Prize(t))return;
            if(!W.holes.Exists(b=>b.ship==S.id))return;
            if(Tab==4&&r.foe==0&&r.triage!="")r.advice=r.triage;
            var route=RepairTarget();
            var touch=W.Nearby(H,S);
            var here=touch.type==Touch.Patch?W.holes.Find(b=>b.id==touch.slot):null;
            if(here==null&&(route==null||r.foe!=0))return;
            if(here!=null)r.useLabel=(H.room==Room.Cabin?"Seal ":"Patch ")+Triage.Label(W,here)+" here";
            string local=r.useLabel==""?"WASD move":"E "+r.useLabel;
            r.tip=local+(route==null?" · Crew en route":route==here?" · R routes here too":" · R route "+Triage.Label(W,route));
            if(r.tip.Length<=58)r.tip+=route==null?" · H repairs":" · H choose";
        }
        string Deadline(Ship ship)=>Ceiling(Max(0,ship.termsUntil-W.frame)/30f)+" s";
        void Context(Readout r,Ship t,Deposit n){
            if(H.exiled||S.Lost()||H.hp<=0){
                r.recovering=true;r.canPilot=false;r.primary=r.secondary=r.secondaryKey=r.pilotHint="";
                if(H.exiled){r.warning="Rescue skiff • "+Ceiling(Max(0,H.respawn))+" s";r.tip="A fresh vessel awaits the surviving crew";}
                else if(S.Lost()){r.warning=Modes[(int)S.mode]+" • ship lost";r.tip="Your crew and upgrades stay together";}
                else if(S.mode==Mode.Surrendered){r.warning="Colours struck • "+Deadline(S);r.tip="Medbay on hold • awaiting boarding terms";}
                else{r.warning="Medbay · "+Ceiling(Max(0,H.respawn))+" s";r.tip="Recovering below deck • automatic return";}
                return;
            }
            if(S.mode==Mode.Surrendered){r.warning="Colours struck • "+Deadline(S);r.tip="The boarding captain must decide";r.primary="Review crew";r.secondary="Crew";r.secondaryKey="terms";return;}
            if(H.Outside())r.warning="EVA · "+Ceiling(H.tank)+" s • 2 to refill";
            else if(S.mode!=Mode.Sailing)r.warning=Modes[(int)S.mode]+" • check repairs";
            else if(r.leaks>0)r.warning=r.leaks+" air leak"+(r.leaks>1?"s":"")+(Damage().Any(b=>b.open&&Unattended(b))?" • R to repair":" • sealing");
            else if(H.rebel)r.warning="Mutiny • captain hostile";
            else if(S.deserter)r.warning="Deserter • −20% until victory";
            else if(H.mine!=0)r.warning="Extracting • stay within 54 m";
            if(H.room==Room.Gun){r.primary=Weapons[kind];r.secondary="Next round";r.secondaryKey="round";r.tip="X ammunition   ·   Z aim zone   ·   Click gun bracket to fire";}
            else if(H.room==Room.Lookout){
                bool mark=CanMark(t);
                r.primary="Point defence";r.secondary=mark?"Mark target":"Chart";r.secondaryKey=mark?"spot":"tab:1";
                r.tip=(mark?"F mark":"F chart")+"   ·   L intercept   ·   Space fire within 110 m";
            }
            else if(H.room==Room.Market){r.primary="Trade";r.secondary="Return";r.secondaryKey="helm";r.tip="WASD • walk to a merchant, then choose an item";}
            else if(H.room!=Room.Helm){
                r.primary=ReadyToPatch()?"Route (R)":"Repairs";r.secondary="Refill suit";r.secondaryKey="cabin";
                r.tip="WASD move   ·   H repairs   ·   2 refill suit";
            }
            else if(r.spent){r.primary=H.mine!=0?"Stop mining":"Next ore";r.secondary="Chart";r.secondaryKey="tab:1";r.tip="Deposit recharging   ·   N nearest ore   ·   P return to port";}
            else if(t==null){r.primary=H.mine!=0?"Stop mining":n==null?"Dock":n.ClaimedByOther(S)?"Claim info":"Mine";r.secondary=S.nav==locked?"Stop course":"Set course";r.secondaryKey="course";}
            else if(S.Faction()==t.Faction()){
                r.primary="Fleet orders";r.secondary="Next rival";r.secondaryKey="next";r.tip="J crew and orders   ·   T find a rival";
            }
            if(r.secondaryKey=="volley"){
                if(S.focus==locked){r.secondary="Hold fire";r.secondaryKey="hold:"+locked;}
                else if(t?.mode!=Mode.Sailing){r.secondary="Chart";r.secondaryKey="tab:1";}
                else if(confirmVolley==locked){r.secondary="Confirm target";r.secondaryKey="confirm:"+locked;}
                else if(S.focus!=0)r.secondary="Switch target";
            }
            if(r.secondaryKey=="course"&&!r.canPilot){r.secondary="Chart";r.secondaryKey="tab:1";}
            if(H.room==Room.Helm&&H.mine==0&&n!=null&&n.ClaimedByOther(S))r.tip="Claimed by another crew   ·   N available deposit   ·   P return to port";
            if(S.leader!=0&&S.order!=0&&H.room==Room.Helm&&r.warning=="")r.warning="Under flagship orders • J for crew";
            if(H.aboard==0&&t!=null&&t.Faction()!=S.Faction()&&t.mode==Mode.Drifting&&S.mode==Mode.Sailing){
                r.tip=W.CanBoard(S,t)?"B board   ·   Disable the captain or take their surrender":"Enter to close on disabled target   ·   B board within 64 m";
                if(H.room==Room.Helm&&W.CanBoard(S,t)){r.secondary="Board";r.secondaryKey="board";}
            }
            if(H.aboard!=0||Enemies().Any()){
                r.warning=H.aboard==0?"Hostile aboard":H.Outside()?"Boarding • "+Ceiling(H.tank)+" s":"Boarding • lower deck";
                if(H.room!=Room.Gun){
                    bool armed=World.Armed(H,Opponent());
                    r.primary=armed&&H.room==Room.Lookout?"Repel boarder":"Cutlass";
                    r.secondary=armed?"Sidearm":"Crew";r.secondaryKey=r.secondary=="Crew"?"terms":"sidearm";
                }
                r.tip="2 below   ·   3 above   ·   J choose target"+(H.aboard==0?"":"   ·   B return");
            }

            if(BoardingTruce()&&!Terms(t)){
                r.warning="Enemy surrendered • "+Deadline(W.Find(H.aboard));
                r.tip="Cease fire   ·   Your captain decides   ·   B return";
                r.primary="Review crew";r.secondary="Withdraw";r.secondaryKey="board";
            }
            if(Terms(t)||Prize(t)){
                bool prize=Prize(t);r.primary=prize?"Assign captain":"Review terms";
                r.warning=prize?"Prize secured":"Enemy surrendered • "+Deadline(t);r.secondary="Crew";r.secondaryKey="terms";
                r.tip=prize?"J select a living crewmate to take command":W.RequiredBerths(S,t)>12?
                    "Too few berths  ·  Space to review  ·  B to withdraw":"Space to review   ·   Accept the crew or claim the bounty";
            }
            if(S.docked){
                bool awaiting=S.cargo!=0||S.gold!=0||H.contract!=0&&H.progress>0;
                r.warning=r.invalidHold?World.ServiceOnly:awaiting?"Anchorage • redock to collect":"Anchorage • serviced";
                r.primary=H.room==Room.Market?"Trade":"Market";
                r.tip=H.room!=Room.Market?"G enter market":H.z<2?"W toward the stalls":"A / D across the stalls";
                if(H.rank==2){r.tip+="   ·   O undock";r.secondary="Cast off";r.secondaryKey="dock";}
                else {r.secondary="Crew";r.secondaryKey="tab:5";}
            }
            if(H.job!=0){var b=W.holes.Find(x=>x.id==H.job);if(b!=null)r.warning="Deploying · "+Clock((b.install-W.frame)*World.Dt)+" • hold still";}
            else if(H.walk!=0)r.warning="Routing to breach • move to cancel";
        }
    }
}
