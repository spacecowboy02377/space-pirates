using System;
using System.IO;
using System.Linq;
using Solar;
using static Solar.V;
using static System.Math;

static partial class Bench {
    public static Bolt Untrimmed() => LaunchAt(2,3570,0,0,0).bolt;
    public static void Export() {
        File.WriteAllText("curves.csv",Tables["curves.csv"].ToString());
        File.WriteAllText("range.csv",Tables["range.csv"].ToString());
    }
}

static partial class Orbital {
    static void CommonBore(Bolt b,V desired) => Need(Distance(b.v.Unit(),desired)<1e-6f,"different launch bearing");
    static void WindTrials() {
        var neutral=Bench.Untrimmed();
        Reject(()=>CommonBore(neutral,Z),"different launch bearing",$"neutral cannon mistaken for +Z bore, vx/unit={neutral.v.Unit().x:F6}");
        using var csv=new StreamWriter("shots.csv");
        csv.WriteLine("hull,weapon,test,frame,range_m,wind_right,wind_along,wind_bow,init_right_mps,dv1_right_mps,offset20_m,bend20_m,offset300_m,bend300_m,end_right_m,end_bend_m,flight_fr,zone,loss");
        foreach(int d in Hulls) foreach(int kind in Enumerable.Range(0,4)) {
            foreach(int frame in new[]{3570,5670}) foreach(int range in new[]{65,420}) {
                Shot(csv,d,kind,"cross",frame,range);
                Shot(csv,d,kind,"axial",frame,range);
            }
            Shot(csv,d,kind,"stern");
            Shot(csv,d,kind,"bow");
            Shot(csv,d,kind,"rear");
            if(kind==2) Shot(csv,d,kind,"lookout");
        }
    }

    static readonly string[] Rounds={"cannon","missile","repeater","laser"};
    static void Shot(StreamWriter csv,int d,int kind,string test,int seed=0,int range=0) {
        var w=new World {frame=seed}; var s=w.Launch(1,"Gunner",d); var t=w.Launch(2,"Target",d);
        bool staged=range!=0, watch=test=="lookout";
        int slot=watch?1:test=="rear"?6:4; var room=watch?Room.Lookout:Room.Gun;
        var mount=watch?World.Seat(room,slot):World.Muzzle(d,slot);
        var area=Area.Hull;
        if(staged) {
            // RigTrial phases. Port gun fires across (+Z) or exactly against/with launch wind.
            // Present the target's stern; no pose, speed or wind edits after the trigger.
            s.f=test=="cross"?X:Z*-1;
            var muzzle=s.At(mount.x,mount.y,mount.z);
            var bore=test=="cross"?Z:Orbit.Wind(muzzle,w.Time())*(seed==3570?-1:1);
            t.p=muzzle+bore*range;
            t.f=bore.Plane(t.Up()).Unit();
            Need(t.p.Length()>=Orbit.Floor && t.p.Length()<=Orbit.Ceiling,"outside sailing shell");
        } else {
            w.Populate(false);
            if(test=="rear" || watch) {
                Face(w,s,X);
                Need(Dot((t.p-s.p).Unit(),s.f)<-.999,"target not astern");
                if(!watch) {
                    Act(w,"room",(int)room,slot);
                    Need(!w.Act(1,new Order{op="fire",n=t.id,m=(int)area,k=kind}) && w.shots.Count==0 &&
                         s.ammo==70 && w.PostDelay(s,w.Player(1))==0 && s.combat==0,"dead-astern shot admitted or charged");
                    Act(w,"room",(int)Room.Helm);
                    Face(w,s,X*.8f+Z*.6f);
                    Need(Dot((t.p-s.p).Unit(),s.f)<-.75,"not rear quarter");
                }
            } else {
                var away=(t.p-s.p).Plane(t.Up()).Unit();
                Face(w,t,test=="stern"?away:away*-1,id:2);
                area=test=="stern"?Area.Stern:Area.Bow;
            }
        }
        string key=$"{d:00} {Rounds[kind]} {test} {seed}/{range}";
        Act(w,"room",(int)room,slot);
        Act(w,"fire",t.id,(int)area,kind);
        var b=w.shots.Single(); var from=b.p; var v=b.v; int start=w.frame;
        var aim=World.Aim(t,(int)area)-from; var ray=aim.Unit(); var right=Cross(s.Up(),ray).Unit();
        var wind=Orbit.Wind(from,w.Time());
        float wr=Dot(wind,right), along=Dot(wind,ray), wb=Dot(wind,s.f), vx=Dot(v,right), slope=vx/Dot(v,ray);
        Need(b.kind==kind && b.owner==s.id && b.target==t.id && b.gunner==1 && s.ammo==69 &&
             Distance(from,s.At(mount.x,mount.y,mount.z))<.001 && t.v.Length()==0,"bad trigger: "+key);
        int sign=seed==3570?-1:1;
        if(test=="cross") Need(wr*sign>.8 && wb*sign>.8,"bad stern/head crosswind: "+key);
        if(test=="axial") {
            Need(along*sign>.99999,"bad following/opposing wind: "+key+" actual dot="+along);
            CommonBore(b,ray);
        }
        if(!staged) Need(aim.Length()<65 && wr>.6,"not close with beam wind: "+key);
        float? near=null,far=null; float first=0;
        while(w.shots.Count>0 && w.frame-start<180) {
            var a=b.p-from; w.Step(); var c=b.p-from;
            if(w.frame==start+1) first=Dot(b.v-v,right);
            float? Gate(float plane) {
                float z0=Dot(a,ray), z1=Dot(c,ray);
                if(z0>plane || z1<plane) return null;
                return Dot(a+(c-a)*((plane-z0)/(z1-z0)),right);
            }
            near??=Gate(20); far??=Gate(300);
        }
        var hit=w.holes.SingleOrDefault();
        Need(w.shots.Count==0 && near.HasValue && far.HasValue==(range==420),"incomplete gates: "+key);
        float? bend=near-20*slope, bendFar=far-300*slope;
        if(test=="axial") {
            // The launch wind is exactly axial, not the next tick's weather.
            Need(Abs(first)<.01 && Abs(bend.Value)<.01,"spurious axial kick: "+key);
        } else {
            Need(first*sign>0 && bend*sign>0,"wrong near bend: "+key);
            if(far.HasValue) Need(bendFar*sign>bend*sign && far*sign>0,"wrong far bend: "+key);
        }
        if(range!=420) Need(hit!=null,"close miss: "+key);
        if(test=="cross" && range==65) Need(hit.zone==Area.Stern,"unexpected stern contact: "+key);
        if(!staged) Need(hit.zone==area,"wrong close hit zone: "+key);
        if(hit!=null) Need(hit.ship==t.id && hit.loss==b.damage && t.lastHit==s.id,"wrong victim: "+key);
        var receipt=w.events.Single(e=>e.who==1 && (e.kind=="impact" || e.kind=="miss"));
        Need((receipt.kind=="impact")== (hit!=null) && Distance(receipt.at,b.p)<.001,"bad receipt: "+key);
        var end=b.p-from; float dx=Dot(end,right);
        csv.WriteLine($"{d:00},{Rounds[kind]},{test},{start},{aim.Length():F3},{wr:F5},{along:F5},{wb:F5},{vx:F5},{first:F6},{near:F5},{bend:F5},{far:F5},{bendFar:F5},{dx:F5},{dx-Dot(end,ray)*slope:F5},{w.frame-start},{hit?.zone.ToString()??"miss"},{hit?.loss??0}");
    }
}
