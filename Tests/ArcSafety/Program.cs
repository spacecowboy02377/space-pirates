using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Solar;
using static System.MathF;

static partial class ArcSafety {
    static int failures;
    static void Check(bool pass,string message){
        if(pass)return;
        if(failures++<5)Console.WriteLine("FAIL "+message);
    }
    static void Seat(World w,int id,Room room,int slot=0){
        if(!w.Act(id,new Order{op="room",n=(int)room,m=slot}))throw new Exception($"Station {room}/{slot} refused");
    }
    static void Arcs(){
        int accepted=0,rejected=0,escapes=0,charges=0;
        float least=1;
        foreach(int design in new[]{2,5,10,24})for(int slot=0;slot<8;slot++)for(int kind=0;kind<4;kind++)
        foreach(int along in new[]{-1,1})foreach(var test in new (float outward,float inwardTrim,float vertical,bool shouldFire)[]{
            (.119f,-1,0,false), // an outward trim cannot rescue an illegal lock
            (.121f,0,0,true), (.121f,1,0,false), (.19f,.6f,0,false), // still outward, but below .12
            (.121f,0,1,false), (.5f,1,1,true)
        }){
            var w=new World();var s=w.Launch(1,"Battery",design);var t=w.Launch(2,"Rival",design);
            s.f=new V(1,0,0);Seat(w,1,Room.Gun,slot);
            var m=World.Muzzle(design,slot);var from=s.At(m.x,m.y,m.z);int side=Sign(m.x);
            t.p=from+(s.Right()*(side*test.outward)+s.f*(along*Sqrt(1-test.outward*test.outward)))*180;
            s.protection=6;s.combat=3;t.combat=7;
            int ammo=s.ammo,events=w.events.Count;
            bool fired=w.Act(1,new Order{op="fire",n=t.id,m=(int)Area.Hull,k=kind,x=-along*side*test.inwardTrim,y=test.vertical});
            string key=$"{design:00}/{slot} round {kind}, along {along}, {test}";
            Check(fired==test.shouldFire,key+" fired="+fired);
            if(!fired){
                rejected++;
                if(w.shots.Count!=0||s.ammo!=ammo||w.Player(1).delay!=0||s.special!=0||s.combat!=3||t.combat!=7||s.protection!=6||w.events.Count!=events)charges++;
                continue;
            }
            accepted++;
            var b=w.shots.Single();float projection=V.Dot(b.v.Unit(),s.Right())*side;
            least=Min(least,projection);
            if(!(projection>=.12f))escapes++;
            Check(b.kind==kind&&s.ammo==ammo-1&&w.Player(1).delay>0&&s.protection==0&&s.combat==32&&t.combat==32,"launch effects "+key);
        }
        Console.WriteLine($"Actual muzzle velocities: {accepted} fired, {rejected} refused, {escapes} outside .12, {charges} refusals with side effects; minimum outward dot {least:F6}.");
        Check(escapes==0&&charges==0,"illegal launch or charged refusal");
    }
    static void Crossing(){
        int rejected=0,fired=0;
        foreach(int side in new[]{-1,1})foreach(bool marked in new[]{false,true})foreach(int kind in new[]{0,1,2,3}){
            var w=new World();var s=w.Launch(1,"Battery",10);var t=w.Launch(2,"Crossing",5);
            int slot=side<0?6:7;var m=World.Muzzle(s.design,slot);
            t.p=s.At(m.x+side*36,m.y,m.z+196);t.v=s.Right()*(-side*30);
            if(marked){Seat(w,1,Room.Lookout);Check(Act(w,1,"spot",t),"mark crossing target");}
            Seat(w,1,Room.Gun,slot);var h=w.Player(1);
            string hint=GunDirector.Hint(w,s,h,t,(int)Area.Hull,kind);
            bool accepted=w.Act(1,new Order{op="fire",n=t.id,m=(int)Area.Hull,k=kind});
            Check(accepted==!hint.Contains("Arc blocked"),$"crossing {side}/{kind}, mark {marked}: fired {accepted}, hint {hint}");
            if(accepted){
                fired++;Check(V.Dot(w.shots.Single().v.Unit(),s.Right())*side>=.12f,"lead escaped arc");
            }else{
                rejected++;Check(s.ammo==70&&h.delay==0&&w.shots.Count==0&&t.combat==0,"charged for illegal lead");
                Check(w.Act(1,new Order{op="fire",n=t.id,m=(int)Area.Hull,k=kind,x=side}),"legal countertrim refused");
            }
        }
        Check(fired>0&&rejected>0,"crossing cases must test both outcomes");
        Console.WriteLine($"Crossing targets: {fired} neutral launches, {rejected} rejected lead solutions retried with outward trim.");
    }
    // Follow a wrong-side station hint in a strong crosswind, including positions
    // where small differences in muzzle location decide whether lead is legal.
    static void Stations(){
        int followed=0;
        foreach(int side in new[]{-1,1})foreach(int kind in new[]{0,1,2,3}){
            var w=new World();var s=w.Launch(1,"Gunner",5);var t=w.Launch(2,"Rival",24);
            s.f=new V(1,0,0);t.p=s.At(side*150,0,330);t.v=s.Right()*(-side*26);
            Seat(w,1,Room.Lookout);Check(Act(w,1,"spot",t),"spot for station test");
            Seat(w,1,Room.Gun,side<0?1:0);
            for(int i=0;i<2000;i++){
                t.p=s.At(side*(35+i*.1f),0,330);
                string hint=GunDirector.Hint(w,s,w.Player(1),t,(int)Area.Hull,kind);
                var advice=Regex.Match(hint,@"(Port|Starboard) ([1-4]) bears");
                if(!advice.Success)continue;
                int slot=2*(int.Parse(advice.Groups[2].Value)-1)+(advice.Groups[1].Value=="Port"?0:1);
                Seat(w,1,Room.Gun,slot);
                Check(w.Act(1,new Order{op="fire",n=t.id,m=(int)Area.Hull,k=kind}),$"invalid {kind} station advice: {hint} at {i}");
                followed++;break;
            }
        }
        Check(followed==8,"not all round/side station recommendations exercised");
        Console.WriteLine($"Followed {followed} alternate station recommendations at the edge of traverse.");
    }
    static void OtherWeapons(){
        foreach(bool lookout in new[]{false,true}){
            var w=new World();var s=w.Launch(1,"Helm",2);var t=w.Launch(2,"Rival",5);
            t.p=s.At(0,0,80);
            if(lookout)Seat(w,1,Room.Lookout);
            Check(Act(w,1,lookout?"fire":"special",t)&&w.shots.Single().kind==(lookout?2:4),"broadside gate applied to non-battery");
        }
    }
    static int Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Arcs();Spot();Fleet();Independent();Crossing();Stations();OtherWeapons();
        Console.WriteLine(failures==0?"PASS ArcSafety":$"FAIL {failures} assertions");
        return failures==0?0:1;
    }
}
