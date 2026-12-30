// Link.cs keeps the real Draw dispatch, Pose, Tracked and FrameCamera. Only renderer/native calls use sinks.
using System;
using UnityEngine;
using Solar;

static class Polar {
    static void Main(string[] args) {
        System.IO.File.WriteAllText("runtime.txt",Environment.Version.ToString());
        Resources.root=Resources.cubes=args[0];
        OrbitalStage.Polar(args.Length>1);
    }
}

namespace Solar {
    public sealed partial class OrbitalStage {
        static void Need(bool ok,string label){if(!ok)throw new InvalidOperationException(label);}
        static OrbitalStage Lens(){
            var lens=new GameObject("lens").AddComponent<Camera>();
            Boot.Apply(lens);
            return new OrbitalStage(lens);
        }
        object Measure(GameSession game,Readout ui,bool settle){
            if(settle)lastRoom=-1;
            bool focus=game.Self.room==Room.Helm;
            Draw(game.State,game.Self,ui,settle?1:World.Dt,false,focus,1);
            var t=camera.transform;
            return new {eye=XYZ(t.position),axis=XYZ(t.forward),right=XYZ(t.right),up=XYZ(t.up),
                        fov=camera.fieldOfView,goal=XYZ(Tracked(ui,!focus)),hint=XYZ(EngineMath.lastUp)};
        }
        static object Hull(Ship s)=>new {s.id,s.p,s.v,s.f,s.mode,s.design,s.docked,s.throttle,s.yaw,s.pitch,s.pressure};
        static void Track(OrbitalStage settled,OrbitalStage playing,int design,int sign,string mode){
            var game=new GameSession();game.Begin(new Passage{name="Observer",design=design,crew=4});
            var world=game.State;var s=game.Vessel;var h=game.Self;var panel=new Instruments(game);
            bool focus=mode.StartsWith("port");bool control=mode.EndsWith("miss");
            bool spawned=mode=="watch-spawn";
            var id=$"{design}/{mode}/{(sign>0?"up":"down")}";
            var seat=World.Seat(Room.Lookout,2);
            Ship rival=null;
            void Drive(int player=1,int x=0,int y=0,int z=0){
                Need(world.Act(player,new Order{op="move",x=x,y=y,z=z}),id+" move");game.Tick();
            }
            if(focus){
                // Default Free sail spawn, no pose assignments. P sets the lock; S cancels the course.
                if(sign<0)for(int i=0;i<210;i++)Drive(y:1);
                if(control)for(int i=0;i<5;i++)Drive(x:1);
                panel.Press("home");
            }else{
                rival=world.Launch(2,"Crossing",5);
                Need(world.Act(1,new Order{op="assist"})&&world.Act(2,new Order{op="assist"}),"standby");
                if(spawned){
                    // Both captains at ordinary spawn, using only discrete keys and full world ticks.
                    for(int i=0;i<(design==10?7:6);i++)Drive(x:1);
                    Need(game.Input(new Order{op="move"}),"release helm");
                    for(int i=0;i<135;i++)Drive(2,x:i<48?1:0,y:sign);
                    for(int i=0;i<55;i++)Drive(2);
                }else{
                    // Controlled 90 m flyby; only the initial fixture sets a position and heading.
                    float miss=control?12:mode=="watch-graze"?.02f:0;
                    rival.p=s.At(seat.x+miss,seat.y+90*sign,seat.z-1.5f);
                    rival.f=s.f.Plane(rival.Up()).Unit();
                }
                panel.Press("target:"+rival.id);panel.Press("look:2");
            }
            int target=focus?-1:rival.id;
            int count=focus?290:spawned?200:100;
            Readout held=null;
            foreach(var stage in new[]{settled,playing}){
                stage.fleet.Clear();stage.lastRoom=-1;stage.lastHolder=stage.trackedHull=0;
            }
            for(int tick=0;tick<count;tick++){
                if(tick!=0){
                    if(focus)Drive(z:-1);
                    else Drive(2,z:tick<=(spawned?8:1)?1:0); // throttle persists after W is released
                }
                var ui=panel.View();
                Need(ui.locked==target&&ui.targetChoice==target&&ui.rollReady&&!ui.defending&&ui.tab==0&&ui.sightNote=="",id+" lost lock");
                Need(s.mode==Mode.Sailing&&!s.docked&&world.shots.Count==0,id+" combat / dock");
                if(!focus)Need(h.room==Room.Lookout&&h.slot==2&&ui.zone==(int)Area.Hull&&ui.distance<World.WatchRange&&ui.distance>24&&
                    World.Enemy(s,rival)&&World.Sight(s.p,rival.p)&&rival.p.Length()>Orbit.Floor&&rival.p.Length()<Orbit.Ceiling,id+" station");
                var at=focus?s.At(0,design==2?3.9f:6.1f,0):s.At(seat.x,seat.y,seat.z);
                var goal=focus?ui.point:ui.aimPoint;
                var ray=goal-at;var local=World.Local(s,ray);
                // 30 Hz host, one sample every .065 s in the absence of cooldowns. Separate from settled parity.
                if(held==null||tick%2==0||held.cooling)held=ui;
                var still=settled.Measure(game,ui,true);
                var motion=playing.Measure(game,held,false);
                var ships=focus?new[]{Hull(s)}:new[]{Hull(s),Hull(rival)};
                var data=new {id,tick,world=new {world.frame,ships,world.holes,world.events},
                    hand=new {h.id,h.ship,h.room,h.slot,h.aboard},local,focus,control,
                    ui=new {ui.point,ui.aimPoint,ui.aimLocal,ui.mount,ui.rollReady,ui.rollRight,ui.verticalSight,ui.locked,
                            ui.targetChoice,ui.room,ui.sightNote,ui.defending,ui.moon,ui.port},
                    marker=focus?goal+new V(9,0,0):rival.At(9,0,0),still,motion,heldRight=held.rollRight};
                Console.WriteLine(Codec.Print(data));
            }
        }
        public static void Polar(bool legacy){
            var still=Lens();
            still.Sightlines(true); // exactly the 209 historical cases, in the scratch directory
            if(legacy)return;
            var playing=Lens();
            foreach(int design in new[]{2,5,10,24})foreach(int sign in new[]{1,-1})
                foreach(string mode in new[]{"port","port-miss","watch","watch-graze","watch-spawn","watch-miss"})
                    Track(still,playing,design,sign,mode);
        }
    }
}
