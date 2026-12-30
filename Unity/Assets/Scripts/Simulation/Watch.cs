using System;
using System.Linq;
using static Solar.Orbit;
using static System.MathF;
namespace Solar {
    public sealed partial class World {
        public bool automated,raiders;
        public void Populate(bool raid){
            if(automated||ships.Count==0)return;
            automated=true;raiders=raid;SeedBelt();
            if(!raid)return;
            int self=Array.IndexOf(RaiderDesigns,ships[0].design);
            for(int i=1;i<=3;i++){
                var at=i==1?Point(.051f,1250,.118f):Point(i==2?1.12f:-1.23f,Radius,i==2?.06f:-.14f);
                if(LaunchRaider((self+i)%4,i,at)==null)break;
            }
        }
        static readonly int[] RaiderDesigns={2,5,10,24};
        static readonly string[] RaiderNames={"Briar","Polaris","Cobb","Mirage"};
        Ship LaunchRaider(int kind,int size,V at){
            var a=Launch(--bots,RaiderNames[kind],RaiderDesigns[kind],3+size,true);
            if(a==null)return null;
            a.p=at;a.f=new V(0,0,1).Plane(a.Up()).Unit();a.awake=frame+600;a.cargo=55*size;
            a.volley=frame+(size==1?660:600);
            return a;
        }
        // Keep the crew, ranks, installed equipment and wallets. Give each life a new ship ID
        // so stale ordnance and remote orders cannot acquire the replacement.
        void Recommission(Ship old,bool ai){
            int ix=ships.IndexOf(old);
            var s=new Ship{id=++serial,design=old.design,name=old.name,protection=12,plates=old.plates,level=old.level,
                rig=old.rig,crawl=old.crawl,ai=ai,awake=frame+600,volley=frame+650,hold=old.hold,claims=old.claims,deserter=old.deserter,caretaker=old.caretaker,
                p=ai?Point(.86f*ix,Radius,ix%2==0?-.12f:.14f):Point(0,Radius,.023f*(ix%7))};
            if(ai&&old.patrol!=0){s.patrol=PatrolLane();s.p=Point(s.patrol);}
            s.f=new V(0,0,1).Plane(s.Up()).Unit();ships[ix]=s;
            foreach(var p in people)if(p.ship==old.id&&!p.exiled){
                p.ship=s.id;p.hp=p.MaxHealth();p.tank=p.TankSize();p.respawn=p.delay=0;p.rebel=false;p.decision=0;Return(p);
            }
            foreach(var p in people)if(p.ship==old.id&&p.exiled)p.ship=s.id;
            foreach(var other in ships)if(other.focus==old.id)other.focus=0;
            Say(s,"dock",s.name+" relaunched • 12 s grace");
        }
        public void Leave(int id){
            var p=Player(id);if(p==null||p.bot)return;
            var s=Find(p.ship);StopJob(p);Return(p);p.bot=true;p.id=--bots;p.name="Watch "+(-p.id);
            // Keep allegiance on the reserved hand so death, capture and a coup still clear it.
            if(!p.relief)p.rebel=false;
            // Keep the actual hand alive through rescue: a reconnect ticket points at this object.
            if(p.exiled||p.rank!=2)return;
            if(!HandOver(s,p)){s.ai=s.caretaker=true;s.awake=frame+600;s.focus=0;s.docked=false;}
        }
        bool HandOver(Ship s,Hand acting){
            if(s.mode==Mode.Surrendered)return false;
            var next=people.Where(q=>!q.bot&&q.ship==s.id&&!q.exiled&&!q.rebel&&q.hp>0)
                .OrderByDescending(q=>q.rank).FirstOrDefault();
            if(next==null)return false;
            StopJob(acting);acting.Promote(next.rank);Return(acting);
            StopJob(next);next.Promote(2);Return(next);
            s.caretaker=s.ai=false;s.focus=0;s.nav=s.order;
            Say(s,"click",next.name+" takes the helm");return true;
        }
        // Never fight a mutiny on a disconnected player's behalf.
        static bool OnWatch(Hand p,Ship s)=>p.ship==s.id&&p.bot&&p.hp>0&&p.rank!=2&&p.aboard==0&&!p.exiled&&!p.rebel;
        void Watches(){
            for(int i=0;i<ships.Count;i++){
                var s=ships[i];if(s.Lost()){if(s.ai&&s.wreck==0&&Count(s.id)>0)Recommission(s,true);continue;}
                if(s.docked||s.mode==Mode.Prize||s.mode==Mode.Surrendered)continue;
                var c=Captain(s.id);
                if(c==null)continue;
                if(s.caretaker&&c.bot&&HandOver(s,c))continue;
                // Drifting stops the helm, not the batteries. Relay cease-fire before any gunner acts.
                if(c.bot&&s.leader!=0){
                    var flagship=Find(s.leader);
                    s.focus=flagship?.focus??0;
                    if(s.focus!=0)s.aim=flagship.aim;
                }
                if(c.bot&&c.hp>0)Skipper(s,c);
                if(s.mode==Mode.Surrendered)continue;
                var target=Find(s.focus);
                if(!Enemy(s,target)||target.mode!=Mode.Sailing||!Sight(s.p,target.p)){s.focus=0;target=null;}
                foreach(var p in people){
                    if(!OnWatch(p,s))continue;
                    if(p.job!=0||p.walk!=0)continue;
                    if(Defend(p,s))continue;
                    if(p.Outside())Station(p,s,(int)Room.Cabin,0);
                    if(!s.hold&&Maintain(p,s))continue;
                    if(target!=null)Gunner(p,s,target);
                }
                // Spare hands get first choice. Only interrupt noncritical exterior plating.
                if(s.hold||!DeferPlating(s))continue;
                foreach(var b in holes){
                    if(b.ship!=s.id||!b.skin||b.open||b.done!=0)continue;
                    var p=b.worker!=0?Player(b.worker):people.Find(q=>q.walk==b.id);
                    if(p!=null&&OnWatch(p,s))Maintain(p,s,emergencyOnly:true);
                }
            }
        }
        bool Defend(Hand p,Ship s){
            var invader=people.Find(q=>q.hp>0&&On(q)==s.id&&Opposed(p,q));
            if(invader==null){
                if(p.decision!=0){p.axes=default;p.decision=0;}
                return false;
            }
            Room watch=Layer(invader)==0?Room.Cabin:Layer(invader)==2?Room.Underbelly:Room.Deck;
            if(watch!=Room.Cabin&&p.tank<5){
                if(p.Outside())Station(p,s,(int)Room.Cabin,0);
                p.decision=0;return true;
            }
            if(p.room!=watch||p.decision==0){
                Station(p,s,(int)watch,0);
                p.x=(p.id%2==0?1:-1)*(p.rank==1?3.15f:2.15f);
                p.z=(Abs(p.id)%6-2)*2.1f;
                p.decision=frame+60;
            }
            V delta=new V(invader.x-p.x,0,invader.z-p.z);
            p.axes=p.rank==0&&delta.Length()>2.8f?delta.Unit():default;p.until=frame+6;
            if(p.decision<=frame&&Strike(p,invader,p.rank>0))p.decision=frame+54;
            return true;
        }
        static bool DeferPlating(Ship s)=>s.combat>0&&s.hull>=20;
        bool Maintain(Hand p,Ship s,bool emergencyOnly=false){
            Breach job=null;int best=0;float uncoveredDrive=0;
            foreach(var b in holes){
                if(b.ship!=s.id||b.done!=0||b.worker!=0||people.Exists(q=>q.walk==b.id))continue;
                if(b.open){job=b;break;}
                if(emergencyOnly){
                    if(b.zone!=Area.Drive)continue;
                    uncoveredDrive+=b.loss;
                    // Cover the largest hit first to divert as few platers as possible.
                    if(job==null||b.loss>job.loss)job=b;
                    continue;
                }
                int prio=b.zone==Area.Drive?4:!b.skin?3:DeferPlating(s)?0:1;
                if(prio>best){best=prio;job=b;}
            }
            // A claimed engine repair may already be enough to clear the drive stall.
            if(job==null||emergencyOnly&&!job.open&&uncoveredDrive<38)return false;
            Room room=job.open&&(job.zone!=Area.Keel||s.crawl)?Room.Cabin:job.zone==Area.Keel?Room.Underbelly:Room.Deck;
            if(room!=Room.Cabin&&p.tank<10)return false;
            if(p.room!=room){if(!Station(p,s,(int)room,0))return false;}
            else if(emergencyOnly)StopJob(p);
            return Act(p.id,new Order{op="patch",n=job.id});
        }
        void Gunner(Hand p,Ship s,Ship t){
            var ray=t.p-s.p;float broad=V.Dot(ray.Unit(),s.Right());if(Abs(broad)<.16f||ray.Length()>450)return;
            int side=broad>0?1:0;
            if(p.room!=Room.Gun||p.slot%2!=side){
                bool seated=false;for(int k=side;k<8;k+=2)if(Station(p,s,(int)Room.Gun,k)){seated=true;break;}
                if(!seated)return;
            }
            if(s.volley>frame||p.delay>0)return;
            int kind=s.ai?(frame/30)%4:(p.slot/2)%4;
            float trim=s.ai?Sin(frame*.39f+s.id)*.16f:Sin(frame*.22f+p.id)*.028f;
            if(Fire(p,s,t,kind,s.aim,trim,trim*.36f))s.volley=frame+(s.ai?128:21);
        }
        // Reinforcements patrol between outer deposits rather than shipping ore
        // straight back to Anchorage. They still fight and resupply normally.
        int PatrolCourse(Ship s){
            var a=Point(s.patrol-.42f);var b=Point(s.patrol+.42f);
            var mark=V.Distance(s.p,a)<V.Distance(s.p,b)?b:a;
            int course=0;float best=450;
            foreach(var n in nodes){
                if(n.cool>0||n.owner!=0)continue;
                float d=V.Distance(mark,n.p);
                if(d<best){course=n.id;best=d;}
            }
            return course;
        }
        void Skipper(Ship s,Hand c){
            if(s.mode==Mode.Drifting){
                if(people.Exists(q=>q.aboard==s.id&&q.hp>0)){
                    const int resolve=84;
                    if(c.decision==0){
                        if(c.tank>6){Station(c,s,(int)Room.Deck,0);c.x=-1.55f;c.z=1.35f;}
                        c.decision=frame;
                    }
                    if(c.Outside()&&c.tank<4)Station(c,s,(int)Room.Helm,0);
                    int held=frame-c.decision;
                    bool shaken=(s.design==5||s.design==24)&&c.hp<=c.MaxHealth()*.5f;
                    if(held>=resolve&&(s.hull<55||s.air<50||shaken))Act(c.id,new Order{op="yield"});
                    else if(held%resolve==resolve/2){ // One counter per window; leave time for a solo riposte.
                        var foe=people.Find(q=>q.aboard==s.id&&q.hp>0&&Layer(q)==Layer(c)&&Opposed(c,q));
                        if(foe!=null&&!Strike(c,foe,false))Strike(c,foe,true);
                    }
                }else if(c.decision!=0||c.Outside())Return(c);
                return;
            }
            if(c.room!=Room.Helm&&c.aboard==0)Return(c);
            c.decision=0;
            if(s.leader!=0){
                // The standing order is the retry token. A release or new destination cancels it.
                if(s.order==-1&&Dock(c,s)){
                    s.order=0; // Dock cleared nav; cast off once after successful service.
                    Dock(c,s);
                }
                return;
            }
            Ship target=null;float best=540;
            foreach(var t in ships){
                if(!Enemy(s,t)||t.mode!=Mode.Sailing||!Sight(s.p,t.p))continue;
                float d=V.Distance(s.p,t.p);if(d<best){best=d;target=t;}
            }
            if(target==null||s.ammo==0){
                s.focus=0;if(s.ammo==0||s.air<30||s.cargo+s.gold>420){
                    s.nav=-1;
                    if(s.combat==0&&V.Distance(s.p,Port())<=95&&Dock(c,s))Dock(c,s);
                }else if(s.patrol!=0){
                    if(s.nav==0||Find(s.nav)!=null)s.nav=PatrolCourse(s);
                }else if(c.mine==0&&s.nav==0){
                    var node=nodes.Where(n=>n.cool<=0&&n.owner==0).OrderBy(n=>V.Distance(n.p,s.p)).FirstOrDefault();
                    if(node!=null&&!Act(c.id,new Order{op="mine",n=node.id}))s.nav=node.id;
                }
                return;
            }
            if(frame<s.awake&&s.lastHit==0){s.throttle=0;s.nav=0;return;}
            c.mine=0;s.focus=target.id;s.aim=new[]{5,1,0,4,2,6,1}[(frame/120+s.id)%7];
            if(best>255){s.nav=target.id;return;}
            s.nav=0;var q=target.p-s.p;var side=V.Dot(s.Right(),q)>0?1:-1;
            var goal=V.Cross(q.Unit(),s.Up())*side+q.Unit()*Clamp((best-148)/140,-.7f,.7f);
            float angle=Atan2(V.Dot(goal,s.Right()),V.Dot(goal,s.f));
            c.until=frame+12;c.axes=new V(Clamp(angle*2,-1,1),Clamp((target.p.Length()-s.p.Length())/24,-1,1),0);
            s.throttle=.17f+Abs(best-148)*.0014f;
        }
    }
}
