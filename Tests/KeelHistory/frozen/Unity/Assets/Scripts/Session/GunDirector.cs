using System;
using static System.MathF;

namespace Solar {
    // Both clients compile World and Session together. Read the live round table by
    // value, without exposing its arrays or maintaining a second set of ballistics.
    public sealed partial class World {
        internal static (float speed,float bend) RoundData(int kind)=>(Speed[kind],Bend[kind]);

        // The direct sightline, not a promise about a moving hull or a bent shot.
        internal bool Masked(Ship shooter,Ship target,V from,V ray){
            if(ships.Count<3)return false;
            float end=1;
            Trace(target,from,ray,ref end,out _,out _);
            foreach(var other in ships){
                if(other==target||!Enemy(shooter,other)||!Sight(shooter.p,other.p))continue;
                float along=Orbit.Clamp(V.Dot(other.p-from,ray)/V.Dot(ray,ray),0,end);
                float gap=V.Distance(from+ray*along,other.p);
                if(other.shield>0&&gap<37||gap<=53&&Trace(other,from,ray,ref end,out _,out _))return true;
            }
            return false;
        }
    }

    public static class GunDirector {
        static bool Bears(Ship s,V mount,V ray,V velocity,bool marked,V wind,int kind)=>
            World.InBatteryArc(s,mount,ray)&&World.InBatteryArc(s,mount,World.LaunchVelocity(s,ray,velocity,marked,kind,wind,true));

        static int Battery(Ship s,V center,V aim,V velocity,bool marked,float time,int round,int selected=-1,V? turnedWind=null){
            // Hired crews wait for a slightly wider broadside than human gunners.
            bool watch=round<0;
            float broad=V.Dot((center-s.p).Unit(),s.Right());
            // Leave room on a helm recommendation for the watch's ±.028 trim.
            const float watchMargin=.028f*.22f;
            if(watch&&(Abs(broad)<.16f+watchMargin||V.Distance(s.p,center)>450))return -1;
            for(int slot=0;slot<8;slot++){
                if(selected>=0&&selected!=slot)continue;
                var m=World.Muzzle(s.design,slot);
                if(watch&&m.x*broad<0)continue;
                var from=s.At(m.x,m.y,m.z);
                var ray=aim-from;
                float distance=ray.Length();
                if(distance<1||distance>510)continue;
                // Station swaps are immediate: sample the actual muzzle, not the hull centre.
                var wind=turnedWind??Orbit.Wind(from,time);
                if(Bears(s,m,ray,velocity,marked,wind,watch?slot/2:round)&&World.Sight(from,center))return slot;
            }
            return -1;
        }

        // Full rudder with constant relative motion, sampled in tenths. Rotate the
        // target back into our frame so even the offset muzzles use the real gate.
        static string Turn(World w,Ship s,Ship t,V aim,int slot,int round){
            if(s.mode!=Mode.Sailing||s.leader!=0&&s.order!=0)return "helm locked";
            float rate=(s.design==10?.79f:.99f)*(.4f+.6f*w.Rigging(s))*s.Power();
            var right=s.Right();var up=s.Up();var wind=Orbit.Wind(s.p,w.Time());
            for(int step=1;step*rate*.1f<=PI;step++){
                float seconds=step*.1f,cos=Cos(rate*seconds),sin=Sin(rate*seconds);
                var drift=(t.v-s.v)*seconds;
                var bearing=t.p+drift-s.p;
                int first=V.Dot(bearing,right)*V.Dot(bearing,s.f)>0?-1:1;
                for(int side=0;side<2;side++){
                    int sign=side==0?first:-first;
                    V Rotate(V d)=>d+d.Plane(up)*(cos-1)-V.Cross(up,d)*(sign*sin);
                    if(Battery(s,s.p+Rotate(bearing),s.p+Rotate(aim+drift-s.p),Rotate(t.v),t.spot>seconds,
                               w.Time(),round,slot,Rotate(wind))>=0)
                        return FormattableString.Invariant($"{(sign<0?"A":"D")} ~{seconds:0.0}s");
                }
            }
            return "shift height";
        }

        static string Broadside(World w,Ship s,Ship t,V aim){
            if(V.Distance(s.p,t.p)>450)return "450m max";
            int slot=Battery(s,t.p,aim,t.v,t.spot>0,w.Time(),-1);
            return slot<0?Turn(w,s,t,aim,-1,-1):slot%2==0?"port":"starboard";
        }

        // Estimate the miss of an untrimmed shot. Freeze the current wind field and
        // visible target velocity: no future gusts, steering inputs or hit prediction.
        static V Miss(Ship s,V from,V ray,V velocity,bool marked,int kind,float time,float flight,bool windy){
            var (speed,bend)=World.RoundData(kind);
            var v=World.LaunchVelocity(s,ray,velocity,marked,kind,windy?Orbit.Wind(from,time):default,kind!=4);
            if(!windy&&kind!=1)return (v-velocity)*flight-ray;
            V travel=default;
            for(float t=0;t<flight;t+=World.Dt){
                float dt=Min(World.Dt,flight-t);
                if(kind==1&&550/speed-t<4.35f){
                    var goal=(ray+velocity*(t+dt)-travel).Unit()*speed;
                    v+=(goal-v)*(.83f*dt);
                }
                if(windy)v+=Orbit.Wind(from+travel,time).Plane(v.Unit())*(dt*bend);
                travel+=v*dt;
            }
            return travel-ray-velocity*flight;
        }

        static string Drift(V offset,V right,V up){
            float across=V.Dot(offset,right),rise=V.Dot(offset,up);
            int x=(int)Round(across),y=(int)Round(rise);
            if(x==0&&y==0){
                if(Max(Abs(across),Abs(rise))<.01f)return "0m";
                return (Abs(across)>Abs(rise)?across>0?"R":"L":rise>0?"U":"D")+"<1m";
            }
            string lateral=x==0?"":(x>0?"R":"L")+Math.Abs(x)+"m";
            if(y==0)return lateral;
            return lateral+(x==0?"":" ")+(y>0?"U":"D")+Math.Abs(y)+"m";
        }

        // Wind is where the round drifts; Lead is where the target moves beyond
        // stabilisation. Both are in sight-relative metres, not trim commands.
        // Return an empty string when the station's normal tip should be kept.
        public static string Hint(World w,Ship s,Hand h,Ship target,int area,int round){
            if(w==null||s==null||h==null||target==null||(uint)area>6||h.ship!=s.id||h.hp<=0||h.exiled||h.aboard!=0)return "";
            if(s.docked||s.Lost()||s.mode==Mode.Surrendered||s.mode==Mode.Prize||!World.Enemy(s,target))return "";
            if(target.mode==Mode.Surrendered||target.mode==Mode.Prize)return "";
            bool helm=World.Helm(h,s);
            if(!helm&&(h.room!=Room.Gun||(uint)h.slot>=8||(uint)round>=4))return "";
            var mount=World.Muzzle(s.design,helm?-1:h.slot);
            var from=s.At(mount.x,mount.y,mount.z);
            var aim=World.Aim(target,area);
            if(!World.Sight(s.p,target.p)||!World.Sight(from,target.p)||!World.Sight(from,aim))return "Arc blocked by Earth · climb or change course";
            var ray=aim-from;
            float range=ray.Length();
            if(range<1)return "Too close · open range";
            if(range>510)return $"{Ceiling(range):0}m · out of range · close to 510m";
            if(!helm&&!Bears(s,mount,ray,target.v,target.spot>0,Orbit.Wind(from,w.Time()),round)){
                int other=Battery(s,target.p,aim,target.v,target.spot>0,w.Time(),round);
                string side=other%2==0?"Port":"Starboard";
                string atRest=World.InBatteryArc(s,mount,ray)?" at zero trim":"";
                return $"{range:0}m · Arc blocked{atRest} · "+(other<0?"Helm: "+Turn(w,s,target,aim,h.slot,round):$"{side} {other/2+1} bears (I)");
            }
            if(w.Masked(s,target,from,ray))return $"{range:0}m · Obstructed sightline · change angle";
            int kind=helm?4:round;
            float speed=World.RoundData(kind).speed;
            var dir=ray.Unit();var right=V.Cross(s.Up(),dir).Unit();var up=V.Cross(dir,right);
            if(right.Length()==0)return $"{range:0}m · vertical sight · change angle for trim";
            // Rounds inherit no ship velocity. Only the target's radial speed changes closure.
            float closing=speed-V.Dot(target.v,dir);
            if(closing<=0||range/closing>550/speed)return $"{range:0}m · target opening beyond shot life · close range";
            float flight=range/closing;
            V Estimate(bool windy)=>Miss(s,from,ray,target.v,target.spot>0,kind,w.Time(),flight,windy);
            var lead=Estimate(false)*-1;
            var wind=Estimate(true)+lead;
            string hint=FormattableString.Invariant($"{range:0}m ~{flight:0.0}s · Wind {Drift(wind,right,up)} · Lead {Drift(lead,right,up)}");
            if(target.shield>0)return hint+" · Field up";
            if(!helm||target.mode!=Mode.Sailing)return hint;
            string guns=" · Guns: "+Broadside(w,s,target,aim);
            return hint.Length+guns.Length<=65?hint+guns:hint;
        }
    }
}
