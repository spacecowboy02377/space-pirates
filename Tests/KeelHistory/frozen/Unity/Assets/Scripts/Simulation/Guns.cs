using System;
using System.Collections.Generic;
using static System.MathF;
using static Solar.Orbit;
namespace Solar {
    [Serializable] public sealed class Bolt {
        public int id,owner,target,kind,area;
        [NonSerialized] internal int gunner; // Host attribution; no new wire fields.
        public V p,v;public float life,damage;
    }
    public sealed partial class World {
        sealed class Layout {
            public V[] Guns;
            public V Lance,Drive,DriveHalf,ForeSail,AftSail;
            public Curtain[] Cloth;
            public Chine[] Bilge;
        }
        static Layout Geometry(int design)=>design==2?Rig02:design==5?Rig05:design==10?Rig10:Rig24;
        // Rest-local metres, 0..7 port/starboard pairs from bow to stern; -1 is the lance.
        public static V Muzzle(int design,int slot){
            var rig=Geometry(design);
            return slot==-1?rig.Lance:(uint)slot<8?rig.Guns[slot]:default;
        }
        public List<Bolt> shots=new List<Bolt>();
        static readonly float[] Speed={151,116,295,480,222};
        static readonly float[] Damage={24,31,9,17,42};
        static readonly float[] Reload={3.6f,6.8f,1.1f,3.1f,18};
        static readonly float[] Bend={13,10,25,48,9};
        static readonly string[] Sound={"cannon","missile","bullet","laser","laser"};
        static readonly string[] RoundLabel={"Cannon","Missile","Repeater","Solar laser","Storm lance"};
        public static bool Sight(V a,V b){var d=b-a;float mix=Clamp(-V.Dot(a,d)/Max(.001f,V.Dot(d,d)),0,1);return (a+d*mix).Length()>Earth+2;}
        public static bool Enemy(Ship a,Ship b)=>b!=null&&a.Faction()!=b.Faction()&&!b.docked&&!b.Lost()&&b.protection<=0;
        internal const float ArcLimit=.12f,TrimScale=.22f,GunRange=510,WatchRange=110;
        internal const int ShotCap=96;
        internal bool AtShotLimit=>shots.Count>=ShotCap;
        public static bool InBatteryArc(Ship ship,V mount,V displacement)=>V.Dot(displacement.Unit(),ship.Right())*Sign(mount.x)>=ArcLimit;
        internal static V LaunchVelocity(Ship s,V ray,V targetVelocity,bool marked,int kind,V wind,bool battery,V trim=default)=>
            (LaunchVector(s,ray,targetVelocity,marked,kind,wind,battery)+trim).Unit()*Speed[kind];
        // Share the unnormalised assisted vector with the sight. Trim is added before normalisation.
        internal static V LaunchVector(Ship s,V ray,V targetVelocity,bool marked,int kind,V wind,bool battery){
            var dir=ray.Unit();float flight=ray.Length()/Speed[kind];
            // Between the watch's .16 bearing and the traverse stop, fade automatic
            // windage. A stationary neutral lock must still bear at the stop. Never
            // adjust the gunner's trim or target lead to rescue a forbidden launch.
            if(battery){
                float bearing=Abs(V.Dot(dir,s.Right()));
                if(bearing<.16f)wind*=(bearing-ArcLimit)/(.16f-ArcLimit);
            }
            var lead=targetVelocity*(flight*(marked?.97f:.68f))-wind.Plane(dir)*(flight*flight*Bend[kind]*(marked?.4f:.12f));
            return ray+lead;
        }
        public static V Aim(Ship t,int m){
            var a=(Area)m;var rig=Geometry(t.design);
            // Share one physical point between the reticle, fire control and missile tracking.
            var p=a==Area.Drive?rig.Drive:a==Area.ForeSail?rig.ForeSail:a==Area.AftSail?rig.AftSail:
                new V(0,a==Area.Keel?-3.7f:0,Location(a).z);
            return t.At(p.x,p.y,p.z);
        }
        static void CommitToCombat(Ship s){s.protection=0;s.combat=32;}
        static int PostIndex(Room room,int slot)=>room==Room.Gun&&(uint)slot<8?slot:
            room==Room.Lookout&&(uint)slot<4?8+slot:-1;
        // A hand can move without clearing either clock. These queries also work on decoded snapshots.
        public float PostDelay(Ship s,Room room,int slot){
            if(room==Room.Helm)return s.special;
            int post=PostIndex(room,slot);
            return post>=0&&post<s.postReady?.Length?Math.Max(0,s.postReady[post]-frame)*Dt:0;
        }
        public float PostDelay(Ship s,Hand h)=>h.room==Room.Helm?s.special:Max(h.delay,PostDelay(s,h.room,h.slot));
        internal const int HoldFire=1; // focus.k: zero retains the normal F/F toggle.
        partial void CombatOrder(Hand h,Ship s,Order o,ref bool accepted){
            if(s.docked||s.mode==Mode.Surrendered||h.aboard!=0)return;
            if(o.op=="flare"&&h.room==Room.Lookout&&s.shield==0&&s.flares>0&&s.rearm==0){
                s.flares--;s.shield=3.6f;s.rearm=6;s.combat=32;Say(s,"flare","Interception field • 3.6 s");accepted=true;return;
            }
            if(o.op=="focus"){
                if(h.rank!=2||o.n<=0||(uint)o.m>6||(o.k!=0&&o.k!=HoldFire))return;
                // Hold is bound to the advertised target, even after it leaves sight.
                if(o.k==HoldFire){
                    if(s.focus==o.n){s.focus=0;s.aim=o.m;}
                    accepted=s.focus==0;return;
                }
            }
            var t=Find(o.n);
            if(!Enemy(s,t)||!Sight(s.p,t.p))return;
            if(o.op=="spot"&&h.room==Room.Lookout&&V.Distance(s.p,t.p)<750){
                t.spot=14;CommitToCombat(s);Say(s,"click",t.name+" marked • lead assist");accepted=true;return;
            }
            if(o.op=="focus"&&(s.focus==t.id||t.mode==Mode.Sailing)){s.focus=s.focus==t.id?0:t.id;s.aim=o.m;accepted=true;return;}
            if(o.op=="special"&&Helm(h,s)&&s.special<=0)accepted=Fire(h,s,t,4,o.m,o.x,o.y);
            if(o.op=="fire"&&h.room==Room.Gun&&o.k>=0&&o.k<4)accepted=Fire(h,s,t,o.k,o.m,o.x,o.y);
            if(o.op=="fire"&&h.room==Room.Lookout)accepted=Fire(h,s,t,2,o.m,o.x,o.y);
        }
        public bool Fire(Hand h,Ship s,Ship t,int kind,int area,float ax=0,float ay=0){
            if(h.hp<=0||!Enemy(s,t)||s.docked||s.Lost()||s.mode==Mode.Surrendered||area<0||area>6||kind<0||kind>4||AtShotLimit)return false;
            int post=PostIndex(h.room,h.slot);
            if(kind==4){if(!Helm(h,s)||s.special>0)return false;}
            else if(post<0||h.ship!=s.id||h.aboard!=0||s.ammo<1||PostDelay(s,h)>0)return false;
            if(h.room==Room.Lookout&&(kind!=2||V.Distance(s.p,t.p)>=WatchRange))return false;
            V mount=kind==4?Muzzle(s.design,-1):h.room==Room.Gun?Muzzle(s.design,h.slot):Seat(h.room,h.slot);
            var from=s.At(mount.x,mount.y,mount.z);
            var diff=Aim(t,area)-from;float distance=diff.Length();if(distance>GunRange||distance<1||!Sight(from,t.p))return false;
            if(h.room==Room.Gun&&!InBatteryArc(s,mount,diff))return false;
            var across=V.Cross(s.Up(),diff.Unit()).Unit();
            // Limit the input vector, not its components: diagonal trim has no extra reach.
            float square=ax*ax+ay*ay;
            if(float.IsNaN(square)||float.IsInfinity(square))return false;
            if(square>1){float magnitude=Sqrt(square);ax/=magnitude;ay/=magnitude;}
            var trim=(across*ax+s.Up()*ay)*distance*TrimScale;
            var velocity=LaunchVelocity(s,diff,t.v,t.spot>0,kind,Wind(from,Time()),h.room==Room.Gun,trim);
            // A valid lock does not guarantee the assisted, trimmed bore still bears.
            if(h.room==Room.Gun&&!InBatteryArc(s,mount,velocity))return false;
            var b=new Bolt{id=++serial,owner=s.id,target=t.id,kind=kind,area=area,p=from,v=velocity,life=550/Speed[kind],damage=Damage[kind]*s.Power()*(1+s.level*.08f)*(s.ai?.64f:1)};
            b.gunner=h.id;shots.Add(b);CommitToCombat(s);t.combat=32;
            // Only a bot skipper inherits fleet focus. Human captains and manual
            // gunners can independently choose the same target as the flagship.
            if(s.leader!=0&&h.bot&&h.room==Room.Gun&&s.focus==t.id&&Captain(s.id)?.bot==true){
                var flagship=Find(s.leader);
                if(flagship?.focus==t.id)CommitToCombat(flagship);
            }
            if(kind==4)s.special=Reload[kind];
            else{
                s.ammo--;h.delay=Reload[kind];
                s.postReady[post]=frame+(int)Round(Reload[kind]/Dt);
            }
            string postName=h.room==Room.Lookout?"Watch ":"Battery ";
            Say(s,Sound[kind],kind==4?"Storm lance":postName+(h.slot+1)+" • "+RoundLabel[kind],h.id,from);return true;
        }
        // Slab intersection across the whole tick: fast beam packets must not tunnel through the hull.
        static bool Axis(float a,float d,float size,ref float near,ref float far){
            if(Abs(d)<1e-6f)return Abs(a)<=size;
            float lo=(-size-a)/d,hi=(size-a)/d;near=Max(near,Min(lo,hi));far=Min(far,Max(lo,hi));return near<=far;
        }
        // Mirror each measured lower-hull plane about the keel. Clip the interval,
        // not just its entry point: a ray can pass through a wing before entering hull.
        readonly struct Chine {
            readonly float rise,rake,extent;
            public Chine(float rise,float rake,float extent){this.rise=rise;this.rake=rake;this.extent=extent;}
            static bool Plane(float a,float d,ref float near,ref float far){
                if(Abs(d)<1e-6f)return a<=0;
                if(d<0)near=Max(near,-a/d);else far=Min(far,-a/d);
                return near<=far;
            }
            public bool Clip(V a,V d,ref float near,ref float far){
                float origin=rake*a.z-rise*a.y-extent,rate=rake*d.z-rise*d.y;
                return Plane(origin+a.x,rate+d.x,ref near,ref far)&&Plane(origin-a.x,rate-d.x,ref near,ref far);
            }
        }
        static bool Box(V a,V d,V c,V half,ref float fraction,Chine[] bilge=null){
            V p=a-c;float near=0,far=fraction;
            if(!Axis(p.x,d.x,half.x,ref near,ref far)||!Axis(p.y,d.y,half.y,ref near,ref far)||!Axis(p.z,d.z,half.z,ref near,ref far))return false;
            if(bilge!=null)foreach(var plane in bilge)if(!plane.Clip(a,d,ref near,ref far))return false;
            fraction=near;return true;
        }
        // Clip the whole segment to a capped bell, or a shallow rectangular louvre bank.
        static bool DriveBank(Layout rig,V a,V d,int side,ref float fraction){
            var lip=rig.Drive;var h=rig.DriveHalf;
            a-=new V(lip.x*side,lip.y,lip.z+h.z);
            float near=0,far=fraction;
            if(!Axis(a.z,d.z,h.z,ref near,ref far))return false;
            if(h.x==h.y){
                float r2=h.x*h.x;
                float speed=d.x*d.x+d.y*d.y,along=a.x*d.x+a.y*d.y,offset=a.x*a.x+a.y*a.y-r2;
                if(speed<1e-10f){if(offset>0)return false;}
                else {
                    float disc=along*along-speed*offset;
                    if(disc<0)return false;
                    float root=Sqrt(disc);
                    near=Max(near,(-along-root)/speed);
                    if(near>Min(far,(-along+root)/speed))return false;
                }
            }else if(!Axis(a.x,d.x,h.x,ref near,ref far)||!Axis(a.y,d.y,h.y,ref near,ref far))return false;
            fraction=near;return true;
        }
        // Barycentric axes are immutable. No mesh loads, physics calls or temporary
        // triangle lists in the 30 Hz path. Accept either face and only the nearest hit.
        readonly struct SailFace {
            readonly V origin,normal,u,v;
            public SailFace(V a,V b,V c){
                origin=a;
                var ab=b-a;var ac=c-a;
                normal=V.Cross(ab,ac);
                float square=V.Dot(normal,normal);
                u=V.Cross(ac,normal)/square;v=V.Cross(normal,ab)/square;
            }
            public bool Intersect(V a,V d,ref float fraction){
                float rate=V.Dot(d,normal);
                if(Abs(rate)<1e-6f)return false;
                V offset=a-origin;
                float f=-V.Dot(offset,normal)/rate;
                if(f<0||f>fraction)return false;
                var p=offset+d*f;
                float x=V.Dot(p,u),y=V.Dot(p,v);
                if(x< -1e-5f||y< -1e-5f||x+y>1.00001f)return false;
                fraction=f;return true;
            }
        }
        sealed class Curtain {
            public readonly Area Zone;
            readonly V center,half;
            readonly SailFace[] faces;
            public Curtain(Area zone,V center,V half,int columns,params short[] mm){
                Zone=zone;this.center=center;this.half=half;
                V Point(int i)=>new V(mm[3*i],mm[3*i+1],mm[3*i+2])*.001f;
                int rows=mm.Length/(3*columns),k=0;
                faces=new SailFace[2*(rows-1)*(columns-1)];
                for(int row=0;row<rows-1;row++)for(int col=0;col<columns-1;col++){
                    int i=row*columns+col;
                    V a=Point(i),b=Point(i+1),c=Point(i+columns),d=Point(i+columns+1);
                    faces[k++]=new SailFace(a,b,d);faces[k++]=new SailFace(a,d,c);
                }
            }
            public bool Intersect(V a,V d,ref float fraction){
                float bounds=fraction;
                if(!Box(a,d,center,half,ref bounds))return false;
                bool hit=false;
                foreach(var face in faces)if(face.Intersect(a,d,ref fraction))hit=true;
                return hit;
            }
        }
        internal static V Local(Ship s,V d)=>new V(V.Dot(d,s.Right()),V.Dot(d,s.Up()),V.Dot(d,s.f));
        static bool Trace(Ship s,V a,V d,ref float fraction,out Area zone,out V at){
            var rig=Geometry(s.design);
            a=Local(s,a-s.p);d=Local(s,d);zone=Area.Hull;bool hit=false;
            if(Box(a,d,new V(0,-.3f,0),new V(5,3.7f,20),ref fraction,rig.Bilge)){
                hit=true;var c=a+d*fraction;
                // A broadside can still pierce the engine room through a flank. Match its
                // height to the banks, not the whole transom or a generic keel threshold.
                bool machinery=Abs(c.x)>4.999f&&c.z< -15.3f&&Abs(c.y-rig.Drive.y)<=rig.DriveHalf.y;
                zone=machinery?Area.Drive:c.y< -2.72f?Area.Keel:c.z< -7?Area.Stern:c.z>7?Area.Bow:Area.Hull;
            }
            for(int side=-1;side<=1;side+=2){
                if(DriveBank(rig,a,d,side,ref fraction)){hit=true;zone=Area.Drive;}
            }
            foreach(var curtain in rig.Cloth){
                if(curtain.Intersect(a,d,ref fraction)){hit=true;zone=curtain.Zone;}
            }
            at=a+d*fraction;return hit;
        }
        void Ballistics(){
            for(int i=shots.Count-1;i>=0;i--){
                var b=shots[i];var owner=Find(b.owner);var lockOn=Find(b.target);V wind=Wind(b.p,Time());
                if(b.kind==1&&b.life<4.35f&&owner!=null&&Enemy(owner,lockOn)){V goal=(Aim(lockOn,b.area)-b.p).Unit()*Speed[b.kind];b.v+=(goal-b.v)*(.83f*Dt);}
                b.v+=wind.Plane(b.v.Unit())*(Dt*Bend[b.kind]);V step=b.v*Dt;float f=1;Ship hit=null;Area zone=Area.Hull;V local=default;bool shield=false;
                foreach(var s in ships){
                    if(s.id==b.owner||s.Lost()||s.docked||s.protection>0||owner!=null&&owner.Faction()==s.Faction())continue;
                    float dist=V.Distance(b.p,s.p);if(dist>53)continue;
                    if(s.shield>0&&dist<37){shield=true;hit=s;break;}
                    if(Trace(s,b.p,step,ref f,out Area z,out V a)){hit=s;zone=z;local=a;}
                }
                b.p+=step*f;b.life-=Dt;
                if(hit!=null){
                    if(!shield)Hit(hit,zone,b.damage,b.owner,local);
                    // Hit records the wound. This separate gunner receipt owns the physical burst.
                    Say(owner,shield?"flare":"impact",shield?"Shot deflected":RoundLabel[b.kind]+" · "+hit.name+" • "+zone+" hit",b.gunner,b.p);
                }else if(b.life>0&&b.p.Length()>=Earth)continue;
                else if(b.gunner>0&&owner!=null&&!owner.Lost()&&Player(b.gunner)?.ship==owner.id)
                    Say(owner,"miss",RoundLabel[b.kind]+" missed",b.gunner,b.p);
                shots.RemoveAt(i);
            }
        }
    }
}