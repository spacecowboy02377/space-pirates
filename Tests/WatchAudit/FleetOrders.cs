using System;
using System.Linq;
using Solar;

sealed partial class Audit {
    void Panel(string key) {
        Need(ui.View().items.Any(x=>x.key==key),"unavailable panel order "+key);
        ui.Press(key);
    }
    Hand Commission(bool human) {
        var mate=human?W.Enlist(2,"Skipper",S.id):null;
        ui.Press("area:4"); ui.Press("primary"); Step(39);
        Need(rival.mode==Mode.Drifting && W.Loss(rival,Area.Drive)>=38,"raid drive not struck");
        ui.Press("course"); Until(()=>W.CanBoard(S,rival),480,"boarding range");
        ui.Press("board"); ui.Press("pick:"+Enemy.id);
        for (int i=0;i<210 && rival.mode!=Mode.Surrendered;i++) {
            if (i%22==0) ui.Press("sidearm");
            Step();
        }
        Need(rival.mode==Mode.Surrendered,"raid terms");
        ui.Press("accept");
        Need(rival.mode==Mode.Prize && S.claims==1 && H.aboard==0,"prize not secured");
        var captain=mate??Crew.First(p=>p.bot && p.hp>0);
        ui.View(); Panel("pick:"+captain.id); Panel("appoint");
        Need(W.Captain(rival.id)==captain && captain.bot!=human && rival.leader==S.id && rival.order==S.id && rival.ai!=human,"wrong prize appointment");
        Need(W.Count(S.id)>=3 && W.Count(S.id)<=12 && W.Count(rival.id)==3,"invalid prize crew");
        Mark("appointed",new { captain.id,captain.bot,flagCrew=W.Count(S.id),escortCrew=W.Count(rival.id),rival.order });
        return captain;
    }
    void CrewPanel() { if (ui.View().tab!=5) ui.Press("tab:5"); }
    void FleetOrders(bool human) {
        var captain=Commission(human);
        var node=W.nodes.Where(n=>V.Distance(n.p,S.p)>420 && V.Distance(n.p,rival.p)>350)
                        .OrderBy(n=>V.Distance(n.p,rival.p)).First();
        ui.Press("tab:1"); Panel("target:"+node.id); CrewPanel();
        float start=V.Distance(node.p,rival.p);
        Panel("command:"+rival.id);
        Need(rival.order==node.id && rival.nav==node.id,"escort destination");
        if (human) Need(!W.Act(captain.id,new Order {op="brake"}),"subordinate overrode order");
        Until(()=>V.Distance(rival.p,S.p)>155 && V.Distance(node.p,rival.p)<start-50,500,"escort did not move away");
        float away=V.Distance(rival.p,S.p);
        Mark("ordered",new { start,toOre=V.Distance(node.p,rival.p),away,rival.order });
        Panel("target:"+rival.id);
        Need(ui.View().items.Any(x=>x.key=="command:"+rival.id && x.text.StartsWith("Recall")),"recall not advertised");
        Panel("command:"+rival.id);
        Need(rival.nav==S.id && rival.order==S.id,"recall did not retask");
        Until(()=>V.Distance(rival.p,S.p)<=103,650,"escort never returned");
        Mark("recalled",new { distance=V.Distance(rival.p,S.p),rival.order });
        Panel("release:"+rival.id);
        Step(60);
        Need(rival.leader==S.id && !rival.deserter && rival.nav==0 && rival.order==0,"release lost allegiance or reacquired");
        if (human) {
            Act(captain,"course",node.id); Step(12);
            Need(rival.nav==node.id,"human release ineffective");
        }
        Mark("released",new { rival.leader,rival.order,rival.nav });
    }
    void FleetFocus(bool human, bool disable=false) {
        var captain=Commission(human);
        CrewPanel(); Panel("release:"+rival.id);
        // Wait for the captured raider's existing volley cooldown before pointing at a fresh rival.
        Until(()=>Now>=660,660,"cooldown");
        var hostile=W.Launch(100,"Copper",S.design,4);
        Need(hostile!=null && World.Enemy(rival,hostile),"missing target");
        ui.Press("target:"+hostile.id); ui.Press("area:"+(int)Area.ForeSail); ui.Press("volley");
        Need(S.focus==hostile.id && S.aim==(int)Area.ForeSail,"flag focus");
        if (human) Act(captain,"focus",hostile.id,(int)Area.Drive);
        int ammo=rival.ammo;
        Step(NextDecision());
        Mark("aim",new { S.focus,flagZone=S.aim,escortFocus=rival.focus,escortZone=rival.aim,range=V.Distance(hostile.p,rival.p),bearing=V.Dot((hostile.p-rival.p).Unit(),rival.Right()),before=ammo,rival.ammo });
        Need(rival.focus==hostile.id && rival.ammo==ammo-1,"no escort volley");
        var shot=W.shots.Single(x=>x.owner==rival.id && x.target==hostile.id);
        Mark("escort bolt",new { shot.target,shot.kind,zone=((Area)shot.area).ToString() });
        Expect(shot.area==(human?(int)Area.Drive:S.aim),"escort fired at the wrong section");
        if (disable) {
            Act(W.Captain(hostile.id),"special",rival.id,(int)Area.Drive);
            Until(()=>!W.shots.Any(x=>x.owner==hostile.id),40,"lance in flight");
            Mark("counterfire",new { mode=rival.mode.ToString(),drive=W.Loss(rival,Area.Drive),rival.hull });
            Need(rival.mode==Mode.Drifting && W.Loss(rival,Area.Drive)>=38,"lance did not disable escort");
        }
        ui.Press("volley"); Need(S.focus==0,"flag did not hold");
        Step(Watch);
        Expect(rival.focus==(human?hostile.id:0),"fleet hold or independent human focus failed");
        if (human) Act(captain,"focus",hostile.id,(int)Area.Drive);
        int postHold=0;
        for (int i=0;i<165;i++) {
            Step();
            if (rival.ammo==ammo-1-postHold) continue;
            var extra=W.shots.Single(x=>x.owner==rival.id && x.target==hostile.id);
            Mark("extra shot",new { extra.target,extra.area,rival.ammo });
            postHold++;
        }
        Expect(rival.ammo==ammo-1 && rival.focus==0,"escort continued firing");
        Mark("after hold",new { rival.ammo,rival.focus,postHold,mode=rival.mode.ToString() });
    }
}
