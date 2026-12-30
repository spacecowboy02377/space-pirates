using System;
using System.IO;
using Solar;
using static Solar.V;

static partial class Orbital {
    // SailingTrial's five real belt berths. Home is a separate manoeuvre, never a shortcut.
    static void Chart() {
        using var csv=new StreamWriter("chart.csv");
        csv.WriteLine("hull,pole,stops,net_deg,antipode_deg,closure_m,elapsed_fr,seconds,berth_fr,dock_fr,dock_m,origin,normal,q1,q2,q3,finish");
        foreach(int d in Hulls) foreach(int sign in new[]{1,-1}) {
            var w=new World(); var s=w.Launch(1,"Pilot",d); w.Populate(false);
            var t=new Track(s.p,X*sign); int stops=0; V finish=default;
            void Advance() {
                Need(w.frame<400*Hz && World.Helm(w.Player(1),s),"chart timeout");
                var p=s.p; w.Step();
                if(t.gates==4) return;
                t.Add(p,s.p,w.frame);
                if(t.gates==4) finish=s.p;
            }
            int[] ids=sign>0?new[]{2,11,16,25,2}:new[]{2,25,16,11,2};
            foreach(int id in ids) {
                for(int i=0;i<2*Hz;i++) Advance();
                Act(w,"course",id);
                while(s.nav!=0) Advance();
                for(int i=0;i<Hz;i++) Advance();
                var node=w.nodes.Find(n=>n.id==id);
                Need(Distance(s.p,node.p)<=54 && s.v.Length()<=8 && s.throttle==0,"not berthed");
                stops++;
            }
            int berth=w.frame;
            if(sign<0) {
                if(d==2) Reject(()=>t.Accept(s.p),"no signed revolution",$"five retrograde stops, {t.angle:F3} deg");
                for(int i=0;i<2*Hz;i++) Advance();
                Act(w,"course",25);
                while(s.nav!=0 && t.gates<4) Advance();
            }
            t.Accept(finish);
            Act(w,"course",-1);
            while(s.nav!=0) Advance();
            var gap=Distance(s.p,Orbit.Port()); Act(w,"dock");
            Need(stops==5 && gap<=99 && s.docked,"dock failed");
            csv.WriteLine($"{d:00},{(sign>0?"+X":"-X")},{stops},{t.angle:F4},{t.opposite:F3},{t.Gap(finish):F3},{t.split[3]},{t.split[3]/30d:F3},{berth},{w.frame},{gap:F2},{t.Proof}");
        }
    }
}
