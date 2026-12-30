using System.Linq;
using Solar;

sealed partial class Audit {
    void ManualFirst() {
        var mate=W.Enlist(2,"Relief",S.id);
        var gun=W.Enlist(101,"Red gun",rival.id);
        Assist(true);
        Fire(gun,Area.Bow,3); Fire(Enemy,Area.Hull);
        Until(()=>Ours.Count()==2,20,"manual impacts");
        var hull=Ours.Single(b=>b.zone==Area.Hull); var bow=Ours.Single(b=>b.zone==Area.Bow);
        Need(Ours.All(Free),"watch interfered before orders");
        Act(mate,"patch",bow.id);
        HumanPatch(hull);
        int ours=hull.install;
        Need(mate.walk==bow.id,"officer not walking");
        Assist(false); Step(Watch); Assist(true);
        Need(mate.walk==bow.id && H.job==hull.id && hull.install==ours,"standby disturbed human work");
        Until(()=>bow.worker==mate.id,80,"officer deployment");
        int theirs=bow.install;
        Mark("manual claims",new { captain=H.id,officer=mate.id,ours,theirs });
        Assist(false); Step(Watch);
        Need(bow.install==theirs && Ours.All(b=>b.worker>0),"AI stole manual placement");
        Complete(hull,H); Complete(bow,mate);
        ui.Press("helm"); Act(mate,"room",(int)Room.Gun,0);
        Seal(hull); Seal(bow);
        Need(S.hull==66 && W.Leaks(S)==0 && Crew.All(p=>p.walk==0 && p.job==0),"human reset or orphaned repair");
        Mark("sealed",new { S.hull,S.air });
    }

    void Recall(int stage) {
        // One round each. Hostile repairs must never be recalled by our captain.
        if (stage==-2) Assist(true);
        Volley(Area.Hull,true); Step(Watch);
        Need(S.ammo==69 && W.shots.Any(b=>b.owner==S.id),"no AI return fire");
        Volley(Area.Hull,false);
        var b=Impact(Area.Hull); int hit=Now;
        Step(NextDecision());
        if (stage==-2) {
            Step(40); Need(Free(b),"standby still accepted work");
            Assist(false); Step(NextDecision());
        }
        var bot=Assigned(b);
        Need(bot!=null && bot.bot && bot.walk==b.id,"missing AI approach");
        Mark("dispatch",new { hit, bot.id, room=bot.room.ToString() });
        if (stage>=0) {
            Until(()=>b.worker==bot.id,100,"bot never arrived");
            Need(b.install==Now+Place && bot.job==b.id,"deployment timer");
            Step(stage);
        }
        if (stage==-2) {
            Until(()=>b.worker==bot.id,100,"watch did not resume");
            Complete(b,bot); Seal(b); return;
        }
        int due=b.done, install=b.install;
        Assist(true);
        var panel=ui.View();
        bool actionable=panel.items.Any(x=>x.key=="repair:"+b.id);
        Mark("standby",new { b.id,bot.walk,bot.job,b.worker,priorInstall=install,b.install,b.done,actionable,free=Free(b) });
        if (stage==Place) {
            Need(due==Now+Fill && b.done==due && !actionable && Assigned(b)==null,"launched robot was recalled");
            ui.Press("repair:"+b.id); Need(H.job==0 && H.walk==0,"robot double-booked");
            // Change the actual roster, removing this bot, not merely changing rooms.
            var mate=W.Enlist(2,"Mate",S.id);
            Need(mate!=null && W.Player(bot.id)==null && b.done==due,"crew change disturbed robot");
        } else {
            Expect(Free(b) && actionable,"Standby did not release the watch for manual repairs");
            if (!Free(b)) {
                ui.Press("repair:"+b.id);
                Mark("manual request",new { game.Notice,H.walk,H.job });
                Expect(H.walk==b.id || H.job==b.id,"captain unable to take over");
                Until(()=>b.worker==bot.id,100,"bot did not keep claim");
                Complete(b,bot);
            } else {
                HumanPatch(b);
                Assist(false); Step(Watch); Assist(true);
                Need(b.worker==H.id && b.install==Now- Watch+Place,"watch interfered with human");
                Complete(b,H);
            }
        }
        Mark("hands free",new { b.done });
        Seal(b);
        var enemyHole=W.holes.Single(x=>x.ship==rival.id);
        Until(()=>!enemyHole.open,150,"other crew interrupted by standby");
        Need(S.hold && !b.open && W.Leaks(S)==0,"unexpected held-ship state");
        Mark("sealed",new { S.hull,S.air,enemyHole.open });
    }
}
