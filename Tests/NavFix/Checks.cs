using System;
using Solar;
using static System.MathF;
using static Solar.Orbit;

// Supplement WorldSoak with first-tick, tangent-frame and service handoff checks.
static class Checks {
    static readonly V[] Axes = { new V(1,0,0), new V(-1,0,0), new V(2,3,-4).Unit() };
    static int failed, total;

    static void Test(string name, Func<int,V,bool> trial) {
        int passed=0, count=0;
        foreach(int hull in new[]{2,5,10,24}) foreach(var axis in Axes) {
            count++;
            if(trial(hull,axis)) passed++;
            else Console.WriteLine($"  miss: {name}, hull {hull:D2}, up ({axis.x},{axis.y},{axis.z})");
        }
        failed+=count-passed; total+=count;
        Console.WriteLine($"{name}: {passed}/{count}");
    }

    static void Place(Ship s,V p) {
        s.p=p;
        s.f=new V(0,0,1).Plane(s.Up()).Unit();
    }

    static bool Sound(Ship s) => s.p.Finite() && s.v.Finite() && s.f.Finite() &&
        s.p.Length()>=Orbit.Floor-.001f && s.p.Length()<=Orbit.Ceiling+.001f &&
        Abs(s.f.Length()-1)<.0001f && Abs(V.Dot(s.Up(),s.f))<.0001f;

    static bool Antipode(int hull,V axis) {
        var w=new World(); var s=w.Launch(1,"pilot",hull); var t=w.Launch(2,"mark",5);
        Place(s,axis*Orbit.Floor); Place(t,axis*-Orbit.Ceiling);
        var bow=s.f;
        if(!w.Act(1,new Order{op="course",n=t.id})) return false;
        w.Step();
        return Sound(s) && s.throttle>.99f && Abs(s.yaw)<.0001f && V.Dot(s.f,bow)>.9999f;
    }

    static bool Reverse(int hull,V axis,int sign) {
        var w=new World(); var s=w.Launch(1,"pilot",hull);
        float limit=sign<0 ? Orbit.Floor : Orbit.Ceiling;
        Place(s,axis*limit);
        for(int i=0;i<120;i++) {
            if(i%6==0 && !w.Act(1,new Order{op="move",y=sign,z=1})) return false;
            w.Step();
            if(!Sound(s) || Abs(s.p.Length()-limit)>.001f || Abs(V.Dot(s.v,s.Up()))>.001f) return false;
        }
        if(V.Dot(s.v,s.f)<30 || !w.Act(1,new Order{op="move",y=-sign})) return false;
        w.Step();
        return Sound(s) && (s.p.Length()-limit)*sign<-.01f && V.Dot(s.v,s.Up())*sign<0 && V.Dot(s.v,s.f)>30;
    }

    static bool Contact(int hull,V axis,int sign) {
        float limit=sign<0 ? Orbit.Floor : Orbit.Ceiling;
        foreach(bool swap in new[]{false,true}) foreach(float gap in new[]{0f,.002f,3f,23.5f})
        foreach(float slope in new[]{0f,.4f,1f}) {
            var w=new World(); var first=w.Launch(1,"first",hull); var second=w.Launch(2,"second",10);
            var pinned=swap?second:first; var free=swap?first:second;
            Place(pinned,axis*limit);
            var dir=pinned.f*Sqrt(1-slope*slope)-axis*(sign*slope);
            var q=pinned.p+dir*gap;
            Place(free,q.Unit()*Clamp(q.Length(),Orbit.Floor,Orbit.Ceiling));
            for(int tick=0;tick<8;tick++) {
                w.Step();
                if(!Sound(pinned) || !Sound(free) || Abs(V.Distance(pinned.p,free.p)-24)>.002f) return false;
            }
        }
        return true;
    }

    static bool Arrival(int hull,V axis) {
        foreach(bool bot in new[]{false,true}) foreach(bool escort in new[]{false,true})
        foreach(bool ordered in new[]{false,true}) {
            var w=new World(); var flagship=w.Launch(1,"lead",5); var s=w.Launch(bot?-100:2,"pilot",hull);
            Place(flagship,axis*Orbit.Floor); Place(s,Port());
            s.leader=escort?flagship.id:0; s.nav=-1; s.order=ordered?-1:0;
            int expected=bot && escort && ordered ? -1 : 0;
            // Do not run the automated watch; check what it sees on its next service tick.
            for(int i=0;i<6;i++) {
                w.Step();
                if(!Sound(s) || s.nav!=expected || s.order!=expected || s.throttle!=0 || s.docked) return false;
            }
        }
        return true;
    }

    static bool Service(int hull,V axis) {
        var w=new World(); var flag=w.Launch(1,"lead",2); var s=w.Launch(-100,"escort",hull,4,true);
        s.leader=flag.id; s.ammo=0; s.combat=.35f;
        Place(s,Port()+axis.Plane(Port().Unit()).Unit()*55);
        w.Populate(false);
        if(!w.Act(1,new Order{op="command",n=s.id,m=-1})) return false;
        // Arrive before the first watch; combat must defer, not lose, the order.
        for(int tick=0;tick<6;tick++) w.Step();
        if(s.nav!=-1 || s.order!=-1 || s.ammo!=0 || s.docked) return false;
        for(int tick=0;tick<12;tick++) w.Step();
        return Sound(s) && s.nav==0 && s.order==0 && s.ammo==70 && s.leader==flag.id && !s.docked;
    }

    static int Main() {
        Test("Exact opposition holds bearing and accelerates",Antipode);
        foreach(int sign in new[]{-1,1}) {
            string edge=sign<0 ? "Floor" : "Ceiling";
            Test(edge+" tangent speed and immediate reversal",(d,u)=>Reverse(d,u,sign));
            Test(edge+" coincident, glancing and pinned contacts",(d,u)=>Contact(d,u,sign));
        }
        Test("Only ordered bot escorts await port service",Arrival);
        Test("Watch retries after combat, services and releases escort",Service);
        Console.WriteLine($"NavFix: {total-failed}/{total} hull/axis trials passed");
        return failed==0?0:1;
    }
}
