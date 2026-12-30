using System;
using System.Collections.Generic;
using UnityEngine;
using static Solar.StageKit;
using static UnityEngine.Mathf;
using Obj=UnityEngine.Object;
namespace Solar {
    public sealed partial class OrbitalStage {
        sealed class Craft : IDisposable {
            public readonly Transform root;
            public readonly int design;
            Transform model;
            bool distant;
            SailDamage tears;
            CanvasWind canvasWind;
            readonly Wreckage.Witness witness;
            public Vector3 Wound(Breach b){
                var p=tears.Point(b);
                var bank=pieces[(int)b.zone];
                return b.zone>=Area.ForeSail&&bank!=null?root.InverseTransformPoint(bank.TransformPoint(p)):p;
            }
            readonly Transform[] pieces=new Transform[7];
            public Transform Stern=>pieces[(int)Area.Stern];
            readonly Vector3[] place=new Vector3[7];
            readonly Quaternion[] turn=new Quaternion[7];
            readonly IonWake wake;
            public Craft(StageKit kit,Ship s,bool far,Wreckage.Witness history=null){
                witness=history??new Wreckage.Witness(s);
                root=kit.Group(s.name+" / "+s.id).transform;design=s.design;
                try { Rig(far);wake=new IonWake(kit,model,s); }
                catch { Obj.Destroy(root.gameObject);throw; }
            }
            // Preserve the pose, repair sockets and actors when only the hull mesh changes.
            void Rig(bool far){
                var vessel=FleetMesh.Create(design,far);
                try { if(!far)Heraldry.Attach(vessel,design); }
                catch { Obj.Destroy(vessel);throw; }
                vessel.transform.SetParent(root,false);
                if(model!=null){
                    wake.Rebind(vessel.transform);canvasWind?.Dispose();tears.Dispose();
                    model.gameObject.SetActive(false);Obj.Destroy(model.gameObject);
                }
                distant=far;model=vessel.transform;
                for(int i=0;i<pieces.Length;i++){
                    var a=pieces[i]=model.Find(((Area)i).ToString());if(a==null)continue;
                    place[i]=a.localPosition;turn[i]=a.localRotation;
                }
                tears=new SailDamage(model);
                canvasWind=far?null:new CanvasWind(model,tears);
            }
            public void Draw(World w,Ship s,float dt,bool hidden,bool onDeck,float metres,float eye){
                var center=witness.Sample(w,s,dt);
                var cloth=s.Lost()?witness.cuts??w:w;
                Pose(root,s,dt);root.gameObject.SetActive(!hidden&&(!s.Lost()||s.wreck>0));
                if(!root.gameObject.activeSelf&&!s.Lost())return;
                bool far=eye>(distant?225:290);
                if(root.gameObject.activeSelf&&far!=distant)Rig(far);
                // Translate only the model. Root remains the camera/navigation
                // pose; cancel its interpolation instead of adding it twice.
                model.localPosition=s.mode==Mode.Split&&s.wreck>0?root.InverseTransformPoint(center):Vector3.zero;
                if(canvasWind!=null)canvasWind.Update(cloth,s,onDeck?float.PositiveInfinity:metres,dt);
                else tears.Apply(cloth,s.id);
                if(!root.gameObject.activeSelf)return;
                float split=s.mode==Mode.Split?Min(8,30-s.wreck):0;
                for(int i=0;i<7;i++){
                    var p=pieces[i];if(p==null)continue;
                    float sail=i<5||s.mode!=Mode.Split?0:Sin(w.Time()*1.8f+i)*.8f+s.pitch*2;
                    p.gameObject.SetActive(!(i>=5&&onDeck));
                    p.localPosition=place[i]+new Vector3(Sin(i*7)*1.5f,i>4?2:-.65f,i==0||i==5?3:i==1?0:-2)*split;
                    p.localRotation=turn[i]*Quaternion.Euler(sail+split*(i+1),Sin(i)*split*7,split*Cos(i)*11);
                }
                wake.Draw(s,dt);
            }
            public void Dispose(){wake.Dispose();canvasWind?.Dispose();tears.Dispose();if(root!=null){root.gameObject.SetActive(false);Obj.Destroy(root.gameObject);}}
        }
        GameObject droneTemplate;
        void Impacts(World world,Ship s,bool inside,bool port){
            if(!port)foreach(var b in world.holes){
                if(!fleet.TryGetValue(b.ship,out var boat)||inside&&(s.id!=b.ship||!b.open))continue;
                keep.Add(b.id);var parent=inside?cabin.transform:boat.root;
                if(!wounds.TryGetValue(b.id,out var item)){
                    wounds[b.id]=item=kit.Group("Breach / "+b.zone);
                    var scorch=kit.Shape("Fracture",item.transform,PrimitiveType.Sphere,Surface("metal","140F17"),Vector3.zero,new Vector3(1.63f,1.27f,.23f));
                    scorch.SetActive(b.skin||b.zone==Area.Drive);
                    var ring=kit.Group("Scar",item.transform);
                    for(int i=0;i<8;i++){
                        float t=i*PI*.25f;
                        kit.Shape("Cinder",ring.transform,PrimitiveType.Cube,Surface("glass","FF642D",2.2f),new Vector3(.79f*Cos(t),.61f*Sin(t),.12f),new Vector3(.12f,.42f,.14f)).transform.localRotation=Quaternion.Euler(0,0,t*Rad2Deg);
                    }
                    var tool=kit.Group("Nanite applicator",item.transform);
                    if(droneTemplate==null)droneTemplate=kit.Fittings(drone:true);
                    var model=Obj.Instantiate(droneTemplate,tool.transform,false);model.transform.localRotation=Quaternion.Euler(90,0,0);model.SetActive(true);
                    kit.Shape("Scan",tool.transform,PrimitiveType.Cube,Surface("glass","3AFCE9",3.2f),new Vector3(0,0,.13f),new Vector3(2.38f,.032f,.04f));
                }
                var sign=b.at.x<0?-1:1;var loc=P(b.at);var face=b.zone==Area.Keel?Vector3.down:b.zone==Area.Drive?Vector3.back:Vector3.right*sign;
                if(inside){loc=new Vector3(Clamp(loc.x,-4.25f,4.25f),b.zone==Area.Keel?.12f:1,Clamp(loc.z,-15,15));face=-face;}
                bool atDeck=weather.activeSelf&&s.id==b.ship&&b.zone!=Area.Keel;
                bool working=b.worker!=0||b.done>0,sail=b.zone>=Area.ForeSail;
                if(atDeck){loc=P(b.outlet);face=Vector3.up;}else if(sail)loc=boat.Wound(b);
                item.SetActive(!sail||atDeck||working);
                item.transform.GetChild(0).gameObject.SetActive(!atDeck&&!sail&&(b.skin||b.zone==Area.Drive));
                item.transform.SetPositionAndRotation(parent.TransformPoint(loc),parent.rotation*Quaternion.LookRotation(face,Abs(face.y)>.99f?Vector3.forward:Vector3.up));
                var robot=item.transform.GetChild(2);robot.gameObject.SetActive(working);
                robot.localRotation=Quaternion.Euler(0,0,world.Time()*86);robot.localPosition=new Vector3(0,0,.16f+.058f*Sin(world.Time()*5));
                robot.GetChild(1).localPosition=new Vector3(0,.84f*Sin(world.Time()*6.3f),.13f);
                item.transform.GetChild(1).gameObject.SetActive((b.open||!b.skin)&&(!sail||atDeck)&&!working);
            }Cleanup(wounds);
        }
        sealed class Spark {public Transform part;public float life,start;public Vector3 v;}
        readonly List<Spark> sparks=new List<Spark>();
        int lastEvent,cursor;
        void Effects(World w,Ship s,float dt){
            for(int j=0;j<w.events.Count;j++){
                var e=w.events[j];
                if(e.id<=lastEvent)continue;lastEvent=e.id;if(w.frame-e.frame>12||V.Distance(e.at,s.p)>550)continue;
                bool blast=e.kind=="explosion",cool=e.kind=="seal";
                // Salvos owns launches. A paired wound precedes its gunner receipt;
                // keep the newer world-space contact even at the rolling log boundary.
                if(!blast&&!cool){
                    if(e.kind!="impact"&&e.kind!="tear"&&e.kind!="breach")continue;
                    if(e.who==0&&j+1<w.events.Count){
                        var next=w.events[j+1];
                        if(next.kind=="impact"&&next.who!=0&&next.frame==e.frame&&next.ship!=e.ship)continue;
                    }
                }
                int count=blast?50:cool?14:9;
                for(int k=0;k<count;k++){
                    Spark a;var mat=Surface("glass",cool?"63FEED":k%3==0?"FFF8C3":"FF7528",4.6f);
                    if(sparks.Count<108){a=new Spark{part=kit.Shape("Spark",null,PrimitiveType.Cube,mat,P(e.at),Vector3.one).transform};sparks.Add(a);}
                    else{a=sparks[cursor++%sparks.Count];a.part.GetComponent<Renderer>().sharedMaterial=mat;}
                    a.part.gameObject.SetActive(true);a.start=a.life=(blast?1.9f:.48f)*(1+.25f*Sin(k));
                    a.v=new Vector3(Sin(k*2.72f),Cos(k*3.67f),Cos(k*.731f))*(blast?16:9);a.part.SetPositionAndRotation(P(e.at),Quaternion.LookRotation(a.v));
                }
            }
            foreach(var a in sparks){if(a.life<=0)continue;a.life-=dt;if(a.life<=0){a.part.gameObject.SetActive(false);continue;}
                a.part.localScale=new Vector3(.18f,.18f,1.04f)*a.life*(a.start>1?2:1);a.part.position+=a.v*dt;}
        }
    }
}
