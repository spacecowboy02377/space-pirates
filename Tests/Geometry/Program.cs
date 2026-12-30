using System;
using System.Linq;
using System.Text.Json;
using Solar;

// No Unity, private collision calls or copied simulation: compare live commands and impacts
// to the independent, exported rest-local anchors.
static partial class GeometryTests {
    static int failures;
    static void Check(bool ok,string message) {
        if (ok) return;
        failures++;
        Console.WriteLine("FAIL " + message);
    }
    static V Vec(JsonElement a, string field="center") {
        var p=a.GetProperty(field);
        return new V(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
    }
    static V At(Ship s,V p) => s.At(p.x,p.y,p.z);

    static void Launches(int design,JsonElement model) {
        int count=0;
        for (int slot=0;slot<=8;slot++) {
            var w=new World();
            var s=w.Launch(1,"Captain",design);
            var t=w.Launch(2,"Target",design);
            bool lance=slot==8;
            t.p=s.At(slot%2==0?-68:68,0,10);
            if (!lance) Check(w.Act(1,new Order{op="room",n=(int)Room.Gun,m=slot}),"gun station");
            Check(w.Act(1,new Order{op=lance?"special":"fire",n=t.id,m=(int)Area.Hull}),"trigger");
            var p=Vec(lance?model.GetProperty("lance"):model.GetProperty("guns")[slot]);
            Check(V.Distance(World.Muzzle(design,lance?-1:slot),p)<.00001f,$"{design:00} muzzle {slot}");
            var shot=w.shots.Single();
            Check(V.Distance(shot.p,w.events.Last().at)<.0001f,"flash and bolt disagree");
            if (V.Distance(shot.p,At(s,p))<.0001f) count++;
        }
        Check(count==9,$"{design:00} {count}/9 launches on measured gun/lance origins");
    }

    static string Pos(V p) => $"({p.x:F2},{p.y:F2},{p.z:F2})";

    // Request a bearing with ordinary player trim. No bolt edits, teleporting a target into
    // the path or private trace calls. Solar wind and the complete flight are still live.
    static Breach FireAt(int design, V station, V goal, Area dial, string label) {
        var w=new World();
        var s=w.Launch(1,"Pilot",design);
        var t=w.Launch(2,"Rival",design);
        t.p=Orbit.Point(0);
        s.p=At(t,station);
        var to=At(t,goal);
        s.f=(to-s.p).Plane(s.Up()).Unit();
        var from=At(s,World.Muzzle(design,-1));
        V aim=World.Aim(t,(int)dial)-from, ray=to-from;
        V right=V.Cross(s.Up(),aim).Unit(), flat=V.Cross(right,s.Up());
        V trim=(ray*(V.Dot(aim,flat)/V.Dot(ray,flat))-aim)/(.22f*aim.Length());
        float x=V.Dot(trim,right),y=V.Dot(trim,s.Up());
        Check(Math.Abs(x)<=1 && Math.Abs(y)<=1 && V.Distance(from,t.p)>37,
              $"{label}: invalid firing station, trim {x:F2},{y:F2}");
        Check(w.Act(1,new Order{op="special",n=t.id,m=(int)dial,x=x,y=y}),label+" fire");
        for (int i=0;i<40 && w.shots.Count!=0;i++) w.Step();
        return w.holes.SingleOrDefault(b=>b.ship==t.id);
    }

    static void CloseLocks(int design) {
        foreach (int side in new[]{-1,1}) foreach (var zone in new[]{Area.Drive,Area.ForeSail,Area.AftSail}) {
            var w=new World();var s=w.Launch(1,"Captain",design);var t=w.Launch(2,"Rival",design);
            t.p=s.At(65*side,0,0);
            bool lance=zone==Area.Drive;
            if(!lance) Check(w.Act(1,new Order{op="room",n=(int)Room.Gun,m=side<0?0:1}),"near-side gun");
            Check(w.Act(1,new Order{op=lance?"special":"fire",n=t.id,m=(int)zone}),"close shot");
            for(int i=0;i<30;i++) w.Step();
            var b=w.holes.SingleOrDefault();
            Check(b?.zone==zone,$"{design:00} side {side} default {zone} hit {b?.zone} at {Pos(b?.at??default)}");
        }
    }

    static void Drives(int design,JsonElement model) {
        var mouths=model.GetProperty("drives");
        var target=new World().Launch(1,"Pilot",design);
        var aim=World.Aim(target,(int)Area.Drive);
        Check(mouths.EnumerateArray().Any(d=>V.Distance(At(target,Vec(d)),aim)<.001f),
              $"{design:00} drive marker must sit on a primary mouth");
        foreach (var mouth in mouths.EnumerateArray()) {
            V p=Vec(mouth);
            string label=$"{design:00} drive {Pos(p)}";
            var hit=FireAt(design,p-new V(0,0,56),p,Area.Drive,label);
            Check(hit?.zone==Area.Drive && V.Distance(hit.at,p)<.35f,
                  $"{label}: {hit?.zone} at {Pos(hit?.at??default)}");
            if(mouth.TryGetProperty("slats",out var slats)) foreach(var slat in slats.EnumerateArray()) {
                var q=Vec(slat);
                var louvre=FireAt(design,q-new V(0,0,56),q,Area.Drive,"louvre");
                Check(louvre?.zone==Area.Drive && V.Distance(louvre.at,q)<.15f,$"recessed louvre {Pos(q)}");
            }
        }
        var gap=FireAt(design,new V(0,0,-70),new V(0,-1,-20),Area.Drive,"transom gap");
        Check(gap?.zone==Area.Stern,$"{design:00} between engines hit {gap?.zone}, expected Stern");
    }

    static void Drill(int design) {
        var g=new GameSession();
        g.Begin(new Passage{name="Pilot",design=design,raid=true,crew=4});
        var ui=new Instruments(g);
        var w=g.State; var t=w.ships[1];
        ui.Press("area:4"); ui.Press("primary");
        Check(w.shots.Single().kind==4 && w.shots[0].owner==g.Vessel.id,"raid lance");
        for (int i=0;i<39;i++) g.Tick();
        var wound=w.holes.SingleOrDefault(b=>b.ship==t.id);
        Console.WriteLine($"Drill {design:00} -> {t.design:00}: {t.mode}, {wound?.zone} {wound?.loss} at {Pos(wound?.at??default)}, hull {t.hull}");
        Check(t.mode==Mode.Drifting && wound?.zone==Area.Drive && wound.loss==42 && t.hull==100 && t.lastHit==g.Vessel.id,
              $"{design:00}: first salvo must disable the drive, not wound the hull");
    }

    // Original two-weapon broadside, with explicit contacts for quick diagnosis.
    static void Broadside() {
        var w=new World();
        var s=w.Launch(1,"Keelwing",2);
        var t=w.Launch(2,"Ghost",24);
        t.p=s.p-s.Right()*65; t.f=s.f;
        Check(w.Act(1,new Order{op="special",n=t.id,m=(int)Area.Drive}),"65 m lance");
        Check(w.Act(1,new Order{op="room",n=(int)Room.Gun,m=0}),"port gun");
        Check(w.Act(1,new Order{op="fire",n=t.id,m=(int)Area.ForeSail,k=0}),"65 m cannon");
        for(int i=0;i<30;i++) w.Step();
        var hits=w.holes.Where(b=>b.ship==t.id).ToArray();
        Console.WriteLine("65 m broadside: "+string.Join("; ",hits.Select(b=>$"{b.zone} {b.loss} at {Pos(b.at)}")));
        Check(hits.Any(b=>b.zone==Area.ForeSail && b.loss==24) && hits.Any(b=>b.zone==Area.Drive && b.loss==42),
              "Keelwing port cannon and bow lance must both hit Ghost");
    }

    static void FireControl() {
        var w=new World();
        var s=w.Launch(1,"Pilot",2);var t=w.Launch(2,"Target",10);
        var ally=w.Launch(3,"Fleet",5);var protectedShip=w.Launch(4,"Protected",24);
        t.p=s.At(105,0,0);ally.p=s.At(35,0,8);protectedShip.p=s.At(70,0,0);
        ally.leader=s.id;protectedShip.protection=s.protection=5;
        ally.shield=protectedShip.shield=3;
        Check(w.Act(1,new Order{op="room",n=(int)Room.Gun,m=0}),"wrong-side gun");
        Check(!w.Act(1,new Order{op="fire",n=t.id,m=(int)Area.Hull}),"gun fired through own ship");
        Check(w.Act(1,new Order{op="room",n=(int)Room.Lookout,m=1}),"take lookout");
        foreach(var invalid in new[]{ally,protectedShip}) {
            Check(!w.Act(1,new Order{op="spot",n=invalid.id}) && invalid.spot==0,"spotted non-enemy");
            Check(!w.Act(1,new Order{op="fire",n=invalid.id}),"fired on non-enemy");
        }
        Check(w.Act(1,new Order{op="spot",n=t.id}) && t.spot==14,"lookout mark");
        Check(w.Act(1,new Order{op="room",n=(int)Room.Helm}),"retake helm");
        Check(w.Act(1,new Order{op="special",n=t.id,m=(int)Area.Hull}) && s.protection==0,"firing breaks cover");
        for(int i=0;i<30;i++) w.Step();
        Check(w.holes.Count==1 && w.holes[0].ship==t.id && w.holes[0].zone==Area.Hull,
              "protected and allied ships must not absorb or deflect a valid shot");
    }

    static int Main() {
        // A direct `dotnet Geometry.dll` launch can inherit the Windows OEM page, unlike dotnet run.
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        Console.WriteLine($"Gunnery / {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} / {Environment.OSVersion}");
        FireControl();
        Broadside();
        using var input=typeof(GeometryTests).Assembly.GetManifestResourceStream("fleet.json");
        using var doc=JsonDocument.Parse(input);
        foreach (int design in new[]{2,5,10,24}) {
            var model=doc.RootElement.GetProperty(design.ToString("00"));
            int before=failures;
            Launches(design,model);
            CloseLocks(design);
            Drives(design,model);
            if(failures==before) Console.WriteLine($"{design:00} PASS: 8 guns + lance, both drive mouths, transom gap, 65 m locks from both sides");
            Cloth(design,model);
            Coverage(design,model);
            Drill(design);
        }
        Console.WriteLine(failures==0?"Geometry PASS":$"Geometry FAIL: {failures} checks");
        return failures==0?0:1;
    }
}
