using System;
using System.Collections.Generic;
using System.Linq;
using Solar;
using static Solar.Area;

static partial class Bench {
    // A seed is a world frame, not a random override. Each triplet samples
    // head/cross/tail wind from a different part of the live weather cycle.
    static readonly int[,] Frames = { {3570,4590,5670}, {10380,9360,8310}, {12990,14010,15120} };
    static readonly string[] Weather = { "head", "cross", "tail" };
    record Rig(string Name, int Fore=0, int Aft=0, int Engine=0, bool Repair=false);
    static readonly Rig[] Rigs = {
        new Rig("clean"), new Rig("F24",1), new Rig("A24",0,1), new Rig("FA24",1,1),
        new Rig("F48",2), new Rig("A48",0,2), new Rig("FA48",2,2),
        new Rig("D24",Engine:24), new Rig("D35",Engine:35), new Rig("D37",Engine:37), new Rig("D38",Engine:38),
        new Rig("F24R",1,Repair:true), new Rig("A24R",0,1,Repair:true),
        new Rig("FA48R",2,2,Repair:true), new Rig("D38R",Engine:38,Repair:true)
    };
    record Leg(float Speed, float Travel, float Turn, float Wind, float Cloth);
    record Pair(int Design, int Frame, int Phase, string Name, Leg Left, Leg Right) {
        public float Rate => (Right.Turn-Left.Turn)/2;
    }

    // Capture real tear sockets once. Controlled repeats via Hit preserve identical
    // starting pose, wind time and damage, even for the drive threshold probes.
    static Dictionary<Area,V> Contacts(int design) {
        var points = new Dictionary<Area,V>();
        foreach (Area zone in new[]{ForeSail,AftSail}) foreach (int side in new[]{-1,1}) {
            var w = new World();
            var s = w.Launch(1,"Gunner",design);
            var t = w.Launch(2,"Target",design);
            t.p=s.At(65*side,0,0);
            Seat(w,1,Room.Gun,side<0 ? 0 : 1);
            Check(Fire(w,t,0,area:zone),"Close sail lock refused");
            Resolve(w);
            var hole=w.holes.SingleOrDefault();
            Check(hole?.ship==t.id && hole.zone==zone && hole.loss==24 && w.Leaks(t)==0 && t.hull==100,
                  $"{design:00} {side}: cannon aimed at {zone} struck {hole?.zone}");
            points[zone]=hole.at;
        }
        return points;
    }

    static void RepairAll(World w, Ship s, int start) {
        Seat(w,1,Room.Deck);
        foreach (var b in w.holes.ToArray()) {
            Check(w.Act(1,new Order {op="patch",n=b.id}),$"Cannot walk to {b.zone}");
            while (b.worker==0 && w.frame<start) w.Step();
            Check(b.worker==1 && b.install==w.frame+90,$"Deployment failed: {b.zone}");
            while (b.done==0 && w.frame<start) w.Step();
            Check(b.done==w.frame+450 && w.Player(1).job==0,$"Robot did not deploy: {b.zone}");
        }
        Seat(w,1,Room.Helm);
        while (w.frame<start) w.Step();
        Check(w.holes.Count==0 && s.mode==Mode.Sailing && w.Rigging(s)==1 && w.Player(1).hp==240,
              $"{s.name}: repair did not restore readiness");
    }

    static Leg Sail(int design, int frame, int direction, Rig rig, Dictionary<Area,V> points) {
        var w = new World { frame=frame-(rig.Repair ? 1200 : 0) };
        var s = Launch(w,1,design);
        foreach (Area zone in new[]{ForeSail,AftSail}) {
            int count = zone==ForeSail ? rig.Fore : rig.Aft;
            for (int i=0; i<count; i++) Check(w.Hit(s,zone,24,contact:points[zone])?.zone==zone,"Tear refused");
        }
        if (rig.Engine>0) Check(w.Hit(s,Drive,rig.Engine)?.zone==Drive,"Drive hit refused");
        if (rig.Repair) RepairAll(w,s,frame);
        Check(w.frame==frame && V.Distance(s.p,Orbit.Point(0))<.001f && V.Distance(s.f,Bow)<1e-6f && s.v.Length()==0,
              "Start state diverged");
        Check((s.mode==Mode.Drifting)==(!rig.Repair && rig.Engine>=38),$"{design} {rig.Name}: drive mode");
        float travel=0,speed=0,turn=0,wind=0;
        for (int tick=0; tick<210; tick++) {
            if (tick%6==0) Check(w.Act(1,new Order {op="move",z=1,x=tick<180 ? 0 : direction}),"Helm command denied");
            V p=s.p, f=s.f, right=s.Right();
            w.Step();
            if (tick<180) {
                travel += V.Distance(p,s.p);
                wind += V.Dot(Orbit.Wind(p,w.Time()),f)/180;
                if (tick>=150) speed+=s.v.Length()/30;
            } else {
                // Measure the heading in the preceding tangent frame, not the rudder animation.
                turn += MathF.Atan2(V.Dot(s.f,right),V.Dot(s.f,f))*180/MathF.PI;
            }
        }
        return new Leg(speed,travel,turn,wind,w.Rigging(s));
    }

    static void ValidateLegs(Dictionary<string,Pair> a, string key) {
        var c = a["clean"];
        Check(c.Left.Turn<0 && c.Right.Turn>0 && c.Left.Speed>0,$"{key}: missing steering or drive");
        foreach (var p in a.Values) {
            Check(p.Left.Speed==p.Right.Speed && p.Left.Travel==p.Right.Travel && Math.Abs(p.Left.Turn+p.Right.Turn)<.02,
                  $"{key} {p.Name}: port/starboard mismatch");
            if (p.Name.EndsWith("R")) Check(p.Left==c.Left && p.Right==c.Right,$"{key}: {p.Name} failed to retrace clean course");
        }
        foreach (string n in new[]{"24","48"}) {
            var f=a["F"+n]; var b=a["A"+n]; var both=a["FA"+n];
            Check(f.Left==b.Left && f.Right==b.Right,$"{key} {n}: fore/aft asymmetry");
            Check(c.Left.Speed>f.Left.Speed && f.Left.Speed>both.Left.Speed && both.Left.Speed>0 &&
                  c.Rate>f.Rate && f.Rate>both.Rate && both.Rate>0,$"{key} {n}: tears not reducing speed and turn");
        }
        Check(a["F24"].Left.Speed>a["F48"].Left.Speed && a["FA24"].Rate>a["FA48"].Rate,$"{key}: tear dose response");
        Check(c.Left.Speed>a["D24"].Left.Speed && a["D24"].Left.Speed>a["D35"].Left.Speed &&
              a["D35"].Left==a["D37"].Left && Math.Abs(c.Rate-a["D37"].Rate)<.02 &&
              a["D38"].Left.Travel==0 && a["D38"].Rate==0,$"{key}: drive threshold or steering");
    }

    static void Sailing() {
        var csv=Table("courses","hull,triplet,frame,wind_phase,condition,rigging,mean_wind_dot,mean_speed_mps,travel_m,port_deg,starboard_deg,speed_loss_pct,turn_loss_pct");
        var all=new List<Pair>();
        foreach (int d in Fleet) {
            var points=Contacts(d);
            for (int trip=0; trip<Frames.GetLength(0); trip++) {
                var sets=new List<Dictionary<string,Pair>>();
                for (int phase=0; phase<Weather.Length; phase++) {
                    int frame=Frames[trip,phase];
                    var set=Rigs.ToDictionary(r=>r.Name,r=>new Pair(d,frame,phase,r.Name,Sail(d,frame,-1,r,points),Sail(d,frame,1,r,points)));
                    ValidateLegs(set,$"{d:00} frame {frame}");
                    var clean=set["clean"];
                    Check(Math.Abs(clean.Left.Wind-(phase-1))<.42,$"{d:00} {frame}: wrong wind class {clean.Left.Wind}");
                    foreach (var pair in set.Values) {
                        var a=pair.Left;
                        csv.AppendLine($"{d:00},{trip},{frame},{Weather[phase]},{pair.Name},{a.Cloth:F4},{a.Wind:F5},{a.Speed:F5},{a.Travel:F4},{a.Turn:F5},{pair.Right.Turn:F5},{100*(1-a.Speed/clean.Left.Speed):F4},{100*(1-pair.Rate/clean.Rate):F4}");
                    }
                    all.AddRange(set.Values);
                    sets.Add(set);
                }
                foreach (var r in Rigs.Where(r=>r.Name!="D38"))
                    Check(sets[0][r.Name].Left.Speed<sets[1][r.Name].Left.Speed && sets[1][r.Name].Left.Speed<sets[2][r.Name].Left.Speed,
                          $"{d:00} triplet {trip}: wind order {r.Name}");
            }
        }
        SummariseSailing(all);
    }

    static void SummariseSailing(List<Pair> all) {
        Line("## Sailing from rest");
        Line();
        Line($"{all.Count} paired port/starboard runs. Same +X heading, throttle input and 3 frame seeds per wind class on every hull. Speed = mean m/s in second 6, turn = actual degrees in second 7 at full helm. No AI, upgrades or artificial wind. [Frame-level pairs](courses.csv).");
        Line();
        Line("|Hull|Clean head / cross / tail|Tail vs head|Tail gain m/s: clean / F24 / FA48|Clean turn °/s|Worst repaired Δ m/s / °/s|");
        Line("|---|---:|---:|---:|---:|---:|");
        var baseline=all.Where(p=>p.Name=="clean").ToDictionary(p=>(p.Design,p.Frame));
        Pair Control(Pair p)=>baseline[(p.Design,p.Frame)];
        foreach (int d in Fleet) {
            var clean=baseline.Values.Where(p=>p.Design==d).ToArray();
            float Speed(int n,string name="clean")=>all.Where(p=>p.Design==d && p.Name==name && p.Phase==n).Average(p=>p.Left.Speed);
            float Gain(string name)=>Speed(2,name)-Speed(0,name);
            var repairs=all.Where(p=>p.Design==d && p.Name.EndsWith("R")).ToArray();
            var deltas=repairs.Select(r=>(s:Math.Abs(r.Left.Speed-Control(r).Left.Speed),y:Math.Abs(r.Rate-Control(r).Rate))).ToArray();
            Line($"|{d:00} {Orbit.Name(d)}|{Speed(0):F2} / {Speed(1):F2} / {Speed(2):F2}|+{100*(Speed(2)/Speed(0)-1):F1}%|{Gain("clean"):F2} / {Gain("F24"):F2} / {Gain("FA48"):F2}|{clean.Average(p=>p.Rate):F2}|{deltas.Max(x=>x.s):F3} / {deltas.Max(x=>x.y):F3}|");
        }
        Line();
        Line("F/A = fore/aft loss per curtain; FA = both. 24 is one measured cannon tear; 48 is two. D = controlled drive loss. R rows in CSV walked to each socket, deployed each tool, waited for all robots and retraced both turns from the identical start frame. All losses vs same hull/phase clean, averaged over paired runs.");
        Line();
        Line("|Damage|Speed loss|Turn loss|Rigging left|");
        Line("|---|---:|---:|---:|");
        foreach (string name in new[]{"F24","A24","FA24","F48","A48","FA48","D24","D35","D37","D38"}) {
            var rows=all.Where(p=>p.Name==name).ToArray();
            var losses=rows.Select(p=>(v:100*(1-p.Left.Speed/Control(p).Left.Speed),r:100*(1-p.Rate/Control(p).Rate))).ToArray();
            Line($"|{name}|{losses.Average(l=>l.v):F2}%|{losses.Average(l=>l.r):F2}%|{100*rows.Average(p=>p.Left.Cloth):F1}%|");
        }
        Line();
    }
}
