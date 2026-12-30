// Shared simulation and actual managed stage methods, isolated from Unity native objects by Link.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static Solar.StageKit;

namespace Solar {
    public sealed partial class OrbitalStage {
        static float[] XYZ(Vector3 d)=>new[]{d.x,d.y,d.z};
        static void Put(BinaryWriter b,Vector3 d){b.Write(d.x);b.Write(d.y);b.Write(d.z);}
        static void PoseData(BinaryWriter b,Transform t){Put(b,t.right);Put(b,t.up);Put(b,t.forward);}
        static object Rig(Camera lens){
            var profile=Volume.last.profile;
            profile.TryGet(out HDRISky sky);
            profile.TryGet(out VisualEnvironment env);
            profile.TryGet(out ScreenSpaceReflection ssr);
            profile.TryGet(out ContactShadows contact);
            profile.TryGet(out HDShadowSettings shadow);
            var key=HDLinks.lights.Single(l=>l.GetComponent<Light>()==RenderSettings.sun);
            var hd=lens.GetComponent<HDAdditionalCameraData>();
            bool Frame(FrameSettingsField f)=>hd.customRenderingSettings &&
                hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] && hd.renderingPathCustomFrameSettings.mask[(uint)f];
            var tiers=new[]{0,2,1}.Select(tier=>{
                LightRig.SetQuality(tier);
                return new {tier,ssr=ssr.enabled.value,frame=Frame(FrameSettingsField.SSR),
                    caster=key.shadows && Frame(FrameSettingsField.ShadowMaps),key.resolution,key.resolutionOverride,
                    distance=shadow.maxShadowDistance.value,cascades=shadow.cascadeShadowSplitCount.value,
                    volume=contact.enable.value,contacts=Frame(FrameSettingsField.ContactShadows),
                    keyContact=key.useContactShadow.useOverride && key.useContactShadow.@override};
            }).ToArray();
            var lights=HDLinks.lights.Select(l=>new {name=l.gameObject.name,forward=XYZ(l.transform.forward),l.intensity,
                l.shadows,l.angularDiameter,sun=l.GetComponent<Light>()==RenderSettings.sun,
                rgb=new[]{l.color.r,l.color.g,l.color.b}}).ToArray();
            return new {sky=(sky?.hdriSky.value as Cubemap)?.name,yaw=sky?.rotation.value,kind=env.skyType.value,
                global=XYZ(Shader.globals["_SolarSunward"]),Debug.warning,lights,tiers,
                ssr=new {ssr.minSmoothness,ssr.smoothnessFadeStart,sky=ssr.reflectSky.value},
                lens.nearClipPlane,lens.farClipPlane,lens.fieldOfView,lens.aspect};
        }
        object[] Masks()=>kit.root.transform.children
            .Where(t=>t.GetComponent<Renderer>()?.shadowCastingMode==ShadowCastingMode.ShadowsOnly)
            .Select(t=>{
                var mesh=t.GetComponent<MeshFilter>().sharedMesh;
                return (object)new {origin=XYZ(t.position),scale=XYZ(t.localScale),right=XYZ(t.right),up=XYZ(t.up),
                    incoming=XYZ(t.forward),points=mesh.vertices.Select(XYZ).ToArray(),normals=mesh.normals.Select(XYZ).ToArray(),
                    indices=mesh.triangles,opaque=t.GetComponent<Renderer>().sharedMaterial==planet.GetComponent<Renderer>().sharedMaterial};
            }).ToArray();
        object Bodies(){
            var air=kit.root.transform.children.Single(t=>t.GetComponent<Renderer>()?.sharedMaterial.shader.name=="OrbitalHaze");
            var sphere=planet.GetComponent<MeshFilter>().sharedMesh;
            using var b=new BinaryWriter(File.Create("mesh.bin"));
            for(int i=0;i<sphere.vertices.Length;i++){
                Put(b,sphere.vertices[i]);Put(b,sphere.normals[i]);b.Write(sphere.uv[i].x);b.Write(sphere.uv[i].y);
            }
            return new[]{planet,cloud,moon,air}.Select(t=>{
                var rend=t.GetComponent<Renderer>();var mat=rend.sharedMaterial;
                if(t.GetComponent<MeshFilter>().sharedMesh!=sphere)throw new Exception("unexpected split globe geometry");
                return new {name=t.gameObject.name,scale=XYZ(t.localScale),casts=rend.shadowCastingMode!=ShadowCastingMode.Off,
                    shader=mat.shader.name,maps=mat.maps.ToDictionary(x=>x.Key,x=>x.Value.name),
                    scales=mat.scales.ToDictionary(x=>x.Key,x=>new[]{x.Value.x,x.Value.y}),mat.numbers,
                    colors=mat.colors.ToDictionary(x=>x.Key,x=>new[]{x.Value.r,x.Value.g,x.Value.b,x.Value.a})};
            }).ToArray();
        }
        void Capture(BinaryWriter b){
            Put(b,camera.transform.position);PoseData(b,camera.transform);b.Write(camera.fieldOfView);
        }
        // Reach the real input clamps with saturated pointer/wheel deltas, not copies of their numbers.
        float[] Limits(Hand hand,Ship ship,Readout ui){
            Input.held=true;Input.begin=true;
            FrameCamera(hand,ship,ui,World.Dt,true,false);Input.begin=false;
            float[] state=new float[4];
            foreach(int i in new[]{0,1}){
                float delta=i==0?10000:-10000;
                Input.mousePosition=Vector3.up*delta;Input.mouseScrollDelta=Vector2.up*delta;
                FrameCamera(hand,ship,ui,World.Dt,true,false);state[i]=elevation;state[i+2]=zoom;
            }
            Input.held=false;Input.mouseScrollDelta=Vector2.zero;
            FrameCamera(hand,ship,ui,World.Dt,true,false);
            return state;
        }
        object Circuit(){
            var w=new World();var s=w.Launch(1,"Sea",2);var h=w.Player(1);
            if(!World.Helm(h,s))throw new Exception("not at helm");
            h.axes=new V(0,0,1);h.until=int.MaxValue;
            var ui=new Readout{locked=99};
            var defaults=new[]{azimuth,elevation,zoom};
            Draw(w,h,ui,1,false,false,1);
            var limits=Limits(h,s,ui);
            float last=0;double total=0;
            using var b=new BinaryWriter(File.Create("lap.bin"));
            void Look(float az,float el,float z,bool focus=false,bool settle=true){
                if(settle) lastRoom=-1;
                azimuth=az;elevation=el;zoom=z;
                FrameCamera(h,s,ui,World.Dt,false,focus);Capture(b);
            }
            for(;;){
                float a=MathF.Atan2(s.p.z,s.p.y);double delta=Math.Atan2(Math.Sin(a-last),Math.Cos(a-last));
                if(delta<0||Math.Abs(s.p.x)>.01||Math.Abs(s.p.Length()-Orbit.Radius)>.5||w.frame>15000)
                    throw new Exception("unsteered circuit no longer prograde");
                total+=delta;last=a;
                ui.point=s.p+s.Up()*3.9f+s.f*200;ui.aimPoint=ui.point+s.Right()*11+s.Up()*6;
                ui.mount=new V(2,4,-3);ui.moon=Orbit.Moon(w.Time());
                b.Write((float)total);b.Write(w.Time());Put(b,P(s.p));Put(b,P(s.f));Put(b,P(s.v));
                Put(b,P(ui.moon));Put(b,P(ui.point));Put(b,P(ui.aimPoint));Put(b,P(ui.mount));
                azimuth=defaults[0];elevation=defaults[1];zoom=defaults[2];lastRoom=-1;
                // One second makes the visual pose filter settle to float precision; the simulation still steps at 30 Hz.
                Draw(w,h,ui,1,false,false,1);
                Put(b,moon.position);PoseData(b,planet);PoseData(b,cloud);PoseData(b,moon);Capture(b);
                Look(36,0,defaults[2]);Look(defaults[0],defaults[1],defaults[2],true);
                h.room=Room.Gun;Look(0,0,defaults[2]);h.room=Room.Lookout;Look(0,0,defaults[2]);h.room=Room.Helm;
                var original=s.p;s.p=s.Up()*Orbit.Floor;
                Pose(fleet[s.id].root,s,1);
                Look(defaults[0],limits[0],limits[3]);
                Look(defaults[0]+180,limits[0],zoom,false,false);
                Look(defaults[0],limits[1],zoom);
                b.Write(zoom);
                // Same legal boom in both clients; the per-client extrema above intentionally differ.
                Look(17,-53,132);
                int design=s.design;s.design=5;Look(17,-53,132);s.design=design;
                s.p=original;
                if(total>=2*Math.PI) break;
                w.Navigate(s);w.frame++;
            }
            return new {floor=Orbit.Floor,radius=Orbit.Radius,ceiling=Orbit.Ceiling,earth=Orbit.Earth,dt=World.Dt,
                port=XYZ(P(Orbit.Port())),frames=w.frame+1,defaults,limits,room=(int)h.room};
        }
        // Separate from the unsteered lap: feed actual presenter decisions to both stages.
        void Sightlines(bool sweep){
            var game=new GameSession();game.Begin(new Passage{name="Sea",design=2,crew=4});
            var w=game.State;var s=game.Vessel;var h=game.Self;var t=w.Launch(2,"Lock",5);
            s.p=Orbit.Point(-.55f,Orbit.Radius,-.30f);s.f=new V(.37f,.2f,1).Plane(s.Up()).Unit();
            var panel=new Instruments(game);panel.Press("target:"+t.id);
            var samples=new List<object>();
            object Hull(Ship ship)=>new {ship.id,ship.design,ship.p,ship.f};
            void Place(V p){t.p=p;t.f=s.f.Plane(t.Up()).Unit();}
            void Record(string name,V location,float boom=72,bool shifted=false,bool near=false){
                Place(location);
                var ui=panel.View();
                if(ui.locked!=t.id||ui.defending||ui.tab!=0)throw new Exception(name+": unexpected lock");
                // Separate displayed and snapshot positions. Only the displayed hull's
                // local section should survive, not the stale world-space aim point.
                if(shifted)Place(location+s.Right()*4-s.f*3);
                bool focus=h.room==Room.Helm;
                lastRoom=-1;zoom=boom;Draw(w,h,ui,1,false,focus,1);
                var lens=camera.transform;
                samples.Add(new {name,boom,home=Hull(s),other=Hull(t),drawn=fleet.ContainsKey(t.id),h.slot,ui,
                    diagnostic=near?RollProbe(s,ui,focus):null,
                    goal=focus?t.p:World.Aim(t,ui.zone),tracked=XYZ(Tracked(ui,!focus)),eye=XYZ(lens.position),
                    axis=XYZ(lens.forward),side=XYZ(lens.right),up=XYZ(lens.up),fov=camera.fieldOfView});
            }
            var ahead=s.At(0,3.9f,200);
            Record("close",ahead,35);Record("onset",ahead,96);Record("full",ahead,132);
            Record("inclined",s.At(80,113,140));
            Record("focusUp",s.At(0,125,0));Record("focusDown",s.At(0,-125,0));
            if(sweep){
                // Sweep across sin(theta)^2 = .0001 at 125 m above the ship origin.
                float boundary=(125-3.9f)/MathF.Sqrt(9999);
                for(int i=-4;i<=3;i++)for(int j=0;j<25;j++){
                    float offset=boundary+(2*i+1)*.00001f,angle=j*.25f;
                    Record($"focus/{i}/{j}",s.At(offset*MathF.Cos(angle),125,offset*MathF.Sin(angle)),near:true);
                }
            }
            panel.Press("look:2");var seat=World.Seat(Room.Lookout,2);
            Record("watchUp",s.At(seat.x,seat.y+90,seat.z));Record("watchDown",s.At(seat.x,seat.y-90,seat.z));
            if(sweep)foreach(float offset in new float[]{0,.002f,.01f,.03f,.1f,.5f,1,2,4})
                Record(FormattableString.Invariant($"watch/{offset}"),s.At(seat.x+offset,seat.y+90,seat.z),near:true);
            panel.Press("gun:1");panel.Press("area:"+(int)Area.Drive);
            Record("localAim",s.At(190,26,80),shifted:true);
            Record("worldAim",Orbit.Point(-.55f,Orbit.Radius,.65f));
            Record("parkGun",s.p*(-1));panel.Press("look:1");Record("parkWatch",s.p*(-1));
            File.WriteAllText("sights.json",JsonSerializer.Serialize(samples,new JsonSerializerOptions{IncludeFields=true}));
        }
        // Diagnostic only. Preserve the live axis/up as doubles to avoid a decimal round trip
        // through float JSON. The alternate quaternion never touches the camera or the live gates.
        object RollProbe(Ship s,Readout ui,bool focus){
            var axis=EngineMath.lastAxis;var up=EngineMath.lastUp;var root=fleet[s.id].root;
            double[] Raw(Vector3 q)=>new double[]{q.x,q.y,q.z};
            var origin=focus?s.At(0,3.9f,0):s.At(ui.mount.x,ui.mount.y,ui.mount.z);
            var d=((focus?ui.point:ui.aimPoint)-origin).Unit();var side=V.Cross(s.Up(),d);
            bool pole=focus?V.Dot(side,side)<.0001f:ui.verticalSight;
            var local=pole?default:World.Local(s,side.Unit());
            var lateral=root.TransformDirection(P(local));
            if(focus){
                float scale=Math.Min(1,zoom/96),rise=Vector3.Dot(root.up,(Tracked(ui,false)-root.position-root.up*3.9f).normalized);
                lateral=lateral*(zoom+22*scale*rise)+Vector3.Cross(root.up,lateral)*(16*scale);
            }
            var hint=pole?(Vector3.Dot(axis,root.up)>0?-root.forward:root.forward):Vector3.Cross(axis,lateral).normalized;
            var q=EngineMath.LookRotation(axis,hint);
            return new {rawAxis=Raw(axis),rawUp=Raw(up),local,alternateAxis=XYZ(q*Vector3.forward),alternateSide=XYZ(q*Vector3.right)};
        }
        public static void Main(string[] args){
            Resources.root=args[0];Resources.cubes=args[1];
            var lens=new GameObject("test").AddComponent<Camera>();Boot.Apply(lens);
            var rig=Rig(lens);
            object bodies=null,orbit=null,masks=null;
            if(args.Length>2){var stage=new OrbitalStage(lens);bodies=stage.Bodies();masks=stage.Masks();orbit=stage.Circuit();stage.Sightlines(args[2]=="pole-sweep");}
            Console.WriteLine(JsonSerializer.Serialize(new {rig,bodies,orbit,masks}));
        }
    }
}
