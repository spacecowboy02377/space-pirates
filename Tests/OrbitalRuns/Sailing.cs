using System;
using System.IO;
using System.Linq;
using Solar;
using static Solar.V;
using static System.Math;

static partial class Orbital {
    // Signed longitude in the intended great-circle plane, not hull yaw or mileage.
    sealed class Track {
        readonly V origin, meridian, forward, pole;
        double prior;
        public double angle, path, arc, maxLat, opposite=180, back;
        public int gates;
        public readonly int[] split = new int[4];
        readonly V[] gatesAt = new V[4];
        static string Vec(V v) => $"{v.x:F4} {v.y:F4} {v.z:F4}";
        public string Proof => $"{Vec(origin)},{Vec(pole)},{string.Join(',',gatesAt.Select(Vec))}";
        public Track(V start, V targetPole) {
            origin=start; meridian=start.Unit(); pole=targetPole.Plane(meridian).Unit();
            forward=Cross(pole,meridian).Unit();
            Need(Dot(targetPole,pole)>.999,"pole not on start tangent");
        }
        public void Add(V a, V p, int tick) {
            var q=p.Unit();
            double now=Atan2(Dot(q,forward),Dot(q,meridian));
            double delta=IEEERemainder(now-prior,Tau)*Deg;
            prior=now;
            double lat=Abs(Asin(Clamp(Dot(q,pole),-1,1)))*Deg;
            Need(Abs(delta)<.25 && lat<45 && p.Finite(),"ambiguous track");
            angle+=delta; back+=Max(0,-delta); path+=Distance(a,p); maxLat=Max(maxLat,lat);
            arc+=Atan2(Cross(a,p).Length(),Dot(a,p))*Deg;
            opposite=Min(opposite,Atan2(Cross(meridian,q).Length(),-Dot(meridian,q))*Deg);
            gatesAt[3]=p; // Actual terminal position even if combat ends the voyage early.
            if (gates<4 && angle>=90*(gates+1)) { gatesAt[gates]=p; split[gates++]=tick; }
        }
        public double Gap(V p) => Distance(origin,p);
        public void Accept(V p,bool timed=true) {
            Need(gates==4 && angle>=360 && angle<360.25,"no signed revolution");
            Need(Gap(p)<99 && opposite<15,"missed return or antipode");
            if(timed) Need(split[3]>=120*Hz && split[3]<=300*Hz,"outside 120-300 s");
        }
    }
    static void Controls() {
        var w=new World(); var s=w.Launch(1,"Pilot",10); w.Populate(false);
        var track=new Track(s.p,X);
        for (int tick=0;tick<130*Hz;tick++) {
            if(tick%6==0) Act(w,"move",x:1);
            var p=s.p; w.Step(); track.Add(p,s.p,w.frame);
        }
        Need(track.angle==0 && track.Gap(s.p)==0,"spin translated ship");
        Reject(()=>track.Accept(s.p),"no signed revolution","130 s yaw only, zero closure gap");
        w=new World(); s=w.Launch(1,"Pilot",10); w.Populate(false);
        track=new Track(s.p,X); var wrong=new Track(s.p,X*-1);
        while (track.gates<4 && w.frame<500*Hz) {
            if(w.frame<18 && w.frame%6==0) Act(w,"move",z:1);
            if(w.frame==18) Act(w,"move");
            var p=s.p; w.Step(); track.Add(p,s.p,w.frame); wrong.Add(p,s.p,w.frame);
        }
        Need(wrong.back>=360 && wrong.angle<=-360 && wrong.gates==0,"reversed progress counted");
        Reject(()=>wrong.Accept(s.p),"no signed revolution",$"opposite pole {wrong.angle:F2} deg");
        Reject(()=>track.Accept(s.p),"outside 120-300 s",$"18 ticks W on 10, {w.Time():F2} s");
    }

    static void Face(World w, Ship s, V target, int id=1) {
        for (int n=0;n<150 && Dot(s.f,target)<.99985f;n++) {
            if(n%6==0) Act(w,"move",id:id,x:Dot(s.Right(),target)<0?-1:1);
            w.Step();
        }
        Act(w,"move",id:id);
        Need(Dot(s.f,target)>=.99985f && s.v.Length()<.01f,"missed helm alignment");
    }

    // Reach +Z first to sail round either Y pole. Q/E and this ferry leg are setup,
    // not part of the measured circuit. No preset positions, clocks or velocities.
    static void Stage(World w, Ship s, string route) {
        if(route=="ferry") {
            Hold(w,42,z:1);
            while (s.p.y>0 && w.frame<90*Hz) w.Step();
            Act(w,"brake");
            for(int i=0;i<5*Hz;i++) w.Step();
            Need(Dot(s.Up(),Z)>.999,"ferry failed");
        } else if(route=="low" || route=="high") {
            int side=route=="low"?-1:1;
            Hold(w,24*Hz,y:side);
            Need(Abs(s.p.Length()-(side<0?Orbit.Floor:Orbit.Ceiling))<.01,"wrong shell");
        }
    }

    static readonly (string name,V normal)[] Poles = {
        ("+X",X),("-X",X*-1),("+Z",Z),("-Z",Z*-1),("incl",(X-Z).Unit()),("revIncl",(Z-X).Unit())
    };
    static void Laps() {
        Controls();
        using var csv=new StreamWriter("laps.csv");
        csv.WriteLine("hull,route,pole,status,setup_fr,helm_fr,q1_fr,q2_fr,q3_fr,elapsed_fr,seconds,net_deg,back_deg,max_lat_deg,antipode_deg,closure_m,travel_m,wind_dot,rig_min,hull_min,air_min,hostile_shots,fields,lances,rounds,r_min_m,r_max_m,contacts,origin,normal,q1,q2,q3,finish");
        foreach(int d in Hulls) {
            foreach(var p in Poles) {
                Sail(csv,d,"free",p.name,p.normal);
                Sail(csv,d,"raid",p.name,p.normal);
                Sail(csv,d,"guard",p.name,p.normal);
                Sail(csv,d,"crew",p.name,p.normal);
                if(Abs(p.normal.x)==1) {
                    Sail(csv,d,"fight",p.name,p.normal);
                    Sail(csv,d,"dive",p.name,p.normal);
                    Sail(csv,d,"jink",p.name,p.normal);
                }
            }
            foreach(int side in new[]{1,-1}) {
                Sail(csv,d,"ferry",side>0?"+Y":"-Y",Y*side);
                foreach(string route in new[]{"low","high"}) Sail(csv,d,route,side>0?"+X":"-X",X*side);
            }
        }
    }

    static void Sail(StreamWriter csv,int d,string route,string label,V pole) {
        bool dive=route=="dive", jink=route=="jink";
        bool fight=route=="fight" || route=="crew";
        bool defend=route=="guard" || fight || jink;
        bool raid=route=="raid" || defend || dive;
        var w=new World(); var s=w.Launch(1,"Pilot",d); w.Populate(raid);
        Need(w.automated && w.nodes.Count==32 && w.ships.Count==(raid?4:1),"bad population");
        Stage(w,s,route);
        var start=s.p; var track=new Track(start,pole);
        Face(w,s,Cross(pole,s.Up()).Unit());
        Need(Distance(s.p,start)<.01f,"turn displaced origin");
        int first=w.frame, setup=route=="free"||raid?0:first;
        double wind=0,minRig=1,minHull=100,minAir=100,rMin=start.Length(),rMax=rMin; int shots=0, last=0, attacker=0, lances=0;
        int contacts=0;
        while(track.gates<4 && w.frame-first<360*Hz && !s.Lost()) {
            int n=w.frame-first;
            if(dive || jink) {
                if(n%3==0) {
                    // Return to launch altitude from 300 degrees, allowing for coast.
                    int lift;
                    if(dive) lift=n<12*Hz?-1:track.angle>=300 && s.p.Length()<Orbit.Radius-5?1:0;
                    else if(track.angle<300) lift=n/(3*Hz)%2==0?-1:1;
                    else {
                        float error=Orbit.Radius-s.p.Length()-s.pitch*5;
                        lift=Abs(error)>1?Sign(error):0;
                    }
                    Act(w,"move",y:lift,z:n<42?1:0);
                }
            } else {
                if(n<42 && n%6==0) Act(w,"move",z:1);
                if(n==42) Act(w,"move");
                // A disabled helm drops its throttle. After the watch repairs it, press W anew.
                if(route=="crew" && n>42 && w.frame%3==0 && World.Helm(w.Player(1),s) && s.throttle<1)
                    Act(w,"move",z:1);
            }
            // OpenWorld/Raid.cs: a lookout can raise a field without cutting throttle.
            if(defend && w.frame%3==0 && s.flares>0 && s.rearm==0 &&
               w.shots.Any(b=>b.target==s.id && Distance(b.p,s.p)<170)) {
                Act(w,"room",(int)Room.Lookout); Act(w,"flare"); Act(w,"room",(int)Room.Helm);
            }
            if(route=="crew" && s.focus==0 && w.frame%3==0) {
                var enemy=w.ships.Where(q=>World.Enemy(s,q) && q.mode==Mode.Sailing && Distance(q.p,s.p)<450)
                    .OrderBy(q=>Distance(q.p,s.p)).FirstOrDefault();
                if(enemy!=null) Act(w,"focus",enemy.id,(int)Area.Drive);
            }
            if(fight && w.frame%3==0 && s.special==0 && World.Helm(w.Player(1),s)) {
                var t=w.ships.FirstOrDefault(q=>World.Enemy(s,q) && q.mode==Mode.Sailing && Distance(q.p,s.p)<180);
                if(t!=null) { Act(w,"special",t.id,(int)Area.Drive); lances++; }
            }
            var p=s.p; var bow=s.f; var mode=s.mode; w.Step();
            if(route=="crew" && mode!=s.mode) Console.WriteLine($"{d:00} {route} {label}: {w.frame} {mode}->{s.mode}, hull={s.hull:F2}, air={s.air:F2}, throttle={s.throttle}");
            wind+=Dot(Orbit.Wind(p,w.Time()),bow);
            track.Add(p,s.p,w.frame-setup);
            minRig=Min(minRig,w.Rigging(s)); minHull=Min(minHull,s.hull); minAir=Min(minAir,s.air);
            rMin=Min(rMin,s.p.Length()); rMax=Max(rMax,s.p.Length());
            if(s.lastHit!=0) attacker=s.lastHit; // OnLoss clears attribution and holes.
            foreach(var other in w.ships) if(other!=s && !other.docked && !other.Lost() && Abs(Distance(s.p,other.p)-24)<.001) contacts++;
            foreach(var b in w.shots) if(b.target==s.id && b.id>last) { last=b.id; shots++; }
            Need(s.rig==0 && s.plates==0 && s.level==0 && s.Power()==1 && s.nav==0,"not stock");
            Need(s.p.Length()>=Orbit.Floor-.01 && s.p.Length()<=Orbit.Ceiling+.01,"left shell");
        }
        int frames=w.frame-setup; double seconds=frames/(double)Hz;
        string status=s.Lost()?s.mode.ToString():"lap";
        if(s.Lost()) {
            Need(raid && shots>0 && attacker!=0 && track.gates<4 && (s.air==0 || s.hull==0),"unexplained loss");
            Need(route!="crew",$"{d} {label}: crew strategy lost the ship at {track.angle:F2} deg");
            if(track.Gap(s.p)<99) Reject(()=>track.Accept(s.p),"no signed revolution",$"live {d:00} {route} {status} at {track.angle:F2} deg inside 99 m");
        } else {
            track.Accept(s.p);
            // A forced separation can push the ship sideways. Still require the full
            // signed winding and return inside one Motion separation (not 99 m).
            int tolerance=contacts>0?24:3;
            Need(track.Gap(s.p)<tolerance && track.maxLat<1.1 && track.opposite<(contacts>0?1.1:.15) &&
                 s.throttle==1 && Abs(track.arc-360)<.25 &&
                 (dive ? rMin<=Orbit.Floor+.01 : jink ? rMax-rMin>30 : Abs(track.path-Tau*start.Length())<tolerance),
                 $"{d}/{route}/{label}: gap={track.Gap(s.p)} arc={track.arc} min={rMin}, off={track.maxLat} anti={track.opposite} contacts={contacts} err={track.path-Tau*start.Length()}");
        }
        csv.WriteLine($"{d:00},{route},{label},{status},{setup},{first-setup},{track.split[0]},{track.split[1]},{track.split[2]},{frames},{seconds:F3},{track.angle:F4},{track.back:F4},{track.maxLat:F3},{track.opposite:F3},{track.Gap(s.p):F3},{track.path:F2},{wind/(w.frame-first):F4},{minRig:F4},{minHull:F2},{minAir:F2},{shots},{6-s.flares},{lances},{70-s.ammo},{rMin:F2},{rMax:F2},{contacts},{track.Proof}");
    }
}
