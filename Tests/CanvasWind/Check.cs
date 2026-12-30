// Execute the Unity module's managed kernel on shipped SCF2 data, not mock engine objects.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Solar;
using UnityEngine;

static class Check {
    static void Require(bool yes,string message){if(!yes)throw new Exception(message);}
    internal static IEnumerable<(string,Area,Vector3[],Vector3[],Vector2[],int[])> Read(string file){
        using var b=new BinaryReader(File.OpenRead(file));
        Require(b.ReadUInt32()==0x32464353,"SCF2");b.ReadInt32();
        int mats=b.ReadInt32(),parts=b.ReadInt32();
        for(int i=0;i<mats;i++){
            b.ReadString();b.BaseStream.Seek(32,SeekOrigin.Current);b.BaseStream.Seek(b.ReadInt32(),SeekOrigin.Current);
        }
        Vector3 Vec()=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        for(int i=0;i<parts;i++){
            var area=(Area)b.ReadByte();b.ReadByte();string name=b.ReadString();
            int n=b.ReadInt32(),m=b.ReadInt32();
            if(!name.StartsWith("Curtain_",StringComparison.Ordinal)){
                b.BaseStream.Seek(48L*n+m*(n<65536?2:4),SeekOrigin.Current);continue;
            }
            var p=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];var indices=new int[m];
            for(int j=0;j<n;j++){
                p[j]=Vec();normal[j]=Vec();b.BaseStream.Seek(16,SeekOrigin.Current);uv[j]=new Vector2(b.ReadSingle(),b.ReadSingle());
            }
            for(int j=0;j<m;j++)indices[j]=n<65536?b.ReadUInt16():b.ReadInt32();
            yield return (name,area,p,normal,uv,indices);
        }
        Require(b.BaseStream.Position==b.BaseStream.Length,"Complete SCF2 read");
    }
    public static void Main(){
        int total=0;
        using var anchors=JsonDocument.Parse(File.ReadAllBytes("Art/Anchors/fleet.json"));
        foreach(int design in new[]{2,5,10,24}){
            var s=new Ship{id=7,design=design,throttle=1,p=Orbit.Point(0),f=new V(0,0,1)};
            foreach(var (name,area,p,n,uv,idx) in Read($"Unity/Assets/Resources/Fleet/{design:00}.bytes")){
                var panel=new CanvasWind.Panel(name,area,p,n,uv,idx);
                var field=new CanvasWind.Field(s,69,0);
                panel.Sample(field,0);
                var first=(Vector3[])panel.Points.Clone();
                panel.Sample(new CanvasWind.Field(s,87,0),0);
                float peak=0,travel=0;
                for(int i=0;i<p.Length;i++){
                    peak=Math.Max(peak,(p[i]-panel.Points[i]).magnitude);
                    travel=Math.Max(travel,(first[i]-panel.Points[i]).magnitude);
                }
                Require(peak<=.18001f && travel>.003f,name+" must visibly move under cap");total++;
                foreach(string group in new[]{"sails","sailHits"})
                    foreach(var mark in anchors.RootElement.GetProperty($"{design:00}").GetProperty(group).EnumerateArray()){
                        if(name!=mark.GetProperty("mesh").GetString())continue;
                        int k=mark.GetProperty("triangle").GetInt32()*3;
                        Require(k==CanvasWind.Panel.AimFace(name)*3,name+" measured face ID");
                        var center=mark.GetProperty("center");
                        var expected=new Vector3(center[0].GetSingle(),center[1].GetSingle(),center[2].GetSingle());
                        var actual=(p[idx[k]]+p[idx[k+1]]+p[idx[k+2]])/3;
                        Require((actual-expected).magnitude<.00001f,name+" marker must be the face centroid");
                        if(group=="sailHits"){
                            var marker=World.Aim(s,(int)area);
                            Require(V.Distance(marker,s.At(actual.x,actual.y,actual.z))<.001f,name+" sight lock");
                        }
                        for(int i=k;i<k+3;i++)Require(p[idx[i]].Equals(panel.Points[idx[i]]),name+" aim triangle");
                    }
                float light=0;
                for(int i=0;i<n.Length;i++)light=Math.Max(light,(panel.Normals[i]-n[i]).magnitude);
                Require(light>.003f,name+" responsive normals");
                int most=0;for(int i=1;i<p.Length;i++)if((panel.Points[i]-p[i]).sqrMagnitude>(panel.Points[most]-p[most]).sqrMagnitude)most=i;
                var snapshot=(Vector3[])panel.Points.Clone();
                panel.Pin(p[most],24);panel.Sample(new CanvasWind.Field(s,87,0),24f/55);
                for(int i=0;i<p.Length;i++)if((p[i]-p[most]).magnitude<2.34f)Require(panel.Points[i].Equals(p[i]),name+" damage rim");
                panel.ResetPins();panel.Sample(new CanvasWind.Field(s,87,0),0);
                for(int i=0;i<p.Length;i++)Require(snapshot[i].Equals(panel.Points[i]),name+" repair");
            }
        }
        Require(total==20,"Expected all twenty primary paired sheets");
        Console.WriteLine($"{total} managed SCF2 panel responses passed");
        Survey.Run(anchors.RootElement);
    }
}
