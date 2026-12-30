using System;
using System.Linq;
using Solar;
using UnityEngine;

static class Scenarios {
    static GameSession g;
    static Instruments ui;
    static World W=>g.State;
    static Ship S=>g.Vessel;
    static Hand H=>g.Self;
    static void Need(bool ok,string what){if(!ok)throw new Exception(what+": "+g.Notice);}
    static void Start(int hull=2,bool raid=false,int crew=4){
        g=new GameSession();g.Begin(new Passage{name="Quartermaster Rook",design=hull,raid=raid,crew=crew});
        ui=new Instruments(g,true);ui.View();
    }
    static void Tick(int n){for(int i=0;i<n;i++)g.Tick();}
    static void Sample(string scenario,int panel=0,float yaw=-88,float pitch=30,bool focus=false,string toast="",Vector2 trim=default){
        if(ui.Tab!=panel)ui.Press("tab:"+panel);
        var r=ui.View();
        if(S.Lost()||H.exiled||H.hp<=0){
            Need(r.recovering&&r.tab==0&&ui.Tab==0,"tab over rescue: "+panel);
        }else Need(r.tab==panel,"failed to open "+panel);
        var f=new Flight{Session=g,Info=r,Toast=toast,Trim=trim};
        Audit.Capture(f,scenario,panel,yaw,pitch,focus);
    }
    static void Common(){
        foreach(int hull in Flight.Designs)foreach(bool raid in new[]{false,true}){
            Start(hull,raid,hull==24?12:4);
            for(int i=0;i<Instruments.Tabs.Length;i++)Sample((raid?"raid":"free")+hull,i,toast:Launch.Toast);
        }
        Start(5);ui.Press("course");Need(S.nav!=0,"pilot");Sample("pilot");Sample("pilot",1);
        ui.Press("course");ui.Press("mine");Need(g.Notice!="","denied mine");Sample("denied",toast:g.Notice);
        ui.Press("gun");Need(ui.View().sightNote!="","no rival at battery");Sample("parked");Sample("parked",3);
        Start(10,true);ui.Press("gun");Need(H.room==Room.Gun,"battery");Sample("battery");Sample("battery",3);
        ui.Press("look:2");Need(H.room==Room.Lookout,"lookout");Sample("lookout");Sample("lookout",3);
        foreach(int i in new[]{-1,1}){
            Sample("watch-x"+i,trim:new Vector2(i,0));Sample("watch-y"+i,trim:new Vector2(0,i));
        }
        Start(5);var enemy=W.Launch(102,"Broadside",10);enemy.p=S.At(170,0,0);enemy.f=S.f;
        ui.Press("target:"+enemy.id);ui.Press("gun:1");Need(ui.View().sightNote=="","valid gun lock");
        Sample("gun-ready");Sample("gun-range",trim:new Vector2(0,.11f));
        foreach(int i in new[]{-1,1}){
            Sample("gun-x"+i,trim:new Vector2(i,0));Sample("gun-y"+i,trim:new Vector2(0,i));
        }
        // The raid lookout above is outside watch range. Keep it, and also test
        // the four live trim extremes at a lock the simulation will accept.
        enemy.p=S.At(80,0,0);ui.Press("look:2");
        Need(H.room==Room.Lookout&&ui.View().sightNote==""&&ui.View().sightWarning=="","live lookout");
        foreach(int i in new[]{-1,1}){
            Sample("near-watch-x"+i,trim:new Vector2(i,0));Sample("near-watch-y"+i,trim:new Vector2(0,i));
        }
        Start(24);ui.Press("dock");Need(S.docked,"dock");Sample("docked",6);
        ui.Press("market");Need(H.room==Room.Market,"market");Sample("stalls");
        foreach(int i in new[]{0,1,2}){
            H.x=(i-1)*7;H.z=3;Need(World.Vendor(H)==i,"booth");Sample("booth"+i,6);
        }
        Start(5);var n=W.nodes[0];n.p=S.At(0,0,46);ui.Press("target:"+n.id);ui.Press("mine");Tick(45);
        Need(H.mine==n.id&&ui.View().fraction>0,"mine");Sample("mining");Sample("mining",6);
        Tick(n.duration*30);Need(ui.View().spent,"spent");Sample("spent");Sample("spent",1);
    }
    static void Emergencies(){
        Start(10);W.automated=false;W.Hit(S,Area.Hull,18);W.Hit(S,Area.Bow,12);
        W.Hit(S,Area.Stern,12);W.Hit(S,Area.Keel,12);
        Need(ui.View().leaks==4,"four leaks");Sample("leaks",toast:Launch.Toast);Sample("leaks",4);
        ui.Press("repair");Need(H.walk!=0,"repair walk");Sample("routing",4);
        for(int i=0;i<150&&H.job==0;i++)g.Tick();
        Need(H.job!=0&&ui.View().activity!="","tool");Sample("deploy");Sample("deploy",4);
        Tick(95);Need(H.job==0&&ui.View().activity!="","repair drone");Sample("nanites");Sample("nanites",4);
        ui.Press("helm");Sample("nanite-helm");
        W.Hit(S,Area.Drive,40);Need(S.mode==Mode.Drifting,"disabled");Sample("disabled");Sample("disabled",4);
        W.Hit(S,Area.Hull,120);Need(S.Lost(),"split");Sample("wreck");Sample("wreck",4);Sample("wreck",5);
        Tick(155);Need(S.wreck<25,"relaunch available");Sample("rescue");Sample("rescue",1);
        Start(24);W.automated=false;ui.Press("belly");Tick(710);
        Need(H.Outside()&&H.tank<8,"low suit");Sample("eva");Sample("eva",4);
        Tick(490);Need(H.hp<=0,"medbay");Sample("medbay");Sample("medbay",2);
        Start(5);var other=W.Launch(101,"Defender",24);other.p=S.At(45,0,3);other.f=S.f;
        W.Hit(other,Area.Drive,45,S.id);ui.Press("target:"+other.id);Need(W.CanBoard(S,other),"board range");Sample("in-range",5);
        ui.Press("board");Need(H.aboard==other.id&&ui.View().duel!="","boarding");Sample("boarding");Sample("boarding",5);Sample("boarding",2);
        Need(W.Act(101,new Order{op="yield"}),"surrender");Sample("terms");Sample("terms",5);
        Start(10);other=W.Launch(101,"Raider",2);other.p=S.At(40,0,0);other.f=S.f;
        W.Hit(S,Area.Drive,45,other.id);Need(W.Act(101,new Order{op="board",n=S.id}),"repel boarder");
        Need(ui.View().defending,"defend helm");Sample("defend");Sample("defend",5);
        Start(2);W.automated=false;W.Hit(S,Area.Bow,1);S.air=.01f;Tick(1);
        Need(S.mode==Mode.Suffocated,"air loss");Sample("suffocation");Sample("suffocation",4);
    }
    static void Bearings(){
        // Same live ore lock under alternate valid orbit angles. Include a real
        // launch hint and four breach events so both overlay rails are occupied.
        Start(24);W.automated=false;
        foreach(var area in new[]{Area.Bow,Area.Stern,Area.Hull,Area.Keel})W.Hit(S,area,3);
        foreach(int pitch in new[]{-45,0,30,65})foreach(int yaw in Enumerable.Range(-6,12).Select(k=>30*k))
            Sample($"orbit/{yaw}/{pitch}",yaw:yaw,pitch:pitch,toast:Launch.Toast);
        Sample("focus",focus:true,toast:Launch.Toast);
        Sample("trim-course",yaw:90,pitch:-45,trim:new Vector2(0,.26f));
        Sample("trim-chart",yaw:90,pitch:0,trim:new Vector2(0,-1));
        Start(2,true);
        foreach(int yaw in new[]{-120,-80,-50,0,50,80,120}){
            Sample("raid-orbit/"+yaw,yaw:yaw,toast:Launch.Toast);
            Sample("raid-trim/"+yaw,yaw:yaw,trim:new Vector2(.6f,.8f));
        }
    }
    static void Cabin(){
        // Switching decks hides the defender; a pressure alarm belongs to
        // the occupied cabin, not the home hull on the fixed HUD card.
        Start(5);var other=W.Launch(101,"Defender",24);other.p=S.At(45,0,3);other.f=S.f;
        W.Hit(other,Area.Drive,45,S.id);ui.Press("target:"+other.id);ui.Press("board");
        ui.Press("cabin");Need(H.aboard==other.id&&H.room==Room.Cabin,"enemy cabin");
        other.pressure=28;Sample("cabin-low");Sample("cabin-low",5);
        other.pressure=28.01f;Sample("cabin-clear",5);
        ui.Press("deck");Need(H.room==Room.Boarding,"return to enemy deck");Sample("boarding-return");
    }
    static void FiringLimit(){
        Start(5);var enemy=W.Launch(102,"Broadside",10);enemy.p=S.At(170,0,0);enemy.f=S.f;
        ui.Press("target:"+enemy.id);ui.Press("gun:1");
        // Controlled saturation without changing the station clock or ticking
        // any projectile. A second gunner fills the final slot before we fire.
        var fresh=W.Enlist(443,"Relief",S.id);
        Need(fresh!=null&&W.Act(fresh.id,new Order{op="room",n=(int)Room.Gun,m=3}),"reserve gunner");
        for(int n=1;n<World.ShotCap;n++)W.shots.Add(new Bolt{id=1000+n,owner=enemy.id,target=S.id,p=enemy.p,life=1});
        Need(W.shots.Count==95&&ui.View().sightWarning=="","one shot left");Sample("last-shot");
        Need(W.Act(fresh.id,new Order{op="fire",n=enemy.id,k=0,m=1})&&W.shots.Count==96,"full shot pool");
        Need(ui.View().sightWarning=="Fire limit"&&W.PostDelay(S,H)==0,"cap warning on ready post");
        Sample("fire-limit");ui.Press("primary");Need(W.shots.Count==96&&W.PostDelay(S,H)==0,"shot cap refusal");
        Sample("fire-limit-denied",toast:g.Notice);
        W.shots.RemoveAt(0);ui.Press("primary");
        Need(W.shots.Count==96&&W.PostDelay(S,H)>0&&ui.View().sightWarning=="Reloading","cooldown after slot freed");Sample("reload");
    }
    // Real CanvasHud mouse phases with the same button centre before and after
    // target loss. The managed boundary records dispatch, not native pixels.
    static void HeldTrigger(){
        int held=0,retried=0;
        foreach(int hull in Flight.Designs)foreach(bool tray in new[]{false,true})foreach(var size in new[]{(800,600),(1920,1080)}){
            Start(hull);var a=W.Launch(102,"East",5);var b=W.Launch(103,"West",5);
            a.p=S.At(110,0,0);b.p=S.At(-110,0,0);a.f=b.f=S.f;
            ui.Press("target:"+a.id);ui.Press("tab:3");
            var f=new Flight{Session=g,Info=ui.View()};
            Screen.width=size.Item1;Screen.height=size.Item2;
            using var hud=new CanvasHud(f);
            Vector2 Centre(){
                f.Info=ui.View();f.Stage=new OrbitalStage(f.Lens,g,f.Info,-88,30,false);
                GUI.Begin(0);hud.Paint();
                return GUI.Ops.Single(x=>x.Kind=="button"&&x.Full&&x.Scroll==tray&&x.Text==(tray?"Storm lance":"Space   Storm lance")).Raw.centre;
            }
            void Down(Vector2 at){
                GUI.Begin(0);Event.current.type=EventType.MouseDown;Event.current.mousePosition=at;hud.Paint();
                Need(GUI.Pressed.Count==0,"action on down");
            }
            var original=Centre();Need(f.Info.locked==a.id,"wrong original");Down(original);
            W.Hit(a,Area.Hull,200,S.id);var fresh=Centre();
            Need(a.Lost()&&f.Info.locked==b.id&&original.x==fresh.x&&original.y==fresh.y,"new lock not at old centre");
            GUI.Begin(0,original);hud.Paint();if(GUI.Pressed.Count==0)held++;
            Down(fresh);Tick(3);Centre();GUI.Begin(0,fresh);hud.Paint();
            ui.Press(GUI.Pressed.Single());
            if(W.shots.Count(s=>s.owner==S.id&&s.target==b.id&&s.kind==4)==1&&S.special>0)retried++;
        }
        Console.WriteLine($"CanvasHud: stale cancelled {held}/16, fresh lance {retried}/16");
        Need(held==16&&retried==16,"held or fresh trigger");
    }
    public static void Run(){HeldTrigger();Common();Emergencies();Bearings();Cabin();FiringLimit();}
}
