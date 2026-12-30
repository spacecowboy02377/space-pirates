using System;
using System.Linq;
using Solar;
using static Solar.V;
using static System.Math;

static partial class Trial {
    static string Click(Run r,int mark) {
        var ui=r.ui;
        if(mark==0)ui.Press("ore");
        else {
            ui.Press("tab:1");
            var row=ui.View().items.Single(i=>i.key=="target:"+mark);
            Need(row.text.Contains(" · "+mark+" /"),"mark not visible");
            ui.Press(row.key);ui.Press("tab:1");
        }
        var view=ui.View();
        Need(view.tab==0 && view.canPilot && view.locked==(mark==0?2:mark),"wrong target");
        string name=view.target.Replace(" · "," #");
        r.Note(mark==0?"N: "+name:"Tab > "+name+" > Tab");
        return name;
    }
    static void Novice(int hull,int direction,string fault) {
        var r=new Run(hull,fault,direction);var ui=r.ui;var s=r.ship;
        int[] marks=direction>0?new[]{0,11,16,25,2}:new[]{0,25,16,11,2,25};
        for(int k=0;k<marks.Length;k++) {
            int id=marks[k];var label=Click(r,id);
            r.Wait((fault=="browse"?8:2)*Hz);int start=r.tick;
            void Plot() {
                ui.Press("course"); r.Note("Enter: "+label);
                Need(s.nav==ui.Target,"pilot did not engage");
            }
            Plot();
            string error="none";double coast=0,drift=0;
            if(k==1 && fault!="chart" && fault!="browse") {
                r.Wait(10*Hz);
                Need(s.nav==ui.Target && s.throttle>.95,"not cruising before interruption");
                var p=s.p;
                if(fault=="nudge") {r.Hold(9,x:-1);error="A";}
                else if(fault=="cancel"){ui.Press("course");r.Note("Enter: cancel");error="Enter";}
                else {ui.Press("brake");r.Note("C");error="C";}
                Need(s.nav==0 && ui.Target==(id==0?2:id),"manual pilot interruption");
                r.Wait(4*Hz-(fault=="nudge"?9:0));
                coast=Distance(p,s.p);drift=s.v.Length();
                Need(fault=="stop"?drift<.1:drift>20,"unexpected cancel motion");
                Plot();
            }
            if(direction<0 && k==marks.Length-1) {
                // Select (do not plot) the port. Turn home on a visible range rise,
                // not a hidden position test, rather than continuing to #25.
                r.Wait(Hz);
                ui.Press("tab:1");ui.Press(ui.View().items.Single(i=>i.key=="target:-1").key);
                ui.Press("tab:1"); r.Note("Tab > Anchorage > Tab (no Enter)");
                Need(s.nav==25 && ui.Target==-1,"observing range changed course");
                double closest=Round(ui.View().distance);
                while(s.nav!=0) {
                    r.Wait(15);double now=Round(ui.View().distance);
                    closest=Min(closest,now);
                    if(closest<180 && now>=closest+15)break;
                }
                Need(s.nav!=0,"missed Anchorage flyby");
                break;
            }
            while(s.nav!=0)r.Wait(1);
            r.Wait(Hz);
            var view=ui.View();
            Need(view.distance<=54 && view.speed<=8 && s.throttle==0,$"{r.key} {label} failed berth {view.distance} m {view.speed} m/s");
            r.Note("berthed: "+label);
            legs.WriteLine($"{r.key},{k+1},{label},{error},{coast:F2},{drift:F2},{(r.tick-start)/30d:F2},{view.distance:F2},{view.speed:F2}");
        }
        Need(r.track.finish!=0,$"{r.key} last leg ended at {r.track.net:F1} deg");
        r.Finish();
        r.Note("P"); int home=r.tick;ui.Press("home");Need(s.nav==-1,"P failed");
        while(s.nav!=0 && r.tick<700*Hz) r.game.Tick();
        Need(s.nav==0,"home timed out");
        Need(Distance(s.p,Orbit.Port())<99,"home outside docking range");
        double gap=Distance(s.p,Orbit.Port());
        r.Note("O");ui.Press("dock");Need(s.docked,"O failed");
        returns.WriteLine($"{r.key},{home/30d:F2},{r.tick/30d:F2},{gap:F2}");
    }
}
