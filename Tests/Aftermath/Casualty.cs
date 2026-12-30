using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using static Solar.StageKit;
using static Contract;

namespace Solar {
    public sealed partial class OrbitalStage {
        // The native boundary records mesh ownership and transforms. Everything
        // from World.Step through Craft.Draw and Wreckage.Batch is production.
        internal static int Casualty(){
            Finish.Preload();
            var checks=new List<object>();int motions=0,cuts=0;
            foreach(int design in Flight.Designs)foreach(var branch in new[]{"impact","missed","rolled","stationary","air","repaired"}){
                using var kit=new StageKit();
                var w=new World();var s=w.Launch(1,"Pilot",design);var h=w.Player(1);
                for(int i=0;i<53;i++){
                    Require(w.Act(h.id,new Order{op="move",z=1,x=i<20?.66f:0,y=i<14?.18f:0}),"move");w.Step();
                }
                var fore=w.Hit(s,Area.ForeSail,24);var aft=w.Hit(s,Area.AftSail,14);
                var other=w.Launch(2,"Twin",design);w.Hit(other,Area.ForeSail,8);
                using var craft=new Craft(kit,s,false);var frame=craft.root;
                var wr=new Wreckage.Batch();
                MeshFilter[] Sheets()=>frame.GetChild(0).GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name.StartsWith("Curtain_")).ToArray();
                string[] Faces()=>Sheets().Select(f=>f.name+":"+string.Join(',',f.sharedMesh.triangles)).ToArray();
                void Draw(float range,float dt=0,bool hidden=false){
                    var before=Codec.Print(w);
                    craft.Draw(w,s,dt,hidden,false,range,range);wr.Compose(w,s,h,dt);
                    Require(before==Codec.Print(w),"mutated world");global::Ledger.Flush();
                }
                Draw(280);var near=Faces();var nearAnchor=craft.Wound(fore);
                Draw(320);var far=Faces();var farAnchor=craft.Wound(fore);
                Require(!near.SequenceEqual(far),"switch did not change index buffers");
                Draw(60);Require(Sheets().Any(f=>f.sharedMesh.dynamicMesh),"missing flutter");
                if(branch=="repaired"){
                    fore.done=aft.done=w.frame+1;w.Step();Draw(110);
                    Require(!w.holes.Any(b=>b.ship==s.id),"repair not complete");
                }
                var prior=s.v;Require(prior.Length()>30&&MathF.Abs(prior.x)>1,"need real non-axial motion");
                bool air=branch=="air";
                if(air){w.Hit(s,Area.Hull,1);s.air=.001f;}
                if(branch=="rolled"){
                    // Only a swept lethal shot burns the first timer tick in the
                    // loss frame. An out-of-step Hit() is not a rollover fixture.
                    other.p=s.p-s.Right()*50;other.f=s.f.Plane(other.Up()).Unit();
                    w.Hit(s,Area.Hull,66);
                    Require(w.Act(2,new Order{op="special",n=s.id,m=(int)Area.Hull}),"lance denied");
                    while(w.shots.Count>0&&!s.Lost()){Draw(60);prior=s.v;w.Step();}
                    Require(s.wreck==30-World.Dt,"lance did not strike");
                }else{
                    w.Step();
                    if(branch=="stationary")s.v=default;
                    if(!air)w.Hit(s,Area.Hull,110);
                }
                Require((air?s.mode==Mode.Suffocated:s.mode==Mode.Split)&&!w.holes.Any(b=>b.ship==s.id),"wrong loss or remaining live holes");
                int launch=w.frame;var velocity=s.v;var origin=P(s.p);
                if(branch=="rolled")for(int i=0;i<24;i++)w.Say(other,"impact","rollover");
                if(branch is "missed" or "rolled"){for(int i=0;i<3;i++)w.Step();velocity=prior;Require(s.v.Length()==0,"no sparse fallback");}
                float worst=0,clock=0;int samples=0;
                foreach(var (tick,range,dt) in new (int,int,float)[]{(0,60,0),(0,330,1f/60),(0,226,1f/60),(6,225,0),(30,320,0),(138,200,0),(155,400,0),(420,180,0),(880,290,0)}){
                    while(w.frame<launch+tick)w.Step();
                    Draw(range,dt);clock=Math.Max(clock+dt,(w.frame-launch)*World.Dt);
                    var model=frame.GetChild(0);bool distant=range>225&&range!=290;
                    Require(model.children.Count==7&&frame.children.Count==1,"retained rig");
                    Require(!Sheets().Any(f=>f.sharedMesh.dynamicMesh),"animated wreck");
                    if(branch=="repaired")Require(Sheets().All(f=>f.sharedMesh.origin==0),"resurrected repaired hole");
                    else {
                        Require(Faces().SequenceEqual(distant?far:near),$"{design} {branch} {tick} {range}: lost static tear");
                        var bank=model.Find("ForeSail");var expected=bank.TransformPoint(distant?farAnchor:nearAnchor);
                        Require((frame.TransformPoint(craft.Wound(fore))-expected).magnitude<.001f,"moved wound");cuts++;
                    }
                    Require((wr.count>0)==(!air&&tick<138),"fragment gate");
                    float split=air?0:Math.Min(8,30-s.wreck);
                    for(int k=0;k<7;k++){
                        var piece=model.Find(((Area)k).ToString());
                        var spread=new Vector3(MathF.Sin(k*7)*1.5f,k>4?2:-.65f,k==0||k==5?3:k==1?0:-2)*split;
                        var centre=air?frame.position:origin+P(velocity)*clock;
                        var expected=centre+frame.rotation*spread;
                        var filter=piece.GetComponentsInChildren<MeshFilter>(true).First();
                        var vertex=filter.sharedMesh.vertices[0];
                        float error=Math.Max((piece.position-expected).magnitude,(filter.transform.TransformPoint(vertex)-(expected+piece.rotation*vertex)).magnitude);
                        Require(error<.001,$"{design} {branch} {tick} {k}: pivot/vertex off {error} m");worst=Math.Max(worst,error);motions++;
                    }
                    samples++;
                }
                while(s.wreck>0)w.Step();Draw(330);Require(!frame.gameObject.activeSelf&&wr.count==0,"wreck remained visible");
                Require(Sheets().All(f=>f.sharedMesh.origin==0),"expired private cut held");
                Require(w.Act(h.id,new Order{op="relaunch"})&&s.id!=h.ship,"relaunch");
                var fresh=w.Find(h.ship);using var next=new Craft(kit,fresh,false);
                next.Draw(w,fresh,0,false,false,280,280);
                Require(next.root.GetChild(0).GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name.StartsWith("Curtain_")).All(f=>f.sharedMesh.origin==0),"replacement inherited wound");
                checks.Add(new{design,branch,samples,worst,velocity=velocity.Length()});
            }
            global::Ledger.Flush();Require(!global::Ledger.Live.OfType<Mesh>().Any(m=>m.key.Contains("SailDamage.cs")||m.key.Contains("CanvasWind.cs")),"private cloth leak");
            Console.WriteLine(JsonSerializer.Serialize(new{clean=true,motions,cuts,checks}));return 0;
        }
    }
}
