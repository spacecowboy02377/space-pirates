using System;
using Solar;
using static Solar.Orbit;
using static System.MathF;

static partial class NavigationChecks
{
    static V Local(Ship ship,V point)
    {
        V delta=point-ship.p;
        return new V(V.Dot(delta,ship.Right()),V.Dot(delta,ship.Up()),V.Dot(delta,ship.f));
    }

    static void Tracking()
    {
        int repeats=0;
        float biggestMoonJump=0;
        foreach (int d in Hulls)
        {
            var game=Start(d);
            var w=game.State;
            var s=game.Vessel;
            var ui=new Instruments(game);
            Place(s,Y*Orbit.Floor,0);
            var target=w.Launch(2,"runner",d);
            Place(target,Moon(World.Dt).Unit()*Orbit.Ceiling,90);
            ui.Press("target:"+target.id);
            var baseline=new V[7];
            for (int area=0; area<7; area++) baseline[area]=Local(target,World.Aim(target,area));
            for (int i=0; i<30*600; i++)
            {
                if (i<36 && i%6==0) Move(w,2,z:1);
                if (i>0 && i%450==0) Move(w,2,x:i%900==0?-1:1);
                Tick(w);
                if (i%150==0) CheckAim(w,s,target,ui,baseline);
            }
            // A late-clock window, not a claim to have integrated seven days of flight.
            w.frame=7*24*60*60*30;
            for (int i=0; i<300; i++)
            {
                float old=w.Time();
                Tick(w);
                float jump=V.Distance(Moon(old),Moon(w.Time()));
                if (w.Time()==old) repeats++;
                biggestMoonJump=Max(biggestMoonJump,jump);
                if (i%30==0) CheckAim(w,s,target,ui,baseline);
            }
        }
        Console.WriteLine($"Late clock diagnostic only | frame preset to day 7, four 300-tick windows: {repeats} repeated float timestamps, max Moon step {biggestMoonJump:F2} m");
    }

    static void CheckAim(World w,Ship s,Ship target,Instruments ui,V[] baseline)
    {
        var copy=Snapshot(w);
        var other=copy.Find(target.id);
        var delta=target.p-s.p;
        for (int area=0; area<7; area++)
        {
            ui.Press("area:"+area);
            var view=ui.View();
            var pose=Local(target,view.aimPoint);
            bool ok=view.locked==target.id && view.zone==area && view.aimPoint.Finite() &&
                    V.Distance(pose,baseline[area])<.002f && V.Distance(World.Aim(other,area),view.aimPoint)<.001f &&
                    V.Distance(view.point,target.p)==0 && V.Distance(view.moon,Moon(copy.Time()))==0 &&
                    V.Distance(view.wind,Wind(copy.Find(s.id).p,copy.Time()))==0 && Abs(view.distance-delta.Length())<.001f &&
                    Abs(view.bearing-Atan2(V.Dot(delta,s.Right()),V.Dot(delta,s.f))*180/PI)<.001f;
            Check("dynamic aim, heading, Moon and wind",ok,$"hull {target.design:D2}, frame {w.frame}, area {area}");
        }
    }
}
