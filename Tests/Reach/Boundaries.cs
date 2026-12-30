using System;
using System.Linq;
using Solar;

static partial class Reach {
    // Crossing the full room rules out a route that only works from the spawn pad.
    static int CrossRoom(Site site, Room room) {
        var w=new World(); var s=w.Launch(1,"Crossing",site.Design,3); var h=w.Player(1);
        w.Populate(false); Act(w,h,"assist"); RoomOrder(w,h,room);
        var end=Service(site.At,room);
        float x=end.x>=0?-1:1, z=end.z>=0?-1:1;
        for (int i=0;i<11;i++) { Act(w,h,"move",x:x,z:z); Step(w,12); }
        Act(w,h,"move");
        var start=Feet(h);
        Need(start.z*z>=(room==Room.Deck ? (z<0?9.19f:15.39f):15.99f),"did not reach opposite end");
        var b=w.Hit(s,site.Zone,site.Damage,contact:site.At);
        Need(w.Nearby(h,s).type!=Touch.Patch,"remote E prompt");
        float gap=V.Distance(start,end); int steps=0;
        Act(w,h,"patch",b.id);
        while (h.job==0 && steps<170) {
            float next=V.Distance(Feet(h),end);
            Need(h.walk==b.id && Math.Abs(gap-next-6*World.Dt)<.0001f,"non-progress or teleport en route: "+site);
            gap=next; w.Step(); steps++;
        }
        Need(h.job==b.id && gap<1.1f && b.install==w.frame+Place,"did not arrive at terminal");
        Step(w,Place); Need(b.done==w.frame+Fill && h.tank>2 && h.hp==h.MaxHealth(),"no return margin");
        RoomOrder(w,h,Room.Cabin); Step(w,Fill);
        Need(!b.open && w.holes.Contains(b)==(room==Room.Cabin),"crossing robot failed");
        return steps;
    }
    static void Crossings() {
        int count=0,maxDeck=0,maxInside=0,maxKeel=0;
        foreach (int design in Designs) {
            var cases=Mesh(design).ToList();
            foreach (int side in new[]{-1,1}) foreach (int travel in new[]{-1,1}) {
                var nearSide=cases.Where(q=>q.At.x*side>0);
                var end=nearSide.Where(q=>q.Zone==(travel>0?Area.Bow:Area.Stern)).MaxBy(q=>q.At.z*travel);
                var keel=nearSide.Where(q=>q.Zone==Area.Keel).MaxBy(q=>q.At.z*travel);
                maxDeck=Math.Max(maxDeck,CrossRoom(end,Room.Deck));
                maxInside=Math.Max(maxInside,CrossRoom(end,Room.Cabin));
                maxKeel=Math.Max(maxKeel,CrossRoom(keel,Room.Underbelly)); count+=3;
            }
        }
        Console.WriteLine($"PASS {count} opposite-corner routes at 6 m/s; max movement steps: deck {maxDeck}, cabin {maxInside}, underbelly {maxKeel}");
    }
    static void Deadline() {
        var site=Landmarks(5).First(v=>v.Zone==Area.Hull);
        (World,Ship,Hand,Breach) Start() {
            var w=new World(); var s=w.Launch(1,"Late",5,3); var h=w.Player(1); w.Populate(false);
            Act(w,h,"assist"); RoomOrder(w,h,Room.Cabin);
            var b=w.Hit(s,site.Zone,site.Damage,contact:site.At);
            return (w,s,h,b);
        }
        var (sample,test,_,_)=Start();
        Until(sample,test.Lost,4000,"uncapped reserve");
        Need(test.mode==Mode.Suffocated,"unexpected loss mode");
        foreach (int early in new[]{1,0}) {
            var (w,s,h,b)=Start(); var site2=Service(b.at,Room.Cabin);
            while (w.frame<90 && V.Distance(Feet(h),site2)>=1) {
                V d=(site2-Feet(h)).Unit(); Act(w,h,"move",x:d.x,z:d.z); w.Step();
            }
            Act(w,h,"move"); int finish=sample.frame-early;
            Step(w,finish-Place-Fill-w.frame);
            var prompt=w.Nearby(h,s); Need(prompt.type==Touch.Patch && prompt.slot==b.id,"last chance prompt");
            Act(w,h,"use",(int)prompt.type,prompt.slot); Step(w,Place);
            Need(b.done==finish,"late launch"); Step(w,Fill-1);
            Need(!s.Lost() && b.open && w.frame+1==finish,"premature loss or seal"); w.Step();
            if (early==1) {
                Need(!s.Lost() && !b.open && b.skin && s.air>0,"one tick of gas erased");
                Complete(w,s,b,Room.Deck,false,false);
            } else {
                Need(s.mode==Mode.Suffocated && !w.holes.Any() && h.job==0,"last gas must be charged before sealing");
                Step(w,152); Act(w,h,"relaunch"); var next=w.Find(h.ship);
                Need(next!=null && next.id!=s.id && next.hull==100 && next.air==100,"wreck state leaked to relaunch");
                Until(w,()=>next.protection==0,370,"relaunch grace stuck");
                var fresh=w.Hit(next,site.Zone,site.Damage,contact:site.At);
                RoomOrder(w,h,Room.Deck); Denied(w,h,b); Complete(w,next,fresh,Room.Deck,false,false);
            }
        }
        Console.WriteLine($"PASS natural reserve exhaustion: seal on tick {sample.frame-1} saves ship, {sample.frame} loses it; fresh repair after relaunch");
    }
    static void Disabled() {
        // Healthy pressure alone must not clear structural or engine disablement.
        var w=new World(); var s=w.Launch(1,"Drift",24,3); w.Populate(false);
        var hull=Landmarks(24).Where(p=>p.Shell).Take(3).ToArray();
        for (int i=0;i<hull.Length;i++) w.Hit(s,hull[i].Zone,i==2?24:31,contact:hull[i].At);
        w.Hit(s,Area.Drive,42,contact:Landmarks(24).First(t=>t.Zone==Area.Drive).At);
        Need(s.mode==Mode.Drifting && s.hull==14 && w.Leaks(s)==3,"disablement fixture");
        bool sealedOnly=false, earlyPlate=false;
        for (int i=0;i<2400 && w.holes.Any();i++) {
            w.Step();
            bool stalled=s.hull<18 || w.Loss(s,Area.Drive)>=38;
            Need(s.mode==(stalled?Mode.Drifting:Mode.Sailing),"ship stranded or prematurely released");
            sealedOnly|=w.Leaks(s)==0 && s.hull==14;
            earlyPlate|=s.combat>0 && w.holes.Any(b=>b.skin && !b.open && b.worker!=0);
        }
        Need(sealedOnly && earlyPlate && !w.holes.Any() && s.hull==100 && s.mode==Mode.Sailing,"watch did not prioritize critical plates");
        Console.WriteLine("PASS 24 emergency watch plates at 14 hull while combat lock active; drift ends only with structure and drive restored");
    }
}
