using System;
using System.Linq;
using static System.MathF;
namespace Solar {
    public sealed partial class Instruments {
        void VolleyHint(Readout r){
            string mark="#"+S.focus+" · "+Areas[S.aim];
            if(H.room==Room.Helm){
                if(r.secondaryKey=="hold:"+S.focus)r.tip="Volley "+mark+"   /   Players fire with Space";
            }else{
                string keys=H.room==Room.Lookout?"L intercept":"E leave";
                string action;
                if(!Matched)action=Tab==3?"Choose Match":"K match";
                else if(Tab==3)action="K close";
                else if(Tab==0&&!r.cooling&&r.sightNote==""&&r.sightWarning=="")action="Space fires";
                else action=H.room==Room.Lookout?"E leave":"X round";
                r.tip=(Matched?"Matched ":"Volley ")+mark+"   /   "+action+" · "+keys;
            }
        }
        void Fill(Readout r,Ship t){
            bool signal=LiveVolley(t,r.foe!=0);
            if(signal)VolleyHint(r);
            switch(Tab){
                case 1:
                    if(r.route!="")r.Row("",r.route);
                    if(r.spent)r.Row("ore","Next deposit","N",1);
                    else if(r.canPilot)r.Row(r.courseKey,S.nav==locked?"Disengage pilot":"Sail to "+(Callsigns.Vessel(t,13)??r.target),"Enter",1);
                    r.Row("target:-1","Anchorage",Range(Orbit.Port()),locked==-1?1:0);
                    r.Row("","VESSELS");
                    foreach(var a in Other())r.Row("target:"+a.id,Callsigns.Vessel(a),(S.Faction()==a.Faction()?"Ally  ":"")+Range(a.p),locked==a.id?1:0);
                    r.Row("","DEPOSITS");
                    foreach(var n in Ore(true))r.Row("target:"+n.id,Rock(n)+" / "+(n.ClaimedByOther(S)?"Claimed":n.duration+"s"),Range(n.p),locked==n.id?1:0);
                    break;
                case 2:
                    if(H.aboard!=0){
                        r.Row("cabin","Enemy lower deck","2",H.room==Room.Cabin?1:0);
                        r.Row("deck","Enemy top deck","3",H.room==Room.Boarding?1:0);
                        r.Row(BoundKey("board"),"Return to vessel","B");break;
                    }
                    if(H.rank==2)r.Row("helm","Helm","1",H.room==Room.Helm?1:0);
                    r.Row("cabin","Pressurised cabin","2",H.room==Room.Cabin?1:0);
                    r.Row("deck","Top deck · EVA","3",H.room==Room.Deck?1:0);
                    r.Row("belly","Underside · EVA","6",H.room==Room.Underbelly?1:0);
                    r.Row("","BROADSIDE   /   4");
                    for(int k=0;k<8;k++)StationItem(r,k,Room.Gun,(k%2==0?"Port ":"Starboard ")+(k/2+1));
                    r.Row("","LOOKOUTS   /   5");
                    for(int k=0;k<4;k++)StationItem(r,k,Room.Lookout,Posts[k]);
                    break;
                case 3:
                    if(r.solution!="")r.Row("",r.solution);
                    r.Row(r.primaryKey,r.primary,"Space",1);r.Row(BoundKey(r.secondaryKey),r.secondary,"F");r.Row("next","Next target","T");
                    if(signal){
                        bool helm=H.room==Room.Helm;
                        r.Row(helm||Matched?"":MatchKey(),(helm?"Volley #":Matched?"Matched #":"Match #")+S.focus,Areas[S.aim],1);
                    }
                    if(H.aboard==0&&!S.docked&&!S.Lost()&&H.hp>0&&S.mode!=Mode.Surrendered){
                        if(FindPost(Room.Lookout,0)>=0)r.Row("look",H.room==Room.Lookout?"Next lookout":"Take lookout","5");
                        else r.Row("","Lookouts fully crewed");
                        if(H.room==Room.Lookout&&!r.defending)r.Row("","Mark grants 14 s of lead assist   /   within 750 m");
                        if(H.room!=Room.Lookout)r.Row("","LOOKOUT   /   Mark targets and intercept fire");
                        else if(S.flares<=0)r.Row("","No flares   /   Dock to resupply");
                        else if(S.rearm>0||S.shield>0)r.Row("","Intercept recharging   /   "+Ceiling(Max(S.rearm,S.shield))+" s");
                        else r.Row("flare","Intercept   /   L",S.flares+" left");
                    }
                    r.Row("","FOCUS   /   Z");for(int i=0;i<Areas.Length;i++)r.Row("area:"+i,Areas[i],i==zone?"LOCKED":"",i==zone?1:0);
                    r.Row("","AMMUNITION   /   X");
                    for(int i=0;i<Weapons.Length;i++){
                        bool active=H.room==Room.Lookout?i==2:i==kind;
                        r.Row("kind:"+i,Weapons[i],active?"ARMED":i==kind?"For battery":"",active?1:0);
                    }
                    break;
                case 4:
                    if(r.triage!="")r.Row("",r.triage);
                    var route=ReadyRepair();
                    if(route!=null)r.Row("repair","Route "+Triage.Label(W,route),"R · first free",1);
                    if(H.rank==2)r.Row("assist","Repair watch",S.hold?"Standby":"Auto");
                    r.Row("cabin","Cabin · seal / refill","2");r.Row("deck","Deck · full patch","3");r.Row("belly","Keel · full patch","6");
                    if(route!=null)r.Row("","E at socket · pick a row to route");
                    r.Row("","ON SITE · 3s STILL + 15s ROBOT");
                    if(!Damage().Any())r.Row("","NO DAMAGE REPORTED");
                    foreach(var b in Damage()){
                        bool free=Unattended(b);string info;
                        if(b.worker!=0)info=(b.worker==H.id?"Hold ":"Placing ")+Triage.Seconds(b.install-W.frame);
                        else if(b.done!=0)info="Robot "+Triage.Seconds(b.done-W.frame);
                        else if(!free)info=H.walk==b.id?"You en route":"Crew en route";
                        else {
                            info=b.open?"Air leak":b.skin?"Outer skin":"Exposed";
                            var room=Triage.Access(S,H,b);
                            if(route!=null)info+=" · "+(room==Room.Cabin?2:room==Room.Deck?3:6);
                        }
                        r.Row(free&&route!=null?"repair:"+b.id:"",Triage.Label(W,b),info,b.open?2:0);
                    }
                    break;
                case 5:Crew(r,t);break;
                case 6:Trade(r);break;
                case 8:
                    foreach(var line in log.Summary())r.Row("",line);
                    r.Row("tab:7","Field guide","F1");break;
                case 7:
                    r.Row("tab:8","Voyage log","This voyage");
                    if(Solo)r.Row("mentor","First Watch",mentorOn?"On":"Off",mentorOn?1:0);
                    r.Row("","PILOT • W/S throttle, A/D yaw, Q/E down/up. C brakes. Right drag, scroll to zoom; Y tracks the target.");
                    r.Row("","FIGHT • T selects a rival. Z chooses a section. Space fires the lance. Turn side-on. F orders a volley; repeat to hold. Confirm an automatic target change first.");
                    r.Row("","VOLLEY • Hired gunners fire when able. At a gun or lookout, open K and choose Match to copy the target and section. Close K, then fire with Space.");
                    r.Row("","BATTERY • 4 takes a gun, X changes round. Adjust lead with arrow keys. Space fires. 5 takes a lookout. F spots, L counters fire.");
                    r.Row("","SURVIVE • R walks to a breach. Stay still for 3s, then leave the robot for 15s. Cabin seals leaks; repair skin outside. 2 refills air.");
                    r.Row("","BOARD • Take out drives, approach within 64 m, press B. Select a rival in Crew, fight or take surrender. Promote a crew member to command the prize.");
                    r.Row("","TRADE • N selects ore, Enter sets course. M mines once stopped. P sails home. O docks out of combat. G enters the market; walk forward to the stalls.");
                    r.Row("","VOICE • Hold V to talk to nearby pirates in a networked voyage. Do not share crew codes publicly.");break;
            }
        }
        void StationItem(Readout r,int k,Room room,string title){
            var occupant=W.PostOwner(S.id,room,k);
            var key=World.CanRelieve(H,occupant)?(room==Room.Gun?"gun:":"look:")+k:"";
            r.Row(key,title,occupant==H?"YOU":Callsigns.Pirate(occupant,13)??"Free",occupant==H?1:0);
        }
        void Crew(Readout r,Ship t){
            if(Terms(t)){
                r.Row("","DECIDE THEIR FATE   /   "+Deadline(t));
                int needed=W.RequiredBerths(S,t);
                if(needed<=12)r.Row("accept","Accept their crew","Full loot",1);
                else r.Row("",needed+" / 12 berths needed. Rejoining sailors keep their places. Claim the bounty or withdraw.","",2);
                r.Row("execute","Claim bounty","Execute",2);
                if(H.aboard!=0)r.Row(BoundKey("board"),"Withdraw to vessel","B");
                return;
            }
            if(S.mode==Mode.Surrendered){
                r.Row("","Colours struck  /  "+Deadline(S));
                foreach(var p in Hands().Where(q=>q.ship==S.id))CrewEntry(r,p);
                return;
            }
            if(!Prize(t)&&!H.exiled){
                if(H.aboard!=0||t!=null&&W.CanBoard(S,t))r.Row(BoundKey("board"),H.aboard==0?"Board "+Callsigns.Vessel(t,13):"Return to vessel","B");
                if(Enemies().Any()){r.Row("sword","Arc cutlass","4.8 m");if(World.Armed(H,Opponent()))r.Row("sidearm","Sidearm","35 m");}
            }
            r.Row("tab:8","Voyage log","This voyage");
            if(H.rank==2){
                if(S.mode==Mode.Drifting)r.Row("yield","Surrender","To boarders",2);
                if(Prize(t)){
                    if(Eligible(W.Player(pick)))r.Row("appoint:"+pick+":"+locked,"Promote "+Callsigns.Pirate(W.Player(pick),11),"Give prize",1);
                    else r.Row("","Select a living crewmate to command this prize");
                }
                if(S.leader!=0)r.Row("break","Desert fleet","−20% power",2);
                foreach(var x in W.ships)if((x.mode==Mode.Prize?x.grantor:x.leader)==S.id&&!x.rescueHull){
                    r.Row("target:"+x.id,"Flag: "+Callsigns.Vessel(x,13),Modes[(int)x.mode]);
                    if(x.mode==Mode.Sailing){
                        bool recall=x.id==locked;
                        if(recall||!r.spent)r.Row(BoundKey("command:"+x.id),(recall?"Recall ":"Order ")+Callsigns.Vessel(x,13),recall?"To flagship":Callsigns.Vessel(t,13)??r.target);
                        if(x.order!=0)r.Row("release:"+x.id,"Release helm "+Callsigns.Vessel(x,0),"Stay allied");
                    }
                }
            }else if(!H.rebel)r.Row("mutiny","Raise mutiny","Hostile",2);
            if(Prize(t)){
                r.Row("","ELIGIBLE FOR COMMAND");
                foreach(var p in Nominees())CrewEntry(r,p);
                return;
            }
            if(Enemies().Any()){
                r.Row("","HOSTILES • SAME DECK FIRST");
                foreach(var p in Enemies().OrderBy(q=>World.Layer(q)!=World.Layer(H)))CrewEntry(r,p);
            }
            r.Row("","YOUR CREW");
            foreach(var p in Hands().Where(q=>!W.Opposed(H,q)))CrewEntry(r,p);
        }
        void CrewEntry(Readout r,Hand p){
            bool foe=W.Opposed(H,p);
            string where=foe?World.Layer(p)!=World.Layer(H)?Rooms[(int)p.room]:V.Distance(W.Position(H),W.Position(p)).ToString("0.0")+" m":p.relief?"Relief":p.bot?"AI":"";
            r.Row("pick:"+p.id,Callsigns.Pirate(p,where.Length==0?18:where.Length<=6?12:9)+(where.Length==0?"":" • "+where),Ranks[p.rank]+"  "+Ceiling(p.hp),p.id==pick?1:foe?2:0);
        }
        void Trade(Readout r){
            string contract=H.contract>=0&&H.contract<Contracts.Length?Contracts[H.contract]:"Invalid contract";
            r.Row("",H.credits+" CR   /   "+(r.invalidHold?"CHECK HOLD & PAY":(S.cargo+S.gold)+" IN HOLD"));
            r.Row("",contract+(H.contract==0?"":r.invalidHold?" • pay on hold":H.progress>0?" • dock to collect":" • pending"));
            if(H.rank==2){
                string gate=W.DockBlock(H,S);
                if(gate=="")r.Row("dock",S.docked?"Cast off":"Dock at Anchorage","O",1);
                else r.Row("",gate);
            }
            if(!S.docked){
                if(r.route!="")r.Row("",r.route);
                r.Row("ore","Nearest deposit","N");
                if(r.canPilot)r.Row(r.courseKey,S.nav==locked?"Stop course":"Chart course","Enter");
                var seam=W.nodes.Find(n=>n.id==locked);
                if(H.mine!=0)r.Row("mine","Stop mining","M");
                else if(seam!=null&&!r.spent){
                    string block=World.MiningBlock(H,S,seam);
                    if(block=="")r.Row("mine","Mine deposit","M");else r.Row("",block);
                }
                if(PilotFree())r.Row("home","Sail to Anchorage","P");
                return;
            }
            if(H.room!=Room.Market){r.Row("market","Enter market","G",1);return;}
            int booth=World.Vendor(H);
            r.Row("",H.z<2?"WALK FORWARD TO A STALL • A / D TO CROSS":
                booth<0?"A / D TO REACH A STALL":r.useLabel+" • A / D TO CROSS");
            r.Row("","LEFT  /  SHIPWRIGHT     •     CENTRE  /  ARMOURER     •     RIGHT  /  FACTOR");
            if(booth<0)return;
            if(booth<2){
                for(int i=booth==0?0:4;i<(booth==0?4:7);i++){
                    string block=World.PurchaseBlock(W,H,S,i);
                    r.Row(block==""?"buy:"+i:"",World.Goods[i]+"  "+World.Level(H,S,i),block==""?World.Prices[i]+" cr":block);
                }
            }else{
                bool swap=H.contract==3&&W.CanSignContract(H,S,1);
                if(H.contract!=0)r.Row("","Signed • "+contract,swap||r.invalidHold?"":"+175 cr");
                if(swap)r.Row("","No fresh rival • no pay on swap");
                for(int i=1;i<=3;i++)if(W.CanSignContract(H,S,i))
                    r.Row("quest:"+i,(swap?"Swap to ":"")+Contracts[i],swap?"175 on sale":"+175 cr");
            }
        }
    }
}
