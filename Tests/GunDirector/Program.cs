using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Solar;
using static System.MathF;

static class GunneryTests {
    static readonly int[] Designs={2,5,10,24};
    static void Check(bool pass,string message){if(!pass)throw new Exception(message);}
    static string Read(World w,Ship s,Hand h,Ship t,int area,int round){
        string hint=GunDirector.Hint(w,s,h,t,area,round);
        Check(hint!=null&&hint.Length<=65,"HUD width: "+hint);
        return hint;
    }
    static (World w,Ship s,Hand h,Ship t) Pair(int design,int slot){
        var w=new World();var s=w.Launch(1,"Helm",design);var t=w.Launch(2,"Rival",24);
        if(slot>=0)Check(w.Act(1,new Order{op="room",n=(int)Room.Gun,m=slot}),"take station");
        return (w,s,w.Player(1),t);
    }
    static bool Fire(World w,Hand h,Ship t,int area,int round)=>w.Act(h.id,new Order{
        op=h.room==Room.Helm?"special":"fire",n=t.id,m=area,k=round});

    static void Ranges(){
        int launches=0;
        foreach(int design in Designs)for(int slot=-1;slot<8;slot++)for(int round=0;round<4;round++){
            var (w,s,h,t)=Pair(design,slot);
            t.p=s.At(slot%2==0?-205:205,22,105);t.f=t.f.Plane(t.Up()).Unit();
            int zone=(slot+1+round)%7;
            string hint=Read(w,s,h,t,zone,round);
            Check(Fire(w,h,t,zone,round),"launch");
            var shot=w.shots.Single();
            float range=V.Distance(shot.p,World.Aim(t,zone));
            string expected=$"{range:0}m ~{range/shot.v.Length():0.0}s";
            Check(hint.StartsWith(expected),$"{design} slot {slot} shot {shot.kind}: expected {expected}, got {hint}");
            launches++;
        }
        Console.WriteLine($"PASS measured ranges and flight times: {launches} live launches");
    }
    static void Limits(){
        int probes=0;
        foreach(int design in Designs)for(int slot=0;slot<8;slot++)
        foreach(float side in new[]{.1199f,.1201f,.85f,-.85f})foreach(int fore in new[]{-1,1}){
            var (w,s,h,t)=Pair(design,slot);
            var m=World.Muzzle(design,slot);
            t.p=s.At(m.x+Sign(m.x)*side*100,m.y,m.z+fore*Sqrt(1-side*side)*100);
            string hint=Read(w,s,h,t,1,0);
            bool fired=Fire(w,h,t,1,0);
            Check(fired==!hint.Contains("Arc blocked"),$"{design}/{slot} traverse {side}: fired {fired} / {hint}");
            if(side<0)Check(hint.Contains(m.x>0?"Port":"Starboard"),"missing alternate station: "+hint);
            probes++;
        }
        foreach(int slot in new[]{-1,0,7})foreach(float distance in new[]{.8f,509.99f,510.01f}){
            var (w,s,h,t)=Pair(10,slot);
            var m=World.Muzzle(s.design,slot);
            t.p=s.At(m.x,m.y,m.z)+(slot<0?s.f:s.Right()*Sign(m.x))*distance;
            string hint=Read(w,s,h,t,1,0);
            bool fired=Fire(w,h,t,1,0);
            Check(fired==hint.Contains("~")&&(fired||hint.Contains(distance<1?"close":"510m")),"range limit: "+hint);
            probes++;
        }
        Console.WriteLine($"PASS {probes} live traverse/range probes");
    }
    static float Component(string hint,string label,string axis){
        Check(hint.Contains(label+" "),"missing "+label+": "+hint);
        string field=hint.Split(label+" ")[1].Split('·')[0];
        var match=Regex.Match(field,$@"([{axis}])(\d+)m");
        return !match.Success?0:int.Parse(match.Groups[2].Value)*(match.Groups[1].Value[0]==axis[0]?-1:1);
    }

    // Observe the untrimmed bolt at contact or closest approach, not a copied solver.
    static void Drift(){
        int flights=0,hits=0;float worst=0;
        foreach(int kind in new[]{0,1,2,3,4})foreach(int side in new[]{-1,1})
        foreach(int speed in new[]{0,-24,24})foreach(bool marked in new[]{false,true}){
            int slot=kind==4?-1:side<0?6:7;
            var (w,s,h,t)=Pair(Designs[kind%4],slot);
            var m=World.Muzzle(s.design,slot);
            t.p=s.At(m.x+side*235,m.y,m.z);
            t.f=(s.f*(speed<0?-1:1)).Plane(t.Up()).Unit();
            t.throttle=Abs(speed)/t.Cruise()/(1+.16f*V.Dot(Orbit.Wind(t.p,w.Time()),t.f));
            t.v=t.f*Abs(speed);
            if(marked){
                Check(w.Act(1,new Order{op="room",n=(int)Room.Lookout}),"lookout");
                Check(w.Act(1,new Order{op="spot",n=t.id}),"mark");
                Check(w.Act(1,new Order{op="room",n=(int)(slot<0?Room.Helm:Room.Gun),m=Math.Max(0,slot)}),"resume");
            }
            string hint=Read(w,s,h,t,1,kind%4);
            Check(Fire(w,h,t,1,kind%4),"trial shot");
            Bolt b=w.shots.Single();var direction=(t.p-b.p).Unit();
            var right=V.Cross(s.Up(),direction).Unit();var up=V.Cross(direction,right);
            Check(Abs(V.Dot(Orbit.Wind(b.p,w.Time()),right))>.8f,"need strong crosswind");
            float dx=Component(hint,"Wind","LR"),dy=Component(hint,"Wind","DU");
            float lead=Component(hint,"Lead","LR");
            if(kind==0){
                Check(Sign(dx)==-side,"wrong wind direction: "+hint);
                if(!marked&&speed!=0)Check(Sign(lead)==-side*Sign(speed),"wrong lead direction: "+hint);
                if(marked)Check(Abs(lead)<3,"double-counted automatic lead: "+hint);
            }
            float best=float.MaxValue;V miss=default;
            while(w.shots.Count>0){
                w.Step();var offset=b.p-t.p;
                if(offset.Length()>best)break;
                best=offset.Length();miss=offset;
            }
            if(w.holes.Count!=0)hits++;
            float error=Max(Abs(dx-lead-V.Dot(miss,right)),Abs(dy-V.Dot(miss,up)));
            worst=Max(worst,error);flights++;
            Check(error<3,$"round {kind}, speed {speed}: {hint}; observed {V.Dot(miss,right):0.0}, {V.Dot(miss,up):0.0}m");
            if(!marked&&side==1&&speed==24)Console.WriteLine($"{kind}: {hint} | measured miss {V.Dot(miss,right):0.0}, {V.Dot(miss,up):0.0}m");
        }
        Check(hits>0&&hits<flights,"test must exercise hits and misses");
        Console.WriteLine($"PASS {flights} crosswind flights ({hits} contacts), worst transverse error {worst:0.00}m");
    }
    static void Turns(){
        int turns=0;
        foreach(int design in Designs)foreach(int slot in new[]{-1,0,7})foreach(int fore in new[]{-1,1})
        foreach(bool damaged in new[]{false,true})foreach(int crossing in new[]{0,1,-1}){
            var (w,s,h,t)=Pair(design,-1);
            t.p=s.At(0,0,145*fore);t.f=t.f.Plane(t.Up()).Unit();
            if(crossing!=0){
                t.f=s.Right()*crossing;t.v=t.f*28;
                t.throttle=28/t.Cruise()/(1+.16f*V.Dot(Orbit.Wind(t.p,w.Time()),t.f));
            }
            if(slot>=0){
                h=w.Enlist(3,"Gunner",s.id);
                Check(w.Act(h.id,new Order{op="room",n=(int)Room.Gun,m=slot}),"man battery");
                Check(!Fire(w,h,t,1,0),"unexpected initial arc");
            }else Check(w.Act(h.id,new Order{op="focus",n=t.id,m=1}),"order crew");
            if(damaged){w.Hit(s,Area.AftSail,45);w.Hit(s,Area.ForeSail,45);s.deserter=true;}
            string hint=Read(w,s,h,t,1,0);
            var turn=Regex.Match(hint,@"([AD]) ~(\d+\.\d)s");
            Check(turn.Success&&(slot<0?hint.Contains("Guns:"):hint.Contains("Arc blocked")),"missing yaw advice: "+hint);
            int ticks=(int)Round(float.Parse(turn.Groups[2].Value)/World.Dt);
            for(int i=0;i<ticks;i++){
                Check(w.Act(1,new Order{op="move",x=turn.Groups[1].Value=="A"?-1:1}),"turn helm");w.Step();
            }
            if(slot>=0)Check(Fire(w,h,t,1,0),$"{design}/{slot} turn too short: {hint}");
            else {
                Check(w.Act(1,new Order{op="move"}),"steady helm");
                s.hold=true;w.automated=true;
                for(int i=0;i<6;i++)w.Step();
                Check(w.shots.Any(b=>b.owner==s.id),$"{design} watch still masked: {hint}");
            }
            turns++;
        }
        Console.WriteLine($"PASS {turns} helm turns followed by live fire (crossing targets, full/damaged rigs)");
    }
    static void Privacy(){
        var (w,s,h,t)=Pair(2,1);
        t.p=s.At(150,0,0);s.focus=t.id;s.nav=t.id;h.axes=new V(.25f,0,0);h.until=80;
        string before=Codec.Print(w);
        string hint=Read(w,s,h,t,1,0);
        var remote=Codec.Decode(Codec.Snapshot(w));
        Check(hint.Contains("Wind")&&Read(remote,remote.Find(s.id),remote.Player(h.id),remote.Find(t.id),1,0)==hint,"snapshot differs");
        Check(before==Codec.Print(w)&&h.axes.x==.25f&&h.until==80,"HUD changed orders or state");
        t.ammo=0;t.nav=s.id;t.focus=s.id;t.aim=4;t.planned=82;t.throttle=1;w.Captain(t.id).axes=s.Right();
        Check(Read(w,s,h,t,1,0)==hint,"enemy intentions appeared on HUD");
        t.p=s.p*-1;
        string blind=Read(w,s,h,t,1,0);
        Check(blind.Contains("Earth")&&!blind.Contains("Lead")&&!Fire(w,h,t,1,0),"hidden by Earth: "+blind);
        t.p=s.p*-1.1f;t.v=s.Right()*22;
        Check(Read(w,s,h,t,4,0)==blind,"hidden motion/range leaked");
        t.p=s.At(150,0,0);t.leader=s.id;
        Check(Read(w,s,h,t,1,0)=="","friendly");
        t.leader=0;t.protection=2;Check(Read(w,s,h,t,1,0)=="","protected");t.protection=0;
        Check(Read(w,s,h,null,1,0)==""&&Read(w,s,h,t,7,0)==""&&Read(w,s,h,t,1,-1)=="","invalid lock or round");
        h.slot=-1;Check(Read(w,s,h,t,1,0)=="","bad slot");h.slot=1;
        h.aboard=t.id;Check(Read(w,s,h,t,1,0)=="","aboard");h.aboard=0;
        h.room=Room.Lookout;Check(Read(w,s,h,t,1,0)=="","not a gun or helm");
        Console.WriteLine("PASS eligibility, visibility, snapshot parity and read-only orders");
    }
    static void Obstructions(){
        int probes=0;
        foreach(int design in Designs)foreach(int slot in new[]{-1,1})
        foreach(string screen in new[]{"hull","field","ally","grace","clear"}){
            var (w,s,h,t)=Pair(design,slot);
            var m=World.Muzzle(design,slot);
            t.p=s.At(m.x+138,m.y,m.z);t.f=s.f.Plane(t.Up()).Unit();
            var other=w.Launch(3,"Screen",5);
            other.p=s.At(m.x+65,m.y,m.z+(screen=="field"?29:screen=="clear"?48:0));
            other.f=s.f.Plane(other.Up()).Unit();
            if(screen=="ally")other.leader=s.id;
            if(screen=="grace")other.protection=8;
            if(screen=="field"){
                Check(w.Act(3,new Order{op="room",n=(int)Room.Lookout}),"lookout");
                Check(w.Act(3,new Order{op="flare"}),"screen");
            }
            string hint=Read(w,s,h,t,1,3);
            Check(Fire(w,h,t,1,3),"intervening hull does not prevent pulling trigger");
            for(int i=0;i<30&&w.shots.Count>0;i++)w.Step();
            bool stopped=screen=="field"?w.events.Any(e=>e.text=="Shot deflected"):w.holes.Any(b=>b.ship==other.id);
            Check(stopped==(screen=="field"||screen=="hull")&&stopped==hint.Contains("sightline"),$"{screen}: stopped={stopped} / {hint}");
            if(!stopped)Check(w.holes.Any(b=>b.ship==t.id),"unexpected miss through "+screen);
            probes++;
        }
        Console.WriteLine($"PASS {probes} live sightlines including fields and nonblocking allies");
    }
    static void Currents(){
        foreach(int frame in new[]{300,900}){
            var (w,s,h,t)=Pair(2,-1);w.frame=frame;
            var m=World.Muzzle(s.design,-1);
            t.p=s.At(0,m.y,m.z+240);t.f=s.f.Plane(t.Up()).Unit();
            string hint=Read(w,s,h,t,1,0);
            Check(Fire(w,h,t,1,0),"lance in changing wind");var b=w.shots.Single();
            while(w.shots.Count!=0)w.Step();
            float drift=V.Dot(b.p-t.p,s.Right());
            Check(Sign(drift)==(frame==300?1:-1)&&Sign(drift)==Sign(Component(hint,"Wind","LR")),"wind clock: "+hint);
        }
        foreach(int sign in new[]{-1,1}){
            var (w,s,h,t)=Pair(5,1);
            t.p=s.At(305,0,10);t.f=(s.Right()*sign).Plane(t.Up()).Unit();
            t.v=t.f*32;t.throttle=32/t.Cruise()/(1+.16f*V.Dot(Orbit.Wind(t.p,w.Time()),t.f));
            string hint=Read(w,s,h,t,1,0);
            float eta=float.Parse(Regex.Match(hint,@"~(\d+\.\d)s").Groups[1].Value);
            Check(Fire(w,h,t,1,0),"range rate");var b=w.shots.Single();
            float closest=float.MaxValue,time=0;
            while(w.shots.Count!=0){
                w.Step();float gap=V.Distance(b.p,t.p);
                if(gap<closest){closest=gap;time=w.Time();}
            }
            Check(Abs(eta-time)<.2f,$"approach {time:0.00}s: {hint}");
        }
        {
            var (w,s,h,t)=Pair(24,1);
            var m=World.Muzzle(s.design,1);t.p=s.At(m.x+55,m.y,m.z);
            string hint=Read(w,s,h,t,1,3);
            Check(hint.Contains("Wind L<1m"),"short-range drift lost direction: "+hint);
            Check(w.Act(2,new Order{op="room",n=(int)Room.Lookout})&&w.Act(2,new Order{op="flare"}),"field");
            Check(Read(w,s,h,t,1,3).Contains("Field up"),"no warning for visible target shield");
            Check(Fire(w,h,t,1,3),"shoot field");while(w.shots.Count!=0)w.Step();
            Check(w.events.Any(e=>e.text=="Shot deflected"),"field failed to intercept");
        }
        Console.WriteLine("PASS changing solar wind, range rate, close drift and shield");
    }
    static void Edges(){
        var (w,s,h,t)=Pair(10,-1);
        var m=World.Muzzle(s.design,-1);
        t.p=s.At(m.x,m.y+170,m.z);
        string vertical=Read(w,s,h,t,1,0);
        Check(vertical.Contains("vertical")&&!vertical.Contains("Wind 0m"),"degenerate trim axes: "+vertical);
        t.p=s.At(m.x+480,m.y,m.z);t.f=s.Right().Plane(t.Up()).Unit();t.v=t.f*42;t.throttle=1;
        Check(Read(w,s,h,t,1,0).Contains("shot life"),"escaping rival");
        Check(Fire(w,h,t,1,0),"launch after fleeing target");
        while(w.shots.Count>0)w.Step();
        Check(w.holes.Count==0,"target escaped but took a hit");
        t.p=s.At(0,0,160);s.leader=13;s.order=-1;
        Check(!w.Act(1,new Order{op="move",x=1})&&Read(w,s,h,t,1,0).Contains("locked"),"flagship orders ignored");
        Console.WriteLine("PASS vertical sights, shot life and locked helm");
    }
    static void Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Ranges();Limits();Drift();Turns();Privacy();Obstructions();Currents();Edges();
    }
}
