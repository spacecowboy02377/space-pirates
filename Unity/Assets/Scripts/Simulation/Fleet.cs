using System;
using System.Collections.Generic;
using System.Linq;
using static Solar.Orbit;
namespace Solar {
    public enum Area { Bow, Hull, Stern, Keel, Drive, ForeSail, AftSail }
    public enum Room { Cabin, Helm, Deck, Gun, Lookout, Market, Boarding, Underbelly }
    public enum Mode { Sailing, Drifting, Surrendered, Split, Suffocated, Prize }
    [Serializable] public sealed class Ship {
        public int nav,aim=1;
        // Absolute world frames on this hull: eight batteries, then four lookout repeaters.
        public int[] postReady=new int[12];
        [NonSerialized] public int volley,awake,planned,claimUntil;
        [NonSerialized] public bool caretaker;
        // The remote factor must distinguish a paid deserter from a fresh rescue.
        public bool settled;
        [NonSerialized] public float patrol;
        public int grantor,termsUntil;
        public bool rescueHull;
        public int id,design,leader,order,focus,cargo,gold,ammo=70,flares=6,level,plates,rig,claims,lastHit;
        public string name;
        public V p,f,v;
        public float throttle,pitch,yaw,air=100,pressure=100,hull=100,combat,special,shield,rearm,spot,protection,wreck,scuttle;
        public bool docked,crawl,deserter,ai,hold;
        public Mode mode;
        public V Up()=>p.Unit();
        public V Right()=>V.Cross(Up(),f).Unit();
        public V At(float x,float y,float z)=>p+Right()*x+Up()*y+f*z;
        public bool Lost()=>mode==Mode.Split || mode==Mode.Suffocated;
        public int Faction()=>leader==0?id:leader;
        public float Power()=>deserter?.8f:1;
        public float Cruise()=>design==2?44:design==5?48:design==10?38:41;
    }
    [Serializable] public sealed class Hand {
        public int id,ship,rank,slot,aboard,credits=250,kit,blade,gun,contract,progress,kills;
        public int stationRevision;
        public string name;
        public Room room;
        public float hp,tank=30,x,z,delay,respawn,deploy;
        public int job,mine,walk;
        [NonSerialized] public int rescue,rescueRank,reservedUntil;
        [NonSerialized] public bool recycle,wasDeserter;
        [NonSerialized] public int until;
        [NonSerialized] public V axes;
        [NonSerialized] internal (int hull,Room room,int revision,float x,float z) footing;
        // Peers can account for returning sailors, but never see the ticket or expiration clock.
        public bool rebel,bot,exiled,relief;
        public bool HoldsBerth()=>!bot||relief;
        internal void Reserve(int deadline){
            reservedUntil=deadline;relief=deadline>0;
            if(!relief&&bot)rebel=false; // Ticket expired; this is now an ordinary hired hand.
        }
        [NonSerialized] public int decision;
        public float MaxHealth()=>rank==2?240:rank==1?160:120;
        public bool Outside()=>room==Room.Deck||room==Room.Underbelly||room==Room.Boarding;
        public float TankSize()=>30+kit*5;
        public void Promote(int to){float fraction=hp/MaxHealth();rank=to;hp=fraction*MaxHealth();}
    }
    [Serializable] public sealed partial class World {
        public const float Dt=1f/30;
        public int frame;
        public List<Ship> ships=new List<Ship>();
        public List<Hand> people=new List<Hand>();
        public float Time()=>frame*Dt;
        public Ship Find(int id)=>ships.Find(s=>s.id==id);
        public Hand Player(int id)=>people.Find(h=>h.id==id);
        public Hand Captain(int ship)=>people.Find(h=>h.ship==ship && h.rank==2);
        public int Count(int ship)=>people.Count(h=>h.ship==ship&&!h.exiled);
        private int serial, bots;
        public Ship Launch(int player,string name,int design,int crew=4,bool ai=false){
            if(Player(player)!=null||!(design==2||design==5||design==10||design==24))return null;
            if(!HasFreeHull()&&(ai||player<=0||!ReleaseIdleHull()))return null;
            var s=new Ship{id=++serial,design=design,name=Name(design),p=Point(0,Radius,(ships.Count%2==0?1:-1)*.042f*((ships.Count+1)/2)),f=new V(0,0,1),ai=ai};
            ships.Add(s);var captain=Add(s,player,name,2,Room.Helm);captain.z=-10;
            for(int i=1;i<Math.Min(12,Math.Max(3,crew));i++){
                int id=--bots;var h=Add(s,id,new[]{"Vale","Latch","Cinder","Finch","Brass","Kit","Mara","Pike","Hex","Sal","Sable"}[i-1],i<=2?1:0,i==1?Room.Gun:Room.Cabin);h.slot=i-1;h.x=i==1?Seat(Room.Gun,0).x:(i%2==1?-1:1)*2;h.z=i==1?10:6-i*1.2f;
            }
            return s;
        }
        private Hand Add(Ship s,int id,string name,int rank,Room room){var h=new Hand{id=id,name=name,rank=rank,ship=s.id,room=room,bot=id<0};h.hp=h.MaxHealth();people.Add(h);return h;}
        public Hand Enlist(int id,string name,int ship){
            // The welcome packet precedes the first tick. Account for the berth's health first.
            Hand SignedOn(Hand sailor){StandClear(sailor,joining:true);return sailor;}
            var s=Find(ship);if(s==null||s.Lost()||s.ai||s.mode==Mode.Surrendered||s.mode==Mode.Prize||id<=0||Player(id)!=null)return null;
            var h=people.Where(x=>x.ship==ship&&x.bot&&x.rank!=2&&!x.rebel&&!x.exiled&&x.aboard==0&&!x.relief)
                .OrderByDescending(x=>x.hp>0).ThenByDescending(x=>x.rank).FirstOrDefault();
            if(h==null)return Count(ship)<12?SignedOn(Add(s,id,name,0,Room.Cabin)):null;
            // Replace a berth, not a person's wallet, loadout, or disconnected session identity.
            StopJob(h);people.Remove(h);var recruit=Add(s,id,name,h.rank,Room.Cabin);
            recruit.hp=h.hp;recruit.respawn=h.respawn;recruit.delay=h.delay;
            return SignedOn(recruit);
        }
        public void Step(){
            frame++;if(automated&&frame%6==0)Watches();Motion();Ballistics();LifeSupport();Extract();
            // LifeSupport subtracts float seconds. Snap only the final whole tick so a
            // few microseconds of round-off never give relief a one-tick advantage.
            foreach(var hand in people)if(hand.delay>Dt&&hand.delay<Dt+.00001f)hand.delay=Dt;
            for(int i=ships.Count-1;i>=0;i--){
                var s=ships[i];
                if(s.Lost()){
                    s.wreck=Math.Max(0,s.wreck-Dt);
                    if(s.wreck<=0&&!people.Exists(p=>p.ship==s.id))ships.RemoveAt(i);
                    continue;
                }
                if(s.mode==Mode.Surrendered)CheckTerms(s);
                if(s.mode==Mode.Sailing&&Count(s.id)<3)Refill(s);
            }
            if(automated&&raiders&&frame%30==0)ReinforceRaid();
            foreach(var h in people)if(!h.bot)StandClear(h);
            foreach(var h in people)if(WaitingAtHatch(h))StandClear(h);
        }
    }
}
