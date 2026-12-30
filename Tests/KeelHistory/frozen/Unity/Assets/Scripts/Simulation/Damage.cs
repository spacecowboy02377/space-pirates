using System;
using System.Collections.Generic;
using static System.MathF;
namespace Solar {
    [Serializable] public sealed class Breach {
        public int id,ship,worker,install,done;
        public Area zone;
        public bool open,skin,inside;
        public float loss;
        public V at,outlet;
    }
    [Serializable] public sealed class Signal {
        public int id,ship,who,frame,victim;
        public string kind,text;
        public V at;
    }
    public sealed partial class World {
        public List<Breach> holes=new List<Breach>();
        public List<Signal> events=new List<Signal>();
        public void Say(Ship s,string kind,string text,int who=0,V? pos=null,int victim=0){
            events.Add(new Signal{id=++serial,ship=s?.id??0,kind=kind,text=text,frame=frame,who=who,victim=victim,at=pos??s?.p??default});
            if(events.Count>24){
                // A text-only miss must not displace an audible shot between snapshots.
                int i=frame-events[0].frame<=12?events.FindIndex(e=>e.kind=="miss"):-1;
                events.RemoveAt(i<0?0:i);
            }
        }
        public static V Location(Area area,int side=1){
            switch(area){
                case Area.Bow:return new V(3.2f*side,.1f,13);
                case Area.Stern:return new V(3.7f*side,.1f,-12);
                case Area.Keel:return new V(0,-4,0);
                case Area.Drive:return new V(2.3f*side,-1,-18);
                case Area.ForeSail:return new V(0,12,6);
                case Area.AftSail:return new V(0,11,-6);
                default:return new V(4.6f*side,0,0);
            }
        }
        public float Loss(Ship s,Area zone){float a=0;foreach(var h in holes)if(h.ship==s.id&&h.zone==zone)a+=h.loss;return a;}
        public float Rigging(Ship s)=>Max(.16f,1-Min(.42f,Loss(s,Area.ForeSail)/110)-Min(.42f,Loss(s,Area.AftSail)/110));
        public int Leaks(Ship s){int n=0;foreach(var h in holes)if(h.ship==s.id&&h.open)n++;return n;}
        public Breach Hit(Ship s,Area area,float damage,int attacker=0,V? contact=null){
            if(s.Lost()||s.docked||s.protection>0||damage<=0)return null;
            if(attacker!=0)s.lastHit=attacker;
            bool shell=area<=Area.Keel;
            float loss=shell?damage/(1+s.plates*.13f):damage;
            var local=contact??Location(area,serial%2==0?1:-1);
            var b=new Breach{id=++serial,ship=s.id,zone=area,open=shell,skin=shell,loss=loss,at=local};
            // Rigging and transom repairs launch from a magnetic socket on the accessible weather deck.
            float z=Orbit.Clamp(local.z,-8.4f,14.8f),beam=WalkBeam(z)-.27f;
            b.outlet=new V(Orbit.Clamp(local.x,-beam,beam),2.12f,z);
            if(!shell&&Loss(s,area)>=55){area=Area.Hull;return Hit(s,area,damage,attacker);}
            holes.Add(b);s.combat=32;
            if(shell)s.hull=Max(0,s.hull-loss);
            if(s.hull==0){Lose(s,Mode.Split);return b;}
            if(s.mode==Mode.Sailing && (Loss(s,Area.Drive)>=38||s.hull<18)){
                s.mode=Mode.Drifting;s.throttle=0;Say(s,"alarm","Disabled • boarding possible");
            }
            Say(s,shell?"breach":area==Area.Drive?"impact":"tear",shell?area+" breached • losing air":area+" damaged",0,s.At(local.x,local.y,local.z));
            return b;
        }
        private void Lose(Ship s,Mode how){
            if(s.Lost())return;
            s.mode=how;s.throttle=0;s.wreck=30;s.docked=false;
            Say(s,how==Mode.Split?"explosion":"alarm",s.name+(how==Mode.Split?" split apart":" ran out of air"));
            OnLoss(s);
        }
        partial void OnLoss(Ship s);
        public static bool Accessible(Ship s,Hand p,Breach b){
            if(p.aboard!=0||s==null||s.Lost()||b.ship!=s.id||p.hp<=0||p.ship!=s.id)return false;
            if(p.room==Room.Cabin)return b.open&&(b.zone!=Area.Keel||s.crawl);
            return b.zone==Area.Keel?p.room==Room.Underbelly:p.room==Room.Deck;
        }
        public bool Patch(Hand p,int id){
            var h=holes.Find(b=>b.id==id);var s=Find(p.ship);
            if(h==null||h.done!=0||h.worker!=0||p.job!=0||!Accessible(s,p,h))return false;
            // A walk-up claim can beat a routed hand to the socket between ticks.
            foreach(var q in people)if(q.walk==id)q.walk=0;
            h.inside=p.room==Room.Cabin;h.worker=p.id;h.install=frame+90;p.job=id;p.mine=0;
            Say(s,"patch","Deploying nanite tool • "+h.zone,p.id);return true;
        }
        public void StopJob(Hand p){
            if(p.job!=0){var h=holes.Find(b=>b.id==p.job&&b.worker==p.id);if(h!=null){h.worker=h.install=0;}p.job=0;}
            p.walk=p.mine=0;
        }
        void LifeSupport(){
            foreach(var s in ships){
                if(s.Lost())continue;
                int leaks=Leaks(s);
                s.air=Max(0,s.air-Dt*.83f*leaks);
                // Closing the breach isolates the cabin. Compressors recover cabin pressure, not spent reserve gas.
                s.pressure=Min(Min(100,s.air*5),Max(0,s.pressure+Dt*(leaks>0?-1.55f*leaks:5.6f)));
                if(s.air<=0)Lose(s,Mode.Suffocated);
            }
            foreach(var p in people){
                if(p.relief&&frame>=p.reservedUntil)p.Reserve(0);
                p.delay=Max(0,p.delay-Dt);
                if(p.hp<=0){RespawnTick(p);continue;}
                // Keep seconds on the wire, but spend and refill whole suit ticks.
                // The last tick of gas protects its wearer through the handoff.
                const int hz=30;
                if(p.Outside()){
                    if(p.tank>0)p.tank=Max(0,Round(p.tank*hz)-1)/hz;
                    else{p.hp=Max(0,p.hp-26*Dt);if(p.hp==0)Fallen(p,null);}
                }else if(Find(On(p))?.air>0)p.tank=Min(p.TankSize(),(Round(p.tank*hz)+10)/hz);
            }
            for(int i=holes.Count-1;i>=0;i--){
                var h=holes[i];var s=Find(h.ship);if(s==null||s.Lost())continue;
                if(h.worker!=0){
                    var p=Player(h.worker);
                    if(p==null||!Accessible(s,p,h)||h.inside!=(p.room==Room.Cabin)){
                        if(p!=null)p.job=0;h.worker=h.install=0;
                    }else if(h.install<=frame){p.job=h.worker=0;h.done=frame+450;Say(s,"click","Robot working • hands free");}
                }else if(h.done!=0&&h.done<=frame){
                    h.done=h.install=0;h.open=false;
                    if(!h.inside){if(h.skin)s.hull=Min(100,s.hull+h.loss);holes.RemoveAt(i);}
                    if(s.mode==Mode.Drifting&&s.hull>=18&&Loss(s,Area.Drive)<38)s.mode=Mode.Sailing;
                    Say(s,"seal",h.zone+(h.inside?" sealed • outer skin exposed":" restored"));
                }
            }
        }
        partial void Fallen(Hand victim,Hand attacker);
        partial void RespawnTick(Hand p);
    }
}
