using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Solar;

// Direct CPU test of the shared 30 Hz rules. No browser-, Unity- or session-side prediction.
static class FireCard {
    static void Main() {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (!File.Exists("Tests/FireCard/FireCard.csproj")) throw new Exception("Run from the project root");
        var data = Bench.Measures();
        Directory.CreateDirectory("Evidence/FireCard");
        var options = new JsonSerializerOptions { Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        // One scenario per line makes a future simulation change reviewable in the embedded card.
        string dataText=Regex.Replace(JsonSerializer.Serialize(data,options),@"(?=""\d\d/(?:head|tail)/)","\n");
        File.WriteAllText("Evidence/FireCard/Simulation.json", dataText);
    }
}

// The original RigTrial is compiled here for its fixtures only. Its Main and Save never run.
static partial class Bench {
    static readonly int[] SchoolRanges = {150,300,450};
    static readonly string[] Sections = {"Bow","Hull","Stern","Keel","Ion drive","Fore curtain","Aft curtain"};
    static IEnumerable<string[]> Csv(string file) => File.ReadLines("Evidence/RigTrial/" + file + ".csv").Skip(1).Select(line => line.Split(','));
    static void Close(float a,float b,string message) => Check(MathF.Abs(a-b)<.0001f,$"{message}: {a} vs {b}");
    static float Decimal(float n) => MathF.Round(n,1);

    static Dictionary<string,object> FleetTrials() {
        var results = new Dictionary<string,object>();
        foreach (int d in Fleet) {
            string ship = $"{d:00}";
            var sails = new List<string>();
            foreach (string phase in Weather) {
                var speeds = new List<float>();
                foreach (var row in Csv("courses").Where(r => r[0]==ship && r[3]==phase && r[4]=="clean")) {
                    var leg = Sail(d,int.Parse(row[2]),-1,new Rig("clean"),null);
                    Close(leg.Speed,float.Parse(row[7]),$"{ship} {phase} speed");
                    speeds.Add(leg.Speed);
                }
                Check(speeds.Count==3,"Need three measured starts for each wind");
                sails.Add(speeds.Average().ToString("F2"));
            }
            results.Add(ship,new {name=Orbit.Name(d),sails});
        }
        Console.WriteLine("PASS measured stock courses against RigTrial/courses.csv · 4 hulls × 3 winds × 3 starts");
        return results;
    }
    static void FixedBore() {
        // Same two winds and outward port bearing as the school. The historical 420 m
        // fixed-bore runs are a direction control, not assisted shot miss distances.
        Table("curves", "");
        int runs=0;
        foreach (var row in Csv("curves")) {
            int frame=int.Parse(row[2]);
            var points=Curve(int.Parse(row[0]),frame,Array.IndexOf(Weapons,row[1]),frame==3570?-1:1);
            for(int i=0;i<points.Length;i++) Close(points[i],float.Parse(row[7+i]),"Fixed bore drift");
            runs++;
        }
        Check(runs==Fleet.Length*Weapons.Length*2,"Missing fixed-bore records");
        Console.WriteLine($"PASS {runs} fixed-bore trajectories vs RigTrial/curves.csv");
    }
    static int[][] RangeTrials() {
        // Release an actual battery round for every reported cell. Check zone order, not just totals.
        var totals = new List<int[]>();
        foreach (int k in Enumerable.Range(0,Weapons.Length)) {
            var hits = new List<int>();
            foreach (var (range,mark) in new[]{(150,false),(300,false),(450,false),(450,true)}) {
                int sum = 0;
                foreach (int d in Fleet) {
                    var row = Csv("range").Single(r => r[0]==$"{d:00}" && r[1]==Weapons[k] && bool.Parse(r[2]) && bool.Parse(r[3])==mark && int.Parse(r[4])==range);
                    var shots = Enumerable.Range(0,Samples).Select(i => Trial(i,d,k,range,true,mark)).ToArray();
                    int count = shots.Count(s => s.Hit);
                    Check(shots.Length==int.Parse(row[8]) && count==int.Parse(row[9]) && new string(shots.Select(s=>s.Zone).ToArray())==row[13],$"RigTrial range drift {d}/{k}/{range}/{mark}");
                    sum += count;
                }
                hits.Add(sum);
            }
            totals.Add(hits.ToArray());
        }
        Console.WriteLine($"PASS {totals.Count*totals[0].Length*Samples*Fleet.Length} moving-target flights vs RigTrial/range.csv");
        return totals.ToArray();
    }
    static List<object> Armament() {
        var table = new List<object>();
        for(int k=0;k<=4;k++) {
            foreach (int d in Fleet) {
                var w = new World();var s = Launch(w,1,d);var t = Launch(w,2,d);
                int slot = k==4 ? -1 : 4;
                t.p=Muzzle(s,slot)+Port*150;
                if (slot>=0) Seat(w,1,Room.Gun,slot);
                Check(w.Act(1,new Order{op=k==4?"special":"fire",n=t.id,m=(int)Area.Hull,k=k}),"Stock launch");
                var b = w.shots.Single();
                Close(b.v.Length(),World.RoundData(k).speed,"Launch speed");
                var specs = new { speed=Decimal(b.v.Length()), reload=k==4?s.special:w.Player(1).delay, loss=b.damage };
                if (d==Fleet[0]) table.Add(specs);
                Check(table[k].Equals(specs),"Unexpected hull-specific weapon");
            }
        }
        Console.WriteLine("PASS launch speed, base section loss & cooldown · 4 batteries + helm, all designs");
        return table;
    }
    static void Conditions() {
        foreach(int d in Fleet) {
            foreach(float distance in new[]{749.9f,750f,750.1f}) {
                var w=new World();var s=Launch(w,1,d);var t=Launch(w,2,d);
                t.p=s.p+Port*distance;
                Seat(w,1,Room.Lookout);
                Check(w.Act(1,new Order{op="spot",n=t.id})==(distance<750),"Mark range");
                if(distance<750) Close(t.spot,14,"Mark duration");
            }
            foreach (float distance in new[]{.9f,1f,1.1f,509.9f,510f,510.1f}) {
                var w=new World();var s=Launch(w,1,d);var t=Launch(w,2,d);
                // Keep the far endpoint below z=512: float spacing above that boundary
                // can turn a nominal 510 m offset into an actual 510.00003 m shot.
                s.p=Orbit.Point(-.012f);
                t.p=Muzzle(s,4)+Port*distance;
                Seat(w,1,Room.Gun,4);
                float actual=V.Distance(Muzzle(s,4),World.Aim(t,(int)Area.Hull));
                if(distance==1 || distance==510) Check(actual==distance,$"Exact endpoint {d}: {actual:R}");
                Check(Fire(w,t,0)==(actual>=1 && actual<=510),$"Muzzle range, design {d}: {distance:R} requested, {actual:R} measured");
            }
            foreach (float distance in new[]{449.9f,450f,450.1f}) {
                var w=new World { automated=true };var s=Launch(w,1,d);var t=Launch(w,2,d);
                t.p=s.p+Port*distance;
                Check(w.Act(1,new Order{op="focus",n=t.id,m=1}),"Set focus");
                for(int i=0;i<6;i++)w.Step();
                Check(w.shots.Any(b=>b.owner==s.id)==(distance<=450),"Hired watch range");
                Check(w.Act(1,new Order{op="focus",n=t.id,m=1}) && s.focus==0,"Hold volley");
            }
        }
        Console.WriteLine("PASS mark, manual range, hired watch and hold-fire orders");
    }
    // GunDirector spells out fractions as <1m. The training pass ignores sub-metre terms.
    static int Component(string field,char positive,char negative) {
        var match=Regex.Match(field,$@"([{positive}{negative}])(\d+)m");
        return match.Success ? (match.Groups[1].Value[0]==positive ? 1 : -1)*int.Parse(match.Groups[2].Value) : 0;
    }
    record Track(string zone, float target, float depth, float height, float seconds, float[] path);
    record Lesson(string hint,int[] offset,Track neutral,Track trimmed);
    static Lesson Exercise(int d,int frame,int k,int range,int speed,bool mark) {
        string hint=null;int[] offset=null;
        Track Pass(bool apply) {
            var w=new World{frame=frame};var s=Launch(w,1,d);var t=Launch(w,2,d);
            V origin=Muzzle(s,4);
            t.p=origin+Port*range;
            t.f=(Bow*(speed<0?-1:1)).Plane(t.Up()).Unit();
            // Controlled initial crossing. Thereafter only World.Step moves the two ships and bolt.
            t.v=t.f*Math.Abs(speed);
            t.throttle=Math.Abs(speed)/t.Cruise()/(1+.16f*V.Dot(Orbit.Wind(t.p,w.Time()),t.f));
            Check(t.throttle<=1 && Math.Abs(V.Dot(t.v,Bow)-speed)<.01f,"Unreachable crossing");
            if (mark) {
                Seat(w,1,Room.Lookout);
                Check(w.Act(1,new Order{op="spot",n=t.id}) && t.spot==14,"Spot command");
            }
            Seat(w,1,Room.Gun,4);
            string sight=GunDirector.Hint(w,s,w.Player(1),t,(int)Area.Hull,k);
            Check(sight.StartsWith(range+"m ~") && sight.Contains(" · Wind ") && sight.Contains(" · Lead "),"Missing K solution: "+sight);
            if (!apply) {
                hint=sight;
                var parts=sight.Split(" · ");
                int Diff(char a,char b)=>Component(parts[2],a,b)-Component(parts[1],a,b);
                offset=new[]{Diff('R','L'),Diff('U','D')};
            }
            Check(hint==sight,"Passes started on different sights");
            float scale=apply?1/(.22f*range):0;
            float ax=offset[0]*scale, ay=offset[1]*scale;
            Check(ax*ax+ay*ay<=1,"Offset exceeds available trim: "+hint);
            Check(Fire(w,t,k,ax,ay),"Refused fire order: "+hint);
            var b=w.shots.Single();
            // Check the real angular change, not just the formula used to pick the input.
            if (apply) {
                var v=World.LaunchVelocity(s,Port*range,t.v,mark,k,Orbit.Wind(origin,w.Time()),true);
                float longitudinal=range+V.Dot(t.v,Port)*(range/World.RoundData(k).speed)*(mark?.97f:.68f);
                Check(Math.Abs((b.v.x/b.v.z-v.x/v.z)*longitudinal-offset[0])<.005f && Math.Abs((b.v.y/b.v.z-v.y/v.z)*longitudinal-offset[1])<.005f,"Trim scale changed");
            }
            var path=new List<V>{default};
            int closest=0;float gap=float.MaxValue;V target=default;
            while(w.shots.Count>0) {
                Check(path.Count<180,"Shot lifetime");
                w.Step();path.Add(b.p-origin);
                float dist=V.Distance(b.p,t.p);
                if(dist<gap || w.holes.Count>0){gap=dist;closest=path.Count-1;target=t.p-origin;}
            }
            // Contacts stop at the actual swept impact. Misses stop at the nearest sampled tick.
            var hole=w.holes.SingleOrDefault();
            Check(hole==null || hole.ship==t.id && hole.loss==b.damage,"Wrong victim");
            var last=path[closest];
            // A guided round can cross the same range twice. Sample by tick, keeping its
            // furthest reach and true endpoint even when they fall between regular samples.
            int stride=Math.Max(1,closest/16);
            float peak=path.Take(closest+1).Max(p=>p.z);
            var samples=path.Take(closest+1).Where((p,i)=>i%stride==0 || i==closest || p.z==peak)
                .SelectMany(p=>new[]{Decimal(p.x),Decimal(p.z)}).ToArray();
            Close(samples[^2],Decimal(last.x),"Lost lateral endpoint: "+hint);
            Close(samples[^1],Decimal(last.z),"Lost downrange endpoint: "+hint);
            Close(samples.Where((_,i)=>i%2==1).Max(),Decimal(peak),"Lost apogee: "+hint);
            return new Track(hole==null?"Miss":Sections[(int)hole.zone],Decimal(target.x),Decimal(target.z),
                Decimal(last.y-target.y),Decimal(closest*World.Dt),samples);
        }
        var neutral=Pass(false);var trimmed=Pass(true);
        return new Lesson(hint,offset,neutral,trimmed);
    }
    public static object Measures() {
        Conditions();
        FixedBore();
        var fleet=FleetTrials();var rounds=Armament();var hits=RangeTrials();
        var passes=new Dictionary<string,Lesson>();
        foreach(int d in Fleet) foreach(var (wind,frame) in new[]{("head",3570),("tail",5670)})
        foreach(int k in Enumerable.Range(0,4)) foreach(int range in SchoolRanges)
        foreach(int speed in new[]{-24,0,24}) foreach(int mark in new[]{0,1}) {
            string key=$"{d:00}/{wind}/{k}/{range}/{speed}/{mark}";
            passes.Add(key,Exercise(d,frame,k,range,speed,mark!=0));
        }
        Console.WriteLine($"PASS {passes.Count} GunDirector snapshots · {passes.Count*2} recorded launches, neutral vs trimmed");
        return new {fleet,rounds,hits,passes};
    }
}
