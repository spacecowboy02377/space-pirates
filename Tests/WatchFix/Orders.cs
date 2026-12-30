using System;
using System.Globalization;
using System.Linq;
using Solar;

// Reuse WatchAudit's real command, impact, boarding and trace helpers.
static class WatchFix {
    static int Main(string[] args) => Audit.Extra(args);
}
sealed partial class Audit {
    internal static int Extra(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        foreach (int design in new[]{2,5,10,24}) {
            void Test(string name, Action<Audit> body, bool raid=false) {
                if (args.Length==0 || args.Contains(name)) Run(name,design,3,body,raid);
            }
            Test("mixed-plates",a=>a.MixedPlates());
            Test("two-leaks",a=>a.DoubleLeak());
            Test("covered-drive",a=>a.CoveredDrive());
            Test("split-drive",a=>a.SplitDrive());
            Test("overlap-standby",a=>a.OverlapStandby());
            Test("critical-plates",a=>a.CriticalPlates());
            Test("drift-retask",a=>a.NewOrdersWhileDrifting(false),true);
            Test("drift-human",a=>a.NewOrdersWhileDrifting(true),true);
            if (args.Length==0 || args.Contains("hot-battery"))
                foreach (int crew in Enumerable.Range(3,10)) Run("hot-battery",design,crew,a=>a.HotBattery());
        }
        return bad==0?0:1;
    }

    (Hand gun, Breach[] skins) Plates(bool critical=false) {
        var gun=W.Enlist(101,"Gunner",rival.id);
        int kind=critical?1:3;
        Fire(gun,Area.Bow,3,kind); Fire(Enemy,Area.Bow,1,kind);
        Until(()=>Ours.Count()==2,40,"paired hits");
        Until(()=>S.combat==0,980,"combat lock");
        Need(Ours.Count()==2 && Ours.All(b=>!b.open && b.skin && Free(b)),"not two sealed wounds");
        return (gun,Ours.ToArray());
    }
    void Recovery() {
        Until(()=>!Ours.Any(),2100,"unfinished recovery");
        Need(S.hull==100 && S.mode==Mode.Sailing && Crew.All(p=>p.hp==p.MaxHealth() && p.walk==0 && p.job==0),"orphan or unsafe crew");
    }
    void MixedPlates() {
        Need(W.Enlist(2,"Mate",S.id)!=null,"replace a bot");
        var (_,skins)=Plates();
        var bot=Crew.Single(p=>p.bot);
        ui.Press("repair:"+skins[0].id);
        Until(()=>skins[0].worker==H.id && skins[1].worker==bot.id,100,"mixed deployment");
        int due=skins[0].install;
        var leak=Impact(Area.Hull);
        Step(NextDecision());
        Mark("owners",new { human=skins[0].worker,bot=skins[1].worker,seal=Assigned(leak)?.id });
        Need(H.job==skins[0].id && skins[0].install==due,"interrupted human plating");
        Expect(Free(skins[1]) && Assigned(leak)==bot && bot.room==Room.Cabin,"bot kept optional work");
        Complete(skins[0],H); ui.Press("cabin"); Recovery();
    }
    void DoubleLeak() {
        var (gun,skins)=Plates();
        Until(()=>skins.All(b=>b.worker<0),100,"two bot placements");
        Fire(gun,Area.Hull,3); Fire(Enemy,Area.Hull);
        Until(()=>W.Leaks(S)==2,30,"two leaks");
        Step(NextDecision());
        var hands=Ours.Where(b=>b.open).Select(Assigned).ToArray();
        Mark("dispatch",new { owners=hands.Select(h=>h?.id).ToArray(),released=skins.Count(Free) });
        Expect(skins.All(Free) && hands.All(p=>p!=null && p.bot && p.room==Room.Cabin) && hands.Distinct().Count()==2,"two leaks need separate hands");
        Recovery();
    }
    void CoveredDrive() {
        var (gun,skins)=Plates();
        Step(NextDecision());
        var owners=skins.Select(Assigned).ToArray();
        Need(owners.All(p=>p!=null && p.bot),"missing plate routes");
        Fire(Enemy,Area.Drive,7); Fire(gun,Area.Drive,5,0);
        Until(()=>S.mode==Mode.Drifting,30,"drive disable");
        var engines=Ours.Where(b=>b.zone==Area.Drive).ToArray();
        Need(engines.Length==2 && W.Loss(S,Area.Drive)==41,"two partial drive hits");
        ui.Press("repair:"+engines[0].id);
        Need(Assigned(engines[0])==H,"human drive claim");
        // Finishing the first engine is already sufficient to unstall the ship.
        while (skins.Any(b=>b.done==0)) {
            Step();
            Need(Now<1300,"plating stalled");
            if (skins.Where((b,i)=>b.done==0 && Assigned(b)!=owners[i]).Any()) {
                Expect(false,"counted covered drive loss twice"); break;
            }
        }
        Mark("covered",new { drive=W.Loss(S,Area.Drive),humanDue=engines[0].done,finished=skins.Count(b=>b.done!=0) });
        Until(()=>engines[0].done>0,180,"human never deployed");
        ui.Press("cabin"); Recovery();
    }
    void CriticalPlates() {
        var (_,skins)=Plates(true);
        Until(()=>skins.All(b=>b.worker<0),100,"two critical-bound placements");
        var deadlines=skins.Select(b=>b.install).ToArray();
        var leak=Impact(Area.Hull,5,0);
        Need(S.hull==14 && S.mode==Mode.Drifting,"not critically damaged");
        Step(NextDecision());
        Mark("critical",new { S.hull,deadlines,now=skins.Select(b=>b.install).ToArray() });
        Expect(skins.All(b=>b.worker<0) && deadlines.SequenceEqual(skins.Select(b=>b.install)),"sacrificed critical structure");
        Until(()=>leak.done!=0,240,"leak not serviced after launch"); Recovery();
    }

    void SplitDrive() {
        var (_,skins)=Plates();
        Until(()=>skins.All(b=>b.worker<0),100,"two bot placements");
        var minor=Impact(Area.Drive,7);
        Step(NextDecision());
        Need(Free(minor) && skins.All(b=>b.worker<0),"minor damage cost a plater");
        Act(Enemy,"room",(int)Room.Helm);
        // The bow lance needs a little aft trim to clear the near flank at this range.
        Need(W.Act(Enemy.id,new Order {op="special",n=S.id,m=(int)Area.Drive,x=.065f,y=-.02f}),"lance refused");
        Until(()=>Ours.Count()==4,40,"lance missed");
        var major=Ours.Last();
        Need(S.mode==Mode.Drifting && major.zone==Area.Drive && major.loss==42 && W.Loss(S,Area.Drive)==59,"wrong disabling impact");
        Step(NextDecision());
        int kept=skins.Count(b=>b.worker<0);
        Mark("drive triage",new { minor=Assigned(minor)?.id,major=Assigned(major)?.id,kept });
        Expect(Free(minor) && Assigned(major)!=null && kept==1,"one major drive repair suffices; diverted two platers");
        Recovery();
    }

    void OverlapStandby() {
        var gun=W.Enlist(101,"Gunner",rival.id);
        var robot=Impact(Area.Hull);
        Until(()=>robot.done!=0,150,"first robot");
        int deadline=robot.done;
        var manual=Impact(Area.Bow);
        ui.Press("repair:"+manual.id);
        Fire(gun,Area.Hull,3);
        Until(()=>Ours.Count()==3 && manual.worker==H.id && Ours.Last().worker<0,100,"manual and watch deployments");
        var bot=Ours.Last(); int due=manual.install;
        Assist(true);
        Mark("overlap",new { bot=bot.worker,manual=manual.worker,robot=robot.done });
        Need(Free(bot) && manual.worker==H.id && manual.install==due && robot.done==deadline,"Standby released the wrong jobs");
        Complete(manual,H); Need(Free(bot),"Standby reassigned the bot");
        Assist(false); Step(NextDecision());
        Need(Assigned(bot)?.bot==true,"watch did not resume");
        Seal(robot); Recovery();
    }
}
