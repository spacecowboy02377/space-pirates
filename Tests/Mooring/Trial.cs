using System.Text;
using Solar;
using static Deck;

static partial class Trial {
    static readonly (string side,V axis)[] Faces = {
        ("east",new V(1,0,0)),("west",new V(-1,0,0)),("high",new V(0,1,0)),
        ("low",new V(0,-1,0)),("north",new V(0,0,1)),("south",new V(0,0,-1))
    };
    static Deck At(int design,V offset) {
        var d=new Deck(design); var s=d.S;
        s.p=Orbit.Port()+offset;
        var aim=(Orbit.Port()-s.p).Plane(s.Up());
        s.f=aim.Length()<.01f?new V(1,0,0):aim.Unit();
        return d;
    }
    static void Boundary(int design) {
        foreach (var (side,axis) in Faces) {
            foreach (int radius in new[]{100,99}) {
                foreach (bool locked in new[]{false,true}) {
                    var d=At(design,axis*radius);
                    // The south axis loses one ULP when subtracting the float port centre.
                    // Correct tangentially by centimetres; never accept a tolerance as 'on'.
                    if (d.Range<radius && d.S.p.x==0) {
                        var r=d.S.p-Orbit.Port();
                        d.S.p.x=MathF.Sqrt(radius*radius-V.Dot(r,r));
                        Need(d.S.p.x<.06f,"excessive lateral correction");
                    }
                    Need(d.Range==radius, $"{side}: representability of {radius}m");
                    if (locked) {
                        d.Press("look:0"); d.Press("flare"); d.Press("helm");
                        Need(d.S.combat==32 && World.Helm(d.H,d.S),"flare not armed");
                    }
                    d.S.cargo=37; d.S.gold=21;
                    string state=locked?"Barred":radius==99?"Clear":"Approach";
                    d.Dock($"axis/{side}/{radius}/"+(locked?"locked":"free"), state,
                        locked?"combat":radius==99?"":"range", side is "east" or "low"?"primary":"dock");
                }
            }
            // One last representable decimal band where 99.25 m normally displays as 99 m.
            var rim=At(design,axis*99.25f);
            rim.Dock($"rounding/{side}","Approach","range");
        }
        var off=At(design,new V(0,0,99)); off.Press("gun:0"); off.Dock("station/gun","Standby","helm");
        var outside=At(design,new V(80,60,0));
        Need(outside.Range==100,"3D high-side distance"); outside.Dock("slant/80+60","Approach","range");
        // O works independently of the current chart target. Space must not hijack it.
        At(design,new V(99,0,0)).Dock("ore-lock/on","Clear",ore:true);
        At(design,new V(100,0,0)).Dock("ore-lock/outside","Approach","range",ore:true);
        var hot=At(design,new V(145,0,0)); hot.Move(0,1,36);
        hot.Press("dock"); hot.Press("market");
        string different=hot.Game.Notice;
        Need(different.Contains("market"),"still at sea");
        while (hot.Range>99 && hot.W.frame<180) hot.Tick();
        Need(hot.Game.Notice==different,"clearance wrongly dismissed a later refusal");
        hot.Press("look:0"); hot.Press("flare"); hot.Press("helm");
        Need(hot.Range<=99 && hot.S.combat>0 && hot.S.v.Length()>8,"underway combat case");
        hot.Dock("ore-lock/hot-moving","Barred","combat",ore:true);
        foreach (int sign in new[]{-1,1}) {
            var d=At(design,new V(145*sign,0,0));
            d.S.gold=9;
            // Manual W, no pilot. A failed O must not brake or consume the inbound order.
            d.Move(0,1,36);
            while (d.Range>102 && d.W.frame<180) d.Tick();
            Need(d.Range>99 && d.Range<=102 && d.S.v.Length()>8,"manual approach");
            d.Dock($"moving/{sign}/out","Approach","range");
            while (d.Range>99 && d.W.frame<180) d.Tick();
            Need(d.Range<=99 && d.S.v.Length()>8 && d.S.nav==0,"first in-range tick");
            d.Dock($"moving/{sign}/in","Clear");
        }
    }
    static void Holds(int design) {
        foreach (var (name,iron,gold) in new[]{("empty",0,0),("negative",-43,3),("cancel",-15,15),
                  ("sum-wrap",int.MaxValue,1),("wallet-wrap",0,int.MaxValue)}) {
            var d=At(design,new V(99,0,0));
            d.S.cargo=iron; d.S.gold=gold; d.S.ammo=3;
            d.Dock("hold/"+name,"Clear",corrupt:name!="empty");
        }
        var valid=At(design,new V(-99,0,0));
        valid.W.Enlist(2,"Mate",valid.S.id); valid.S.gold=int.MaxValue;
        valid.Dock("hold/large-but-splittable","Clear");
        var unsafeShare=At(design,new V(-99,0,0));
        var other=unsafeShare.W.Enlist(2,"Mate",unsafeShare.S.id);
        other.credits=int.MaxValue-175; other.contract=1; other.progress=1;
        unsafeShare.S.cargo=3;
        unsafeShare.Dock("hold/second-wallet-overflow","Clear",corrupt:true);
    }
    static void Capture(int design) {
        var d=At(design,new V(91,0,0)); var w=d.W; w.automated=false;
        var rival=w.Launch(2,"Pilot two",design,3); rival.p=Orbit.Port()+new V(45,0,0);
        var mate=w.Enlist(3,"Boarder",d.S.id); rival.cargo=17; rival.gold=4;
        w.Hit(rival,Area.Drive,43,d.S.id); d.Order(mate.id,"board",rival.id); d.Order(mate.id,"room",(int)Room.Cabin);
        d.Tick(33*30); Need(d.S.combat==0 && mate.aboard==rival.id,"human away past lock");
        d.Dock("capture/crew-away","Barred","away");
        d.Order(2,"yield"); d.Press("target:"+rival.id); d.Press("accept");
        Need(rival.mode==Mode.Prize && d.S.claims==1 && d.S.cargo==122 && d.S.gold==4 && d.S.combat==32,"real capture");
        d.Dock("capture/renewed","Barred","combat");
        while (d.S.combat>World.Dt && w.frame<2050) d.Tick();
        Need(d.S.combat>0 && d.S.combat<=World.Dt,"last locked tick");
        d.Dock("capture/last-lock","Barred","combat"); d.Tick();
        Need(d.S.combat==0 && d.Range<99,"first free tick");
        d.Dock("capture/first-clear","Clear");
    }
    static void Fleet(int design,int order) {
        // The former captain is accepted, demoted and reappointed to their own prize.
        var d=At(design,new V(-94,0,0)); var w=d.W; var ship=d.S;
        w.automated=false;
        var flag=w.Launch(2,"Flagship",5,3); flag.p=Orbit.Port()+new V(-49,0,0);
        w.Hit(ship,Area.Drive,43,flag.id); d.Order(2,"board",ship.id);
        if (order==-1) d.Dock("prize/inbound-boarder","Barred","board");
        d.Press("yield");
        if (order!=-1) d.Dock("prize/terms","Barred","board");
        d.Order(2,"accept",ship.id);
        Need(d.H.rank==0 && d.S==flag && ship.mode==Mode.Prize,"accepted enemy captain");
        d.Order(2,"appoint",ship.id,d.H.id); d.Order(2,"command",ship.id,0);
        d.Tick(33*30);
        Need(d.S==ship && d.H.rank==2 && !d.H.bot && !ship.ai && !ship.docked && ship.combat==0 && d.Range<=99,"commission");
        int target=order==-1?-1:flag.id;
        d.Order(2,"command",ship.id,target);
        Need(!d.Game.Input(new Order{op="move",z=1}) && ship.order==target,"live human order ignored");
        d.Dock("prize/"+order+"/human-order","Clear");
        Need(ship.docked,"human still controls docking");
        d.Press("market"); d.Move(0,1,12);
        Need(d.H.room==Room.Market && World.Vendor(d.H)==1,"helm order blocked walking");
        d.Record("prize/"+order+"/cast-off","fleet",new {target},()=>{
            d.Press("dock"); d.Game.Input(new Order{op="move",z=1}); d.Tick();
        });
    }
    static void Main() {
        Console.OutputEncoding=new UTF8Encoding(false);
        foreach (bool barred in new[]{false,true}) {
            var ring=Berth.Gate(barred).pos.Select(v=>v.magnitude).Where(r=>r<105).ToArray();
            Console.WriteLine(Codec.Print(new {kind="ring",barred,vertices=ring.Length,min=ring.Min(),max=ring.Max(),mean=ring.Average()}));
        }
        foreach (int design in new[]{2,5,10,24}) {
            Boundary(design); Holds(design); Capture(design); Fleet(design,-1); Fleet(design,1); Market(design);
        }
    }
}
