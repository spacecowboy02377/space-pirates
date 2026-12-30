using Solar;
using static Assure;

static partial class Replay {
    // Play the normal opening: disable the rival with the skipper's lance, then
    // actually cross the gap. Human seats prevent a watch from killing the test subjects.
    static void Duel(bool fresh,bool sidearm) {
        using var r=new Match(); var a=r.Captain;var gunner=r.Join();var mate=r.Join();
        r.Join(false,aboard:r.Enemy.id);r.Join(false,aboard:r.Enemy.id);
        r.Press(r.Rival,"deck");
        r.Arm(a,"helm",0);r.Press(a,"area:"+(int)Area.Drive);
        r.Arm(gunner,"gun:0",1);r.Tick(3);
        r.Open(a,4);int start=r.Open(gunner,1);
        r.Press(gunner,"deck");r.Arm(mate,"gun:0",2);r.Tick(15);
        var p=fresh?mate:gunner;
        Need(r.Actor(p).rank==1 && r.W.CanBoard(r.S,r.Enemy),"no officer boarding window: "+r.Enemy.mode);
        string label="duel/"+(fresh?"reliever":"shooter")+"-"+(sidearm?"pistol":"blade");
        if(fresh) r.Read(label+"/seat",p,start,"reload",Cadence[1]-15,kind:2);
        r.Press(p,"board");r.Tick(3);r.Press(p,"tab:5");r.Press(p,"pick:"+r.Rival.G.Id);
        Need(r.Actor(p).aboard==r.Enemy.id && p.Panel.View().foe==r.Rival.G.Id,"no duel with captain");
        int target=r.Rival.G.Id;
        void Strike(string step,bool free) {
            var result=r.Read(label+"/"+step,p,start,free?"ready":"reload",free?0:Cadence[1]-(r.W.frame-start),sidearm?"secondary":"primary",free?"hit":"deny",victim:target);
            if(result.hp>0)Need(result.orders.Contains("strike"),"damage without strike");
        }
        Strike("landing",fresh);
        if(fresh)return;
        r.Read(label+"/same-frame",p,start,"reload",Cadence[1]-18);
        int seen=((Cadence[1]+2)/3)*3;
        r.Tick(start+seen-r.W.frame);
        Need(r.Actor(p).aboard==r.Enemy.id && r.Actor(r.Rival).hp>0,"duel interrupted");
        Strike("open",true);
    }

    static void Dock() {
        using var r=new Match();var a=r.Captain;var b=r.Join();
        r.Arm(a,"gun:0",1);int start=r.Open(a,1);r.Press(a,"helm");
        r.Arm(b,"gun:0",2);r.Tick(3);
        Need(V.Distance(r.S.p,Orbit.Port())<=99,"not in port range");
        r.Read("port/before",b,start,"reload",Cadence[1]-3,kind:2);
        r.Press(a,"dock");
        Need(!r.S.docked && r.S.ammo==69 && r.S.combat>0,"mid-reload combat dock bypass");
        r.Read("port/lock",a,start,"ready",kind:4);
        r.Tick(3);r.Read("port/after-refusal",b,start,"reload",Cadence[1]-6,kind:2);
        // No time jump or combat reset; service only after a normal port lock expires.
        while(r.S.combat>0 && r.W.frame-start<1020)r.Tick(1);
        r.Press(a,"dock");Need(r.S.docked && r.S.ammo==70,"no actual port service");
        r.Tick(3);r.Read("port/service",b,start,"blocked",0,"primary","safe",2);
        r.Read("port/docked-notice",b,start,"blocked",kind:2);
        r.Tick(3);Need(b.G.Self.room==Room.Market,"Market button did not go ashore");
        r.Press(a,"dock");r.Tick(3);
        Need(!r.S.docked && r.S.ammo==70,"cast-off failed");
        r.Arm(b,"gun:0",2);r.Tick(3);
        r.Read("port/depart",b,start,"ready",0,"primary","shot",2);
    }
    static void ServiceWhileStale() {
        // Docking while a missile physically reloads is forbidden. A remote gunner can
        // still be looking at that cycle when the real port service reaches them.
        using var r=new Match();var a=r.Captain;var b=r.Join();
        r.Arm(b,"gun:0",1);r.Tick(3);int start=r.Open(b,1);
        r.Tick(3);r.Read("hold/cycling",b,start,"reload",Cadence[1]-3,kind:1);
        r.Hold(b);
        while(r.S.combat>0 && r.W.frame-start<1020)r.Tick(1);
        r.Press(a,"dock");r.Tick(3);
        Need(r.S.docked && r.S.ammo==70 && !b.G.Vessel.docked && b.G.State.frame==start+3,"service/hold precondition");
        r.Read("hold/still-at-sea",b,start,"observe");
        r.Release(b);
        Need(b.G.Vessel.docked && b.G.Vessel.ammo==70,"service not delivered");
        r.Read("hold/docked",b,start,"blocked",kind:1);
        r.Press(a,"dock");r.Tick(3);r.Arm(b,"gun:0",2);r.Tick(3);
        r.Read("hold/clear",b,start,"ready",0,"primary","shot",2);
    }
    static Display Challenge(Match r) {
        var b=r.Join();
        r.Press(b,"deck");r.Press(b,"mutiny");r.Tick(3);r.Press(b,"tab:5");r.Press(b,"pick:"+r.Host.Id);
        Need(r.Actor(b).rebel && b.Panel.View().foe==r.Host.Id,"no target for port test");
        return b;
    }
    static int SidearmControl() {
        using var r=new Match();var b=Challenge(r);
        Need(r.Attempt(b,"secondary",r.Host.Id).hp>0,"missing first sidearm hit");
        for(int age=1;age<=60;age++) {
            r.Tick(1);
            if(r.Attempt(b,"secondary",r.Host.Id).hp>0)return age;
        }
        throw new Exception("no repeat sidearm hit");
    }
    static void PortDuel() {
        using var r=new Match();var a=r.Captain;var b=Challenge(r);
        int start=r.W.frame;
        var hit=r.Read("harbour/duel",b,start,"ready",0,"secondary","hit",victim:r.Host.Id);
        Need(hit.hp>0,"officer failed to hit captain");
        r.Tick(3);r.Read("harbour/cycling",b,start,"reload",Cadence[6]-3);
        r.Press(a,"dock");
        Need(!r.S.docked && r.S.combat>0,"unexpected mid-duel service");
        r.Read("harbour/captain",a,start,"ready");
        r.Tick(3);r.Read("harbour/operator",b,start,"reload",Cadence[6]-6,"secondary","deny",victim:r.Host.Id);
        r.Tick(((Cadence[6]+2)/3)*3-6);
        r.Read("harbour/resume",b,start,"ready",0,"secondary","hit",victim:r.Host.Id);
    }
    static void Contexts() {
        Duel(false,false);Duel(false,true);Duel(true,false);Duel(true,true);Dock();PortDuel();ServiceWhileStale();
    }
}
