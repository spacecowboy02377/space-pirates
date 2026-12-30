using System;
using System.Linq;
using Solar;

static partial class Reach {
    // Start at the two regular launch positions. No pre-positioned bolt, ship or crew.
    // Only gun slot, lock, lead trim and (for the keel) helm descent are commanded.
    static void Broadside(int design, int side, Area zone, bool wing, bool bot, int keelEnd=0) {
        var w=new World();
        var first=w.Launch(1,"Sun",design,3); var other=w.Launch(2,"Moon",design,3);
        w.Populate(false);
        var target=side<0 ? first : other; var shooter=side<0 ? other : first;
        var h=w.Captain(target.id); var gunner=w.Captain(shooter.id);
        if (!bot) Act(w,h,"assist");
        if (zone==Area.Keel) {
            int descent=keelEnd==0?3:20;
            for (int i=0;i<descent;i++) {
                Need(w.Act(gunner.id,new Order {op="move",y=-1}),"descent refused"); Step(w,10);
            }
            Act(w,gunner,"move");
        }
        bool aft=zone==Area.AftSail || zone==Area.Stern || zone==Area.Drive || keelEnd<0;
        int slot=(aft?6:0)+(side<0?1:0);
        Act(w,gunner,"room",(int)Room.Gun,slot);
        var shot=new Order {op="fire",n=target.id,m=(int)(wing?Area.Hull:zone),k=3};
        V goal=default;
        if (wing || zone==Area.Stern || zone==Area.Bow || keelEnd!=0) {
            goal=keelEnd!=0?new V(0,-4,aft?-19.25f:16.75f):
                wing?Wing((aft?"Aft":"Fore")+(side<0?"Port":"Starboard")):new V(0,1,aft?-20:20);
            var p=World.Muzzle(design,slot); var muzzle=shooter.At(p.x,p.y,p.z);
            var aim=World.Aim(target,shot.m)-muzzle; var ray=target.At(goal.x,goal.y,goal.z)-muzzle;
            var up=shooter.Up(); var across=V.Cross(up,aim).Unit(); var forward=V.Cross(across,up);
            var trim=(ray*(V.Dot(aim,forward)/V.Dot(ray,forward))-aim)/(.22f*aim.Length());
            shot.x=V.Dot(trim,across); shot.y=V.Dot(trim,up);
            Need(Math.Abs(shot.x)<=1 && Math.Abs(shot.y)<=1,"trim outside controls");
        }
        Need(w.Act(gunner.id,shot) && w.shots.Count==1,"gunnery command rejected");
        Until(w,()=>w.shots.Count==0,50,"bolt failed to resolve");
        var b=w.holes.SingleOrDefault();
        Need(b!=null && b.ship==target.id && b.zone==zone,$"expected {zone}, hit {b?.zone} at {Pos(b?.at??default)}");
        if (wing) Need(b.at.y<0 && b.at.x*side>4 && V.Distance(b.at,goal)<1.5f,"wrong lower wing: "+Pos(b.at));
        if (keelEnd!=0) Need(b.at.z*keelEnd>16,"keel contact within walk bounds: "+Pos(b.at));
        if (zone<=Area.Stern) Need(b.at.x*side>0 && (zone==Area.Hull || Math.Abs(b.at.z)>18),"wrong hull side or not at end: "+Pos(b.at));
        var site=new Site(design,"live round",zone,b.at); CheckSocket(site,b);
        RoomOrder(w,gunner,site.Exterior); Denied(w,gunner,b); RoomOrder(w,gunner,Room.Cabin);
        if (site.Shell && zone!=Area.Keel) Complete(w,target,b,Room.Cabin,bot,false);
        Complete(w,target,b,site.Exterior,bot,false);
        if (!bot && (wing || (design==2 && keelEnd!=0 && side<0))) {
            var e=Service(b.at,site.Exterior);
            Console.WriteLine($"  {design:00} {zone} hit {Pos(b.at)} -> {site.Exterior} XZ ({e.x:F3},{e.z:F3})");
        }
        Need(w.Leaks(shooter)==0 && shooter.air==100 && shooter.hull==100,"repair affected another ship");
    }
    static void LiveFire() {
        int count=0, wings=0, ends=0;
        foreach (int design in Designs) foreach (int side in new[]{-1,1}) foreach (bool bot in new[]{false,true}) {
            foreach (Area zone in Enum.GetValues<Area>()) {
                void Shot(bool wing) {
                    try { Broadside(design,side,zone,wing,bot); count++; if (wing) wings++; }
                    catch (Exception e) { throw new Exception($"{design:00} side={side} {zone} lower={wing} bot={bot}",e); }
                }
                Shot(false);
                if (design==2 && zone>=Area.ForeSail) Shot(true);
                if (zone==Area.Keel) foreach (int end in new[]{-1,1}) {
                    try { Broadside(design,side,zone,false,bot,end); count++; ends++; }
                    catch (Exception e) { throw new Exception($"{design:00} side={side} keel end={end} bot={bot}",e); }
                }
            }
        }
        Console.WriteLine($"PASS {count} live impacts, {wings} lower wing, {ends} beyond keel walk bounds: both sides, all 7 zones, human and watch restoration");
    }
}
