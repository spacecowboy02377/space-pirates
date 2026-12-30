using System;
using static Solar.Orbit;
using static System.MathF;
namespace Solar {
    // An input precondition, never authority to enter a room. A new claim, even for
    // the same post, invalidates packets from the previous occupancy.
    [Serializable] public sealed class StationCheck {
        public int ship,aboard,slot,revision,frame;
        public Room room;
        public bool docked;
        internal const int SnapshotTicks=3,MaxAge=3*SnapshotTicks;
        internal bool Occupies(Hand h,Ship s)=>ship==h.ship&&aboard==h.aboard&&room==h.room&&slot==h.slot&&
            docked==s.docked&&revision==h.stationRevision;
        internal bool Matches(Hand h,Ship s,int now)=>Occupies(h,s)&&frame>=0&&now>=frame&&now-frame<=MaxAge;
    }
    [Serializable] public sealed class Order {
        public string op;
        public StationCheck at;
        public int n,m,k;
        public float x,y,z;
    }
    public sealed partial class World {
        public bool Act(int id,Order o){
            var h=Player(id); if(h==null||o==null||string.IsNullOrEmpty(o.op)||o.op.Length>20||!new V(o.x,o.y,o.z).Finite())return false;
            var s=Find(h.ship);if(s==null)return false;
            if(o.at!=null&&o.at.ship!=0&&!o.at.Matches(h,s,frame))return false;
            if(h.exiled)return false;
            if(s.Lost())return o.op=="relaunch"&&Relaunch(h,s);
            if(h.hp<=0)return false;
            if(s.leader!=0&&s.order!=0&&Helm(h,s)&&(o.op=="move"||o.op=="course"||o.op=="brake"))return false;
            if(o.op=="move"){
                // Reserve the landing before a real walking input, never for a neutral
                // key release. Idle hands settle together on the next simulation step.
                if(!h.bot&&(o.x!=0||o.z!=0)&&!Walking(h)&&h.footing!=Footing(h))StandClear(h,Clamp(o.x,-1,1),Clamp(o.z,-1,1));
                h.axes=new V(Clamp(o.x,-1,1),Clamp(o.y,-1,1),Clamp(o.z,-1,1));h.until=frame+12;
                if(h.axes.Length()>.01f){StopJob(h);h.walk=0;if(Helm(h,s))s.nav=0;}return true;
            }
            if(o.op=="use")return Operate(h,s,o);
            if(o.op=="room")return Station(h,s,o.n,o.m);
            if(o.op=="assist"&&h.rank==2){
                s.hold=!s.hold;
                // Standby returns unfinished repairs to the panel. Launched robots have no crew claim.
                if(s.hold)foreach(var p in people)
                    if(OnWatch(p,s)&&(p.walk!=0||p.job!=0))StopJob(p);
                Say(s,"click",s.hold?"Watch off • manual repairs":"Watch on • crew repairs");return true;
            }
            if(o.op=="patch"){
                var b=holes.Find(t=>t.id==o.n);
                if(b==null||b.ship!=s.id||b.worker!=0||b.done!=0||h.job!=0)return false;
                // A panel route is one claim. Never vacate a post for a socket already taken.
                if(o.m==1){
                    if(h.aboard!=0||h.walk!=0||people.Exists(p=>p.walk==b.id))return false;
                    if(!Accessible(s,h,b)){
                        var room=b.open&&(b.zone!=Area.Keel||s.crawl)?Room.Cabin:b.zone==Area.Keel?Room.Underbelly:Room.Deck;
                        if(!Station(h,s,(int)room,0))return false;
                    }
                }
                if(!Accessible(s,h,b))return false;
                // Standby offsets must not advance or delay the watch's route from the grating.
                if(h.bot&&h.room==Room.Cabin&&h.decision==0&&h.footing==Footing(h)){h.x=h.z=0;h.footing=default;}
                h.axes=default;h.walk=b.id;Walk(h,s);return true;
            }
            if(o.op=="brake"&&Helm(h,s)){s.throttle=0;s.nav=0;h.axes=default;return true;}
            if(o.op=="course"&&Helm(h,s)){
                if(o.n!=0&&!Destination(s,o.n,out _,out _))return false;
                s.nav=o.n;h.axes=default;return true;
            }
            bool accepted=false;CombatOrder(h,s,o,ref accepted);PortOrder(h,s,o,ref accepted);PartyOrder(h,s,o,ref accepted);return accepted;
        }
        partial void CombatOrder(Hand h,Ship s,Order o,ref bool accepted);
        partial void PortOrder(Hand h,Ship s,Order o,ref bool accepted);
        partial void PartyOrder(Hand h,Ship s,Order o,ref bool accepted);
        partial void ResourceDestination(Ship s,int id,ref V point,ref float stop,ref bool valid);
        public static bool Helm(Hand h,Ship s)=>h.rank==2&&h.room==Room.Helm&&h.hp>0&&h.ship==s.id&&!s.docked&&s.mode==Mode.Sailing;
        public bool Destination(Ship s,int n,out V point,out float stop){
            stop=81;point=Port();if(n==-1)return true;
            var target=Find(n);
            if(target!=null&&target!=s&&!target.docked&&!target.Lost()){point=target.p;stop=target.Lost()||target.mode!=Mode.Sailing?32:100;return true;}
            bool found=false;ResourceDestination(s,n,ref point,ref stop,ref found);return found;
        }
        public static V Seat(Room room,int k){
            if(room==Room.Gun)return new V(k%2==0?-2.55f:2.55f,0,10-6*(k/2));
            if(room==Room.Lookout)return k==0?new V(0,2,15):k==1?new V(0,2,-14):k==2?new V(4,2,0):new V(0,2,-7);
            if(room==Room.Helm)return new V(0,2,-10);
            return default;
        }
        internal Hand PostOwner(int ship,Room room,int k)=>
            people.Find(p=>p.ship==ship&&p.room==room&&p.slot==k&&p.hp>0);
        internal static bool CanRelieve(Hand h,Hand owner)=>owner==null||owner==h||owner.bot&&!h.bot;
        public bool Station(Hand h,Ship s,int n,int k){
            if(n<0||n>7||n==(int)Room.Boarding||h.hp<=0||s.Lost())return false;
            var room=(Room)n;
            if(h.aboard!=0){
                if(room!=Room.Cabin&&room!=Room.Deck)return false;
                var layer=room==Room.Deck?Room.Boarding:Room.Cabin;
                if(h.room==layer)return false;
                h.stationRevision++;StopJob(h);h.axes=default;h.walk=0;h.room=layer;h.slot=0;h.x=0;h.z=4;
                return true;
            }
            if(room==Room.Helm&&h.rank!=2||room==Room.Market&&!s.docked)return false;
            if(room==Room.Gun||room==Room.Lookout){
                int count=room==Room.Gun?8:4;if(k<0||k>=count)return false;
                var occupant=PostOwner(s.id,room,k);
                if(!CanRelieve(h,occupant))return false;
                if(occupant!=null&&occupant!=h){occupant.stationRevision++;occupant.room=Room.Cabin;occupant.slot=0;occupant.x=0;}
            }
            h.stationRevision++;StopJob(h);h.axes=default;h.walk=0;h.room=room;h.slot=k;var loc=Seat(room,k);h.x=loc.x;h.z=loc.z;
            return true;
        }
        public V Position(Hand h){
            if(h.room==Room.Market)return Port()+new V(h.x,h.z,5);
            var s=Find(h.aboard==0?h.ship:h.aboard);if(s==null)return default;
            float y=h.room==Room.Underbelly?-5:h.room==Room.Cabin||h.room==Room.Gun?0:2.1f;
            return s.At(h.x,y,h.z);
        }
        static float WalkBeam(float z)=>3.35f-Max(0,z-7)*.161f;
        // Keep crossing lanes permeable. At rest, defer to a post, installer or planted hand.
        // Only idle hires returned to the common entry can yield; never redirect a watch or sentry.
        static bool WaitingAtHatch(Hand p)=>p.bot&&p.room==Room.Cabin&&p.x==0&&p.z==0&&p.decision==0;
        static bool FixedPost(Hand p)=>p.job!=0||p.room==Room.Gun||p.room==Room.Lookout||p.room==Room.Helm;
        bool Walking(Hand p)=>p.walk!=0||p.until>=frame&&(p.axes.x!=0||p.axes.z!=0);
        static (int,Room,int,float,float) Footing(Hand p)=>(On(p),p.room,p.stationRevision,p.x,p.z);
        // Leave the port aisle open at sign-on. Every spot still gets the grating, not a battery.
        static readonly (float x,float z)[] Grating={
            (0,0),(.71f,.575f),(-.41f,.82f),(-.41f,-.82f),(.71f,-.575f),
            (-.11f,1.68f),(-.11f,-1.68f),(.8f,1.49f),(.8f,-1.49f),(1.62f,.46f),(1.62f,-.46f),(-1.25f,0)
        };
        // Face the grapple first; keep the first watch in cutlass reach and clear of the starboard post.
        static readonly (float x,float z)[] DeckHatch={
            (0,0),(0,1.05f),(.78f,.59f),(-.78f,.59f),(0,-1),(.81f,-.59f),(-.81f,-.59f),
            (.79f,1.495f),(-.79f,1.495f),(.74f,-1.52f),(-.74f,-1.52f),(-1.6f,0),(1.6f,0)
        };
        static readonly (float x,float z)[] StepsAside={
            (0,0),(-.92f,0),(.92f,0),(-.46f,-.8f),(.46f,-.8f),(-1.38f,-.8f),(1.38f,-.8f),
            (-1.84f,0),(1.84f,0),(-2.3f,-.8f),(2.3f,-.8f),(-1.84f,-1.6f),(1.84f,-1.6f),
            (-.46f,.8f),(.46f,.8f),(-1.38f,.8f),(1.38f,.8f),(0,1.6f),(0,-1.6f),
            (-.92f,-1.6f),(.92f,-1.6f),(-.92f,1.6f),(.92f,1.6f),(-.46f,-2.4f),(.46f,-2.4f),
            (-1.38f,-2.4f),(1.38f,-2.4f),(-2.3f,.8f),(2.3f,.8f),(0,-2.4f),(0,2.4f)
        };
        // Two crews cannot fit at full separation within E reach. Never evict a regular pad.
        static readonly (float x,float z)[] TightHatch={
            (0,-1.69f),(0,1.69f),(-1.61f,-.525f),(1.61f,-.525f),(-1.56f,.655f),(1.61f,.525f),
            (-.8f,.065f),(.8f,.065f),(-1.375f,-.995f),(1.375f,-.995f),(1.375f,.995f)
        };
        void StandClear(Hand h,float steerX=0,float steerZ=0,bool joining=false){
            if(h.hp<=0||h.exiled||FixedPost(h)||Walking(h)){h.footing=default;return;}
            bool port=h.room==Room.Market, weather=h.room==Room.Deck||h.room==Room.Boarding;
            int hull=On(h),layer=Layer(h);
            bool Clear(float x,float z,float radius=.9f){
                foreach(var q in people){
                    if(q==h||q.hp<=0||q.exiled||!port&&On(q)!=hull||Layer(q)!=layer)continue;
                    float dx=q.x-x,dz=q.z-z;
                    if(dx*dx+dz*dz>=radius*radius)continue;
                    if(joining||radius<.9f||FixedPost(q))return false;
                    if(q.walk!=0||Walking(q)&&(q.axes.x!=steerX||q.axes.z!=steerZ))continue;
                    if(q.bot&&!WaitingAtHatch(q))return false;
                    if((h.bot||!q.bot)&&q.footing==Footing(q))return false;
                }
                return true;
            }
            h.footing=Footing(h);
            if(Clear(h.x,h.z))return;
            float ox=h.x,oz=h.z;var ship=Find(h.ship);var prompt=Nearby(h,ship);
            // Centre hatch pads on the grating, not on the latest hand to stop there.
            bool hatch=prompt.type==Touch.Up||prompt.type==Touch.Down;
            float centre=weather&&oz==15.4f?0:ox; // The bow tapers to a single short rail.
            foreach(var step in hatch?(weather?DeckHatch:Grating):StepsAside){
                float x=hatch?step.x:centre+step.x,z=hatch?step.z:oz+(port?-step.z:step.z);
                if(z<(port?-9:weather?-9.2f:-16)||z>(port?5:weather?15.4f:16))continue;
                if(Abs(x)>(port?10:weather?WalkBeam(z)-.27f:2.95f)||!Clear(x,z))continue;
                h.x=x;h.z=z;
                var next=Nearby(h,ship);
                if(next.type==prompt.type&&next.slot==prompt.slot){h.footing=Footing(h);return;}
            }
            h.x=ox;h.z=oz;h.footing=default;
            if(!hatch||Clear(ox,oz,.52f))return;
            foreach(var pad in TightHatch){
                if(!Clear(pad.x,pad.z,.52f))continue;
                h.x=pad.x;h.z=pad.z;
                if(Nearby(h,ship).type==prompt.type)return;
            }
            h.x=ox;h.z=oz;
        }
        public void Walk(Hand p,Ship s){
            if(p.room!=Room.Deck&&p.room!=Room.Cabin&&p.room!=Room.Market&&p.room!=Room.Boarding&&p.room!=Room.Underbelly)return;
            bool port=p.room==Room.Market,weather=p.room==Room.Deck||p.room==Room.Boarding;
            V d=p.until>=frame?p.axes:default;
            if(p.walk!=0){
                var b=holes.Find(v=>v.id==p.walk);
                if(b==null||!Accessible(s,p,b)||b.worker!=0||b.done!=0){p.walk=0;return;}
                V site=weather?b.outlet:b.at;
                d=new V(Clamp(site.x,-3.6f,3.6f)-p.x,0,Clamp(site.z,-15,15)-p.z);
                if(d.Length()<1.1f){p.walk=0;Patch(p,b.id);return;}d=d.Unit();
            }
            d.y=0;if(d.Length()>1)d=d.Unit();
            p.z=Clamp(p.z+Dt*6*d.z,port?-9:weather?-9.2f:-16,port?5:weather?15.4f:16);
            float beam=port?10:weather?WalkBeam(p.z):4;
            p.x=Clamp(p.x+Dt*6*d.x,-beam,beam);
        }
        void RetireDestination(int id){
            foreach(var s in ships){
                if(s.nav==id){s.nav=0;s.throttle=0;}
                if(s.order==id)s.order=0;
            }
        }
        public void Navigate(Ship s){
            s.rearm=Max(0,s.rearm-Dt);s.shield=Max(0,s.shield-Dt);s.special=Max(0,s.special-Dt);s.spot=Max(0,s.spot-Dt);s.protection=Max(0,s.protection-Dt);s.combat=Max(0,s.combat-Dt);
            if(s.Lost()||s.docked){s.v=default;s.pitch=s.yaw=0;return;}
            var h=Captain(s.id);var u=s.Up();var r=s.Right();var steer=h!=null&&Helm(h,s)&&h.until>=frame?h.axes:default;
            float altitude=s.p.Length();float rig=Rigging(s);float power=s.Power();
            if(s.mode==Mode.Sailing&&s.leader!=0&&s.order!=0&&h!=null&&h.aboard==0)s.nav=s.order;
            if(s.nav!=0&&s.mode==Mode.Sailing&&h!=null&&h.hp>0&&h.aboard==0){
                if(!Destination(s,s.nav,out var q,out float stop)){s.throttle=0;s.nav=s.order=0;}
                else {
                    // The tangent vanishes at both ends of a diameter. Brake on the arc,
                    // holding the current bow while the bearing is indeterminate.
                    var go=q.Plane(u);float across=go.Length(),radius=q.Length();
                    float arc=Atan2(across,V.Dot(u,q))*radius;
                    float turn=across<.01f?0:Atan2(V.Dot(r,go),V.Dot(s.f,go));
                    steer.x=Clamp(turn*2,-1,1);steer.y=Clamp((radius-altitude)/24,-1,1);
                    bool mining=s.nav>0&&Find(s.nav)==null;
                    // After the helm releases the throttle, drag still carries the ship
                    // (1 / 2.6 - Dt) seconds of velocity. Aim the *coasting* stop at
                    // the cutter berth, not the current bow: the longest ram is 38 m.
                    if(mining&&arc<150){
                        var coast=(s.p+s.v.Plane(u)*(1/2.6f-Dt)).Unit();
                        arc=Atan2(q.Plane(coast).Length(),V.Dot(coast,q))*radius;
                        // A nearly vertical approach needs room under the keel first.
                        if(arc<stop-.25f)steer.y=0;
                    }
                    float drive=mining?Clamp((arc-stop)*.091f,-.25f,1):Clamp((arc-stop)*.045f,0,1);
                    s.throttle=drive*Max(0,Cos(turn));
                    if((mining?Abs(arc-stop)<.25f:V.Distance(s.p,q)<stop+3)&&Abs(radius-altitude)<4){
                        s.throttle=0;steer.y=0;
                        // The watch clears an escort's return order after port service.
                        bool awaitService=s.leader!=0&&h.bot&&s.order==-1;
                        if(!awaitService&&(s.nav==-1||Find(s.nav)==null))s.nav=s.order=0;
                    }
                }
            }
            if(s.mode!=Mode.Sailing||h!=null&&h.aboard!=0){s.nav=0;s.throttle=0;steer=default;}
            s.throttle=Clamp(s.throttle+steer.z*Dt*.87f,-.25f,1);
            s.yaw+=(steer.x-s.yaw)*Dt*6;
            float yaw=steer.x*Dt*(s.design==10?.79f:.99f)*(.4f+.6f*rig)*power;
            s.f=(s.f*Cos(yaw)+r*Sin(yaw)).Unit();s.pitch+=(steer.y-s.pitch)*Dt*3;
            float force=1+.16f*V.Dot(Wind(s.p,Time()),s.f);float speed=s.Cruise()*s.throttle*force*rig*power*(1+s.rig*.06f)*Max(.65f,1-Loss(s,Area.Drive)*.01f);
            var velocity=s.f*speed+u*(s.pitch*17*rig);s.v+=(velocity-s.v)*(Dt*2.6f);
            // Transport inertia with the orbital frame, otherwise tangent velocity slowly becomes lift.
            var axis=(s.p+s.v*Dt).Unit();
            PlaceInShell(s,axis,altitude+s.pitch*17*rig*Dt);
        }
        static void PlaceInShell(Ship s,V axis,float altitude){
            s.p=axis*Clamp(altitude,Orbit.Floor,Orbit.Ceiling);
            s.f=s.f.Plane(axis).Unit();
            if(altitude>Orbit.Floor&&altitude<Orbit.Ceiling)return;
            // Clip only blocked lift. Don't wind up the pitch filter against a wall.
            float outward=altitude<=Orbit.Floor?-1:1;
            if(V.Dot(s.v,axis)*outward>0)s.v=s.v.Plane(axis);
            if(s.pitch*outward>0)s.pitch=0;
        }
        static V ShellCorrection(V point){
            float radius=point.Length();
            return point*((Clamp(radius,Orbit.Floor,Orbit.Ceiling)-radius)/radius);
        }
        void Motion(){
            foreach(var h in people)if(h.hp>0)Walk(h,Find(h.ship));
            foreach(var s in ships)Navigate(s);
            for(int i=0;i<ships.Count;i++)for(int j=i+1;j<ships.Count;j++){
                var a=ships[i];var b=ships[j];if(a.docked||b.docked||a.Lost()||b.Lost())continue;
                const float separation=24;
                V d=b.p-a.p;float m=d.Length();if(m>=separation)continue;
                V mid=(a.p+b.p)*.5f,offset=(m<.01f?a.Right():d/m)*(separation*.5f);
                // Split contact evenly, transferring any blocked displacement to the other hull.
                V left=mid-offset,right=mid+offset;
                V pa=left+ShellCorrection(right),pb=right+ShellCorrection(left);
                PlaceInShell(a,pa.Unit(),pa.Length());
                PlaceInShell(b,pb.Unit(),pb.Length());
            }
        }
        public bool Relaunch(Hand h,Ship s){
            if(h.bot||s.wreck>25)return false;
            Recommission(s,false);return true;
        }
    }
}
