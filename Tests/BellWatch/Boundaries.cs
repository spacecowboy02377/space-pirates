using System;
using System.Linq;
using Solar;

static partial class Bell {
    // Construct adversarial geometry, not fabricated arrivals: cross with authority-checked World.Act.
    static void Boundaries(){
        var g=new GameSession();g.Begin(new Passage{name="Captain",design=24,crew=3});
        var w=g.State;var t=g.Vessel;var a=w.Launch(11,"Echo",24,6);var b=w.Launch(21,"Echo",24,6);
        a.p=t.At(42,0,0);b.p=t.At(-42,0,0);
        foreach(var ship in new[]{a,b})for(int i=1;i<6;i++)Need(w.Enlist((ship==a?11:21)+i,"Echo",ship.id)!=null,"no berth");
        var ui=new Instruments(g);ui.View();
        w.Hit(t,Area.Drive,42,a.id);w.Hit(t,Area.Hull,8,b.id);
        void Board(int id){Need(w.Act(id,new Order{op="board",n=t.id}),"board failed: "+id);}
        string[] See(string key,params string[] expected){
            var actual=Capture(key,g,ui.View());
            if(!before)Need(expected.SequenceEqual(actual),key+" expected "+string.Join(" / ",expected)+" got "+string.Join(" / ",actual));
            return actual;
        }
        string A(int n)=>$"{n} boarded #{t.id} from #{a.id}";
        string B(int n)=>$"{n} boarded #{t.id} from #{b.id}";
        const string Single="Echo boarded Secondhand Ghost",Leak="Hull breached • losing air";
        Board(11);Board(21);Board(12);Board(22);Board(13);
        See("twins",A(3),B(2),Leak,"Drive damaged");
        // Distinct target with identical model/name; a rival's arrival is not a home event.
        w.Say(a,"alarm","Other ship only");w.Say(b,"alarm","Other ship only");
        See("unseen",A(3),B(2),Leak,"Drive damaged");
        // A false friend (including a legit callsign containing 'boarded') is never a grouping key.
        w.Say(t,"alarm",Single);w.Say(t,"alarm",Single);
        See("unmarked",Single,Single,A(3),B(2));
        Board(14);w.Say(t,"breach",Leak);Board(15);
        See("interleaved",A(5),Leak,Single,Single);
        g.Tick();Board(16);
        See("next-tick",Single,A(5),Leak,Single);
        Board(23);Board(24);
        See("second-burst",B(2),Single,A(5),Leak);
        var old=ui.View();var oldText=Codec.Print(old);
        ui.Press("tab:8");var log=ui.View();
        if(!before)Need(log.items.Count(i=>i.text.Contains(Single))==12&&log.items.All(i=>!i.text.Contains("Other ship only")),"same names collapsed in log or foreign disclosure");
        ui.Press("tab:0");
        // Evict the oldest visible members while the newest representative ID does not change.
        for(int i=0;i<24;i++)w.Say(a,"click","foreign");
        See("evicted");ui.Press("tab:8");var later=ui.View();Capture("log-after-eviction",g,later);
        if(!before)Need(later.items.Select(i=>i.text).SequenceEqual(log.items.Select(i=>i.text)),"log lost the first hand or warning on eviction");
        Need(oldText==Codec.Print(old),"reused/mutated a previous view");
        Console.WriteLine("PASS opposing namesakes, hidden hulls, unmarked alerts, interleaving, ticks, rolling history");
    }
}
