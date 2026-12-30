using System;
using System.Linq;
using Solar;

sealed partial class Voyage
{
    void Raid()
    {
        TakeRaiders();
        EmptyContract(3600);
        Finish();
    }
    void Free()
    {
        EmptyContract(900);
        Finish();
    }
    void Fleet()
    {
        TakeRaiders();
        foreach (var prize in W.ships.Where(t=>t.mode==Mode.Prize))
        {
            var officer=W.people.First(p=>p.ship==H.ship && p.rank!=2 && p.bot && p.hp>0);
            Do("appoint",prize.id,officer.id);
            Do("command",prize.id,0);
        }
        Require(W.ships.Count(t=>t.ai && t.mode==Mode.Sailing)==3, "three AI escorts expected");
        Log("all three prizes re-crewed and helms released");
        EmptyContract(3600);
        Finish();
    }
    void TakeRaiders(int mate=0)
    {
        var officer=W.Player(mate);
        int captures=0, end = W.frame + 900 * Hz;
        while (RivalCount > 0 && W.frame < end)
        {
            var t = W.ships.Where(s=>s.Faction()!=S.Faction() && !s.Lost()).OrderBy(s=>V.Distance(s.p,S.p)).First();
            Log($"Pursue {t.name} #{t.id}, distance={V.Distance(t.p,S.p):F0}");
            while (W.frame < end && !t.Lost() && t.Faction()!=S.Faction())
            {
                if (S.Lost())
                {
                    if (S.wreck <= 25) { Do("relaunch"); Log("relaunch"); }
                }
                else if (H.aboard != 0)
                {
                    var c = W.Captain(t.id);
                    if (t.mode==Mode.Surrendered)
                    {
                        Do(mate==0?"execute":"accept",t.id);
                        captures++;
                        Log($"claimed {t.name} #{t.id}, claims={S.claims} rivals={RivalCount}");
                    }
                    else
                    {
                        if (c.hp>0 && H.delay==0) Do("strike",c.id,k:1);
                        if (c.hp>0 && officer!=null && officer.aboard==t.id && officer.delay==0)
                            Do("strike",c.id,k:1,id:mate);
                    }
                }
                else if (H.hp>0 && S.mode==Mode.Sailing)
                {
                    if (W.CanBoard(S,t))
                    {
                        Do("board",t.id);
                        if (officer!=null && officer.hp>0 && officer.aboard==0) Do("board",t.id,id:mate);
                        Log("boarded");
                    }
                    else
                    {
                        // Before the final capture the reserve can be too low to wait for another seal.
                        if (S.air<30 && S.flares>0 && S.rearm==0 && W.shots.Any(b=>b.target==S.id && V.Distance(b.p,S.p)<170))
                        {
                            Do("room",(int)Room.Lookout); Do("flare"); Do("room",(int)Room.Helm);
                            Log($"intercept, reserve={S.air:F1}, flares={S.flares}");
                        }
                        if (S.nav!=t.id) Do("course",t.id);
                        float d=V.Distance(t.p,S.p);
                        if (d<180 && S.special==0 && t.mode==Mode.Sailing && World.Enemy(S,t))
                        {
                            int zone=S.claims==0?(int)Area.Drive:(int)Area.Hull;
                            Do("special",t.id,zone,4);
                            Log($"lance zone={zone} distance={d:F1} us={S.hull:F1} target={t.hull:F1}");
                        }
                    }
                }
                Advance(3);
            }
        }
        Require(captures==3 && S.claims==3 && RivalCount==0,"failed to take the three starting ships");
        Log($"captures={captures}, prizes still afloat={W.ships.Count(t=>t.mode==Mode.Prize)}, total hulls={W.ships.Count}");
    }
    void EmptyContract(int seconds)
    {
        Home();
        Factor();
        var ui = new Instruments(game);
        ui.Press("tab:6");
        bool offered=ui.View().items.Any(c=>c.key=="quest:3");
        bool signed=Try("quest",3);
        Log($"offered={offered}, signed={signed}, contract={H.contract}, progress={H.progress}");
        Do("dock");
        int peak=0;
        for (int i=0; i<seconds*Hz; i++)
        {
            Advance(1);
            peak=Math.Max(peak,RivalCount);
        }
        ui.Press("next");
        Log($"T selected {ui.View().target}, hulls={W.ships.Count} allies={W.ships.Count(t=>t.Faction()==S.Faction())}");
        Home();
        Factor();
        bool iron=Try("quest",1), gold=Try("quest",2);
        if (!gold) Log("factor reply: "+game.Notice);
        if (W.raiders && scenario!="ore") Check(peak>0, "Raid supplies a new rival", $"peak chart rivals={peak} over {seconds}s, AI hulls={W.ships.Count(t=>t.ai)}");
        Check(!offered || !signed || H.contract!=3 || H.progress>0 || iron || gold || peak>0,
              "Factor avoids a blocked prize slot", $"offered={offered}, peak rivals={peak} over {seconds}s, contract={H.contract}, progress={H.progress}, switch to iron={iron}, gold={gold}");
    }
}
