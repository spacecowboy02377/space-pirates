// Optional offline route finder, never attached to a live game. Which ordinary Solo Raid
// manoeuvres will draw suitable fire? Only real orders and natural incoming shots.
using System;
using System.Linq;
using Solar;

foreach (int design in new[]{2,5,10,24}) {
    foreach (int lift in (args.Length==0 ? new[]{0} : Array.ConvertAll(args,int.Parse))) {
        var w=new World(); var s=w.Launch(1,"Spar",design,4); w.Populate(true);
        w.Act(1,new Order{op="assist"});
        Console.Write($"{design:D2} lift {lift}: ");
        int seen=0;
        for (int i=0;i<30*86&&!s.Lost();i++) {
            if(i<Math.Abs(lift)&&i%8==0) w.Act(1,new Order{op="move",y=Math.Sign(lift)});
            if(i==Math.Abs(lift)) w.Act(1,new Order{op="move"});
            w.Step();
            foreach (var b in w.holes.Where(b=>b.ship==s.id&&b.id>seen)) {
                seen=b.id;
                Console.Write($"{w.Time():F1} {b.zone}:{Math.Ceiling(b.loss)} ({b.at.x:F1},{b.at.y:F1},{b.at.z:F1}); ");
            }
        }
        Console.WriteLine($"end {w.Time():F1}");
    }
}
