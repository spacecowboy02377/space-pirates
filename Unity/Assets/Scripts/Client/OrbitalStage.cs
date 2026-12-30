using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Solar.StageKit;
using static UnityEngine.Mathf;
using Obj=UnityEngine.Object;
namespace Solar {
    public sealed partial class OrbitalStage : IDisposable {
        readonly StageKit kit=new StageKit();
        readonly Camera camera;
        readonly Fencing fencing;
        readonly Transform planet,cloud,moon,station;
        readonly GameObject cabin,weather,market;
        readonly Cutter cutter;
        readonly BreachFX breach;
        readonly InterceptField field;
        readonly Salvos salvos;
        readonly Grapnels grapnels;
        readonly Wreckage wreckage;
        readonly Slipstream slipstream;
        readonly Berth berth;
        readonly Stations stations;
        readonly Manometer manometer;
        readonly CabinLighting lanterns;
        readonly Gallery gallery=new Gallery();
        readonly Dictionary<int,GameObject> deposits=new Dictionary<int,GameObject>(),people=new Dictionary<int,GameObject>(),wounds=new Dictionary<int,GameObject>();
        readonly Dictionary<int,Craft> fleet=new Dictionary<int,Craft>();
        readonly HashSet<int> keep=new HashSet<int>();
        readonly List<int> delete=new List<int>();
        int trackedHull;
        Vector3 focusLocal;
        V focusRoll;
        float azimuth=-88,elevation=30,zoom=72;
        bool dragging;
        Vector3 pointer;
        int lastRoom=-1,lastHolder,lastSlot=-1;bool lastFocus,wasParked,wasDefending,wasInTray;
        public OrbitalStage(Camera camera){
            try {
            this.camera=camera;fencing=new Fencing(kit);var sphere=kit.Globe(224);
            planet=Body(sphere,"Earth",Orbit.Earth,.36f);cloud=Body(sphere,"Clouds",GlobePose.CloudRadius,.09f);
            moon=Body(sphere,"Moon",GlobePose.MoonRadius,.24f);
            var shade=kit.Part("Earth / solar shadow",null,kit.SolarLimb(),planet.GetComponent<MeshRenderer>().sharedMaterial,Vector3.zero,Vector3.one*Orbit.Earth);
            shade.transform.rotation=LightRig.SunRotation;
            shade.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            var haze=Resources.Load<Shader>("OrbitalHaze");
            if(haze!=null){var mat=kit.Keep(new Material(haze));mat.SetFloat("_Gain",4.2f);
                var rim=kit.Part("Ozone",null,sphere,mat,Vector3.zero,Vector3.one*GlobePose.HazeRadius);rim.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;}
            station=Harbor.Create("Port").transform;station.SetParent(kit.root.transform,false);station.position=P(Orbit.Port());station.rotation=Quaternion.LookRotation(P(new V(0,0,1).Plane(Orbit.Port().Unit())),P(Orbit.Port().Unit()));
            berth=new Berth(station);
            cutter=new Cutter(kit){Resolve=FleetRoot,Lode=id=>deposits.TryGetValue(id,out var rock)?rock.transform:null};
            field=new InterceptField(kit){Resolve=FleetRoot};
            grapnels=new Grapnels(kit){Resolve=FleetRoot};
            salvos=new Salvos(kit);wreckage=new Wreckage(kit);slipstream=new Slipstream(kit);
            breach=new BreachFX(kit);breach.Bind(wounds);
            cabin=kit.Fittings();weather=kit.Fittings(true,railLamp:CabinLighting.Rail);stations=new Stations(kit,cabin,weather);
            manometer=new Manometer(kit,cabin);lanterns=new CabinLighting(kit,cabin);
            market=Harbor.Create("Market");market.transform.SetParent(kit.root.transform,false);StallSigns.Attach(market);market.SetActive(false);
            } catch { berth?.Dispose();kit.Dispose();throw; }
        }
        Transform FleetRoot(int id)=>fleet.TryGetValue(id,out var craft)?craft.root:null;
        Transform Body(Mesh sphere,string key,float r,float gloss){
            var mat=kit.Keep(new Material(Finish.Get("rock",Color.white,.02f,gloss,Color.black)));
            mat.SetTexture("_BaseColorMap",Resources.Load<Texture2D>("Surface/"+key));mat.SetTextureScale("_BaseColorMap",Vector2.one);
            mat.SetFloat("_NormalScale",.06f);mat.SetFloat("_MetallicRemapMax",.04f);
            if(key=="Earth"){
                mat.SetTexture("_EmissiveColorMap",Resources.Load<Texture2D>("Surface/Night"));mat.SetColor("_EmissiveColor",Color.white*.45f);mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
            }
            if(key=="Clouds"){mat.SetFloat("_AlphaCutoffEnable",1);mat.SetFloat("_AlphaCutoff",.42f);mat.EnableKeyword("_ALPHATEST_ON");mat.renderQueue=2450;}
            // Rebuild the deferred depth/alpha state after replacing the surface maps and cutoff.
            UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat);
            var t=kit.Part(key,null,sphere,mat,Vector3.zero,Vector3.one*r).transform;t.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;return t;
        }
        static void Pose(Transform t,Ship s,float dt){
            var goal=P(s.p);var rot=Quaternion.LookRotation(P(s.f),P(s.Up()));float alpha=(t.position-goal).sqrMagnitude>2600?1:1-Exp(-dt*22);
            t.SetPositionAndRotation(Vector3.Lerp(t.position,goal,alpha),Quaternion.Slerp(t.rotation,rot,alpha));
        }
        void Cleanup(Dictionary<int,GameObject> table){
            delete.Clear();foreach(var pair in table)if(!keep.Contains(pair.Key)){delete.Add(pair.Key);Obj.Destroy(pair.Value);}
            foreach(int i in delete)table.Remove(i);keep.Clear();
        }
        public void Draw(World w,Hand self,Readout ui,float dt,bool input,bool focus,int quality){
            var home=w.Find(self.ship);var s=w.Find(World.On(self))??home;float time=w.Time();
            planet.rotation=GlobePose.Earth(w.frame);cloud.rotation=GlobePose.Clouds(w.frame);
            moon.position=P(Orbit.Moon(time));moon.rotation=GlobePose.Moon(w.frame);
            bool indoors=self.room==Room.Cabin,port=self.room==Room.Market;
            cabin.SetActive(indoors);manometer.Draw(s,self);market.SetActive(port);
            if(indoors){
                cabin.transform.position=P(s.p);cabin.transform.rotation=Quaternion.LookRotation(P(s.f),P(s.Up()));
                lanterns.Draw(ui.lamps??CabinLamp.Bank(w,s));
            }
            if(port){market.transform.position=P(Orbit.Port().Unit()*(Orbit.Radius+140));market.transform.rotation=station.rotation;}
            foreach(var a in w.ships){
                float metres=a==s?0:V.Distance(a.p,s.p);
                if(a!=s&&(metres>=(quality==0?530:880)||!World.Sight(s.p,a.p)))continue;
                keep.Add(a.id);
                float eye=a==s?0:lastHolder==s.id&&lastRoom==(int)self.room?Vector3.Distance(camera.transform.position,P(a.p)):metres;
                if(!fleet.TryGetValue(a.id,out var craft)||craft.design!=a.design){
                    var next=new Craft(kit,a,eye>290,wreckage.WitnessFor(a));craft?.Dispose();fleet[a.id]=craft=next;
                }
                bool deck=a==s&&(ui.defending||self.room==Room.Deck||self.room==Room.Boarding);
                craft.Draw(w,a,dt,port||a==s&&!deck&&(indoors||self.room==Room.Gun||self.room==Room.Lookout),deck,metres,eye);
                if(a==s){
                    bool open=deck&&!s.Lost();
                    gallery.Show(kit,open?craft.Stern:null,s.design);
                    weather.SetActive(open);
                    if(open)weather.transform.SetPositionAndRotation(craft.root.position,craft.root.rotation);
                }
            }
            delete.Clear();foreach(var kv in fleet)if(!keep.Contains(kv.Key)){delete.Add(kv.Key);kv.Value.Dispose();}
            foreach(var id in delete)fleet.Remove(id);keep.Clear();
            Rocks(w,s);Characters(w,self,s,indoors,port,ui.defending,dt);Impacts(w,s,indoors,port);Effects(w,s,dt);
            salvos.Draw(w,s,self,dt);wreckage.Draw(w,s,self,dt);grapnels.Draw(w,s,self,dt);
            cutter.Draw(w,s,self,dt);breach.Draw(w,s,self,dt);field.Draw(w,s,self,dt);
            stations.Draw(w,s,self);
            // A replacement chart lock is not a request to turn Y away from a wreck.
            Vector3? focusPoint=null;V? heldRoll=null;
            if(focus&&self.room==Room.Helm&&!ui.defending){
                var root=fleet[s.id].root;
                if(lastHolder==s.id&&trackedHull!=0&&trackedHull!=ui.locked&&ui.targetChoice!=ui.locked&&w.Find(trackedHull)?.Lost()!=false)
                {focusPoint=root.TransformPoint(focusLocal);heldRoll=focusRoll;}
                else{
                    if(trackedHull!=ui.locked)trackedHull=w.Find(ui.locked)?.id??0;
                    var goal=Tracked(ui,false);focusPoint=goal;
                    var d=goal-root.position;
                    focusLocal=new Vector3(Vector3.Dot(d,root.right),Vector3.Dot(d,root.up),Vector3.Dot(d,root.forward));
                    focusRoll=ui.rollRight;
                }
            }else trackedHull=0;
            FrameCamera(self,s,ui,dt,input,focus,focusPoint,heldRoll);berth.Draw(w,s,self,dt);slipstream.Draw(w,s,self,dt);
        }
        void Rocks(World w,Ship s){
            foreach(var n in w.nodes){
                if(n.cool>0||V.Distance(n.p,s.p)>1100)continue;keep.Add(n.id);
                if(!deposits.TryGetValue(n.id,out var item)){
                    deposits[n.id]=item=Lodes.Create(n.gold,n.id);
                    item.transform.SetParent(kit.root.transform,false);item.transform.position=P(n.p);
                }
                item.transform.rotation=Quaternion.Euler(n.id*63,w.Time()*2.3f+n.id,21);item.transform.localScale=Vector3.one*(5+n.duration*.15f)*(1-n.progress/n.duration*.23f);
            }Cleanup(deposits);
        }
        void Characters(World w,Hand h,Ship s,bool inside,bool port,bool defending,float dt){
            foreach(var p in w.people){
                if(p.hp<=0||s.Lost()||!port&&(p.room==Room.Underbelly)!=(h.room==Room.Underbelly))continue;
                if(port?p.room!=Room.Market:World.On(p)!=s.id||p.room==Room.Market||inside!=(p.room==Room.Cabin||p.room==Room.Gun))continue;
                if(!inside&&!port&&!defending&&h.room!=Room.Boarding&&h.room!=Room.Deck&&h.room!=Room.Underbelly&&h.room!=Room.Helm)continue;
                keep.Add(p.id);var name=p.rank==2?"Captain":p.rank==1?"Officer":"Crew";
                if(!people.TryGetValue(p.id,out var item)||item.name!=name){
                    if(item!=null)Obj.Destroy(item);people[p.id]=item=Harbor.Create(name);item.name=name;
                }
                var parent=port?market.transform:inside?cabin.transform:fleet[s.id].root;
                var local=new Vector3(p.x,inside||port?0:p.room==Room.Underbelly?-5:2.1f,p.z);
                var actor=item.transform;bool changed=actor.parent!=parent;
                if(changed)actor.SetParent(parent,false);
                Livery.Fit(item,p,w.Find(p.ship));
                // Keep footsteps and weapon sockets in deck space, not in the orbiting world.
                actor.localPosition=changed||(actor.localPosition-local).sqrMagnitude>25?local:Vector3.Lerp(actor.localPosition,local,1-Exp(-dt*25));
                actor.localRotation=Quaternion.Euler(0,p.room==Room.Gun?(p.slot%2==0?-90:90):p.aboard!=0?180:0,p.room==Room.Underbelly?180:0);
            }Cleanup(people);
            fencing.Draw(w,s,h,people,dt);
        }
        // Match stage.js: frame both bodies in the space clear of instruments.
        // The camera translates without rotating the walking axes.
        static void DuelFrame(ref Vector3 at,ref Vector3 eye,Vector3 up,Vector3 own,Vector3 foe,bool panel,float aspect){
            var f=(at-eye).normalized;var x=Vector3.Cross(up,f).normalized;var y=Vector3.Cross(f,x);
            float unitY=2*Tan(28*Deg2Rad),unitX=unitY*aspect;
            float sx=panel?Min(.14f,.22f/aspect):0,sy=-.03f,rx=panel?.17f:.26f,ry=.154f;
            float depth=10.4f;
            at=(own+foe)*.5f+up*1.15f;
            for(int i=0;i<4;i++){
                var delta=(i<2?own:foe)+up*((i&1)*2.3f)-at;
                float z=Vector3.Dot(f,delta);
                depth=Max(depth,Max(Abs(Vector3.Dot(x,delta)/unitX+sx*z)/rx,Abs(Vector3.Dot(y,delta)/unitY+sy*z)/ry)-z);
            }
            at+=x*(sx*unitX*depth)+y*(sy*unitY*depth);
            eye=at-f*depth;
        }
        void FrameCamera(Hand p,Ship s,Readout r,float dt,bool input,bool focus,Vector3? focusPoint=null,V? heldRoll=null){
            int room=(int)p.room;bool walk=p.room==Room.Cabin||p.room==Room.Market||p.room==Room.Deck||p.room==Room.Boarding||p.room==Room.Underbelly;
            bool parked=!string.IsNullOrEmpty(r.sightNote);
            bool framed=r.foe!=0&&(r.defending||p.room==Room.Boarding||p.room==Room.Deck||p.room==Room.Cabin)&&people.ContainsKey(p.id)&&people.ContainsKey(r.foe);
            bool inTray=framed&&r.tab!=0;
            bool changed=wasInTray!=inTray||wasDefending!=r.defending||wasParked!=parked||lastRoom!=room||s.id!=lastHolder||lastSlot!=p.slot||lastFocus!=focus;lastRoom=room;lastHolder=s.id;lastSlot=p.slot;lastFocus=focus;wasParked=parked;wasDefending=r.defending;wasInTray=inTray;
            if(input){
                if(Input.GetMouseButtonDown(1)){pointer=Input.mousePosition;dragging=true;}
                if(!Input.GetMouseButton(1))dragging=false;
                if(dragging){var delta=Input.mousePosition-pointer;pointer=Input.mousePosition;azimuth-=delta.x*.26f;elevation=Clamp(elevation-delta.y*.21f,-58,80);}
                if(r.tab==0)zoom=Clamp(zoom-Input.mouseScrollDelta.y*5,35,132);
            }
            var ship=fleet[s.id].root;var up=ship.up;var right=ship.right;var forward=ship.forward;
            Vector3 at=ship.position+up*(s.design==2?3.9f:6.1f);Vector3 position;
            if(r.defending){
                // Frame both fighters along the wide axis. A hidden lower-deck foe cannot be targeted through planks.
                var own=people.TryGetValue(p.id,out var actor)?actor.transform.position:ship.TransformPoint(new Vector3(p.x,2.1f,p.z));
                var foe=people.TryGetValue(r.foe,out var rival)?rival.transform.position:own;
                float span=Vector3.Distance(own,foe);
                at=(own+foe)*.5f+up*1.05f;
                position=at+up*Max(8.2f,4+span*.82f)+right*(6.4f+span*.34f)-forward*2.8f;
            }else if(walk){
                var pivot=p.room==Room.Market?market.transform:p.room==Room.Cabin?cabin.transform:ship;
                bool belly=p.room==Room.Underbelly;up=belly?-pivot.up:pivot.up;
                at=pivot.TransformPoint(new Vector3(p.x,p.room==Room.Market||p.room==Room.Cabin?0:belly?-5:2.1f,p.z))+up*1.1f+pivot.forward*1.1f;
                bool topside=p.room==Room.Deck||p.room==Room.Boarding;
                position=at-pivot.forward*(topside?Clamp(p.z+8.8f,1.4f,7.25f):7f)+up*(topside?11.3f:8.8f);
            }else if((p.room==Room.Gun||p.room==Room.Lookout||focus)&&r.locked!=0){
                var dir=((focusPoint??Tracked(r,false))-at).normalized;
                if(p.room==Room.Gun||p.room==Room.Lookout){
                    var sight=ship.TransformPoint(P(r.mount));
                    at=parked?sight+ship.TransformDirection(P(r.watchAxis))*100f:Tracked(r,true);
                    position=sight+(at-sight).normalized*2.4f;
                    if(p.room==Room.Lookout)position+=up*1.8f;
                    if(p.room==Room.Lookout&&!parked&&r.rollReady){
                        var across=ship.TransformDirection(P(r.rollRight));
                        up=across.sqrMagnitude<.5f?(Vector3.Dot(at-position,up)>0?-forward:forward):Vector3.Cross(at-position,across).normalized;
                    }else if(r.verticalSight)up=Vector3.Dot(at-position,up)>0?-forward:forward;
                }
                else {
                    // Keep the offset perpendicular to the sightline and inside the HUD at close zoom.
                    var side=Vector3.Cross(up,dir);
                    position=at-dir*zoom+((up-dir*Vector3.Dot(up,dir))*22-side*16)*Min(1,zoom/96);
                    if(r.rollReady||heldRoll.HasValue){
                        var across=ship.TransformDirection(P(heldRoll??r.rollRight));
                        if(across.sqrMagnitude<.5f)up=Vector3.Dot(up,dir)>0?-forward:forward;
                        else{
                            // A shoulder offset changes camera-right relative to the raw bearing.
                            float scale=Min(1,zoom/96);
                            across=across*(zoom+22*scale*Vector3.Dot(up,dir))+Vector3.Cross(up,across)*(16*scale);
                            up=Vector3.Cross(at-position,across).normalized;
                        }
                    }else if(side.sqrMagnitude<.0001f)up=Vector3.Dot(up,dir)>0?-forward:forward;
                }
            }else{
                float a=azimuth*Deg2Rad,b=elevation*Deg2Rad;
                position=at+((right*Sin(a)-forward*Cos(a))*Cos(b)+up*Sin(b))*zoom;
            }
            if(framed)DuelFrame(ref at,ref position,up,people[p.id].transform.position,people[r.foe].transform.position,inTray,camera.aspect);
            position=GlobePose.ClampEye(at,position);
            Vector3 ray=at-position,rel=station.position-position;
            float along=Clamp01(Vector3.Dot(ray,rel)/Max(.001f,ray.sqrMagnitude));
            station.gameObject.SetActive(!walk&&rel.sqrMagnitude<1400*1400&&(along>=.89f||(rel-ray*along).sqrMagnitude>43*43));
            float k=changed?1:1-Exp(-dt*18);camera.transform.SetPositionAndRotation(GlobePose.ClearEye(Vector3.Lerp(camera.transform.position,position,k)),Quaternion.Slerp(camera.transform.rotation,Quaternion.LookRotation(at-position,up),k));
            camera.fieldOfView=Lerp(camera.fieldOfView,r.defending?56:p.room==Room.Gun?34:p.room==Room.Lookout?47:walk?56:51,k);
        }
        public void Dispose(){
            berth.Dispose();fencing.Reset();
            if(kit.root){
                stations.Dispose();manometer.Dispose();field.Reset();breach.Reset();cutter.Reset();
                grapnels.Reset();salvos.Reset();wreckage.Reset();slipstream.Dispose();
            }
            foreach(var c in fleet.Values)c.Dispose();kit.Dispose();Livery.ClearCache();
        }
    }
}
