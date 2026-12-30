using System;
using System.Linq;
using Solar;

sealed partial class Trial {
    // Unity uses the displayed key; Flight's Bridge resolves secondary again before dispatch.
    void DockRace(bool resolveAgain) {
        var other=W.Launch(101,"Other",flag.design,4);
        Act(Rival,"course",-1);
        Until(()=>V.Distance(rival.p,Orbit.Port())<99,240,"rival never reached Anchorage");
        F("Order volley");
        var shown=Show("before contact docks");
        Need(shown.secondary=="Hold fire" && shown.locked==rival.id && flag.focus==rival.id,"hold not advertised");
        Act(Rival,"dock");
        Need(rival.docked && World.Enemy(flag,other),"dock race");
        F(resolveAgain ? Show("resolve secondary again") : shown);
        Expect(flag.focus==0,"lost contact still armed after Hold");
        Tick(12);
        Show("after loss");
        Expect(flag.focus==0 && launches.Count==0,"hold redirected to replacement");
    }
    void ExplicitAfterLoss() {
        var other=W.Launch(101,"Other",flag.design,4);
        Act(Rival,"course",-1);
        Until(()=>V.Distance(rival.p,Orbit.Port())<99,240,"docking range");
        F("Order volley");Act(Rival,"dock");Tick(12);
        Need(Show("without stale F").locked==other.id && flag.focus==0 && launches.Count==0,"automatic reassignment fired without a key");
        ui.Press("tab:1");Row("target:"+other.id);ui.Press("tab:3");
        F("Order volley"); Tick(6);
        Need(launches.Count==1 && launches[0].target==other.id,"explicit new target did not fire");
    }
    void CachedHold() {
        F("Order volley");Tick(3);F("Hold fire");
        var cached=Show("cached before acknowledgement");
        Need(cached.secondary=="Hold fire" && flag.focus==0,"wrong cached action");
        // A snapshot is consumed by the session before the cached strip is repainted.
        Tick(3); Need(captain.Vessel.focus==0,"missing acknowledgement");
        F(cached);Tick(12);Show("after cached F");
        Expect(flag.focus==0 && launches.Count==0,"cached Hold rearmed after acknowledgement");
    }
    void DoubleHold() {
        F("Order volley"); Tick(3);
        Need(flag.focus==rival.id && launches.Count==0,"first snapshot");
        F("Hold fire"); Need(flag.focus==0,"hold ignored");
        F("Hold fire"); Tick(9);Show("acknowledgement");
        Expect(flag.focus==0 && launches.Count==0,"second advertised hold rearmed guns");
    }
    void MovingZone() {
        Act(Rival,"move",z:1); Tick(12); Act(Rival,"move",z:1); Tick(12);
        Need(rival.v.Length()>10,"rival must be moving");
        F("Order volley"); ui.Press("sector");
        var z=Show("Z preview");
        Need(z.zone==(int)Area.Stern && z.secondary=="Hold fire" && flag.focus==rival.id && flag.aim==(int)Area.Hull,"selection changed order");
        Until(()=>launches.Count==2,50,"no live volley");
        Need(launches.All(b=>b.target==rival.id && b.area==(int)Area.Hull),"aim silently changed");
        var missile=launches.Single(b=>b.kind==1);
        F("Hold fire"); Need(flag.focus==0 && W.shots.Contains(missile),"hold did not preserve missile");
        Guidance(missile,true);
        Tick(24); Need(launches.Count==2,"new shot on hold");
        F("Order volley"); Until(()=>launches.Count==3,60,"did not resume");
        Need(launches.Last().area==(int)Area.Stern,"new order did not use new section");
        F("Hold fire"); Tick(180);Need(launches.Count==3 && flag.focus==0,"late release");
    }
    void Switch() {
        var other=W.Launch(101,"Other",flag.design,4);
        F("Order volley"); Tick(6);
        ui.Press("next");Row("area:5");
        Need(ui.Target==other.id && flag.focus==rival.id && flag.aim==(int)Area.Hull,"T or K switched without F");
        F("Switch target");
        Need(flag.focus==other.id && flag.aim==(int)Area.ForeSail && W.shots.Single().target==rival.id,"switch rewrote old shot");
        Until(()=>launches.Count==2,40,"no shot at replacement");
        Need(launches.Last().area==(int)Area.ForeSail && launches.Last().target==other.id && rival.lastHit==flag.id,"wrong target or suppressed first impact");
        F("Hold fire"); Tick(160);Need(launches.Count==2 && flag.focus==0,"switch hold");
    }
    void Clear() {
        F("Order volley"); F("Hold fire"); Tick(12);
        Need(flag.focus==0 && launches.Count==0,"F before watch fired");
        F("Order volley"); ui.Press("course");Need(flag.nav==rival.id,"plot");
        ui.Press("course"); Need(flag.nav==0 && flag.focus==rival.id,"cancel course canceled fire");
        Tick(6);Need(launches.Count==1,"no shot after course cancel");
        F("Hold fire");Tick(150);
        Need(launches.Count==1 && rival.lastHit==flag.id && rival.hull==76 && flag.ammo==69,"hold altered the real cannon impact");
        Note("old round landed",new {rival.hull,rival.lastHit,flag.focus,flag.ammo});
    }
    void Range() {
        for(int i=0;i<50 && V.Distance(flag.p,rival.p)<465;i++){Act(Rival,"move",z:1); Tick(12);}
        Need(V.Distance(flag.p,rival.p)>450 && World.Sight(flag.p,rival.p),"range setup");
        // Turn the flagship broadside while the contact is beyond reach. Returning
        // down a bow-on track is a traverse failure, not a dropped fire order.
        for(int i=0;i<3;i++){Need(host.Input(new Order{op="move",x=1}),"yaw");Tick(12);}
        Need(Math.Abs(V.Dot((rival.p-flag.p).Unit(),flag.Right()))>.6f,"no broadside");
        F("Order volley"); Tick(24);
        Need(launches.Count==0 && flag.focus==rival.id,"out of range is not a lost lock");
        Act(Rival,"course",-1);Until(()=>launches.Count>0,900,"standing order failed to resume on return");
        Need(launches.Single().target==rival.id && rival.v.Length()>0,"wrong returning contact");
        F("Hold fire"); Tick(120);Need(launches.Count==1,"held volley resumed");
    }
    void Wreck() {
        var other=W.Launch(101,"Spare",flag.design,4);
        for(int j=0;j<4;j++) {
            var h=j==0?host.Self:W.Enlist(200+j,"Gunner",flag.id);
            Act(h,"room",(int)Room.Gun,j*2);Act(h,"fire",rival.id,(int)Area.Hull,1);
        }
        ui.Press("helm"); F("Order volley");
        Readout shown=null;int shownAt=-1;
        while(!rival.Lost() && Now<35) {
            var view=ui.View();
            if(view.secondary=="Hold fire"){shown=view;shownAt=Now;}
            Tick();
        }
        Need(rival.Lost() && shown!=null && Now-shownAt<=2,"wreck not adjacent to a displayed hold");
        Note("wreck",new {shownAt,shown.secondary,shown.locked});
        F(shown);Expect(flag.focus==0,"wreck still armed after Hold");
        Tick(180);Show("after destruction");
        Expect(flag.focus==0 && !launches.Any(b=>b.target==other.id),"hold switched from wreck to bystander");
    }
    void Disabled() {
        Row("area:4");ui.Press("primary");
        Until(()=>rival.mode==Mode.Drifting,45,"raid shot missed");
        Need(!W.CanBoard(flag,rival),"already in boarding range");
        var r=Show("disabled distant contact");
        Expect(r.secondary!="Order volley","offered volley on disabled target");
        F(r);Show("after F");Expect(flag.focus==0,"accepted impossible order");
        Tick(12); Show("next watch");Need(launches.Count==0 && flag.focus==0,"disabled target fired on");
        Expect(!host.Input(new Order{op="focus",n=rival.id,m=1}),"authority permits fresh order on disabled ship");
    }
    void DoubleTap() {
        // Two genuine F taps before the first acknowledgement should still cancel.
        F("Order volley"); F("Order volley"); Tick(12); Show("after two quick taps");
        Need(flag.focus==0 && launches.Count==0,"two quick taps left guns armed");
        F("Order volley");Tick(6);F("Hold fire");Tick(140);
        Need(flag.focus==0 && launches.Count==1,"subsequent order/hold blocked");
    }
    void OldHold() {
        var other=W.Launch(201,"Spare",flag.design,4);
        F("Order volley");Tick(3);
        ui.Press("next"); F("Switch target");
        Need(flag.focus==other.id,"host did not switch");
        ui.Press("next");Need(ui.Target==rival.id,"return to first target");
        F("Hold fire"); // Correct for the displayed snapshot, stale for the host.
        Tick(6);Show("after snapshot");
        Expect(flag.focus==other.id && launches.Count==1 && launches.Single().target==other.id,"old Hold replaced newer order");
    }
    void HorizonHold() {
        for(int i=0;i<4;i++){Act(Rival,"move",z:1);Tick(12);}
        Until(()=>V.Distance(flag.p,rival.p)>600,750,"departure");
        F("Order volley");
        Until(()=>!World.Sight(flag.p,rival.p),1600,"never lost sight");
        Need(flag.focus==rival.id && launches.Count==0,"no pending distant order");
        int notices=host.NoticeId;F("Hold fire");
        Expect(flag.focus==0 && host.NoticeId==notices,"advertised Hold denied at horizon");
        Tick(6);Need(flag.focus==0,"stale sight lock");
        Act(Rival,"course",-1);
        Until(()=>World.Sight(flag.p,rival.p),700,"never reacquired");
        Tick(12);Show("back over horizon");
        Need(flag.focus==0 && launches.Count==0,"lost order came back with contact");
    }
}
