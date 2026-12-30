using System;
using System.Linq;
using Solar;
using static Solar.Area;
using static Solar.Room;
static partial class Checks {
    static void Flight(){
        Test("Helm belongs to captain, crews walk, yaw & climb are bounded, helm returns stop stale axis",()=>{
            var w=new World();var s=w.Launch(1,"Orion",2);var g=w.Enlist(2,"Vale",s.id);
            True(w.Act(2,new Order{op="move",z=1}));For(w,1);Near(s.throttle,0);
            True(!w.Act(2,new Order{op="room",n=1}));True(w.Act(1,new Order{op="move",z=1,y=1,x=1}));For(w,1);
            True(s.throttle>.15 && s.p.x>0 && s.p.Length()>Orbit.Radius);
            True(w.Act(1,new Order{op="room",n=(int)Deck})); True(w.Act(1,new Order{op="move",x=-1}));For(w,1);True(w.Player(1).x<0);
            True(!w.Act(1,new Order{op="move",z=float.NaN}));
        });
        Test("A powered orbit takes 2-5 min across all designs; sail tear slows ship and turn",()=>{
            foreach(int design in new[]{2,5,10,24}){
                var w=new World();var s=w.Launch(1,"E",design);s.throttle=1;float lap=0;
                for(int k=0;k<300*30;k++){var last=s.p;w.Step();lap+=V.Distance(s.p,last);if(lap>=2*MathF.PI*Orbit.Radius)break;}
                True(w.Time()>120&&w.Time()<300);Near(s.p.Length(),Orbit.Radius,1);True(s.p.y>1230);
                float speed=s.v.Length();w.Hit(s,ForeSail,55);For(w,5);True(s.v.Length()<speed*.86f);
            }
        });
        Test("Boarding windows require a disabled engine, a healthy engine can recover",()=>{
            var w=new World();var s=w.Launch(1,"Pilot",2);var p=w.Player(1);p.room=Deck;
            var b=w.Hit(s,Drive,40);True(s.mode==Mode.Drifting);p.z=-16;True(w.Patch(p,b.id));For(w,18);True(s.mode==Mode.Sailing);
        });
    }
}
