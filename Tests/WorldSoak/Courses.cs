using System;
using Solar;
using static Solar.Orbit;
using static System.MathF;

static partial class NavigationChecks
{
    // Use actual interaction gates, not merely a nav flag. Sailing and disabled ships retain pursuit.
    static bool Arrive(World w, Ship s, int target, out float distance)
    {
        Require(w.Destination(s,target,out var q,out float stop), "invalid route setup");
        Require(w.Act(1,new Order { op="course", n=target }), "course rejected");
        var other=w.Find(target);
        for (int i=0; i<5400; i++)
        {
            Tick(w);
            if (s.nav==0 || (other!=null && V.Distance(s.p,q)<=stop+3 && s.v.Length()<.3f)) break;
        }
        Tick(w,60);
        distance=V.Distance(s.p,q);
        if (target==-1) return s.nav==0 && w.Act(1,new Order { op="dock" });
        if (other==null) return s.nav==0 && w.Act(1,new Order { op="mine", n=target });
        return s.nav==target && (other.mode==Mode.Drifting ? w.CanBoard(s,other) : distance<=stop+3 && s.v.Length()<1);
    }

    static void Opposition(int d, int heading, string kind, float factor)
    {
        var w=new World();
        var s=w.Launch(1,"navigator",d);
        int id=-1;
        if (kind=="ore") { w.SeedBelt(); id=w.nodes[0].id; }
        if (kind=="ship" || kind=="disabled")
        {
            var other=w.Launch(2,"quarry",10);
            if (kind=="disabled") w.Hit(other,Area.Drive,40);
            id=other.id;
        }
        Require(w.Destination(s,id,out var q,out float stop), "no destination");
        // Sample the far hemisphere on both sides of the braking threshold in metres.
        float offset=Asin(factor*stop/q.Length());
        Place(s, (q.Unit()*-Cos(offset)+Z.Plane(q.Unit()).Unit()*Sin(offset))*q.Length(),heading);
        float projected=(q-s.p).Plane(s.Up()).Length();
        bool arrived=Arrive(w,s,id,out float distance);
        string band=factor==0 ? "exact antipode" : Abs(factor)<1 ? "99% stop, far side" : "101% stop, far side";
        Check(kind+" / "+band,arrived,$"hull {d:D2} yaw {heading}, projected {projected:F2}/{stop:F0}, end {distance:F1} m, nav {s.nav}");
        if (heading==0) Snapshot(w);
    }

    static void Courses()
    {
        Console.WriteLine("Route grid | hulls 02/05/10/24 | local yaw 0..315 every 45 deg | stop factors 0,+/-0.99,+/-1.01 | timeout 180 s + 2 s settle");
        foreach (int d in Hulls)
        {
            foreach (int heading in Headings)
            {
                foreach (string kind in new[]{"port","ore","ship","disabled"})
                    foreach (float factor in new[]{0f,-.99f,.99f,-1.01f,1.01f}) Opposition(d,heading,kind,factor);
                int k=0;
                foreach (V axis in new[]{X,X*-1,Y,Y*-1,Z,Z*-1,new V(1,1e-5f,0),new V(-1,0,-1e-5f)})
                {
                    var w=new World();
                    var s=w.Launch(1,"polar",d);
                    float r=k++%2==0 ? Orbit.Floor : Orbit.Ceiling;
                    Place(s,axis.Unit()*r,heading);
                    bool success=Arrive(w,s,-1,out var end);
                    Check(k==4 ? "-Y cardinal to port (near antipode)" : "remaining cardinal and near-pole to port",
                          success,$"hull {d:D2} yaw {heading}, axis {k}, end {end:F2} m");
                    if (heading==90) Snapshot(w);
                }
                var chase=new World();
                var pursuer=chase.Launch(1,"hunter",d);
                var runner=chase.Launch(2,"runner",5);
                Place(pursuer,X*Orbit.Floor,heading);
                Place(runner,new V(Cos(.42f),0,Sin(.42f))*Radius,90);
                Require(chase.Act(1,new Order { op="course", n=runner.id }),"moving target");
                for (int i=0; i<1800; i++)
                {
                    if (i==0 || i==6) Move(chase,2,z:1);
                    if (i==14) Move(chase,2);
                    Tick(chase);
                    if (i==45 || i==1799) Snapshot(chase);
                }
                float gap=V.Distance(pursuer.p,runner.p);
                Check("moving intercept at 60 s (slower quarry)",pursuer.nav==runner.id && gap<=125 && runner.v.Length()>10,
                      $"hull {d:D2} yaw {heading}, gap {gap:F1} m");
            }
            // All seeded deposits from the launch point, not the single node from Tests/Simulation.
            var belt=new World();
            belt.SeedBelt();
            for (int n=0; n<belt.nodes.Count; n++)
            {
                var w=new World();
                var s=w.Launch(1,"miner",d);
                w.SeedBelt();
                int heading=Headings[n%Headings.Length];
                Place(s,s.p,heading);
                bool mined=Arrive(w,s,w.nodes[n].id,out var gap);
                Check("launch to every seeded deposit",mined,$"hull {d:D2} yaw {heading}, node {n}, gap {gap:F2} m");
            }
        }
    }
}
