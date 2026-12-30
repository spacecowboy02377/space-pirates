using Solar;
using static SeaDelay;

// One playing-host opponent, one remote captain, one remote officer. No world writes.
sealed class Voyage(Sea sea,int phase) {
    Sailor captain, officer;
    readonly Dictionary<string,int> times=new();
    Ship Ship=>captain.Ship;
    int U=>sea.Now;
    void At(int ms)=>sea.To(3*(ms+phase));
    void Since(string name,int start)=>times.Add(name,U-start);
    void Join(){
        At(10);
        captain=sea.Request(0,"Skipper");
        sea.Wait(()=>captain.View!=null,"captain join");
        Need(captain.View.rankName=="Captain" && captain.Hud.HelmInput && captain.View.ship!=sea.Host.Self.ship,"captain role");
        captain.Tab(5);
        At(500);
        officer=sea.Request(captain.View.ship,"Reef");
        int roster=-1;
        void Observe(){
            // The captain can see the new roster before Reef's own welcome has arrived.
            var signed=sea.W.people.SingleOrDefault(h=>!h.bot && h.name==officer.Name);
            if(roster<0 && signed!=null && captain.View.items.Any(x=>x.key=="pick:"+signed.id && x.text.Contains("Reef") && x.sub=="Officer  160"))roster=U;
        }
        sea.Wait(()=>officer.View!=null && roster>=0,"officer and crew row",sample:Observe);
        Need(officer.View.rankName=="Officer" && officer.View.roomName=="Lower deck" && officer.Ship==Ship && sea.Host.Connections==2,"officer role");
        foreach(var p in new[]{captain,officer}){
            times[p.Name+"Hello"]=p.Allocated-p.Start;
            times[p.Name+"Accepted"]=p.Accepted-p.Start;
            times[p.Name+"Playable"]=p.First-p.Start;
            Need(p.Allocated<p.Accepted && p.Accepted<=p.First && !p.Actor.bot && p.Game.Self.id==p.Actor.id,"admission ordering");
        }
        times["CrewRow"]=roster-officer.Start;
        sea.Record("Crew",new {roster,officer.First,officer.View.rankName});
        captain.Tab(4);captain.Press("assist");
        sea.Wait(()=>captain.Game.Vessel.hold,"standby repair watch");
        captain.Tab(0);
    }
    void Helm(){
        At(1400);
        int start=U, original=officer.Actor.stationRevision;
        officer.Tab(2); Need(!officer.View.items.Any(x=>x.key=="helm"),"officer invited to helm");
        officer.Press("helm");
        sea.Wait(()=>officer.Denied==1,"officer helm denial");
        Since("OfficerDenied",start);
        Need(officer.Game.Notice=="Only the captain steers" && officer.Actor.stationRevision==original && officer.Actor.room==Room.Cabin,"officer moved");
        officer.Tab(0);
        At(1900);captain.Press("cabin");
        sea.Wait(()=>captain.Game.Self.room==Room.Cabin,"captain below");
        At(2400);start=U;
        captain.Press("helm");
        Need(!captain.Hud.HelmInput && captain.View.readiness=="Pending","optimistic helm");
        // A cabin-tagged walk cannot arm a helm still awaiting its snapshot. Neutral always passes.
        captain.Move(1);captain.Move(0);
        sea.Wait(()=>captain.Actor.room==Room.Helm,"helm host");Since("HelmHost",start);
        sea.Wait(()=>captain.Hud.HelmInput,"helm seen");Since("HelmUI",start);
        Need(captain.View.roomName=="Helm" && captain.Actor.axes.Length()==0 && Ship.throttle==0 && Ship.yaw==0,"stale helm input");
        At(2900);start=U;captain.Move(1);
        int motion=-1, display=-1;
        void Observe(){
            if(motion<0 && Ship.throttle>0 && Ship.yaw>0)motion=U;
            if(display<0 && captain.Game.Vessel.throttle>0 && captain.Game.Vessel.yaw>0 && captain.View.speed>0)display=U;
        }
        // Flight refreshes held movement every 80ms. Keep the turn brief enough to stay broadside.
        for(int i=1;i<=3;i++){
            int edge=start+i*80*3;
            sea.Through(edge,Observe);
            if(i<3)captain.Move(1);else captain.Move(0);
        }
        sea.Wait(()=>display>=0 && captain.Actor.axes.Length()==0,"movement confirmation",sample:Observe);
        Need(motion>start && display>=motion && captain.Game.Vessel.throttle>0 && Ship.throttle>0,"no motion");
        times["SteerHost"]=motion-start;times["SteerUI"]=display-start;
        At(3550);start=U;captain.Press("brake");
        sea.Wait(()=>Ship.throttle==0,"brake host");Since("BrakeHost",start);
        sea.Wait(()=>captain.Game.Vessel.throttle==0,"brake seen");Since("BrakeUI",start);
        Need(captain.Denied==0 && Ship.hold && captain.Actor.rank==2,"duty guard");
    }
    void Seat(){
        At(4300);
        int start=U;
        var p=officer;p.Press("target:"+sea.Host.Vessel.id);
        p.Press("gun");
        Need(p.View.readiness=="Pending" && p.View.primary=="Cannon" && p.View.roomName=="Lower deck","seat preview");
        sea.Wait(()=>p.Actor.room==Room.Gun,"post authority");Since("GunHost",start);
        sea.Wait(()=>p.Game.Self.room==Room.Gun,"post seen");Since("GunUI",start);
        Need(p.View.roomName=="Starboard 1" && p.Actor.slot==1 && p.View.readiness=="Ready" && p.View.sightWarning=="" && p.View.sightNote=="","no shot at claimed battery: "+p.View.sightWarning+" / "+p.View.sightNote);
        // Hold a Gunnery row across reoccupying this very seat. The stale row must submit nothing.
        p.Tab(3);string held=p.View.items.Single(x=>x.sub=="Space").key;
        int rev=p.Actor.stationRevision;
        p.Press("cabin");sea.Wait(()=>p.Game.Self.room==Room.Cabin,"released");
        p.Press("gun");sea.Wait(()=>p.Game.Self.room==Room.Gun,"reoccupy");
        Need(p.Actor.stationRevision==rev+2 && p.Actor.slot==1 && p.View.primaryKey!=held,"revision did not invalidate row");
        p.Press(held);
        Need(p.Game.Notice.Contains("Action changed"),"old row not rejected locally");
        sea.To(U+3*400);
        Need(p.Orders.All(x=>x.Order.op!="fire") && Ship.ammo==70 && sea.W.shots.Count==0,"held shot leaked");
        p.Log();captain.Log();
    }
    void Shoot(Sailor shooter,Sailor mate,bool lance){
        string label=lance?"Lance":"Cannon", kind=lance?"laser":"cannon";
        int start=U,stock=Ship.ammo, actor=shooter.Game.Id,target=sea.Host.Vessel.id;
        Need(shooter.Score(0,0) && shooter.View.locked==target && shooter.View.readiness==(lance?"Lance Ready":"Ready"),"not ready: "+label);
        shooter.Press("primary");
        Need(shooter.View.readiness=="Pending" && shooter.Score(0,0),"immediate pending: "+label);
        int fired=-1,ack=-1,remote=-1,score=-1,gap=-1,seen=-1,impact=-1,visibleImpact=-1;
        int eventId=-1,launchFrame=-1;float hull=sea.Host.Vessel.hull;
        void Observe(){
            if(fired<0 && sea.W.shots.Any(b=>b.gunner==actor)){
                var bolt=sea.W.shots.Single(b=>b.gunner==actor);
                var shot=sea.W.events.Single(e=>e.kind==kind && e.who==actor);
                fired=U;eventId=shot.id;launchFrame=shot.frame;
                Need(shot.ship==Ship.id && bolt.owner==Ship.id && bolt.target==target && bolt.area==1 && bolt.kind==(lance?4:0),"misattributed shot");
                Need(stock-Ship.ammo==(lance?0:1) && (lance?Ship.special>0:Ship.postReady[shooter.Actor.slot]==launchFrame+108),"wrong shot cost/clock");
                sea.Record(label+"Launch",new {actor,target,eventId,launchFrame,Ship.ammo,bolt.id});
            }
            if(impact<0 && sea.W.events.Any(e=>e.kind=="impact" && e.who==actor)){
                impact=U;Need(sea.Host.Vessel.hull<hull,"expected shell hit");
            }
            if(remote<0 && mate.Game.State.events.Any(e=>e.id==eventId && e.who==actor))remote=U;
            if(visibleImpact<0 && shooter.Game.State.events.Any(e=>e.kind=="impact" && e.who==actor))visibleImpact=U;
            if(seen==shooter.LastFrame)return;
            seen=shooter.LastFrame;
            bool confirmed=shooter.Game.State.events.Any(e=>e.id==eventId && e.who==actor && e.kind==kind);
            if(confirmed && ack<0)ack=U;
            if(shooter.Score(1,0) && score<0)score=U;
            if(!confirmed && shooter.View.readiness!="Pending"){
                Need(shooter.View.readiness==(lance?"Lance Ready":"Ready"),"unexpected pre-ack UI");
                if(gap<0)gap=U;
            }
            if(ack<0 || ack==U)sea.Record(label+"UI",new {seen,confirmed,score,shooter.View.readiness,shooter.Game.Vessel.ammo});
            Need(confirmed==shooter.Score(1,0),"wrong shot scoreboard timing");
            if(confirmed)Need(shooter.Game.State.PostDelay(shooter.Game.Vessel,shooter.Game.Self)>0 && shooter.View.readiness.EndsWith(" s"),"shot cooldown missing");
        }
        Observe();
        sea.Wait(()=>ack>=0 && remote>=0 && impact>=0 && visibleImpact>=0,"shot result "+label,1400,Observe);
        Need(start<fired && fired<=ack && ack==score && impact<=visibleImpact && fired<=remote,"bad launch ordering");
        Need(mate.Score(lance?1:0,0),"inherited a crewmate's shot");
        times[label+"Host"]=fired-start;times[label+"UI"]=ack-start;times[label+"Log"]=score-start;
        times[label+"Mate"]=remote-start;times[label+"FalseReady"]=gap<0?0:ack-gap;
        times[label+"Impact"]=impact-start;times[label+"ImpactUI"]=visibleImpact-start;
        times[label+"FrameWait"]=((launchFrame/3+1)*300)-fired;
    }
    void Repair(){
        At(9600);
        var p=officer;
        captain.Tab(4);
        sea.Opponent.Press("target:"+Ship.id);sea.Opponent.Press("primary");
        Need(sea.Host.Vessel.special>0 && sea.W.shots.Single().gunner==sea.Host.Id,"missing return shot");
        sea.Wait(()=>sea.W.Leaks(Ship)>0,"real breach");int hit=U;
        var hole=sea.W.holes.Single(b=>b.ship==Ship.id);
        Need(hole.open && hole.skin && hole.zone!=Area.Keel && Ship.hold,"need cabin leak");
        float damaged=Ship.hull;
        sea.Wait(()=>p.View.leaks==1 && p.View.warning.Contains("R to repair"),"R hint");Since("LeakUI",hit);
        p.Tab(4);
        Need(p.View.items.Any(i=>i.key=="repair:"+hole.id) && p.View.items.Any(i=>i.key=="repair"),"no live H controls");
        p.Log();Need(p.Score(1,0),"job award before work");
        At(10300);int start=U;p.Press("repair");
        sea.Wait(()=>p.Actor.walk==hole.id || p.Actor.job==hole.id,"route grant");Since("RouteHost",start);
        int route=-1,deploy=-1,deploySeen=-1,robot=-1,robotSeen=-1,sealedAt=-1,sealSeen=-1;
        int jobFrame=-1,robotFrame=-1,doneFrame=-1,logged=-1,crewPlacing=-1,crewRobot=-1,crewSkin=-1;
        bool left=false;
        void Observe(){
            if(route<0 && (p.Game.Self.walk==hole.id || p.Game.Self.job==hole.id)){
                route=U;Need(p.View.roomName=="Lower deck" && (p.View.warning.Contains("Routing")||p.View.warning.Contains("Deploying")),"wrong route UI");
            }
            if(deploy<0 && p.Actor.job==hole.id){
                deploy=U;jobFrame=sea.W.frame;
                Need(hole.worker==p.Game.Id && hole.inside && hole.install==jobFrame+90,"incorrect installation");
                sea.Record("Deploy",new {hole.id,hole.install,hole.worker});
            }
            if(deploySeen<0 && p.View.activity=="Deploying tool"){
                deploySeen=U;Need(p.View.warning.Contains("hold still") && p.View.lamps.Any(l=>l.tint==0xff3b24) && p.Score(1,0),"placing UI");
                sea.Record("DeployUI",new {p.LastFrame,p.View.warning,p.View.fraction});
            }
            if(crewPlacing<0 && captain.View.items.Any(i=>i.sub.StartsWith("Placing ")))crewPlacing=U;
            if(robot<0 && hole.done>0){
                robot=U;robotFrame=sea.W.frame;
                Need(hole.worker==0 && p.Actor.job==0 && hole.open && hole.done==robotFrame+450,"robot did not own leak");
                sea.Record("Robot",new {hole.id,hole.done});
            }
            if(crewRobot<0 && captain.View.items.Any(i=>i.sub.StartsWith("Robot ")))crewRobot=U;
            if(logged<0 && p.Score(1,1))logged=U;
            if(robotSeen<0 && p.View.activity=="Nanites · hands free"){
                robotSeen=U;Need(p.View.leaks==1 && p.View.lamps.Any(l=>l.tint==0x42ddff) && p.Score(1,1),"robot UI");
                sea.Record("RobotUI",new {p.LastFrame,p.View.activity,p.View.fraction});
                p.Press("gun"); // leave on the first hands-free cue; no more work orders
            }
            if(robotSeen>0 && p.Actor.room==Room.Gun && hole.open && hole.done>0)left=true;
            if(sealedAt<0 && !hole.open){
                sealedAt=U;doneFrame=sea.W.frame;
                Need(hole.skin && hole.done==0 && Ship.hull==damaged && Ship.air<100 && sea.W.Leaks(Ship)==0,"a cabin seal is not plating");
                sea.Record("Seal",new {hole.id,Ship.air,Ship.hull});
            }
            if(crewSkin<0 && captain.View.items.Any(i=>i.sub.StartsWith("Outer skin")))crewSkin=U;
            if(sealSeen<0 && p.View.leaks==0){
                sealSeen=U;Need(p.View.activity=="" && p.Score(1,1) && p.Game.Vessel.hull==damaged && p.Game.State.holes.Single(b=>b.id==hole.id).skin,"seal UI");
                sea.Record("SealUI",new {p.LastFrame,p.View.leaks,p.View.activity});
            }
        }
        Observe();
        sea.Wait(()=>sealSeen>=0 && crewSkin>=0,"seal and H panel",23000,Observe);
        Need(jobFrame>=0 && robotFrame-jobFrame==90 && doneFrame-robotFrame==450 && robot-deploy==9000 && sealedAt-robot==45000,"repair clock drift");
        Need(route>=start && deploySeen>=deploy && robotSeen>=robot && sealSeen>=sealedAt && logged==robotSeen && left,"timing, scoreboard or autonomous repair");
        Need(crewPlacing>=deploy && crewRobot>=robot && crewSkin>=sealedAt && p.Denied==1 && captain.Denied==0,"H timings / denial");
        times["RouteUI"]=route-start;times["DeployHost"]=deploy-start;times["DeployUI"]=deploySeen-start;
        times["PlaceHost"]=robot-deploy;times["PlaceUI"]=robotSeen-deploySeen;times["FillHost"]=sealedAt-robot;times["FillUI"]=sealSeen-robotSeen;
        times["HandsFreeFromR"]=robotSeen-start;times["SealedFromR"]=sealSeen-start;
        times["DeployLag"]=deploySeen-deploy;times["RobotLag"]=robotSeen-robot;times["SealLag"]=sealSeen-sealedAt;
        times["CrewDeployLag"]=crewPlacing-deploy;times["CrewRobotLag"]=crewRobot-robot;times["CrewSkinLag"]=crewSkin-sealedAt;
        times["RobotLogLag"]=logged-robot;
        captain.Log();Need(captain.Score(1,0) && p.Score(1,1),"credit assigned to observer");
    }
    public Dictionary<string,int> Play(){
        Join(); Helm(); Seat();
        At(6800);Shoot(officer,captain,false);
        At(8100);Shoot(captain,officer,true);
        Repair();
        Need(sea.Ages.All(a=>a<=StationCheck.MaxAge),"over-age on normal path");
        return times;
    }
}
