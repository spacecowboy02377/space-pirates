// Fire through the real command and contact paths. The only Unity substitution is
// CanvasWind/Playback's recording mesh boundary, not projection or tear logic.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;
using UnityEngine;
using Obj=UnityEngine.Object;

static class Target {
    static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
    static float[] XYZ(Vector3 p)=>new[]{p.x,p.y,p.z};
    static V Read(JsonElement mark,string field){var a=mark.GetProperty(field);return new V(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle());}
    static V At(Ship ship,V point)=>ship.At(point.x,point.y,point.z);

    sealed class Rig : IDisposable {
        readonly Transform root=new Transform{name="Test craft"};
        readonly Mesh[] clean;
        readonly SailDamage damage;
        readonly CanvasWind wind;
        public Rig(int design,bool far){
            var fore=new Transform{parent=root,name="ForeSail"};var aft=new Transform{parent=root,name="AftSail"};
            string bank=far?"FleetLOD":"Fleet";
            root.sheets=Check.Read($"Unity/Assets/Resources/{bank}/{design:00}.bytes").Select(a=>new MeshFilter{
                transform=new Transform{parent=a.Item2==Area.ForeSail?fore:aft,name=a.Item1},
                sharedMesh=new Mesh{name=a.Item1,vertices=a.Item3,normals=a.Item4,uv=a.Item5,triangles=a.Item6}
            }).ToArray();
            clean=root.sheets.Select(f=>f.sharedMesh).ToArray();
            damage=new SailDamage(root);wind=far?null:new CanvasWind(root,damage);
        }
        public void Draw(World w,Ship s){
            if(wind!=null)wind.Update(w,s,25);else damage.Apply(w,s.id);
        }
        public object Capture(World w,Ship s,Breach hit){
            Draw(w,s);
            var cuts=new Dictionary<string,List<int>>();var anchor=damage.Point(hit);
            for(int i=0;i<clean.Length;i++){
                var template=clean[i];var live=root.sheets[i].sharedMesh;
                Need(template.uv.SequenceEqual(live.uv),"UV changed");
                if(live.triangles.Length==template.triangles.Length)continue;
                var kept=new HashSet<(int,int,int)>();var ix=live.triangles;
                for(int k=0;k<ix.Length;k+=3)kept.Add((ix[k],ix[k+1],ix[k+2]));
                var lost=cuts[template.name]=new List<int>();ix=template.triangles;
                for(int k=0;k<ix.Length;k+=3){
                    if(kept.Contains((ix[k],ix[k+1],ix[k+2])))continue;
                    lost.Add(k/3);
                    for(int j=k;j<k+3;j++)Need(template.vertices[ix[j]].Equals(live.vertices[ix[j]]),"moving cut rim");
                }
            }
            int writes=Mesh.cuts;
            Draw(w,s);Need(Mesh.cuts==writes&&damage.Point(hit).Equals(anchor),"held snapshot recut");
            return new {anchor=XYZ(anchor),cuts};
        }
        public void Repaired(World w,Ship s){
            Draw(w,s);
            for(int i=0;i<clean.Length;i++)Need(root.sheets[i].sharedMesh.triangles.SequenceEqual(clean[i].triangles),"patch did not restore indexes");
        }
        public void Dispose(){
            wind?.Dispose();damage.Dispose();
            for(int i=0;i<clean.Length;i++)Need(root.sheets[i].sharedMesh==clean[i],"template not restored");
        }
    }
    static void Fire(int design,JsonElement mark,string trial,V? goal=null){
        var w=new World();var gun=w.Launch(1,"Gunner",design);var s=w.Launch(2,"Canvas",design);
        s.p=Orbit.Point(0);
        string name=mark.GetProperty("mesh").GetString();var zone=Enum.Parse<Area>(mark.GetProperty("group").GetString());
        var p=goal??Read(mark,"center");var n=Read(mark,"direction");
        bool wing=name.StartsWith("Curtain_Wing");
        n=wing?new V(Math.Sign(p.x),-.8f,0).Unit():new V(n.x,n.y*.4f,n.z).Unit()*(name=="Curtain_Afterimage"?-1:1);
        bool light=trial=="lookout"||trial=="glance";
        gun.p=At(s,p+n*(light?80:96));gun.f=(At(s,p)-gun.p).Plane(gun.Up()).Unit();
        if(light)Need(w.Act(1,new Order{op="room",n=(int)Room.Lookout,m=0}),"lookout station");
        var from=At(gun,light?World.Seat(Room.Lookout,0):World.Muzzle(design,-1));
        var dial=wing?Area.Hull:zone;var diff=World.Aim(s,(int)dial)-from;var ray=At(s,p)-from;
        var across=V.Cross(gun.Up(),diff).Unit();var flat=V.Cross(across,gun.Up());
        var trim=trial=="lock"?default:(ray*(V.Dot(diff,flat)/V.Dot(ray,flat))-diff)/(.22f*diff.Length());
        float x=V.Dot(trim,across),y=V.Dot(trim,gun.Up());
        Need(Math.Abs(x)<=1&&Math.Abs(y)<=1,name+" trim "+x+" "+y);
        using var near=new Rig(design,false);using var far=new Rig(design,true);
        Need(w.Act(1,new Order{op=light?"fire":"special",n=s.id,m=(int)dial,k=light?2:4,x=x,y=y}),name+" refused");
        var bolt=w.shots.Single();Need(V.Distance(bolt.p,from)<.0001f,"muzzle mismatch");
        while(w.shots.Count>0&&w.frame<100){near.Draw(w,s);far.Draw(w,s);w.Step();}
        var b=w.holes.SingleOrDefault();
        Need(b!=null&&b.ship==s.id&&b.zone==zone&&V.Distance(p,b.at)<.9f&&V.Distance(At(s,b.at),bolt.p)<.001f,
            $"{name} {trial} wrong contact {b?.zone} offset {(b==null?0:V.Distance(p,b.at))}");
        int frame=w.frame;
        var before=new {s.id,s.design,s.mode,s.pitch,s.throttle,p=s.p,v=s.v,f=s.f};
        var hit=new {b.id,b.ship,b.zone,b.loss,b.at,b.outlet};
        var close=near.Capture(w,s,b);var distant=far.Capture(w,s,b);
        Need(w.Act(2,new Order{op="room",n=(int)Room.Deck})&&w.Act(2,new Order{op="patch",n=b.id}),"deck repair");
        while(b.worker==0&&w.frame-frame<120)w.Step();
        Need(b.worker!=0,"repair station");var repair=new {w.frame,b.worker,b.install,b.done};
        while(w.holes.Contains(b)&&w.frame-frame<800)w.Step();
        Need(w.holes.Count==0,"repair timeout");near.Repaired(w,s);far.Repaired(w,s);
        Console.WriteLine(JsonSerializer.Serialize(new {design,name,trial,frame,ship=before,hit,repair,x,y,near=close,far=distant,repaired=w.frame},new JsonSerializerOptions{IncludeFields=true}));
    }
    static void Main(){
        using var fleet=JsonDocument.Parse(File.ReadAllBytes("Art/Anchors/fleet.json"));
        foreach(int id in new[]{2,5,10,24}){
            var ship=fleet.RootElement.GetProperty($"{id:00}");
            foreach(var mark in ship.GetProperty("sails").EnumerateArray()){
                Fire(id,mark,"lance");Fire(id,mark,"lookout");
                // Light packets near the corners of coarse LOD triangles. These
                // are points to aim at; the assertions use the actual contacts.
                V? corner=mark.GetProperty("mesh").GetString() switch {
                    "Curtain_WingAftPort"=>new V(-4.54305f,-1.76958f,-8.57252f),
                    "Curtain_WingAftStarboard"=>new V(4.67471f,-1.8224f,-8.57513f),
                    "Curtain_Moonwake"=>new V(-.48473f,8.33093f,.72787f),
                    "Curtain_Scimitar"=>new V(-3.53435f,10.36266f,-5.4262f),
                    "Curtain_Razor"=>new V(3.58449f,9.92297f,6.84746f),
                    _=>null
                };
                if(corner.HasValue)Fire(id,mark,"glance",corner);
                if(mark.GetProperty("layer").GetString()=="lower"){
                    int side=Math.Sign(Read(mark,"center").x);
                    Fire(id,mark,"root",mark.GetProperty("group").GetString()=="ForeSail"?
                        new V(side*4.222638f,-1.577932f,10.54583f):new V(side*4.589332f,-2.526959f,-14.828229f));
                }
            }
            foreach(var mark in ship.GetProperty("sailHits").EnumerateArray())Fire(id,mark,"lock");
        }
        Need(Obj.created==Obj.destroyed,"mesh leak");
    }
}