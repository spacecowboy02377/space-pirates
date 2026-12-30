using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Linq;
using UnityEngine;
using static Contract;

namespace Solar {
    public sealed partial class OrbitalStage {
        internal static int RivenCheck(){
            Finish.Preload();var rows=new List<object>();
            foreach(var design in Flight.Designs){
                using var kit=new StageKit();
                var world=new World();var a=world.Launch(1,"Helm",design);var s=world.Launch(2,"Target",design);
                a.p=Orbit.Point(0);s.p=a.At(65,0,0);s.f=s.f.Plane(s.Up()).Unit();
                using var craft=new Craft(kit,s,false);
                void Draw(int distance=40,bool hidden=false){
                    var before=Codec.Print(world);
                    craft.Draw(world,s,0,hidden,false,distance,distance);global::Ledger.Flush();
                    Require(before==Codec.Print(world),"renderer modified live world");
                }
                MeshFilter[] Iron()=>new[]{"Bow","Hull","Stern"}.Select(key=>craft.root.GetChild(0).Find(key).Find(key+"_iron").GetComponent<MeshFilter>()).ToArray();
                Draw();var clean=Iron().Select(f=>f.sharedMesh).ToArray();
                Require(world.Act(1,new Order{op="special",n=s.id,m=(int)Area.Hull}),"lance refused");
                while(world.shots.Count>0&&world.frame<120)world.Step();
                var hit=world.holes.Single(b=>b.ship==s.id);Require(hit.skin&&hit.open&&hit.zone==Area.Hull,"not a live breach");
                Draw();Require(clean.SequenceEqual(Iron().Select(f=>f.sharedMesh)),"live skin changed");
                world.Hit(s,Area.Hull,110);Require(s.mode==Mode.Split&&world.holes.Count==0,"expected destructive loss");
                Draw();for(int i=0;i<210;i++)world.Step();Draw();
                var depths=new List<float>();
                foreach(var (i,z,n) in new[]{(0,7,-1),(1,7,1),(1,-7,-1),(2,-7,1)}){
                    var source=clean[i].vertices;var live=Iron()[i].sharedMesh.vertices;
                    var indices=Enumerable.Range(0,source.Length).Where(k=>Math.Abs(source[k].z-(z-.002f*n))<1e-6f).ToArray();
                    Require(indices.Length>=56,"missing real SCF2 cap");
                    depths.Add(indices.Min(k=>(z-live[k].z)*n));
                }
                var pose=craft.root.GetChild(0).children.Select(t=>{var q=t.localRotation.q;var p=t.localPosition;return new{t.name,p=new[]{p.x,p.y,p.z},q=new[]{q.X,q.Y,q.Z,q.W}};}).ToArray();
                Require(pose.Length==7,"pivot count");
                var exposed=new List<int>();
                using(var file=new System.IO.BinaryWriter(System.IO.File.Create($"skin-{design}.bin"))){
                    foreach(var f in Iron()){
                        var attachment=f.transform.parent.Find("Riven");if(attachment==null)continue;
                        Require(attachment.localPosition==Vector3.zero && attachment.localScale==Vector3.one && attachment.localRotation==Quaternion.identity,"registration drift");
                        var r=attachment.GetComponent<MeshRenderer>();Require(r.enabled&&r.sharedMaterial.validated&&r.sharedMaterial.maps.ContainsKey("_EmissiveColorMap"),"unbound palette");
                        var m=attachment.GetComponent<MeshFilter>().sharedMesh;var v=m.vertices;var uv=m.uv;var indices=m.triangles;
                        file.Write(v.Length);file.Write(indices.Length);
                        for(int j=0;j<v.Length;j++){file.Write(v[j].x);file.Write(v[j].y);file.Write(v[j].z);file.Write(uv[j].x);file.Write(uv[j].y);}
                        foreach(var i in indices)file.Write(i);
                        foreach(var (z,n) in f.name switch {"Bow_iron"=>new[]{(7,-1)},"Stern_iron"=>new[]{(-7,1)},_=>new[]{(7,1),(-7,-1)}}){
                            exposed.Add(v.Count(p=>Math.Abs(p.x)<1.8&&Math.Abs(p.y+1)<1.4&&(z-p.z)*n>.18&&(z-p.z)*n<1.35));
                        }
                    }
                }
                var handleCounts=new List<int>();int privateBytes=0,insertBytes=0;
                int Size(Mesh m)=>m.vertexCount*12+m.normals.Length*12+m.uv.Length*8+m.tangents.Length*16+m.triangles.Length*(m.vertexCount<65536?2:4);
                var born=global::Ledger.Live.Where(o=>o.key.Contains(" Riven.cs:")).ToArray();
                void Check(int count){
                    var all=global::Ledger.Live.Where(o=>o.key.Contains(" Riven.cs:")).ToArray();handleCounts.Add(all.Length);
                    Require(all.Length==count&&craft.root.GetComponentsInChildren<MeshFilter>(true).Count(f=>f.name=="Riven")== (count==8?3:0),"lifecycle");
                }
                if(exposed.Count>0){
                    Check(8);
                    foreach(var f in Iron()){
                        privateBytes+=Size(f.sharedMesh);insertBytes+=Size(f.transform.parent.Find("Riven").GetComponent<MeshFilter>().sharedMesh);
                    }
                    Draw(290);Check(8);Require(born.All(o=>global::Ledger.Live.Contains(o)),"asset churn");
                    Draw(291);Check(0);Draw(226);Check(0);Draw(225);Check(8);
                    Draw(24,true);Check(0);Require(clean.SequenceEqual(Iron().Select(f=>f.sharedMesh)),"lost shared mesh");
                    Draw();Check(8);s.wreck=0;Draw();Check(0);s.wreck=18;Draw();Check(8);
                    s.mode=Mode.Suffocated;Draw();Check(0);s.mode=Mode.Split;Draw();Check(8);
                }
                rows.Add(new{design,hit.loss,at=new[]{hit.at.x,hit.at.y,hit.at.z},depths,pose,exposed,handleCounts,privateBytes,insertBytes});
            }
            global::Ledger.Flush();Require(global::Ledger.duplicateAssets==0,"double release");
            Console.WriteLine(JsonSerializer.Serialize(new{rows,ledger=global::Ledger.Totals()}));return 0;
        }
    }
}
