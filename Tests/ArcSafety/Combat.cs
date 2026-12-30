using System;
using System.Linq;
using Solar;

static partial class ArcSafety {
    static bool Act(World w,int id,string op,Ship target=null)=>w.Act(id,new Order{op=op,n=target?.id??0,m=(int)Area.Hull});
    static void Tick(World w,int count){for(int i=0;i<count;i++)w.Step();}
    static void Spot(){
        var w=new World();var s=w.Launch(1,"Spotter",2);var t=w.Launch(2,"Rival",5);
        t.p=s.At(70,0,0);
        Check(Act(w,1,"dock")&&Act(w,1,"dock")&&s.protection==6,"cast off with grace");
        Seat(w,1,Room.Lookout);
        t.protection=1;
        Check(!Act(w,1,"spot",t)&&s.combat==0&&s.protection==6&&t.spot==0,"rejected mark changed combat state");
        t.protection=0;
        Check(Act(w,1,"spot",t)&&t.spot==14&&t.combat==0&&s.combat==32&&s.protection==0,"successful mark must commit only the spotter");
        Tick(w,30);
        Check(Act(w,1,"spot",t)&&s.combat==32&&t.spot==14,"repeat mark must renew the lock");
        Seat(w,1,Room.Helm);
        Check(!Act(w,1,"dock"),"spotter docked immediately");
        Tick(w,33*30);
        Check(Act(w,1,"dock"),"spotter cannot dock after lock expires");
    }
    static void Fleet(){
        var w=new World();var f=w.Launch(1,"Flag",2);var e=w.Launch(-100,"Escort",10,4,true);var t=w.Launch(2,"Rival",5);
        e.leader=f.id;e.p=f.At(38,0,0);t.p=e.At(130,0,0);
        for(int i=10;w.people.Any(h=>h.ship==f.id&&h.bot);i++){
            if(w.Enlist(i,"Sailor",f.id)==null)throw new Exception("crew change");
        }
        Check(Act(w,1,"dock")&&Act(w,1,"dock"),"flag cast off");
        w.Populate(false);e.ammo=0;
        Check(Act(w,1,"focus",t)&&f.combat==0&&f.protection==6,"selection cost grace");
        Tick(w,6);
        Check(e.focus==t.id&&w.shots.Count==0&&f.combat==0&&f.protection>5,"dry escort locked commander");
        e.ammo=1;Tick(w,6);
        Check(w.shots.Single().owner==e.id&&e.ammo==0&&f.ammo==70&&f.combat>31&&f.protection==0,"directed escort volley did not commit flagship");
        Check(Act(w,1,"focus",t)&&f.focus==0&&!Act(w,1,"dock"),"hold fire cleared combat lock");
        Tick(w,33*30);
        Check(Act(w,1,"dock"),"flagship cannot dock after lock expires");
    }
    static void Independent(){
        // Two captains can independently select the same target. A human skipper
        // doesn't inherit the flagship's focus, even when their own crew are bots.
        foreach(bool manual in new[]{false,true}){
            var w=new World();var f=w.Launch(1,"Flag",2);var e=w.Launch(2,"Escort",5);var t=w.Launch(3,"Rival",10);
            e.leader=f.id;e.p=f.At(38,0,0);t.p=e.At(130,0,0);f.ammo=0;
            Check(Act(w,1,"focus",t)&&Act(w,2,"focus",t),"parallel focus selections");
            if(manual){Seat(w,2,Room.Gun,1);Check(Act(w,2,"fire",t),"manual shot");}
            else {w.Populate(false);Tick(w,6);}
            Check(w.shots.Single().owner==e.id&&f.combat==0&&Act(w,1,"dock"),"independent escort locked flagship");
        }
    }
}
