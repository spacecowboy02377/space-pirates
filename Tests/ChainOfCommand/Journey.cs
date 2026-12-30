using System;
using System.Linq;
using Solar;

sealed partial class Chain {
    void Market() {
        var crew = Crew;
        Require(Home.docked && crew.All(h => h.contract == 0), "factor visit outside fresh port call");
        foreach (var h in crew) Station(h, Room.Market);
        for (int i=0; i<4; i++) {
            foreach (var h in crew) Order(h, "move", x:i == 0 ? 0 : 1, z:i == 0 ? 1 : 0);
            Tick(12);
        }
        foreach (var h in crew) {
            Require(World.Vendor(h)==2, "missed factor");
            Order(h, "quest", 1);
            Order(h, "move", x:-1); // still walking ashore when the captain casts off
        }
        Tick(3);
        Order(crew.Last(), "dock", allow:false);
        ui.Press("dock"); Tick(6);
        Require(!Home.docked && World.Helm(Cap, Home) && Cap.x == 0 && Cap.z == -10 && Home.throttle == 0 &&
                crew.All(h => h.contract==1 && h.progress==0 && World.Vendor(h)==-1) &&
                crew.Skip(1).All(h => h.room==Room.Cabin && h.x==0 && h.z==0), "forced return left an absent, walking or steering customer");
        Order(crew.Last(), "buy", 5, allow:false);
        Ranks(crew.Length);
    }

    void RaidingLoss(int loss, Hand officer) {
        Order(Cap, "board", rival.id);
        if (loss == 1) {
            Order(officer, "board", rival.id);
            Hit(foe, officer);
            Order(officer, "return");
            Tick(24);
        }
        for (int i=0; Cap.hp>0 && i<6; i++) {
            if (i!=0) Tick(24);
            if (i<2) Hit(Cap, foe);
            Hit(foe, Cap);
        }
        Require(foe.kills == loss && Cap.hp == 0 && Cap.aboard == 0 && Cap.respawn == 11 && Cap.rank == 2 &&
                Home.mode == Mode.Sailing && rival.mode == Mode.Drifting && Crew.All(h => h.aboard==0), "failed raid erroneously ended command");
        Ranks(3);
        foreach (var h in Crew) NoCommand(h);
        Require(Crew.All(h => h.credits == 250) && !ui.View().canPilot, "premature wages or steering");
        Note($"failed crossing {loss}; crew HP={string.Join('/', Crew.Select(h=>h.hp.ToString("F1")))}; navigation, brake, dock and watch command barred");
    }

    void Fire(Hand h, Ship target, int pair, int kind) {
        var s=W.Find(h.ship);
        int side=V.Dot(target.p - s.p, s.Right())>0 ? 1 : 0;
        Station(h, Room.Gun, pair*2+side);
        int ammo=s.ammo;
        Order(h,"fire",target.id,(int)Area.Hull,kind);
        Require(s.ammo == ammo-1 && W.shots.Last().owner == h.ship && W.shots.Last().target == target.id,
                "unattributed broadside");
    }

    float FailedRaid() {
        var first=Crew[1]; var second=Crew[2];
        Wait(() => Home.protection==0, 190, "port grace");
        Drive(Cap, rival);
        Fire(gunner, Home, 0, 0);
        Wait(() => W.shots.Count==0, 40, "rival cannon");
        var wound = W.holes.Single(b=>b.ship==Home.id);
        Require(wound.open && Home.hull==76 && W.Leaks(Home)==1, "expected real hull damage");
        RaidingLoss(1, first);
        float injury=first.hp;
        Require(Math.Abs(injury-110.4f)<.001f, "wounded officer did not keep the damage");
        int down=W.frame;
        Station(first, Room.Deck); Order(first, "patch", wound.id);
        Fire(second, rival, 0, 0);
        Wait(() => wound.worker==first.id, 100, "first officer routed to exterior");
        Require(wound.install==W.frame+90, "wrong installation time");
        Wait(() => wound.done>0 && second.delay==0, 160, "robot launch and second reload");
        Require(Cap.hp==0 && wound.done > W.frame && wound.worker==0 && first.job==0, "robot not autonomous during medbay");
        Station(first, Room.Cabin);
        Fire(second, rival, 0, 0);
        Wait(() => W.shots.Count==0, 45, "return fire");
        Require(rival.hull==52 && Cap.hp==0, $"officer's two cannon shots: rival hull={rival.hull}");
        Note($"officer robot due t={wound.done}; second officer scored two hull hits; rival hull={rival.hull}");
        Wait(() => Cap.hp>0, 340, "first return");
        Require(W.frame-down>=330 && W.frame-down<=331 && first.hp==injury && first.tank==first.TankSize(), "first recovery or shared healing");
        Note($"first return +{W.frame-down}t; officer tank refilled, still {first.hp:F1} HP");
        Regroup();
        RaidingLoss(2, first);
        down=W.frame;
        Fire(first, rival, 1, 1);
        Fire(second, rival, 0, 1);
        Wait(() => rival.Lost(), 60, "two officer missiles");
        Require(Cap.hp==0 && Home.claims==1 && Home.cargo==26 && Home.gold==0 && rival.mode==Mode.Split,
                "two officers did not earn one dry wreck while captain down");
        Wait(() => W.Leaks(Home)==0, 210, "unattended robot completion");
        Require(Home.hull==100 && !W.holes.Contains(wound) && Home.air<100 && Cap.hp==0 && first.hp==injury,
                "repair not completed during second medbay, or repair healed officer");
        Note($"second absence +{W.frame-down}t: split salvage={Home.cargo}, hull={Home.hull}, reserve={Home.air:F1}, wounded officer={first.hp:F1}");
        Wait(() => Cap.hp>0, 340, "second return");
        Require(W.frame-down>=330 && W.frame-down<=331 && foe.kills==2 && first.hp==injury && Cap.contract==1,
                "second return lost identity, contract or injury");
        Note($"second return +{W.frame-down}t; original captain, both officers still serving");
        Regroup();
        Order(Cap,"dock",allow:false);
        return injury;
    }

    void Leg(int size, float injury) {
        var crew=Crew;
        var cutter=crew.Last();
        var ore=W.nodes.Where(n=>!n.gold && n.cool<=0).OrderBy(n=>V.Distance(n.p,Home.p)).First();
        int cargo=Home.cargo;
        int[] before=crew.Select(h=>h.credits).ToArray();
        NoCommand(cutter);
        Order(Cap, "course", ore.id);
        Wait(() => Home.nav==0 && Home.v.Length()<7, 4500, "iron course");
        Order(cutter,"mine",ore.id);
        Wait(() => ore.cool>0, ore.duration*30 + 5, "iron extraction");
        Require(Home.cargo==cargo+ore.worth && crew.All(h=>h.progress==1 && h.mine==0), "one crew, one completed cut");
        Order(Cap,"course",-1);
        Wait(() => Home.nav==0 && Home.combat==0, 4500, "service approach");
        Require(V.Distance(Home.p,Orbit.Port())<99 && Crew[1].hp==injury && crew.Select(h=>h.credits).SequenceEqual(before),
                "premature healing, wages or wrong destination");
        Order(crew[1],"dock",allow:false);
        int hold=Home.cargo;
        Order(Cap,"dock");
        Require(Home.docked && Home.cargo==0 && Home.air==100 && Home.ammo==70 && Home.hull==100 &&
                crew.All(h=>h.hp==h.MaxHealth() && h.contract==0 && h.progress==0), "incomplete service");
        int[] pay=crew.Select((h,i)=>h.credits-before[i]).ToArray();
        Require(pay.Select((delta,i)=> delta==175+hold/size+(i<hold%size ? 1 : 0)).All(x=>x) && pay.Sum()==hold+175*size,
                "lost or duplicated pay after command recovered");
        Ranks(size);
        Note($"crew={size} recalled from market; cutter=#{cutter.id} {Instruments.Ranks[cutter.rank]} • hold={hold} • shares+contracts={string.Join('/',pay)}");
    }

    void Journey() {
        Ranks(3);
        Order(Cap,"dock"); Market();
        float injury=FailedRaid();
        Leg(3, injury);
        for (int n=4; n<=12; n++) {
            var recruit=Add("Crew "+n);
            Require(recruit.hp==120 && recruit.rank==0 && recruit.credits==250, "new hand received an officer berth or back pay");
            Ranks(n);
            Market();
            Leg(n, 160);
        }
        Require(W.Enlist(55,"Overflow",Home.id)==null, "thirteenth berth granted");
        int paid=Crew.Sum(h=>h.credits);
        Order(Cap,"dock"); Regroup(); Order(Cap,"dock");
        Require(Crew.Sum(h=>h.credits)==paid && Home.claims==1, "empty port call repeated wages");
        Ranks(12);
        Note($"reassembled after cast-off; exactly 1x240, 2x160 and {Crew.Count(h=>h.hp==120)}x120 HP, final crew wallets={paid}");
    }
}
