using System;

namespace Solar {
    public static class Triage {
        const int Hz=30, Place=3*Hz, Robot=15*Hz;
        const float ReturnMargin=2;

        // Ticks to loss, or -1 if the reserve holds. Only autonomous robots are
        // committed: walking and placing can both be interrupted. Air is charged
        // BEFORE seals each tick; keep LifeSupport's float rounding at the margin.
        public static int ReserveTicks(World w,Ship s){
            float air=Math.Min(100,s.air);
            int ticks=0;
            while(air>0){
                int leaks=0,next=int.MaxValue;
                foreach(var b in w.holes){
                    if(b.ship!=s.id||!b.open)continue;
                    if(b.done!=0){
                        int due=Math.Max(1,b.done-w.frame);
                        if(due<=ticks)continue;
                        next=Math.Min(next,due);
                    }
                    leaks++;
                }
                if(leaks==0)return -1;
                float drain=World.Dt*.83f*leaks;
                while(ticks<next&&air>0){air-=drain;ticks++;}
            }
            return ticks;
        }

        static string Deadline(int ticks)=>ticks<0?"Reserve holds":"Reserve "+(ticks<Hz?"<1":(ticks/Hz).ToString())+"s";
        internal static string Seconds(int ticks)=>((Math.Max(1,ticks)+Hz-1)/Hz)+"s";
        static string Name(Breach b)=>Instruments.Areas[(int)b.zone];

        internal static Room Access(Ship s,Hand h,Breach b){
            if(World.Accessible(s,h,b))return h.room;
            if(b.open&&(b.zone!=Area.Keel||s.crawl))return Room.Cabin;
            return b.zone==Area.Keel?Room.Underbelly:Room.Deck;
        }

        static float Distance(Hand h,Breach b,Room room){
            var site=room==Room.Deck?b.outlet:b.at;
            var start=h.room==room?new V(h.x,0,h.z):World.Seat(room,0);
            return (new V(Orbit.Clamp(site.x,-3.6f,3.6f),0,Orbit.Clamp(site.z,-15,15))-start).Length();
        }

        // Act("patch") takes the first step immediately; an existing walk resumes
        // next tick. Placement starts strictly inside 1.1 m (not E's 1.7 m).
        static int WalkTicks(Hand h,Breach b,Room room){
            float gap=Distance(h,b,room)-1.1f;
            int steps=gap<0?0:1+(int)Math.Floor(gap/(6*World.Dt));
            return steps+(h.walk==b.id?1:0);
        }

        static bool Reserved(World w,Breach b){
            if(b.worker!=0)return true;
            foreach(var p in w.people)if(p.walk==b.id)return true;
            return false;
        }

        static int Priority(Ship s,Hand h,Breach b,Room room,int eta){
            if(!b.open)return b.skin&&s.hull<18?4:b.zone==Area.Drive?3:b.skin?1:2;
            // Prefer the cabin unless only an exterior job can beat the clock.
            bool cabin=room==Room.Cabin;
            int exposure=WalkTicks(h,b,room)+Place;
            bool ready=eta>exposure+Robot&&(cabin||Enough(h,exposure));
            return (ready?7:5)+(cabin?1:0);
        }

        static Breach Pick(World w,Ship s,Hand h,int eta,out Breach busy){
            busy=null;
            Breach best=null;float nearest=float.MaxValue;int rank=0,busyRank=0;
            foreach(var b in w.holes){
                if(b.ship!=s.id)continue;
                if(b.worker!=0&&b.worker==h.id||b.id==h.walk&&b.worker==0&&b.done==0){busy=b;return null;}
                if(b.done!=0||Reserved(w,b)){
                    // Show a missed deadline ahead of a robot that finishes in time.
                    int urgency=!b.open?1:b.done==0?3:eta>=0&&b.done-w.frame>=eta?4:2;
                    if(urgency>busyRank||urgency==busyRank&&b.done<busy.done){busy=b;busyRank=urgency;}
                    continue;
                }
                // Damage points don't affect leak rate. Use the actual service point,
                // starting at the landing if the repair panel must switch rooms.
                var room=Access(s,h,b);
                int priority=Priority(s,h,b,room,eta);
                float distance=Distance(h,b,room);
                if(priority<rank||priority==rank&&distance>=nearest)continue;
                best=b;nearest=distance;rank=priority;
            }
            return busy!=null&&busy.open&&best?.open!=true?null:best;
        }

        // The suit drains one second per second. Reserve time to switch below;
        // the 15 autonomous seconds never belong in the wearer's budget.
        static bool Enough(Hand h,int ticks)=>h.tank>=ticks*World.Dt+ReturnMargin;

        static string Progress(World w,Hand h,Breach b,int eta){
            if(b.done!=0){
                int remaining=b.done-w.frame;
                string result=eta>=0&&eta<=remaining?" · too late":" · hands free";
                return Name(b)+" robot "+Seconds(remaining)+result+(h.Outside()?" · 2 refill":"");
            }
            bool mine=b.worker==h.id||h.walk==b.id;
            int exposure=b.worker!=0?b.install-w.frame:h.walk==b.id?WalkTicks(h,b,h.room)+Place:Place;
            if(h.Outside()&&!Enough(h,mine?exposure:Place))
                return mine?"2 refill now · cancels "+Name(b)+" job":"Suit low · 2 refill";
            string late=b.open&&eta>=0&&eta<=exposure+Robot?" · too late":"";
            string stage=b.worker!=0?Name(b)+(mine?" · hold ":" · crew placing ")+Seconds(exposure):
                (mine?"Approach ":"Crew to ")+Name(b)+" · 3s";
            return stage+" + robot 15s"+late;
        }

        internal static string Label(World w,Breach target){
            // The panel keeps insertion order within each open/done group and
            // rounds losses up. Identical rows need an ordinal, not a hidden ID.
            int matches=0,index=0;
            double points=Math.Ceiling(target.loss);
            foreach(var b in w.holes){
                if(b.ship!=target.ship||b.open!=target.open||b.zone!=target.zone||b.done!=0||Math.Ceiling(b.loss)!=points)continue;
                matches++;
                if(b==target)index=matches;
            }
            string part=Name(target)+(!target.open&&target.skin?" skin":"");
            return part+(points<1000?" −"+points:"")+(index>0&&matches>1?" ("+index+"/"+matches+")":"");
        }

        static string Advice(World w,Ship s,Hand h,Breach b,int eta){
            var room=Access(s,h,b);
            string label=Label(w,b);
            int exposure=WalkTicks(h,b,room)+Place;
            if(room!=Room.Cabin&&!Enough(h,exposure))
                return "2 refill before "+label;
            if(b.open&&eta>=0&&eta<=exposure+Robot)
                return Name(b)+" seal "+Seconds(exposure+Robot)+" · too late"+
                    (s.mode==Mode.Sailing&&s.combat<eta*World.Dt?" · try docking":"");
            string path=room==Room.Cabin?(h.room==room?"":"2 ")+(b.zone==Area.Keel?"crawlway":"cabin"):
                room==h.room?"EVA OK":room==Room.Underbelly?"6 EVA OK":"3 EVA OK";
            var nearby=w.Nearby(h,s);
            string key=nearby.type==Touch.Patch&&nearby.slot==b.id?"E ":"";
            return key+(b.open?"Seal ":"Patch ")+label+" · "+path;
        }

        static string Sealed(Ship s,string action){
            if(s.air>=100&&s.pressure>=100)return action;
            string gas="Reserve "+(s.air<1?"<1":Math.Floor(s.air).ToString())+"%";
            string pressure=s.pressure<Math.Min(100,s.air*5)?" · pressure rising":s.pressure<100?" · pressure capped":"";
            if(action==""&&s.air<100)action="Dock to replenish";
            if(gas.Length+pressure.Length+3+action.Length<70)gas+=pressure;
            return action==""?gas:gas+" · "+action;
        }

        public static string Status(World w,Ship s,Hand h){
            if(w==null||s==null||h==null||s.Lost()||h.ship!=s.id||h.hp<=0||h.exiled)return "";
            if(s.mode==Mode.Surrendered||s.mode==Mode.Prize)return "";
            int eta=ReserveTicks(w,s);
            var best=Pick(w,s,h,eta,out var busy);
            bool low=h.Outside()&&!Enough(h,Place);
            string action;
            if(h.aboard!=0)action=low?"B return to refill":best!=null||busy!=null?"B return for repairs":"";
            else if(best!=null)action=Advice(w,s,h,best,eta);
            else if(busy!=null)action=Progress(w,h,busy,eta);
            else action=low?"Suit low · 2 refill":"";
            return w.Leaks(s)==0?Sealed(s,action):Deadline(eta)+" · "+action;
        }
    }
}
