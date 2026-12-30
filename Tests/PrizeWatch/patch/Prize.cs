using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;
namespace Solar {
    public sealed partial class World {
        public static int On(Hand h)=>h.aboard==0?h.ship:h.aboard;
        // The bridge and the four watch turrets cover the weather deck, not the pressurised cabin.
        public static int Layer(Hand h)=>h.room==Room.Cabin||h.room==Room.Gun?0:h.room==Room.Underbelly?2:h.room==Room.Market?3:1;
        public bool Opposed(Hand a,Hand b){
            if(a.ship==b.ship)return a.rebel!=b.rebel;
            var left=Find(a.ship);var right=Find(b.ship);
            return left!=null&&right!=null&&left.Faction()!=right.Faction();
        }
        void Surrender(Ship t,string text){
            t.mode=Mode.Surrendered;t.termsUntil=frame+30*30;t.throttle=0;t.focus=t.nav=0;
            Say(t,"alarm",text);
        }
        void CheckTerms(Ship t){
            if(frame<t.termsUntil&&people.Exists(p=>p.aboard==t.id&&p.hp>0&&!p.exiled&&CanBoard(Find(p.ship),t)))return;
            foreach(var p in people)if(p.aboard==t.id)Return(p);
            t.termsUntil=0;t.mode=Loss(t,Area.Drive)>=38||t.hull<18?Mode.Drifting:Mode.Sailing;
            var cap=Captain(t.id);if(cap!=null){cap.decision=0;if(cap.bot&&cap.Outside())Return(cap);}
            Say(t,"click","Terms lapsed • boarding party withdrawn");
        }
        public bool CanBoard(Ship from,Ship other){
            return from!=null&&Enemy(from,other)&&from.mode==Mode.Sailing&&!from.docked&&V.Distance(from.p,other.p)<64&&
                (other.mode==Mode.Drifting||other.mode==Mode.Surrendered);
        }
        partial void PartyOrder(Hand h,Ship s,Order o,ref bool accepted){
            if(s.Lost())return;
            // Fleet management stays available in port; boarding, strikes and settlements do not.
            bool fleet=o.op=="appoint"||o.op=="command"||o.op=="release"||o.op=="break";
            if(s.docked&&!fleet)return;
            var t=Find(o.n);
            if(o.op=="board"&&h.aboard==0&&CanBoard(s,t)){
                StopJob(h);h.axes=default;h.walk=0;h.aboard=t.id;h.room=Room.Boarding;h.x=0;h.z=4;
                if(h.rank==2){s.throttle=0;s.nav=0;}
                s.protection=0;s.combat=t.combat=32;Say(t,"alarm",h.name+" boarded "+t.name);accepted=true;
            }
            if(o.op=="return"&&h.aboard!=0){Return(h);accepted=true;}
            if(o.op=="strike"&&s.mode!=Mode.Surrendered)accepted=Strike(h,Player(o.n),o.k==1);
            if(o.op=="mutiny"&&h.rank<2&&h.aboard==0&&!h.rebel&&s.mode!=Mode.Surrendered){
                h.rebel=true;s.combat=32;Say(s,"alarm",h.name+" has raised the red flag • mutiny");accepted=true;
            }
            if(h.rank!=2||s.mode==Mode.Surrendered)return;
            if(o.op=="yield"&&s.mode==Mode.Drifting&&people.Exists(x=>x.aboard==s.id&&x.hp>0)){
                Surrender(s,s.name+" offers surrender");accepted=true;
            }
            if((o.op=="accept"||o.op=="execute")&&t!=null&&t.mode==Mode.Surrendered&&CanBoard(s,t)&&people.Exists(p=>p.ship==s.id&&p.aboard==t.id&&p.hp>0)){
                accepted=Capture(s,t,o.op=="accept");
                if(accepted)s.combat=32;
            }
            if(o.op=="appoint"&&t!=null&&t.mode==Mode.Prize&&t.grantor==s.id&&t.Faction()==s.Faction()){
                if(t.rescueHull)return;
                var pick=Player(o.m);if(pick==null||pick.exiled||pick.ship!=s.id||pick.rank==2||pick.hp<=0||pick.rebel)return;
                StopJob(pick);pick.ship=t.id;pick.Promote(2);Return(pick);
                // A prize whose captain is named in port cannot follow a docked flagship.
                t.mode=Mode.Sailing;t.leader=s.Faction();t.grantor=0;t.order=t.nav=s.docked?0:s.id;t.ai=pick.bot;t.caretaker=false;t.lastHit=0;
                Refill(s);Refill(t);Say(t,"dock",pick.name+" takes command under "+h.name);accepted=true;
            }
            if(o.op=="command"&&t!=null&&t.leader==s.id&&t.mode==Mode.Sailing&&(o.m==0?t.order!=0:Destination(t,o.m,out _,out _))){
                t.order=t.nav=o.m;t.throttle=0;var officer=Captain(t.id);if(officer!=null)officer.axes=default;
                Say(t,"click",o.m==0?"Helm released • still in fleet":"Flagship orders received");accepted=true;
            }
            if(o.op=="break"&&s.leader!=0&&s.mode==Mode.Sailing){
                s.order=s.nav=s.leader=0;s.deserter=true;
                foreach(var u in ships)if(u.grantor==s.id)u.leader=s.id;
                Say(s,"alarm","Deserter • minus 20% power until victory");accepted=true;
            }
        }
        void Return(Hand h){h.stationRevision++;h.aboard=0;h.walk=0;h.room=h.rank==2?Room.Helm:Room.Cabin;h.x=0;h.z=h.rank==2?-10:0;h.axes=default;h.until=h.decision=0;}
        void Refill(Ship s){
            while(Count(s.id)<3){int id=--bots;int rank=people.Count(p=>p.ship==s.id&&p.rank==1)<2?1:0;Add(s,id,"Salvager "+(-id),rank,Room.Cabin);}
        }
        // Weapon access only. Opposed checks fleet allegiance before a strike can land.
        public static bool Armed(Hand a,Hand b)=>a!=null&&(a.rank>0||
            a.room==Room.Lookout&&a.aboard==0&&b!=null&&b.ship!=a.ship&&b.aboard!=0&&b.aboard==a.ship&&Layer(a)==Layer(b));
        public bool Strike(Hand a,Hand b,bool gun){
            if(b==null||b.hp<=0||a.hp<=0||a.delay>0||On(a)!=On(b)||Layer(a)!=Layer(b)||!Opposed(a,b)||Find(On(a))?.mode==Mode.Surrendered)return false;
            var s=Find(a.ship);var t=Find(b.ship);if(s==null||t==null||s.Lost()||t.Lost()||s.docked||t.docked)return false;
            if(gun&&!Armed(a,b))return false;
            float dx=b.x-a.x,dz=b.z-a.z;float reach=gun?35:4.8f;if(dx*dx+dz*dz>reach*reach)return false;
            float points=(gun?32:43)*(1+(gun?a.gun:a.blade)*.14f)*(a.rank==2?1.55f:1)*s.Power();
            b.hp=Max(0,b.hp-points);a.delay=gun?.68f:.82f;s.combat=t.combat=32;
            Say(Find(On(a)),gun?"bullet":"cutlass",a.name+" hit "+b.name,a.id,Position(b),b.id);
            if(b.hp<=0)Fallen(b,a);return true;
        }
        partial void Fallen(Hand victim,Hand attacker){
            var s=Find(victim.ship);StopJob(victim);victim.walk=0;victim.respawn=11;
            if(attacker!=null){
                attacker.kills++;
                if(victim.rank==2&&attacker.ship==victim.ship&&attacker.rebel){
                    victim.Promote(0);attacker.Promote(2);foreach(var p in people)if(p.ship==s.id)p.rebel=false;
                    Return(attacker);s.caretaker=false;s.ai=attacker.bot;Say(s,"alarm",attacker.name+" seized the helm");
                }else if(victim.rank==2&&attacker.aboard==s.id){Surrender(s,"Defenders yield • captain down");}
            }
            victim.rebel=false;Return(victim);Say(s,"hurt",victim.name+" down");
        }
        partial void RespawnTick(Hand p){
            if(p.respawn>0)p.respawn-=Dt;
            var s=Find(p.ship);if(p.respawn>0||s==null)return;
            if(p.exiled){Rescue(p,s);return;}
            if(s.Lost()||s.mode==Mode.Surrendered)return;
            p.hp=p.MaxHealth();p.tank=p.TankSize();Return(p);
        }
        // One reservation per defeated crew rather than per exiled hand or per mutable prize ID.
        bool HasFreeHull(){
            if(ships.Count>=12)return false;
            if(!people.Exists(q=>q.exiled))return true;
            int queued=people.Where(q=>q.exiled&&!q.recycle).Select(q=>q.rescue).Distinct().Count();
            return ships.Count+queued<12;
        }
        void Rescue(Hand p,Ship prize){
            var lost=people.Where(x=>x.exiled&&x.rescue==p.rescue).OrderBy(x=>x.bot).ThenByDescending(x=>x.rescueRank).ToArray();
            if(lost.Length==0)return;
            if(p.recycle&&(!prize.rescueHull||Count(prize.id)!=0)||!p.recycle&&ships.Count>=12)return;
            var next=new Ship{id=++serial,p=Orbit.Point(.1f),design=prize.design,name=prize.name,protection=12,deserter=p.wasDeserter,ai=lost[0].bot,caretaker=lost[0].bot};
            next.f=new V(0,0,1).Plane(next.Up()).Unit();
            if(p.recycle){
                holes.RemoveAll(b=>b.ship==prize.id);ships[ships.IndexOf(prize)]=next;
                foreach(var other in people)if(other.ship==prize.id)other.ship=next.id;
            }else ships.Add(next);
            int officers=0;
            foreach(var h in lost){
                h.ship=next.id;h.rank=h==lost[0]?2:h.rescueRank>0&&officers++<2?1:0;h.rescueRank=h.rescue=0;
                h.hp=h.MaxHealth();h.tank=h.TankSize();h.exiled=h.recycle=h.wasDeserter=false;h.respawn=h.delay=0;Return(h);
            }
            Say(next,"dock","Rescue skiff • crew recommissioned");
        }
        bool Reward(Ship winner,Ship victim,bool boarded){
            if(winner==null||winner==victim||winner.Lost()||winner.Faction()==victim.Faction()||Count(victim.id)==0)return false;
            // A re-crewed rival counts as a victory, but a hull only pays its bounty once.
            winner.deserter=false;
            bool first=!victim.settled;victim.settled=true;
            if(first)winner.claims++;
            if(first&&boarded){
                foreach(var h in people)if(!h.exiled&&h.ship==winner.id&&h.contract==3)h.progress++;
            }
            int divisor=boarded?1:4;
            winner.cargo+=(victim.cargo+(first?105:0))/divisor;winner.gold+=victim.gold/divisor;
            victim.cargo=victim.gold=0;
            Say(winner,"ore",(boarded?"Captured ":"Salvaged ")+victim.name);return first;
        }
        partial void OnLoss(Ship s){
            Reward(Find(s.lastHit),s,false);s.lastHit=s.termsUntil=0;
            foreach(var h in people)if(h.aboard==s.id||h.ship==s.id){StopJob(h);Return(h);}
            foreach(var t in ships){
                if(t.grantor==s.id&&t.leader!=s.id)t.grantor=t.leader;
                if(t.leader!=s.id)continue;
                t.leader=t.order=t.nav=0;
                if(t.mode!=Mode.Prize)continue;
                var surviving=Find(t.grantor);
                if(surviving!=null&&!surviving.Lost()){t.leader=surviving.Faction();continue;}
                t.grantor=t.lastHit=0;t.mode=Mode.Drifting;t.air=0;
            }
            holes.RemoveAll(b=>b.ship==s.id);
        }
        // A caretaker skipper cannot be dismissed, even if the entire boarding party is AI.
        public int RequiredBerths(Ship s,Ship t)=>people.Count(p=>!p.exiled&&
            (p.ship==s.id&&(p.rank==2||p.HoldsBerth())||p.ship==t.id&&p.HoldsBerth()));
        bool Capture(Ship s,Ship t,bool accept){
            // No human is silently ejected to make room; hired hands relinquish berths first.
            var survivors=people.Where(x=>x.ship==t.id&&!x.exiled).OrderByDescending(p=>p.rank).ToArray();
            if(accept&&RequiredBerths(s,t)>12)return false;
            bool pay=Reward(s,t,true);var old=Captain(t.id);
            int group=!accept&&survivors.Any(p=>p.HoldsBerth())?++serial:0;
            t.rescueHull=group!=0&&!HasFreeHull();
            foreach(var p in people)if(p.aboard==t.id)Return(p);
            foreach(var p in survivors){
                StopJob(p);p.rebel=false;
                if(!accept){
                    if(!p.HoldsBerth()){people.Remove(p);continue;}
                    // The defeated player's next launch starts a fresh ship without handing out an extra bounty.
                    p.hp=0;p.respawn=8;p.rescue=group;p.rescueRank=p.rank;p.recycle=t.rescueHull;p.wasDeserter=t.deserter;
                    p.Promote(0);p.exiled=true;Return(p);continue;
                }
                if(Count(s.id)>=12){
                    if(!p.HoldsBerth()){people.Remove(p);continue;}
                    var relief=people.Find(q=>!q.HoldsBerth()&&!q.exiled&&q.rank!=2&&q.ship==s.id);if(relief!=null){StopJob(relief);people.Remove(relief);}
                }
                p.Promote(0);p.ship=s.id;p.hp=p.MaxHealth();p.tank=p.TankSize();p.respawn=p.delay=0;Return(p);
            }
            if(!accept&&pay){s.cargo+=45;Say(s,"cutlass","Bounty claimed • "+old?.name);}
            int fleet=s.Faction();
            foreach(var other in ships){
                if(other.leader==t.id)other.leader=fleet;
                if(other.grantor==t.id)other.grantor=s.id;
            }
            t.leader=fleet;t.grantor=s.id;t.lastHit=t.termsUntil=t.order=t.focus=0;t.deserter=false;
            // A prize can desert before the next watch. Retire newly allied fire orders now.
            foreach(var other in ships)
                if(other.focus!=0&&other.Faction()==fleet&&Find(other.focus)?.Faction()==fleet)other.focus=0;
            // Inheriting escorts can turn a boarding party friendly in either direction.
            foreach(var p in people)
                if(p.aboard!=0&&Find(p.ship)?.Faction()==fleet&&Find(p.aboard)?.Faction()==fleet)Return(p);
            t.mode=Mode.Prize;t.hull=Max(t.hull,40);t.air=Max(t.air,38);t.pressure=Max(t.pressure,40);t.ai=t.caretaker=false;t.throttle=0;t.nav=0;
            t.patrol=0;t.claimUntil=frame+90*30;
            holes.RemoveAll(b=>b.ship==t.id&&b.zone==Area.Drive);foreach(var b in holes)if(b.ship==t.id)b.open=false;
            Say(s,"dock",t.name+(t.rescueHull?" • hull reserved for rescue":" captured • appoint within 90 s to keep it at capacity"));return true;
        }
    }
}
