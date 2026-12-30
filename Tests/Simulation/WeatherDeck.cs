using System;
using System.Linq;
using Solar;
static partial class Checks {
    static void WeatherDeck(){
        Test("Top-deck bounds keep a pirate inside the cutwater and out of the stern galleries on all 4 hulls",()=>{
            foreach(var design in new[]{2,5,10,24}){
                var w=new World();var s=w.Launch(1,"Windlass",design);var p=w.Player(1);
                w.Station(p,s,(int)Room.Deck,0);
                void Walk(float sign){for(int i=0;i<21;i++){w.Act(1,new Order{op="move",x=1,z=sign});For(w,.4f);}}
                Walk(1);True(p.x<2.24f&&p.z>13,"bow radius");
                Walk(-1);True(p.z>=-9.2f&&p.x<=3.5f,"transom clearance");
                var aft=w.Hit(s,Area.Drive,40);True(w.Act(1,new Order{op="patch",n=aft.id}));For(w,2);
                True(p.job==aft.id&&p.z>=-9.2f,"can operate aft repair winch without entering gallery");
                For(w,3);True(p.job==0&&aft.done>0,"release drone and leave");
                w.Station(p,s,(int)Room.Cabin,0);For(w,15);True(s.mode==Mode.Sailing&&p.tank==p.TankSize(),"drive and suit restored");
                w.Station(p,s,(int)Room.Deck,0);
                var bow=w.Hit(s,Area.ForeSail,22,0,new V(8,14,15));
                True(w.Act(1,new Order{op="patch",n=bow.id}));For(w,3);
                True(p.job==bow.id&&p.x<2.6f&&p.z>13,"fore service port inboard");
            }
        });
        Test("Small manoeuvring ducts spool with commanded yaw and coast to idle without applying thrust",()=>{
            var w=new World();var s=w.Launch(1,"Ferry",5);
            w.Act(1,new Order{op="move",x=-1});For(w,.3f);True(s.f.x<0&&s.throttle==0,"yaw, not drive");
            True(s.yaw<-.5f,"port bank");For(w,2);Near(s.yaw,0,.01f);
        });
    }
}
