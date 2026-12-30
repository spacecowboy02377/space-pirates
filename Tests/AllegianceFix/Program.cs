using System;
using Solar;

static class AllegianceFix {
    static void Check(bool ok,string why) {
        if(!ok)throw new InvalidOperationException(why);
    }
    // Red owns Copper, Grey owns Blue. Copper (not the flagship) takes Grey
    // while Blue attacks Red, Copper attacks Blue, and Green also attacks Red.
    static void Takeover(string terms,bool full) {
        var w=new World();
        Ship Launch(int id,string name,float x,float z) {
            var ship=w.Launch(id,name,2,3);
            ship.p=Orbit.Port()+new V(x,0,z);
            return ship;
        }
        void Act(int id,string op,int n=0,int m=0,bool deny=false) {
            bool ok=w.Act(id,new Order{op=op,n=n,m=m});
            Check(ok!=deny,$"frame {w.frame}: #{id} {op}({n},{m}) returned {ok}");
        }
        void Tick(int frames) { while(frames-->0)w.Step(); }
        void Escort(Ship flag,Ship target) {
            int captain=w.Captain(flag.id).id,other=w.Captain(target.id).id;
            w.Hit(target,Area.Drive,42,flag.id);
            Act(captain,"board",target.id); Act(other,"yield");
            Act(captain,"accept",target.id); Act(captain,"appoint",target.id,other);
        }
        void Home(Hand h,Ship ship,int rank) {
            Check(h.ship==ship.id && h.aboard==0 && h.rank==rank && h.hp>0 && !h.exiled &&
                  h.room==(rank==2?Room.Helm:Room.Cabin) && h.x==0 && h.z==(rank==2?-10:0),
                  $"#{h.id} expected home #{ship.id} rank {rank}, got ship={h.ship} aboard={h.aboard} room={h.room} rank={h.rank}");
        }
        var red=Launch(1,"Red",0,0); var copper=Launch(2,"Copper",-30,0);
        var grey=Launch(3,"Grey",0,-30); var blue=Launch(4,"Blue",0,30); var green=Launch(5,"Green",30,0);
        Escort(red,copper); Escort(grey,blue);
        var mate=w.Enlist(6,"Copper mate",copper.id); var rival=w.Enlist(7,"Green mate",green.id);
        var engineer=w.Enlist(8,"Red engineer",red.id); var skipper=w.Captain(blue.id);
        w.Enlist(9,"Blue engineer",blue.id);
        if(full)for(int id=10;id<17;id++)Check(w.Launch(id,"Spare",5)!=null,"fleet fill");

        var redDrive=w.Hit(red,Area.Drive,42,blue.id);
        Act(4,"board",red.id); Act(4,"room",(int)Room.Cabin);
        Act(7,"board",red.id); Act(7,"room",(int)Room.Cabin);
        var blueDrive=w.Hit(blue,Area.Drive,42,copper.id);
        Act(6,"board",blue.id);
        Act(8,"room",(int)Room.Deck); Act(8,"patch",redDrive.id);
        Act(9,"room",(int)Room.Deck); Act(9,"patch",blueDrive.id);
        Tick(630); Act(8,"room",(int)Room.Cabin); Act(9,"room",(int)Room.Cabin);
        Check(red.mode==Mode.Sailing && blue.mode==Mode.Sailing && skipper.aboard==red.id &&
              mate.aboard==blue.id && rival.aboard==red.id && w.Opposed(skipper,mate),"missing hostile parties");
        w.Hit(grey,Area.Drive,42,copper.id);
        Act(2,"board",grey.id); Act(5,"board",grey.id); Act(3,"yield");
        Act(8,"strike",4); float hp=skipper.hp;
        Check(w.Act(4,new Order{op="move",z=1}) && w.Act(6,new Order{op="move",x=1}),"away input");
        Act(2,terms,grey.id);

        Check(blue.leader==red.id && grey.grantor==copper.id && !w.Opposed(skipper,mate),"wrong inherited fleet");
        Check(skipper.aboard==0 && mate.aboard==0,
              $"allied parties still away: Blue captain aboard #{skipper.aboard}, Copper officer aboard #{mate.aboard}");
        Home(skipper,blue,2); Home(mate,copper,1); Home(w.Player(5),green,2);
        Check(skipper.hp==hp && skipper.axes.Length()==0 && mate.axes.Length()==0,"recall healed or carried away input");
        Act(4,"return",deny:true); Act(6,"brake",deny:true); Act(4,"brake",deny:true);
        Act(3,"command",blue.id,deny:true); Act(2,"command",blue.id,deny:true);
        Act(1,"command",blue.id); Act(4,"brake");
        Check(rival.aboard==red.id && rival.room==Room.Cabin && w.Opposed(rival,engineer),"third party recalled");
        Act(7,"strike",8); Check(engineer.hp<engineer.MaxHealth(),"third party disarmed");
        if(terms=="execute") {
            Check(w.Player(3).exiled && grey.rescueHull==full,"wrong rescue reservation");
            Tick(246); var rescue=w.Find(w.Player(3).ship);
            Check(rescue!=grey && rescue.leader==0 && (w.Find(grey.id)==null)==full,"wrong rescue hull");
            Home(w.Player(3),rescue,2); Act(3,"brake");
        }else Home(w.Player(3),copper,0);
        Tick(990);
        Act(4,"dock"); Act(1,"dock",deny:true); Act(5,"dock",deny:true);
        Act(7,"return"); Act(1,"dock"); Act(5,"dock");
    }
    static int Main() {
        int failures=0;
        foreach(var (terms,full) in new[]{("accept",false),("execute",false),("execute",true)}) {
            string name=$"{terms} / {(full?"full fleet":"free hull")}";
            try { Takeover(terms,full); Console.WriteLine("PASS "+name); }
            catch(Exception e){ failures++; Console.WriteLine($"FAIL {name}: {e.Message}"); }
        }
        return failures==0?0:1;
    }
}
