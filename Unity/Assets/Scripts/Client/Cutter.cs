using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static System.MathF;
using static Solar.StageKit;

namespace Solar {
    internal sealed class Cutter {
        const int Limit=32; // One slot per deposit, not per hand.
        internal struct Cut {
            internal Vector3 start,axis,outward;
            internal float length,fraction,phase,beat;
            internal bool gold;
            internal float Cooled=>length*fraction;
            internal float Glow=>.81f+.49f*fraction+.26f*beat;
            // Beam-local positions, w is the tapered width. No free particles to
            // track across cancellation, deposit swaps or ship destruction.
            internal Vector4 Mote(int i){
                float u=(phase+i*.25f)%1,arc=Sin(PI*u),angle=i*2.4f+u*5.1f;
                float r=Min(.93f,length*.08f)*arc,size=(.18f+.065f*fraction)*arc;
                return new Vector4(Cos(angle)*r,Sin(angle)*r,length*(.98f-.96f*u),size);
            }
        }

        internal readonly struct Pose {
            internal readonly Vector3 center,right,up,forward;
            internal Pose(Vector3 center,Vector3 right,Vector3 up,Vector3 forward){
                this.center=center;this.right=right;this.up=up;this.forward=forward;
            }
            internal Vector3 Project(Vector3 v)=>new Vector3(Vector3.Dot(v,right),Vector3.Dot(v,up),Vector3.Dot(v,forward));

            // Segment/box separation in the displayed ship's frame, including the end caps.
            static bool Crosses(Vector3 m,Vector3 d,float x,float y,float z,float cy,float cz){
                float u=m.y-cy,w=m.z-cz,a=Abs(d.x),b=Abs(d.y),c=Abs(d.z);
                return Abs(m.x)<=x+a&&Abs(u)<=y+b&&Abs(w)<=z+c&&
                    Abs(u*d.z-w*d.y)<=y*c+z*b&&Abs(w*d.x-m.x*d.z)<=z*a+x*c&&Abs(m.x*d.y-u*d.x)<=x*b+y*a;
            }
            internal bool Blocks(Vector3 a,Vector3 b,int design){
                var m=Project((a+b)*.5f-center);var d=Project((a-b)*.5f);
                if(Abs(m.x)>6.65f+Abs(d.x))return false;
                // Measured station envelopes: transom, stern, waist, narrowing bow and ram.
                return Crosses(m,d,5.55f,9.9f,.7f,4.1f,-21.5f)||Crosses(m,d,6.65f,9.9f,7.1f,4.1f,-14)||
                    Crosses(m,d,6.25f,4.45f,7.2f,-.8f,0)||Crosses(m,d,5.55f,4.8f,2.7f,.1f,9.5f)||
                    Crosses(m,d,4.85f,4.8f,2.2f,.1f,14)||Crosses(m,d,3.95f,4.8f,1.2f,.1f,17)||
                    Crosses(m,d,2.8f,5.5f,5,2.6f,23)||design==10&&Crosses(m,d,5,5,3.4f,6.3f,31);
            }
        }

        // Absolute metres throughout. The ship interpolates, but the deposit does not.
        internal sealed class Frame {
            internal readonly Cut[] cuts=new Cut[Limit];
            internal int count;
            float clock;
            internal Func<int,Pose?> Resolve { get; set; }
            internal Func<int,Pose?> Lode { get; set; }
            readonly Vector3[][] points=new Vector3[16][];

            // Uploaded lodes discard their CPU mesh. Keep only unique support
            // candidates from the same generator, keyed by fracture, not node ID.
            Vector3 Contact(Deposit n,Pose rock,Vector3 target){
                int key=(n.id&7)+(n.gold?8:0);
                if(points[key]==null){
                    var vertices=new HashSet<Vector3>();
                    foreach(var part in Lodes.Build(n.gold,n.id).Parts)vertices.UnionWith(part);
                    vertices.CopyTo(points[key]=new Vector3[vertices.Count]);
                }
                var local=rock.Project(target-rock.center);
                float max=float.NegativeInfinity;Vector3 best=default;
                foreach(var v in points[key]){
                    float score=Vector3.Dot(v,local);if(score>max){max=score;best=v;}
                }
                return rock.center+rock.right*best.x+rock.up*best.y+rock.forward*best.z;
            }

            // World.Find captures its argument. Keep this hot path free of closures.
            static Ship Miner(World w,Ship s,Deposit n,float range){
                if(n.id==0||n.owner==0||n.cool!=0||!(n.progress>0&&n.progress<n.duration))return null;
                foreach(var a in w.ships){
                    if(a.id!=n.owner)continue;
                    if(a.docked||a.mode!=Mode.Sailing||!(V.Distance(n.p,a.p)<=54&&a.v.Length()<9&&V.Distance(s.p,a.p)<range))return null;
                    // The mine command clears the hand before Extract clears ownership.
                    foreach(var h in w.people)if(h.ship==a.id&&h.mine==n.id&&h.hp>0)return a;
                    return null;
                }
                return null;
            }
            Pose? View(Ship a)=>Resolve==null?new Pose(P(a.p),P(a.Right()),P(a.Up()),P(a.f)):Resolve(a.id);
            internal void Reset(){count=0;clock=0;}
            internal void Update(World w,Ship s,Hand self,float dt){
                count=0;if(self.room==Room.Cabin||self.room==Room.Market){Reset();return;}
                clock=(clock+Min(.1f,Max(0,dt))*.75f)%1;
                // A bound fleet already excludes occluded and low-detail culled hulls.
                float range=Resolve==null?530:880;
                bool hideSelf=self.room==Room.Gun||self.room==Room.Lookout;
                foreach(var n in w.nodes){
                    var a=Miner(w,s,n,range);if(a==null||hideSelf&&a.id==s.id)continue;
                    var pose=View(a);
                    if(!pose.HasValue||!Aim(w,a,pose.Value,n,out cuts[count]))continue;
                    if(++count==Limit)break;
                }
            }
            bool Aim(World w,Ship s,Pose pose,Deposit n,out Cut cut){
                cut=default;
                var rock=Lode?.Invoke(n.id);if(Lode!=null&&!rock.HasValue)return false;
                var target=rock?.center??P(n.p);var delta=target-pose.center;
                float radius=rock?.right.magnitude??(5+.15f*n.duration)*(1-.24f*n.progress/n.duration);
                float x=Vector3.Dot(delta,pose.right),side=x<0?-1:1,z=Vector3.Dot(delta,pose.forward),y=Vector3.Dot(delta,pose.up);
                float lift=Min(1,Max(0,(Abs(y)-8)/12)),rail=6.85f+.65f*lift,height=1.35f+(y<0?-3:1)*lift;
                // Cut the exposed shoulder rather than firing through the keel.
                float offset=Min(radius*.93f,Max(0,rail-Abs(x)));
                float aft=Min(1,offset/4)*Min(1,Max(0,(-z-14)/10));
                float station=Max(-7,Min(7,.3f*z))-14.4f*aft;
                float dx=Abs(x)-rail,dy=y-height;
                float gap=Sqrt(Max(0,(radius+1.5f)*(radius+1.5f)-dx*dx-dy*dy));
                station=z<0?Max(station,z+gap):Min(station,z-gap);
                var start=pose.center+pose.right*(side*rail)+pose.up*height+pose.forward*station;
                var ray=target-start;
                if(!(ray.sqrMagnitude>radius*radius))return false;
                if(offset>0){
                    var toward=(ray-pose.right*Vector3.Dot(ray,pose.right)).normalized;
                    target+=pose.right*(side*offset)-toward*Sqrt(radius*radius-offset*offset);
                }else target-=ray.normalized*radius;
                if(rock.HasValue){
                    target=Contact(n,rock.Value,target);
                    if(pose.Blocks(start,target,s.design))target=Contact(n,rock.Value,rock.Value.center+pose.right*side);
                }
                if(pose.Blocks(start,target,s.design))return false;
                foreach(var a in w.ships){
                    if(a.id==s.id||V.Distance(a.p,s.p)>110)continue;
                    if(View(a)?.Blocks(start,target,a.design)==true)return false;
                }
                ray=target-start;
                float phase=(clock+(n.id%29)*.137f)%1;
                cut=new Cut{start=start,axis=ray.normalized,length=ray.magnitude,outward=pose.right*side,
                    gold=n.gold,fraction=n.progress/n.duration,phase=phase,beat=.5f+.5f*Sin(phase*6*PI)};
                return cut.length>.3f;
            }
        }

        sealed class Rig {
            internal readonly GameObject root;
            readonly Transform stream,arm,beam,sleeve,front,tip,eye;
            readonly MeshRenderer[] motes=new MeshRenderer[4];
            readonly Material iron,gold;
            bool golden;

            internal Rig(StageKit kit){
                root=kit.Group("Extractor");stream=kit.Group("Cut",root.transform).transform;
                Transform Make(string name,PrimitiveType shape,Material material,Transform parent=null){
                    var item=kit.Shape(name,parent??stream,shape,material,Vector3.zero,Vector3.one);
                    var renderer=item.GetComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                    return item.transform;
                }
                iron=Surface("glass","71CEFF",1.75f);gold=Surface("glass","FFB83B",1.8f);
                var white=Surface("glass","FFEFBF",2.1f);var cold=Surface("glass","3DEAE1",1.65f);
                arm=Make("Rail",PrimitiveType.Cube,Surface("metal","304657",.15f),root.transform);
                arm.localScale=new Vector3(.29f,.37f,3.6f);
                beam=Make("Cutter",PrimitiveType.Cube,Surface("glass","FF7B2E",2));
                sleeve=Make("Quench",PrimitiveType.Cube,cold);
                front=Make("Cooling front",PrimitiveType.Sphere,white);
                tip=Make("Contact",PrimitiveType.Sphere,white);
                eye=Make("Collector",PrimitiveType.Sphere,cold);
                for(int i=0;i<motes.Length;i++)motes[i]=Make("Ore",PrimitiveType.Cube,iron).GetComponent<MeshRenderer>();
            }
            static void Segment(Transform t,float z,float width,float length){
                t.localPosition=new Vector3(0,0,z);t.localScale=new Vector3(width,width,length);
            }
            internal void Draw(in Cut cut){
                root.transform.position=cut.start;
                stream.localRotation=Quaternion.FromToRotation(Vector3.forward,cut.axis);
                arm.localPosition=cut.outward*(-1.8f);arm.localRotation=Quaternion.FromToRotation(Vector3.forward,cut.outward);
                // The wider cyan layer covers the exact completed fraction of the hot lance.
                Segment(beam,cut.length*.5f,.12f+.035f*cut.beat,cut.length);
                Segment(sleeve,cut.Cooled*.5f,.2f,cut.Cooled);
                Segment(front,cut.Cooled,.46f,Min(.9f,cut.length*.16f));
                Segment(tip,cut.length,cut.Glow,cut.Glow*1.57f);
                Segment(eye,0,.74f-.13f*cut.beat,.86f);
                for(int i=0;i<motes.Length;i++){
                    var m=motes[i];if(golden!=cut.gold)m.sharedMaterial=cut.gold?gold:iron;
                    var p=cut.Mote(i);var t=m.transform;
                    t.localPosition=new Vector3(p.x,p.y,p.z);t.localScale=new Vector3(p.w,p.w*.77f,p.w*2.7f);
                }
                golden=cut.gold;
            }
        }

        readonly Frame frame=new Frame();
        readonly Rig[] pool=new Rig[Limit];
        readonly StageKit kit;
        int used;
        static Pose? Displayed(Transform t,bool scaled){
            if(t==null||!t.gameObject.activeInHierarchy)return null;
            float r=scaled?t.localScale.x:1;
            return new Pose(t.position,t.right*r,t.up*r,t.forward*r);
        }
        internal Func<int,Transform> Resolve {set=>frame.Resolve=id=>Displayed(value(id),false);}
        internal Func<int,Transform> Lode {set=>frame.Lode=id=>Displayed(value(id),true);}
        internal Cutter(StageKit kit){this.kit=kit;}
        internal void Draw(World w,Ship s,Hand self,float dt){
            frame.Update(w,s,self,dt);
            for(int i=0;i<frame.count;i++){
                var rig=pool[i]??=new Rig(kit);if(i>=used)rig.root.SetActive(true);
                rig.Draw(frame.cuts[i]);
            }
            Trim(frame.count);
        }
        void Trim(int count){
            for(int i=count;i<used;i++)pool[i].root.SetActive(false);
            used=count;
        }
        internal void Reset(){frame.Reset();Trim(0);}
    }
}
