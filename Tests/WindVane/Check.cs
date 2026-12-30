using System;
using System.Linq;
using System.Runtime.Loader;
using Solar;
using static System.MathF;
using static Solar.V;

static class Check {
    static void Need(bool ok,string what) { if(!ok) throw new Exception(what); }
    static int ticks,routeChecks,opposed,crossings,views,acceleratingHead,slowingTail;
    static int displayed,otherLeg,otherWind;
    static float maxDv, minZ=1,maxZ=-1;
    static void Main(string[] args) {
        AssemblyLoadContext.Default.Resolving += (ctx,id) => id.Name.StartsWith("UnityEngine.") ?
            ctx.LoadFromAssemblyPath(System.IO.Path.Combine(args[0],id.Name+".dll")) : null;
        foreach(int design in new[]{2,5,10,24}) Sail(design);
        Need(displayed>0 && acceleratingHead>0 && slowingTail>0 && opposed>0 && crossings>=8 && minZ<-.9f && maxZ>.9f,"insufficient tack coverage");
        Console.Error.WriteLine($"Live advice: {displayed} wind labels verified against named leg; {otherLeg} non-locked legs, {otherWind} differing wind classes vs selected leg");
        Console.Error.WriteLine($"4 designs, {ticks} steps, {crossings} sign crossings, {views} HUD pairs; Z [{minZ:F3},{maxZ:F3}], max velocity error {maxDv:G3} m/s; {routeChecks} course labels ({opposed} opposite bow); {acceleratingHead} headwind speed gains, {slowingTail} tailwind speed drops");
    }
    static void Sail(int design) {
        var g=new GameSession();g.Begin(new Passage{design=design,crew=4,name="Test"});
        var w=g.State;var s=g.Vessel;var helm=new Instruments(g);g.Self.contract=1;
        void Sample(string tag,bool draw) {
            var u=helm.View();var up=s.p.Unit();var right=Cross(up,s.f).Unit();var flow=Orbit.Wind(s.p,w.Time());
            Need(Abs(Dot(up,s.f))<2e-6f && Abs(s.f.Length()-1)<2e-6f && Distance(right,s.Right())<2e-6f,"axes");
            Need(Distance(flow,u.wind)<1e-6f && Abs(Dot(right,flow)-u.windX)<1e-6f && Abs(Dot(s.f,flow)-u.windZ)<1e-6f,"wind projections");
            minZ=Min(minZ,u.windZ);maxZ=Max(maxZ,u.windZ);
            if(!draw)return;
            var course=u.point.Plane(up).Unit();float bearing=Atan2(Dot(course,right),Dot(course,s.f))*180/PI;
            Need(Abs(IEEERemainder(u.bearing-bearing,360))<.005f,"helm compass");
            if(u.distance>55 && w.nodes.Any(n=>n.id==u.locked&&!n.gold)) {
                float along=Dot(course,flow);var word=along>.25f?"tailwind":along<-.25f?"headwind":"crosswind";
                var report=PilotBook.Report(w,s,g.Self,u.locked);Need(report.Contains(word),word+" vs "+report);
                // A contract recommendation need not be the current lock. Check the actual named leg too.
                var match=System.Text.RegularExpressions.Regex.Match(u.advice??"",@"Iron #(\d+).*?(headwind|tailwind|crosswind)");
                if(match.Success){
                    var leg=w.nodes.Single(n=>n.id==int.Parse(match.Groups[1].Value));
                    float dot=Dot(leg.p.Plane(up).Unit(),flow);
                    Need(match.Groups[2].Value==(dot>.25f?"tailwind":dot<-.25f?"headwind":"crosswind"),"live forecast");
                    displayed++;if(leg.id!=u.locked)otherLeg++;
                    if(match.Groups[2].Value!=word)otherWind++;
                }
                routeChecks++;if(Abs(along)>.25f && Abs(u.windZ)>.25f && along*u.windZ<0)opposed++;
            }
            var unity=new Capture().Draw(w,s,u);views++;
            Console.WriteLine(Codec.Print(new{tag,ui=u,ship=s,hand=g.Self,unity,world=new{w.frame,w.nodes,w.ships,w.events}}));
        }
        helm.Press("target:"+w.nodes[0].id);Sample("launch",true);
        // Both tacks and a long great-circle crossing, including polar starts.
        if(design==10||design==24){s.p=Orbit.Point(2.4f,1300,1.54f);s.f=new V(0,1,0).Plane(s.Up()).Unit();}
        for(int i=0;i<4800;i++) {
            float turn=i<260?1:i<520?-1:0;
            Need(g.Input(new Order{op="move",x=turn,z=1}),"captain move");
            var p=s.p;var v=s.v;var f=s.f;var r=s.Right();float prev=Dot(Orbit.Wind(p,w.Time()),f);
            float yaw=turn*World.Dt*(design==10?.79f:.99f);
            var bow=(f*Cos(yaw)+r*Sin(yaw)).Unit();var wind=Orbit.Wind(p,(w.frame+1)*World.Dt);
            float target=s.Cruise()*Min(1,s.throttle+.87f*World.Dt)*(1+.16f*Dot(wind,bow));
            var expected=v+(bow*target-v)*(2.6f*World.Dt);
            g.Tick();ticks++;maxDv=Max(maxDv,Distance(s.v,expected));
            Need(maxDv<.0001f && Distance(bow.Plane(s.Up()).Unit(),s.f)<2e-6f,"wind response or orbital transport");
            float z=Dot(Orbit.Wind(s.p,w.Time()),s.f);if(prev*z<0)crossings++;
            if(z<-.25f&&s.v.Length()>v.Length()+.0001f)acceleratingHead++;
            if(z>.25f&&s.v.Length()<v.Length()-.0001f)slowingTail++;
            Sample("sail",i%90==0||prev*z<0);
        }
        if(design!=2)return;
        // Real field, sweep through beam wind on both sides of zero.
        s.p=Orbit.Point(0);w.frame=0;var along=Orbit.Wind(s.p,w.Time()).Plane(s.Up()).Unit();
        foreach(float d in new[]{-.003f,0,.003f}) {
            s.f=(Cross(along,s.Up())+along*d).Unit();Sample("beam",true);
        }
        s.p=Orbit.Point(2.44346095f,Orbit.Radius,-1.22173048f);w.frame=2*30;
        var flat=Orbit.Wind(s.p,w.Time()).Plane(s.Up());
        Need(flat.Length()>.08f && flat.Length()<.11f,"steep sample");
        s.f=(flat.Unit()+Cross(s.Up(),flat.Unit())*.03f).Unit();Sample("steep-tail",true);
        s.f=s.f*(-1);Sample("steep-head",true);
        s.p=Orbit.Point(2.61846482f,Orbit.Radius,-1.23515427f);
        s.f=new V(0,1,0).Plane(s.Up()).Unit();Sample("radial",true);
    }
}
