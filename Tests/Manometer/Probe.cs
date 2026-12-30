using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Solar;
using UnityEngine;
using static Contract;

// NativeLifetime's CPU handle ledger executes the real mesh, StageKit and transform code.
static class Contract {
    internal static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
}
static class Probe {
    static float[] XYZ(Vector3 p)=>new[]{p.x,p.y,p.z};
    static float[] Q(Quaternion q)=>new[]{q.q.X,q.q.Y,q.q.Z,q.q.W};
    static float Angle(Transform needle){var dir=needle.localRotation*Vector3.up;return MathF.Atan2(-dir.x,dir.y)*180/MathF.PI;}
    static void Verify(Transform root,float pressure,bool show=true){
        Require(root.gameObject.activeSelf==show,"display state");
        if(!show)return;
        var actual=Angle(root.GetChild(1));
        Require(Math.Abs(actual-(125-Math.Clamp(pressure,0,100)*2.5f))<.001f,"needle at "+pressure+" reads "+actual);
        Require(root.GetChild(2).gameObject.activeSelf==(pressure<=28),"28 kPa alarm at "+pressure);
    }
    static void Bench(){
        var kit=new StageKit();var cabin=kit.Group("Cabin");var m=new Manometer(kit,cabin);
        var root=cabin.transform.GetChild(0);Verify(root,0,false);
        var ship=new Ship{id=7,air=3};var hand=new Hand{ship=7,room=Room.Cabin};
        void Check(float pressure,bool show=true){ship.pressure=pressure;m.Draw(ship,hand);Verify(root,pressure,show);}
        foreach(float p in new[]{100,88.25f,50,28.01f,28,27.99f,0,-4,11,28,28.01f,100,130})Check(p);
        foreach(float bad in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity})Check(bad,false);
        foreach(var room in Enum.GetValues<Room>())if(room!=Room.Cabin){hand.room=room;Check(70,false);}
        hand.room=Room.Cabin;hand.aboard=22;Check(78,false);ship.id=22;Check(19);ship.mode=Mode.Split;Check(0,false);
        ship.mode=Mode.Suffocated;Check(0,false);ship.mode=Mode.Prize;Check(42);m.Reset();Verify(root,0,false);Check(42);
        var assets=Ledger.issued;
        for(int i=0;i<1000;i++){ship.pressure=i%101;m.Draw(ship,hand);}
        long allocated=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<10000;i++){ship.pressure=i%101;m.Draw(ship,hand);}
        long bytes=GC.GetAllocatedBytesForCurrentThread()-allocated;
        Require(bytes==0&&assets==Ledger.issued,"steady-state resources: "+bytes);
        m.Dispose();m.Dispose();m.Reset();Check(33,false);kit.Dispose();Ledger.Flush();
        Require(Ledger.Live.All(o=>o.borrowed)&&Ledger.duplicateAssets==0,"orphaned/double-freed stage handles");
        var reentry=new StageKit();var roomRoot=reentry.Group("Second cabin");var again=new Manometer(reentry,roomRoot);
        again.Draw(ship,hand);UnityEngine.Object.Destroy(reentry.root);Ledger.Flush();again.Dispose();reentry.Dispose();Ledger.Flush();
        Require(Ledger.Live.All(o=>o.borrowed)&&Ledger.duplicateAssets==0,"root-first cleanup");
        Console.WriteLine("Unity CPU: calibration, aboard, recovery, reset, 10000 draws / 0 managed bytes, 0 orphaned handles");
    }
    static void Export(Transform mount){
        var parts=mount.children.Select(t=>t.GetComponent<MeshFilter>().sharedMesh).ToList();
        var renderers=mount.children.Select(t=>t.GetComponent<MeshRenderer>()).ToList();
        var mat=renderers[0].sharedMaterial;
        Require(mat.validated&&renderers.All(r=>r.sharedMaterial==mat&&!r.receiveShadows&&(int)r.shadowCastingMode==0),"shared enamel");
        var map=mat.maps["_EmissiveColorMap"];
        var rgba=map.pixels.SelectMany(c=>new[]{(int)c.r,c.g,c.b,c.a});
        File.WriteAllText("parts.json",Codec.Print(new{pos=XYZ(mount.localPosition),q=Q(mount.localRotation),rgba,
            meshes=parts.Select(m=>new{xyz=m.vertices.SelectMany(XYZ),uv=m.uv.SelectMany(t=>new[]{t.x,t.y}),index=m.triangles})}));
        File.WriteAllText("layout.json",Codec.Print(Compartment.Layout()));
    }
    static void Voyage(bool render){
        var lens=new GameObject("Walk lens").AddComponent<Camera>();Finish.Preload();
        var stage=new OrbitalStage(lens);Ledger.Flush();
        var mount=Ledger.Live.OfType<GameObject>().Single(o=>o.name=="Fore lock / manometer").transform;
        Export(mount);
        var traceKit=new StageKit();var traceRoom=traceKit.Group("Sample room");
        var trace=new Manometer(traceKit,traceRoom);var gauge=traceRoom.transform.GetChild(0);
        using var frames=new StreamWriter("frames.jsonl");
        using var motion=render?new StreamWriter("motion.jsonl"):null;
        var tape=new List<object>();
        foreach(int design in new[]{2,5,10,24}){
            var g=new GameSession();g.Begin(new Passage{crew=4,design=design,name="Rook"});
            var ui=new Instruments(g);var w=g.State;var s=g.Vessel;var h=g.Self;
            void Command(string op,int n=0,float x=0,float z=0)=>Require(g.Input(new Order{op=op,n=n,x=x,z=z}),op);
            void Capture(string name){
                var readout=ui.View();var actual=w.Find(World.On(h));
                stage.Draw(w,h,readout,1,false,false,1);Ledger.Flush();
                bool inside=h.room==Room.Cabin;Verify(mount,actual.pressure,inside);
                if(!inside)return;
                Require(mount.gameObject.activeInHierarchy,"missing cabin transform");
                var t=lens.transform;var inv=mount.parent.rotation.Inverse();
                var camera=new{eye=XYZ(inv*(t.position-mount.parent.position)),forward=XYZ(inv*t.forward),up=XYZ(inv*t.up),fov=lens.fieldOfView};
                var needle=Q(mount.GetChild(1).localRotation);bool low=mount.GetChild(2).gameObject.activeSelf;
                frames.WriteLine(Codec.Print(new{name,id=g.Id,world=w,ui=readout,camera,needle,low,design}));
            }
            Command("room");
            int ticks=design==5?70:design==10?80:75;
            void Walk(int count,int x,int z){
                for(int n=0;n<count;n++){if(n%10==0)Command("move",x:x,z:z);g.Tick();}
                Command("move");
            }
            Walk(ticks,0,1);
            if(design==5||design==24)Walk(12,design==5?1:-1,0);
            Require(w.Nearby(h,s).type==Touch.None,"pressure door is not an interaction point");
            if(design==2)Capture("full");
            Command("assist");var hit=w.Hit(s,Area.Hull,6);Require(hit!=null&&s.hold,"failed to open leak");
            bool resumed=false,fall=false,low=false,sealedHole=false,rising=false,clear=false;
            for(int n=0;n<3000;n++){
                g.Tick();float p=s.pressure;
                if(design==2&&n%3==0){
                    trace.Draw(s,h);Verify(gauge,p);
                    tape.Add(new{w.frame,s.pressure,s.air,hit.open,angle=Angle(gauge.GetChild(1)),low=gauge.GetChild(2).gameObject.activeSelf});
                }
                if(!fall&&p<=50){fall=true;if(design==2)Capture("falling");}
                if(!resumed&&p<=43){Command("assist");resumed=true;}
                if(!low&&p<=20){low=true;Capture("low-"+design);}
                if(!sealedHole&&!hit.open){sealedHole=true;Require(p<28&&hit.inside,"need actual low pressure after seal");if(design==2)Capture("sealed");}
                if(sealedHole&&!clear&&p>28){clear=true;if(design==2)Capture("clear");}
                if(clear&&!rising&&p>=55){rising=true;if(design==2)Capture("rising");}
                if(design==2&&((n+1)%30==0||(rising&&p==100)))
                    motion?.WriteLine(Codec.Print(new{id=g.Id,world=w,ui=ui.View()}));
                if(rising&&p==100)break;
            }
            Require(low&&sealedHole&&clear&&rising&&s.pressure==100&&s.air<65&&s.air>20,"recovery independent of reserve");
            if(design==2)Capture("recovered");
            Console.WriteLine($"{design:00}: repaired at the cabin; recovered {s.pressure} kPa with {s.air:F2}% air left");
            Command("room",(int)Room.Helm);Capture("outside");
            if(design!=24)continue;
            w.automated=false;var other=w.Launch(2,"Vale",5);other.p=s.p+s.Right()*45;
            w.Hit(other,Area.Drive,45);w.Hit(other,Area.Hull,5);
            for(int i=0;i<1500;i++)g.Tick();
            Require(s.pressure==100&&other.pressure<28,"aboard pressure discriminator");
            Command("board",other.id);Command("room");Walk(55,0,1);Capture("aboard");
        }
        File.WriteAllText("tape.json",Codec.Print(tape));
        trace.Dispose();traceKit.Dispose();
        stage.Dispose();UnityEngine.Object.Destroy(lens.gameObject);Ledger.Flush();
        Require(mount.dead&&!Ledger.Live.Any(x=>x.key.Contains("Manometer.cs")),"manometer survives stage");
    }
    static void Main(string[] args){Resources.Start(args[0]);Bench();Voyage(args[1]=="render");}
}
