namespace Solar {
    public sealed partial class World {
        int raidDue,raidWave;
        // Spawn immunity is temporary; a paid hull can never pay again, even after desertion.
        bool FreshOpponent(Ship s)=>s.leader==0&&!s.settled&&!s.docked&&!s.Lost()&&
            s.mode!=Mode.Prize&&!s.rescueHull&&Captain(s.id)?.exiled==false;
        public bool HasPrizeOpponent(Ship s)=>s!=null&&ships.Exists(t=>t.Faction()!=s.Faction()&&FreshOpponent(t));
        // A crew can sign before a rival arrives. Never strand a saved or newly
        // blocked prize job: the factor can swap it for ore, without a payout.
        public bool CanSignContract(Hand h,Ship s,int item){
            if(item<1||item>3||h==null||s==null||h.ship!=s.id||h.bot||h.exiled||h.hp<=0||
                h.aboard!=0||!s.docked||Vendor(h)!=2)return false;
            return h.contract==0||h.contract==3&&h.progress==0&&item!=3&&!HasPrizeOpponent(s);
        }
        // Two fresh independent hulls give every fleet an opponent. One gives
        // everyone except its own fleet a target; a paid deserter doesn't count.
        bool NeedsOpponent(){
            int only=0;
            foreach(var s in ships){
                if(!FreshOpponent(s))continue;
                if(only!=0)return false;
                only=s.id;
            }
            foreach(var p in people)if(!p.bot&&!p.exiled&&(only==0||Find(p.ship).Faction()==only))return true;
            return false;
        }
        void ReinforceRaid(){
            if(!NeedsOpponent()){raidDue=0;return;}
            // Longer than both a normal AI recommission and a human rescue.
            if(raidDue==0)raidDue=frame+90*30;
            if(frame<raidDue||!HasFreeHull()&&!ReleaseIdleHull())return;
            float lane=PatrolLane();
            var ship=LaunchRaider(raidWave%RaiderDesigns.Length,1,Orbit.Point(lane));
            ship.protection=12;ship.patrol=lane;raidWave++;raidDue=0;
            Say(ship,"alarm",ship.name+" • new raider in the belt");
        }
        // Leave room for the patrol leg and gun range. Prefer a nearer clear
        // stretch of the belt; if it's crowded choose the widest available gap.
        static readonly float[] Lanes={1.6f,-1.6f,2.35f,-2.35f,3.1f};
        float PatrolLane(){
            float lane=Lanes[0],clearance=0;
            foreach(float angle in Lanes){
                var at=Orbit.Point(angle);float gap=float.MaxValue;
                foreach(var s in ships)if(!s.Lost())gap=System.Math.Min(gap,V.Distance(at,s.p));
                if(gap>clearance){lane=angle;clearance=gap;}
                if(clearance>=1500)break;
            }
            return lane;
        }
        // An appointment, even to a hired hand with a released helm, is permanent.
        // Empty prizes stay on the chart past grace until a launch actually needs room.
        Ship IdleHull(){
            Ship oldest=null;
            foreach(var s in ships){
                if(s.rescueHull||s.combat>0||s.mode==Mode.Surrendered)continue;
                // Prefer an abandoned solo watch. A disconnected captain can still
                // have living, mutinous, reserved or exiled crew and allied ships.
                if(s.caretaker&&s.ai&&s.leader==0&&
                    !people.Exists(p=>p.aboard==s.id||p.ship==s.id&&(p.HoldsBerth()||p.exiled||p.aboard!=0))&&
                    !ships.Exists(t=>t.leader==s.id||t.grantor==s.id))return s;
                if(s.mode!=Mode.Prize||s.claimUntil>frame)continue;
                if(people.Exists(p=>p.ship==s.id||p.aboard==s.id))continue;
                if(oldest==null||s.claimUntil<oldest.claimUntil)oldest=s;
            }
            return oldest;
        }
        // Not a combat loss: no salvage, claim, contract credit or new rescue.
        bool ReleaseIdleHull(){
            var hull=IdleHull();
            if(hull==null)return false;
            if(hull.mode==Mode.Prize)Say(Find(hull.grantor),"dock",hull.name+" • uncrewed prize retired to free a berth");
            int id=hull.id;
            ships.Remove(hull);
            people.RemoveAll(p=>p.ship==id);
            holes.RemoveAll(b=>b.ship==id);
            foreach(var n in nodes)if(n.owner==id){n.owner=0;n.progress=0;}
            refitBackers.RemoveAll(b=>b.ship==id);
            foreach(var other in ships){
                if(other.focus==id)other.focus=0;
                if(other.lastHit==id)other.lastHit=0;
                if(other.order==id)other.order=0;
                if(other.nav==id){other.nav=0;other.throttle=0;}
            }
            return true;
        }
    }
}
