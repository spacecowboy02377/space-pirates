using System;
using System.Linq;

namespace Solar {
    public sealed partial class Instruments {
        // Both client renderers consume the same authoritative clock and target selection.
        string UseLabel(Prompt p){
            switch(p.type){
                case Touch.Up:return "Climb to deck";
                case Touch.Down:return "Close airlock • go below";
                case Touch.Battery:return "Man "+(p.slot%2==0?"Port ":"Starboard ")+(p.slot/2+1);
                case Touch.Watch:return Posts[p.slot]+" lookout";
                case Touch.Unmount:return "Leave station";
                case Touch.Patch:var b=W.holes.Find(a=>a.id==p.slot);return b==null?"":"Patch "+Areas[(int)b.zone];
                case Touch.Vendor:return p.slot==0?"Shipwright":p.slot==1?"Armourer":"Factor";
                default:return "";
            }
        }
        // Rest the lens on the real post's outward bearing when its target is not a firing solution.
        void StationSight(Readout r,Ship target){
            // A plotted destination is not a visual contact. Keep the chart, rim and pilot.
            bool visible=World.Sight(S.p,r.point);
            if(!visible&&target!=null&&!r.friendly)r.details="Beyond horizon";
            bool helm=H.room==Room.Helm,gun=H.room==Room.Gun;
            if(helm&&!visible){r.sightNote="Beyond horizon  /  Tab for chart";return;}
            if(helm&&(target==null||r.friendly))return;
            if(!helm&&!gun&&H.room!=Room.Lookout)return;
            var mount=helm?World.Muzzle(S.design,-1):r.mount;
            var origin=S.At(mount.x,mount.y,mount.z);
            if(target==null||r.friendly){
                r.sightNote=target==null?"No hostile lock  /  T to cycle":"Friendly hull  /  T for next rival";
            }else if(!visible||!World.Sight(origin,target.p)){
                r.sightNote="Beyond the horizon  /  T to cycle";
            }else if(!World.Sight(origin,r.aimPoint)){
                r.sightNote="Zone below horizon  /  Z to cycle";
            }else if(gun&&!World.InBatteryArc(S,r.mount,r.aimPoint-origin)){
                var other=World.Muzzle(S.design,H.slot^1);
                var otherOrigin=S.At(other.x,other.y,other.z);
                r.sightNote=World.InBatteryArc(S,other,r.aimPoint-otherOrigin)
                    ?(other.x>0?"Starboard":"Port")+" bears  /  I to switch guns"
                    :"Out of arc  /  Turn broadside";
            }else return;
            if(helm)return;
            r.watchAxis=gun?new V(Math.Sign(r.mount.x),-.08f,0):H.slot==2?new V(1,-.08f,0):new V(0,-.08f,H.slot==1?-1:1);
        }
        // Keep a legal lock in view (lookouts can still mark) even if fire is unavailable.
        // Unlike the chart, a battery measures from the barrel to the selected section.
        void Rangefinder(Readout r,Ship t){
            if(t==null||r.sightNote!=""||H.room!=Room.Gun&&H.room!=Room.Lookout)return;
            bool gun=H.room==Room.Gun;
            var origin=S.At(r.mount.x,r.mount.y,r.mount.z);
            var ray=r.aimPoint-origin;
            float range=ray.Length();
            // Do not round a legal 109.99 m watch shot into a refused 110 m, or vice versa at 510 m.
            float measured=gun?range:r.distance;
            int metres=(int)Math.Floor((double)measured+.5);
            string qualifier=gun&&range>World.GunRange&&metres==World.GunRange?">":
                !gun&&measured<World.WatchRange&&metres==World.WatchRange?"<":"";
            r.sightMetres=qualifier+metres+" m";
            r.verticalSight=!gun&&V.Cross(S.Up(),ray.Unit()).Unit().Length()==0;
            if(!World.Enemy(S,t))r.sightWarning="Protected";
            else if(S.docked||S.Lost()||H.hp<=0||H.exiled||S.mode==Mode.Surrendered||Terms(t)||Prize(t))r.sightWarning="Stand down";
            else if(!gun&&r.distance>=World.WatchRange)r.sightWarning=$"Close to <{World.WatchRange:0} m";
            else if(range>World.GunRange||range<1)r.sightWarning="Out of range";
            else if(S.ammo<1)r.sightWarning="Magazine empty";
            else if(W.PostDelay(S,H)>0)r.sightWarning="Reloading";
            else if(W.AtShotLimit)r.sightWarning=Explain.FireLimit;
            else if(gun){
                // Client trim is live between snapshots. Express the assisted bore in trim units
                // in the shooter's frame so both HUDs can test the same traverse cone locally.
                var assisted=World.LaunchVector(S,ray,t.v,t.spot>0,kind,Orbit.Wind(origin,W.Time()),true);
                r.bore=World.Local(S,assisted)/(range*World.TrimScale);
                r.trimRight=World.Local(S,V.Cross(S.Up(),ray.Unit()).Unit());
                r.arcStop=World.ArcLimit;
            }
        }
        void Advice(Readout r,Ship t){
            log.Observe(W,S,H);
            var lesson=Solo?mentor.Hint(W,S,H,r):"";
            if(H.exiled||S.Lost()||H.hp<=0||S.mode==Mode.Surrendered||Terms(t)||Prize(t))return;
            bool repair=r.leaks>0||H.job!=0||H.walk!=0||H.Outside()&&H.tank<8;
            bool working=H.room==Room.Cabin||H.room==Room.Deck||H.room==Room.Underbelly;
            if(repair||working||Tab==4)r.triage=Triage.Status(W,S,H);
            if(Tab==3||H.room==Room.Gun||H.room==Room.Helm)r.solution=GunDirector.Hint(W,S,H,t,zone,kind);
            if(Tab==1||Tab==6||H.contract>0&&t==null&&H.room==Room.Helm)r.route=PilotBook.Report(W,S,H,r.locked);
            if(repair&&r.triage!="")r.advice=r.triage;
            else if(mentorOn&&lesson!="")r.advice=lesson;
            else if(r.foe==0&&working&&W.holes.Exists(b=>b.ship==S.id))r.advice=r.triage;
            else if(r.foe==0&&(H.room==Room.Helm||r.sightNote==""))r.advice=r.solution!=""?r.solution:r.route;
        }
        static string LayerHint(Hand h,Hand target,Readout r){
            if(World.Layer(target)!=World.Layer(h))return "Target on another deck   ·   2 below   ·   3 above   ·   J targets";
            string alt=r.secondaryKey=="sidearm"?"F sidearm":"F crew";
            return h.room==Room.Lookout?"E leave post   ·   "+alt+"   ·   J targets":"Space cutlass   ·   "+alt+"   ·   J targets";
        }
        // The two renderers have different coordinate handedness and precision. Share
        // the roll reference before interpolation; a zero vector means the pole fallback.
        // This is camera-only: no change to the shot, aim point or vertical trim rules.
        void RollReference(Readout r){
            bool helm=H.room==Room.Helm;
            if(!helm&&(H.room!=Room.Lookout||r.sightNote!=""))return;
            var eye=helm?S.At(0,S.design==2?3.9f:6.1f,0):S.At(r.mount.x,r.mount.y,r.mount.z);
            var dir=((helm?r.point:r.aimPoint)-eye).Unit();
            var side=V.Cross(S.Up(),dir);
            r.rollReady=true;
            if(helm?V.Dot(side,side)>=.0001f:!r.verticalSight)r.rollRight=World.Local(S,side.Unit());
        }
        void Telemetry(Readout r,Ship t){
            r.friendly=t!=null&&t.Faction()==S.Faction();
            StationSight(r,t);Rangefinder(r,t);RollReference(r);
            if(H.exiled||S.Lost()||H.hp<=0)return;
            r.useLabel=UseLabel(W.Nearby(H,S));
            if(r.useLabel!=""&&S.mode!=Mode.Surrendered&&!Terms(t)&&!Prize(t)&&!BoardingTruce()){
                string keys=H.room==Room.Gun?"X round   ·   Arrows trim":H.room==Room.Lookout?"L intercept   ·   F "+(r.secondaryKey=="spot"?"mark":r.secondaryKey=="tab:1"?"chart":r.secondary.ToLowerInvariant()):H.room==Room.Market?"A / D to cross   ·   G entrance":H.aboard!=0?"B return   ·   J target":ReadyToPatch()?"WASD move   ·   R patch":"WASD move   ·   H repairs";
                r.tip="E  "+r.useLabel+"     /     "+keys;
            }
            if(H.mine!=0){
                var deposit=W.nodes.Find(n=>n.id==H.mine&&n.owner==S.id);
                if(deposit!=null){
                    r.activity=deposit.gold?"Extract gold":"Extract iron";
                    r.fraction=deposit.progress/Math.Max(1,deposit.duration);
                }
            }
            if(r.activity==""){
                // A new three-second job must be visible even when an older robot is filling a hole.
                var wound=H.job==0?null:W.holes.Find(b=>b.id==H.job&&b.worker==H.id);
                if(wound==null)wound=W.holes.Find(b=>b.ship==S.id&&b.done>0);
                if(wound!=null){
                    bool free=wound.done>0;
                    int remaining=(free?wound.done:wound.install)-W.frame;
                    r.activity=free?"Nanites · hands free":"Deploying tool";
                    r.fraction=1-remaining/(free?450f:90f);
                }
            }
            r.fraction=Math.Max(0,Math.Min(1,r.fraction));
            if(S.mode==Mode.Surrendered||Terms(t))return;
            var foe=Opponent();
            if(foe==null)return;
            r.foe=foe.id;
            // A hostile party changes these stations to personal combat. Preserve the ship lock for later.
            r.defending=H.room==Room.Lookout||H.room==Room.Helm;
            if(r.defending){
                r.sightNote="";
                r.tip=LayerHint(H,foe,r);
            }
            string range=World.Layer(foe)==World.Layer(H)?V.Distance(W.Position(foe),W.Position(H)).ToString("0.0")+" m":Rooms[(int)foe.room];
            r.duel=Callsigns.Pirate(foe,16)+"  /  "+Math.Ceiling(foe.hp)+" HP  /  "+range;
        }
    }
}
