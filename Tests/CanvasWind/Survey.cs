using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;
using static System.MathF;

static class Survey {
    static readonly JsonSerializerOptions Json=new JsonSerializerOptions{IncludeFields=true};
    const string Out="Evidence/CanvasWind";
    static V Vec(JsonElement mark,string key){var p=mark.GetProperty(key);return new V(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());}
    static V Vec(Vector3 p)=>new V(p.x,p.y,p.z);
    internal static (World,Ship,Breach,JsonElement) Lance(int design,JsonElement layout){
        // A real, untrimmed lance shot fired through World.Act at an exported sail marker.
        var w=new World();var gun=w.Launch(1,"Gunner",design);var target=w.Launch(2,"Canvas",design);
        target.p=Orbit.Point(0);
        var goal=World.Aim(target,(int)Area.AftSail);
        var mark=layout.GetProperty("sails").EnumerateArray().Single(a=>
            a.GetProperty("group").GetString()=="AftSail"&&V.Distance(target.p+Vec(a,"center"),goal)<.001f);
        var n=Vec(mark,"direction");n=new V(n.x,.4f*n.y,n.z).Unit();
        gun.p=goal+n*96;gun.f=(goal-gun.p).Plane(gun.Up()).Unit();
        while(w.frame<45)w.Step();
        if(!w.Act(1,new Order{op="special",n=target.id,m=(int)Area.AftSail}))throw new Exception("Lance failed");
        while(w.shots.Count!=0&&w.frame<90)w.Step();
        var hit=w.holes.Single(b=>b.ship==target.id);
        if(hit.zone!=Area.AftSail||V.Distance(hit.at,Vec(mark,"center"))>.9f)throw new Exception($"{design}: missed {hit.zone}");
        return (w,target,hit,mark);
    }
    static object Trial(int design,JsonElement layout){
        var (w,target,hit,mark)=Lance(design,layout);
        return new{frame=w.frame,ship=target,hit,mark=mark.GetProperty("mesh").GetString(),errorM=V.Distance(hit.at,Vec(mark,"center"))};
    }
    static void Pose(Ship s,int frame){
        float angle=frame*.0011f,heading=frame*.007f;
        s.p=Orbit.Point(angle);s.f=new V(Sin(heading),-Sin(angle)*Cos(heading),Cos(angle)*Cos(heading));
    }
    static object Benchmark(Ship s,CanvasWind.Panel[] panels){
        const int runs=1200;
        var ticks=new long[runs];
        void Update(int i){var field=new CanvasWind.Field(s,i,0);foreach(var panel in panels)panel.Sample(field,0);}
        for(int i=0;i<200;i++)Update(i);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<runs;i++){long t=Stopwatch.GetTimestamp();Update(i);ticks[i]=Stopwatch.GetTimestamp()-t;}
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        if(bytes!=0)throw new Exception($"Kernel allocated {bytes} B");
        Array.Sort(ticks);double us=1e6/Stopwatch.Frequency;
        return new {runs,bytes,medianUs=ticks[runs/2]*us,p95Us=ticks[runs*95/100]*us};
    }
    static (double,double) Probe(int design,Area area,Vector3[] p,int[] idx){
        // Tests/Geometry/Coverage contract. Real 30 Hz shots through each winding
        // from 65 cm off its own face. The coarse collision shell is not replaced.
        var w=new World();var s=w.Launch(1,"Probe",design);s.p=Orbit.Point(0);
        double total=0,covered=0;
        for(int i=0;i<idx.Length;i+=3){
            var a=Vec(p[idx[i]]);var b=Vec(p[idx[i+1]]);var c=Vec(p[idx[i+2]]);
            var q=(a+b+c)/3;var cross=V.Cross(b-a,c-a);var n=cross.Unit();
            double weight=cross.Length()*.25;total+=weight;
            w.holes.Clear();w.shots.Clear();w.shots.Add(new Bolt{p=s.p+(q+n*.65f),v=n*-151,damage=.001f,life=1});w.Step();
            if(w.holes.Count==1&&w.holes[0].zone==area&&V.Distance(w.holes[0].at,q)<=.5f)covered+=weight;
        }
        return (covered,total);
    }
    static void Pair(BinaryWriter data,CanvasWind.Panel panel){
        foreach(var p in panel.Points){data.Write(p.x);data.Write(p.y);data.Write(p.z);}
        foreach(var n in panel.Normals){data.Write(n.x);data.Write(n.y);data.Write(n.z);}
    }
    static Vector3 Cross(Vector3[] p,int[] f,int j){
        var a=p[f[j]];return Vector3.Cross(p[f[j+1]]-a,p[f[j+2]]-a);
    }
    static Vector3[] Projection(Vector3[] p,int[] f){
        var axes=new Vector3[f.Length/3];
        for(int i=0;i<axes.Length;i++){
            var n=Cross(p,f,3*i);axes[i]=n/n.sqrMagnitude;
        }
        return axes;
    }
    internal static void Run(JsonElement fleet){
        Directory.CreateDirectory(Out);var rows=new List<object>();
        using var data=new BinaryWriter(File.Create("Tests/CanvasWind/obj/frames.bin"));
        using var trace=new StreamWriter("Tests/CanvasWind/obj/frames.jsonl");
        foreach(int design in new[]{2,5,10,24}){
            var layout=fleet.GetProperty($"{design:00}");var actual=Trial(design,layout);
            var all=Check.Read($"Unity/Assets/Resources/Fleet/{design:00}.bytes").ToArray();
            var panels=all.Select(a=>new CanvasWind.Panel(a.Item1,a.Item2,a.Item3,a.Item4,a.Item5,a.Item6)).ToArray();
            var s=new Ship{id=7,design=design,throttle=1,p=Orbit.Point(0),f=new V(0,0,1)};
            var timing=Benchmark(s,panels);var peaks=new float[all.Length];var times=new int[all.Length];
            var axes=all.Select(a=>Projection(a.Item3,a.Item6)).ToArray();
            var minimum=Enumerable.Repeat(1f,all.Length).ToArray();
            int frames=1800;
            for(int frame=0;frame<frames;frame++){
                Pose(s,frame);var field=new CanvasWind.Field(s,frame,0);
                for(int j=0;j<panels.Length;j++){
                    var panel=panels[j];panel.Sample(field,0);
                    var p=all[j].Item3;var q=panel.Points;
                    for(int i=0;i<q.Length;i++){
                        float d=(q[i]-p[i]).sqrMagnitude;
                        if(d>peaks[j]){peaks[j]=d;times[j]=frame;}
                    }
                    for(int i=0;i<axes[j].Length;i++){
                        float ratio=Vector3.Dot(Cross(q,all[j].Item6,3*i),axes[j][i]);
                        if(!(ratio>=.5f))throw new Exception($"{all[j].Item1} face {i} tick {frame} retains {ratio}");
                        minimum[j]=Min(minimum[j],ratio);
                    }
                }
                if(frame%97==0||frame==frames-1){
                    trace.WriteLine(JsonSerializer.Serialize(new {ship=s,frame,offset=data.BaseStream.Position},Json));
                    foreach(var panel in panels)Pair(data,panel);
                }
            }
            var tests=new List<object>();double basePass=0,baseArea=0,livePass=0,liveArea=0;
            for(int j=0;j<all.Length;j++){
                var (name,area,p,_,_,idx)=all[j];Pose(s,times[j]);panels[j].Sample(new CanvasWind.Field(s,times[j],0),0);
                var (rest,total)=Probe(design,area,p,idx);var (moved,weight)=Probe(design,area,panels[j].Points,idx);
                if(moved/weight<(name.Contains("Wing")?.8:.95)||Sqrt(peaks[j])>.18001f)throw new Exception(name+" movement budget");
                basePass+=rest;baseArea+=total;livePass+=moved;liveArea+=weight;
                tests.Add(new{name,count=p.Length,faces=idx.Length/3,maxM=Sqrt(peaks[j]),frame=times[j],minProjectedArea=minimum[j],restCoverage=rest/total,animatedCoverage=moved/weight});
            }
            var report=new{design,timing,actual,frames,peakM=Sqrt(peaks.Max()),restCoverage=basePass/baseArea,animatedCoverage=livePass/liveArea,panels=tests};
            rows.Add(report);Console.WriteLine($"{design:00}: {report.peakM:F5} m; area within 50 cm {report.restCoverage:P2} rest / {report.animatedCoverage:P2} peak; {JsonSerializer.Serialize(timing)}");
        }
        File.WriteAllText(Out+"/managed.json",JsonSerializer.Serialize(rows,new JsonSerializerOptions(Json){WriteIndented=true}));
    }
}
