using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Solar;
using UnityEngine;
using static Solar.Orbit;

// Start real local sessions. Only starting poses are fixtures: no overrides of
// weapon speed, damage, sight, command dispatch, movement or useful lifetime.
static class Probe {
    static GameSession g;
    static Instruments panel;
    static Dictionary<string,string> keys;
    static World w=>g.State;
    static Ship own=>g.Vessel;
    static Ship rival;
    static int checks, crossings, hits, denials, courses;
    static readonly List<object> traversals=new();
    static void Need(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
    static void Key(string name,float x=0,float y=0){
        string key=keys[name];panel.Press(key=="secondary"?panel.View().secondaryKey:key,x,y);
    }
    static void Begin(int design=2,bool enemy=true){
        g=new GameSession();g.Begin(new Passage{design=design,crew=4,name="Meridian"});
        rival=enemy?w.Launch(81,"Crossing",design==2?5:2):null;
        panel=new Instruments(g);
    }
    static void Place(Ship s,V p,V bow){
        Need(p.Length()>=Floor-.001f&&p.Length()<=Ceiling+.001f,"outside sailing shell");
        s.p=p;s.f=bow.Plane(s.Up()).Unit();Need(s.f.Length()>.999f,"undefined bow");
    }
    // Ship is bow +Z, starboard +X. Set the rival on the same spherical shell,
    // not a lateral offset on the straight deck plane. Its bow follows the arc.
    static void Pair(float r,double angle,int sign=1){
        Place(own,Point(0,r),new V(0,0,1));
        var tangent=new V((float)Math.Cos(angle),-(float)Math.Sin(angle),0);
        Place(rival,Point(0,r,(float)angle),tangent*sign);
        Key("T");Need(panel.Target==rival.id,"T lock");
    }
    static double Arc(double a,double b,double gap)=>Math.Acos(gap/a)+Math.Acos(gap/b);
    static double AtRange(double d,double r)=>2*Math.Asin(d/(2*r));
    static void Angles(){
        // Independent tangent construction, including non-coplanar-with-map inclinations.
        var radii=new[]{Floor,Radius,Ceiling};
        foreach(var a in radii)foreach(var b in radii)foreach(var tilt in new[]{-.81f,.14f,1.24f}){
            var x=Point(.73f,1,tilt);var t=new V(.2f,.64f,.71f).Plane(x).Unit();
            foreach(double h in new[]{Earth-1d,Earth,Earth+1,Earth+1.99,Earth+2.01,Earth+6,Earth+12,Earth+28}){
                double q=Arc(a,b,h);V p=x*a,z=(x*(float)Math.Cos(q)+t*(float)Math.Sin(q))*b;
                Need(World.Sight(p,z)==(h>Earth+2)&&World.Sight(z,p)==(h>Earth+2),"tangent "+h);
            }
            Need(World.Sight(x*a,x*b)&&!World.Sight(x*a,x*(-b)),"same radial vs antipode");
        }
        Need(!World.Sight(new V(-500,Earth+2,0),new V(500,Earth+2,0)),"inclusive safety boundary");
    }
    static V V3(Vector3 p)=>new(p.x,p.y,p.z);
    static object Paint(Readout u,bool track,float az,float el,float trim){
        var f=new Flight{Info=u,Session=g,Trim=new Vector2(trim,0)};
        f.Stage=new OrbitalStage(f.Lens,g,u,-az,el,track);
        Screen.width=1600;Screen.height=900;GUI.Begin(0);
        using(var hud=new CanvasHud(f))hud.Paint();
        var ring=GUI.Ops.Single(o=>o.Raw.width==14&&o.Raw.height==14&&o.Kind=="fill");
        var tag=GUI.Ops.Where(o=>o.Owner=="Tag").ToArray();
        var point=f.Stage.Tracked(u,u.room==3||u.room==4);
        var loc=f.Lens.WorldToViewportPoint(point);float width=Screen.width/GUI.Scale,height=Screen.height/GUI.Scale;
        bool inFrame=loc.z>f.Lens.nearClipPlane&&loc.z<f.Lens.farClipPlane&&loc.x*width>56&&loc.x*width<width-56&&
            (1-loc.y)*height>185&&(1-loc.y)*height<height-235;
        return new {eye=V3(f.Lens.transform.position),axis=V3(f.Lens.transform.forward),goal=V3(point),
            x=ring.Raw.centre.x-117,y=ring.Raw.centre.y-(Screen.height/GUI.Scale-316),
            inFrame,arrow=tag.Any(o=>o.Text=="◀"||o.Text=="▶"||o.Text=="▲"||o.Text=="▼"),
            marker=tag.Any(o=>o.Text=="◇"),cross=tag.Count(o=>o.Kind=="fill"&&Math.Min(o.Raw.width,o.Raw.height)==2),
            pins=GUI.Ops.Count(o=>o.Kind=="fill"&&Math.Abs(o.Raw.width-6.4f)<.001f&&o.Raw.width==o.Raw.height),
            details=GUI.Ops.Any(o=>o.Text?.StartsWith(u.details+"   /   ")==true),
            advice=u.advice!=""&&GUI.Ops.Any(o=>o.Text==u.advice),
            note=tag.Any(o=>o.Text==u.sightNote&&o.Text!=""),
            refusal=u.sightWarning!=""&&tag.Any(o=>o.Text==u.sightWarning+" / "+u.sightMetres),
            caption=GUI.Ops.Any(o=>o.Text==(own.nav==0?"TACTICAL   /   600 M":"PILOT ENGAGED"))};
    }
    static void Sample(string name,bool track=true,float az=88,float el=30,float trim=.16f){
        var u=panel.View();Need(u.tab==0,"sample with tray open: "+name);
        var t=w.Find(u.locked);var n=w.nodes.Find(a=>a.id==u.locked);
        V p=t?.p??n?.p??Port();
        Need(V.Distance(u.point,p)<.001f&&V.Distance(u.aimPoint,t==null?p:World.Aim(t,u.zone))<.001f,"anchors");
        Need(Math.Abs(u.distance-V.Distance(own.p,p))<.002f,"chart range");
        var native=Paint(u,track,az,el,trim);
        Console.WriteLine(Codec.Print(new {name,track,az,el,trim,id=g.Id,ui=u,native,solution=u.solution,lance=World.Muzzle(own.design,-1),
            world=new {w.frame,w.ships,w.people,w.nodes,w.holes,w.events}}));
    }
    static void Denied(string name){
        var before=g.NoticeId;Key(name);Need(g.NoticeId==before+1,"not refused: "+name);denials++;
    }
    static void NoAttack(){
        foreach(var design in new[]{2,5,10,24}){
            Begin(design);Pair(Floor,Arc(Floor,Floor,Earth-5));
            Need(!World.Sight(own.p,rival.p),"blind fixture");
            Sample("shadow-helm-"+design);Denied("F");Denied("Space");
            Key("4");Need(g.Self.room==Room.Gun&&g.Self.slot==1,"4 selects starboard");
            Sample("shadow-gun-"+design);
            for(int i=0;i<4;i++){Need(panel.View().kind==i,"X round");Denied("Space");Key("X");}
            Key("5");Need(g.Self.room==Room.Lookout&&panel.View().secondaryKey=="tab:1","5 F action");
            Sample("shadow-watch-"+design);Key("F");Need(panel.Tab==1,"F opens chart instead of marking");Key("Tab");
            Need(!g.Input(new Order{op="spot",n=rival.id}),"blind spot via Act");denials++;
            Denied("Space");for(int i=0;i<160;i++)g.Tick();
            Need(w.shots.Count==0&&w.holes.Count==0&&rival.hull==100&&rival.lastHit==0&&rival.spot==0&&
                own.ammo==70&&own.special==0&&own.focus==0&&own.combat==0&&rival.combat==0&&w.events.Count==0,"blind side effects");
        }
    }
    static void Positive(){
        foreach(int distance in new[]{749,751}){
            Begin();Pair(Floor,AtRange(distance,Floor));Key("5");Key("F");
            Need(World.Sight(own.p,rival.p)&&rival.spot==(distance<750?14:0),"mark range");
        }
        // A real mark, then launch through each seat, and observe a hit on the target.
        foreach(int weapon in new[]{0,1,2,3,4,5}){
            Begin();Pair(Radius,AtRange(90,Radius));Key("5");Key("F");Need(rival.spot==14,"visible F mark");
            if(weapon<4){Key("4");for(int j=0;j<weapon;j++)Key("X");}
            else if(weapon==4)Key("1");
            Sample("visible-fire-"+weapon,true,88,30,0);Key("Space");
            Need(w.shots.Count==1&&w.shots[0].kind==(weapon==5?2:weapon),"launch "+weapon);
            for(int i=0;i<160&&w.shots.Count!=0;i++)g.Tick();
            Need(w.shots.Count==0&&rival.lastHit==own.id&&w.holes.Any(b=>b.ship==rival.id),"no impact "+weapon);hits++;
        }
        // Real laser, full down trim: force a crossing of the solid radius, not
        // a forged high-speed Bolt or a pair of impossible below-floor vessels.
        Begin();Pair(Floor,AtRange(505,Floor));Key("4");Key("X");Key("X");Key("X");Key("Space",0,-1);
        var bolt=w.shots.Single();float last=0;
        for(int i=0;i<60&&w.shots.Count>0;i++){last=bolt.p.Length();g.Tick();}
        Need(last>=Earth&&bolt.p.Length()<Earth&&bolt.life>0&&w.shots.Count==0&&w.holes.Count==0,"shot did not terminate on Earth: "+last+" -> "+bolt.p.Length());
        traversals.Add(new {shot="laser/down",last,removed=bolt.p.Length(),remaining=bolt.life});
    }
    static void Transit(int sign){
        Begin();Pair(Floor,Arc(Floor,Floor,Earth+2+sign*12),sign);
        bool first=World.Sight(own.p,rival.p);Need(first==(sign>0),"crossing start");
        if(first){Key("F");Need(own.focus==rival.id,"F acquires visible focus");}
        string dir=sign>0?"set":"rise";bool after=false;int change=0;
        for(int i=0;i<145;i++){
            if(i%6==0)Need(w.Act(81,new Order{op="move",z=1}),"W rival");
            g.Tick();var clear=World.Sight(own.p,rival.p);
            if(first!=clear&&!after){change=w.frame;after=true;crossings++;}
            Need(panel.Target==rival.id&&w.shots.Count==0&&w.holes.Count==0&&rival.v.Length()>0,"moving target");
            if(i%4==0||after&&w.frame-change<8){
                Sample(dir+"-helm");Key("4");Sample(dir+"-gun");Key("5");Sample(dir+"-watch");Key("1");
            }
            if(after&&w.frame-change==36)break;
        }
        Need(after&&World.Sight(own.p,rival.p)!=first&&own.focus==0,"focus not retired/crossing absent");
        if(!first){Key("F");Need(own.focus==rival.id,"reacquire visible focus");}
        traversals.Add(new {dir,change,finalFrame=w.frame});
    }
    static void Plot(string kind){
        Begin(5,kind=="ship");V p;int id;
        if(kind=="ship"){Place(rival,Point(.8f,Radius,.27f),new V(0,0,1));p=rival.p;id=rival.id;}
        else if(kind=="port"){p=Port();id=-1;}
        else{var n=w.nodes.First(n=>n.gold==(kind=="gold"));p=n.p;id=n.id;}
        var tangent=new V(.5f,.25f,.82f).Plane(p.Unit()).Unit();
        Place(own,p.Unit()*(-Radius),tangent);
        Key("Tab");var chart=panel.View();string key="target:"+id;
        Need(chart.items.Any(c=>c.key==key)&&chart.items.Count(c=>c.key.StartsWith("target:"))==w.nodes.Count+w.ships.Count,"incomplete chart");
        panel.Press(key);Need(panel.View().items.Any(c=>c.key==key&&c.tone==1),"not selected");Key("Tab");
        Need(!World.Sight(own.p,p),"not over horizon");Sample("antipode-"+kind,false,88,30,0);
        if(kind=="port")Denied("O");else if(kind!="ship")Denied("M");
        Key("Enter");Need(own.nav==id,"plot "+kind);Key("Enter");Need(own.nav==0,"cancel "+kind);
        Key(kind=="port"?"P":"Enter");Need(own.nav==id,"replot");courses++;
        // Move off the exact diameter before using Y so there is a unique tracking basis.
        bool crossed=false;int change=0;
        for(int i=0;i<3000;i++){
            g.Tick();Need(own.p.Length()>=Floor-.002f&&own.p.Length()<=Ceiling+.002f&&own.nav==id,"pilot left shell/route");
            if(i==45){Need(V.Dot(own.v,tangent)>0,"antipodal bow fallback");Sample("route-"+kind);}
            bool sight=World.Sight(own.p,p);if(!crossed&&sight){change=w.frame;crossed=true;crossings++;}
            if(crossed&&w.frame-change==18)break;
            double gate=(Earth+2)*(Earth+2);
            if(crossed||i%4==0&&Math.Abs(V.Distance(own.p,p)-(Math.Sqrt(own.p.Length()*own.p.Length()-gate)+Math.Sqrt(p.Length()*p.Length()-gate)))<25)Sample("plot-"+kind);
        }
        Need(crossed&&World.Sight(own.p,p)&&own.nav==id,"plot failed to rise");
        traversals.Add(new {kind,id,change,finalFrame=w.frame});
    }
    static void TradePlot(){
        Begin(5,false);Key("O");Key("G");
        for(int i=0;i<42;i++){
            if(i%6==0)Need(g.Input(new Order{op="move",x=1,z=1}),"D+W to factor");
            g.Tick();
        }
        Need(panel.View().items.Any(a=>a.key=="quest:1"),"no factor contract");
        panel.Press("quest:1");Key("O");Need(!own.docked&&g.Self.contract==1,"iron run");
        var n=w.nodes.First(a=>!a.gold);V up=n.p.Unit(),bow=new V(1,0,0).Plane(up).Unit();
        Place(own,up*(-Radius),bow);Key("Tab");panel.Press("target:"+n.id);Key("Enter");
        var clear=panel.View();string label="Iron #"+n.id+" / ETA";
        Need(clear.route.StartsWith(label)&&!clear.route.Contains("risk")&&clear.items.Any(a=>a.text==clear.route),"hidden course preview");
        rival=w.Launch(81,"Blockade",2);Place(rival,(up*Radius+bow*125).Unit()*Radius,bow);
        var risk=panel.View();
        Need(!World.Sight(own.p,rival.p)&&risk.route.StartsWith(label)&&risk.route.Contains("risk")&&risk.items.Any(a=>a.text==risk.route),"destination risk");
        Key("Tab");var helm=panel.View();
        Need(helm.advice==risk.route&&helm.solution==""&&own.nav==n.id&&own.focus==0&&w.shots.Count==0,"forecast, not fire control");
        Sample("route-risk",false,0,10,0);
        traversals.Add(new {plot=label,clear=clear.route,guarded=risk.route});
    }
    static void Edges(){
        // The camera can be below the horizon while the helm is above it.
        foreach(int gap in new[]{Earth-4,Earth+1,Earth+3,Earth+5,Earth+10,Earth+28}){
            Begin();Place(own,Point(0,Floor),new V(0,0,1));
            Place(rival,Point((float)Arc(Floor,Floor,gap),Floor),new V(1,0,0));Key("T");
            Sample("boom-"+gap,false,0,10);Sample("tracked-"+gap,true);
        }
        foreach(int design in new[]{2,5,10,24}){
            Begin(design);Pair(Floor,Arc(Floor,Floor,Earth+3),-1);
            for(int i=0;i<7;i++){Sample("section-helm-"+design);Key("Z");}
            Key("4");for(int i=0;i<7;i++){Sample("section-gun-"+design);Key("Z");}
            Key("5");for(int i=0;i<7;i++){Sample("section-watch-"+design);Key("Z");}
            Key("1");Key("N");Need(panel.Target==w.nodes.OrderBy(n=>V.Distance(own.p,n.p)).First().id,"nearest N");Sample("near-ore",true,88,30,0);
            Key("P");Need(own.nav==-1&&panel.Target==-1,"P");Sample("near-port",true,88,30,0);
        }
        Begin();Pair(Radius,2.4);rival.leader=own.id;Sample("far-escort");
        Key("5");Sample("far-escort-watch");Key("1");
        // A hull below the horizon stays charted even when no ship is locked.
        Key("N");Sample("far-unselected");
    }
    static void Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        keys=Codec.Read<Dictionary<string,string>>(File.ReadAllText("keys.json"));
        Angles();NoAttack();Positive();Transit(1);Transit(-1);Edges();
        foreach(string kind in new[]{"ship","iron","gold","port"})Plot(kind);
        TradePlot();
        Console.WriteLine(Codec.Print(new {checks,crossings,hits,denials,courses,traversals,Earth,Floor,Radius,Ceiling}));
    }
}
