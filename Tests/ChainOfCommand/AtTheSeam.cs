using System;
using System.Linq;
using Solar;

sealed partial class Chain {
    // Both ships converge on one fresh seam. Keep the original helm out of the entire cut.
    void AtTheSeam() {
        Ranks(3);
        Order(Cap,"dock"); Market();
        var ore=W.nodes.First(n=>!n.gold && n.duration==10);
        var mates=Crew.Skip(1).ToArray();
        Order(Cap,"course",ore.id); Order(foe,"course",ore.id);
        Wait(() => Home.nav==0 && rival.nav==0 && Home.v.Length()<2 && rival.v.Length()<2,
             900, "both ships at the iron seam");
        Tick(36);
        float range=V.Distance(Home.p,rival.p);
        Require(range<64 && World.MiningBlock(mates[0],Home,ore)=="", "no mineable iron in boarding range");
        Note($"both crews at fresh iron, range={range:F1} m; bearing={V.Dot((rival.p-Home.p).Unit(),Home.Right()):F2}");
        Order(Cap,"special",rival.id,(int)Area.Hull);
        Fire(mates[0],rival,0,0); Fire(mates[1],rival,1,0);
        Wait(() => W.shots.Count==0, 120,"seam salvo");
        Require(rival.mode==Mode.Drifting && W.CanBoard(Home,rival),$"seam salvo: {rival.mode}, hull {rival.hull:F1}, wounds={string.Join('/',W.holes.Select(b=>b.zone))}");
        Station(mates[0],Room.Cabin); Station(mates[1],Room.Cabin);
        Order(Cap,"board",rival.id);
        for (int i=0;i<5;i++) {
            if (i>0) Tick(24);
            Hit(foe,Cap);
            if (Cap.hp>0) Hit(Cap,foe);
        }
        int down=W.frame;
        Require(Cap.hp==0 && Cap.aboard==0 && Home.cargo==0 && Home.mode==Mode.Sailing,"failed crossing did not leave crew in command of jobs");
        foreach (var mate in mates) NoCommand(mate);
        Tick(12); // 400 ms after the captain falls: give the client time to react
        Order(mates[0],"mine",ore.id);
        Station(mates[1],Room.Lookout); Order(mates[1],"spot",rival.id);
        Tick(299);
        Require(ore.owner==Home.id && mates[0].mine==ore.id && Home.cargo==0 && Cap.hp==0,"early or cancelled ore");
        Tick(1);
        Require(Cap.hp==0 && Home.cargo==ore.worth && ore.cool>0 && rival.spot>0 && Crew.All(h=>h.credits==250 && h.progress==1),
                "captainless cut skipped wages or paid before service");
        Note($"+{W.frame-down}t: officer mined {Home.cargo}, other officer marked; captain HP={Cap.hp}, all three contracts progressed; credits still unbanked");
        Wait(() => Cap.hp>0, 30, "reclaim after ore");
        Require(World.Helm(Cap,Home) && Cap.hp==240, "first helm not returned");
        ui.Press("home"); Require(Home.nav==-1, "captain could not call the return");
        Wait(() => Home.nav==0 && Home.combat==0, 1500, "service after extraction");
        foreach (var mate in mates) NoCommand(mate);
        int money=Home.cargo;
        Order(Cap,"dock"); Ranks(3);
        Require(Home.docked && Home.cargo==0 && Crew.All(h=>h.credits==250+175+money/3 && h.contract==0), "crew shares after absent captain");
        Order(Cap,"dock"); Order(Cap,"dock");
        Require(Home.docked && Crew.All(h=>h.credits==250+175+money/3),"empty return paid the extraction twice");
        Note($"captain docked, wallets={string.Join('/',Crew.Select(h=>h.credits))}, paid once");
    }
}
