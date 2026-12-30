using System;
using Solar;
using static Solar.Orbit;
using static System.MathF;

static partial class NavigationChecks
{
    static void Limits()
    {
        foreach (int d in Hulls)
        {
            foreach (int heading in Headings)
            {
                var w=new World();
                var s=w.Launch(1,"low orbit",d);
                Place(s,X*Orbit.Floor,heading);
                var initial=s.Up();
                var normal=V.Cross(initial,s.f);
                double phase=0;
                float drift=0;
                for (int i=0; i<7200 && phase<2*Math.PI; i++)
                {
                    if (i<36 && i%6==0) Move(w,1,z:1);
                    var prev=s.Up();
                    Tick(w);
                    phase+=Atan2(V.Dot(normal,V.Cross(prev,s.Up())),V.Dot(prev,s.Up()));
                    drift=Max(drift,Abs(s.p.Length()-Orbit.Floor));
                }
                Check("compact polar orbit: signed lap and return",phase>=2*Math.PI && V.Distance(initial,s.Up())<.005f && drift<1,
                      $"hull {d:D2} yaw {heading} phase {phase:F3} drift {drift:F3} m");
                Snapshot(w);
            }
            foreach (int sign in new[]{-1,1})
            {
                string edge=sign<0 ? "floor" : "ceiling";
                float limit=sign<0 ? Orbit.Floor : Orbit.Ceiling;
                var game=Start(d);
                var w=game.State;
                var ui=new Instruments(game);
                var s=game.Vessel;
                var prior=s.p;
                // Hold only Q or E until the ship has been clamped for multiple seconds.
                for (int i=0; i<840; i++)
                {
                    if (i==810) prior=s.p;
                    if (i%6==0) Move(w,1,y:sign);
                    Tick(w);
                }
                float actual=V.Distance(prior,s.p);
                var view=ui.View();
                float wire=Snapshot(w).Find(s.id).v.Length();
                Require(Abs(s.p.Length()-limit)<.01f && actual<.01f, "failed to hold limit");
                Check(edge+" speed vs last 1 s displacement",Abs(view.speed-actual)<.2f && Abs(wire-actual)<.2f,
                      $"hull {d:D2}, moved {actual:F4} m, HUD {view.speed:F2} + snapshot {wire:F2} m/s");
                ui.Press("brake");
                Tick(w,120);
                Check(edge+" brake recovery",s.v.Length()<.1f && s.nav==0,$"speed {s.v.Length():F2}");

                // Two valid, initially disjoint ships. Only the inner ship receives thrust toward the wall.
                var pair=new World();
                var outer=pair.Launch(1,"pinned",d);
                var ram=pair.Launch(2,"press",5);
                Place(outer,Y*limit,0);
                Place(ram,Y*(limit-sign*25),180);
                int outside=0;
                float peak=0;
                for (int i=0; i<150; i++)
                {
                    if (i%6==0) Move(pair,2,y:sign);
                    Tick(pair,collision:true);
                    float overshoot=(outer.p.Length()-limit)*sign;
                    if (overshoot>.01f) outside++;
                    peak=Max(peak,overshoot);
                }
                float radial=Snapshot(pair).Find(outer.id).p.Length();
                Check(edge+" after radial ship contact",outside==0,$"hull {d:D2}, {outside}/150 outside, peak {peak:F3} m, wire radius {radial:F3}");
                Move(pair,2,y:-sign);
                Tick(pair,150,collision:true);
                Check(edge+" after separation",V.Distance(outer.p,ram.p)>24 && (outer.p.Length()-limit)*sign<=.01f,
                      $"final radius {outer.p.Length():F3}, gap {V.Distance(outer.p,ram.p):F2}");
            }
        }
    }
}
