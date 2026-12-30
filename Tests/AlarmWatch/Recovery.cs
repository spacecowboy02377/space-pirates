using System;
using System.Linq;
using Solar;

static partial class AlarmWatch {
    static void Defenders() {
        var v = new Voyage();
        var threat = v.Rival();
        var raider = v.W.Captain(threat.id);
        v.Ui.Press("deck");
        v.Tick(830);
        var drive = v.W.Hit(v.Ship,Area.Drive,41,threat.id);
        v.W.Hit(v.Ship,Area.Hull,8,threat.id);
        v.Ui.Press("tab:5");
        Need(v.Ship.mode==Mode.Drifting, "disabled vessel");
        Check(v.Ui.View().items.All(x=>x.key!="yield"), "no surrender to an absent boarding party");
        v.Act(raider,"board",v.Ship.id);
        v.Act(raider,"strike",v.Me.id,1);
        v.Ui.Press("repair:" + drive.id);
        Need(v.Me.walk==drive.id && v.Me.hp<v.Me.MaxHealth(), "boarder hit and routing");
        v.Until(()=>v.Me.job==drive.id,60);
        v.Ui.Press("pick:"+raider.id);
        var r = v.See("under attack");
        Need(v.Me.tank<2 && r.foe==raider.id && r.duel.Contains(raider.name), "boarder remains targetable");
        Check(r.warning.Contains("Hostile") && r.warning.Contains("J"), "deployment hides boarder / surrender cue");
        Check(Refill(r) && Alerts(r).Contains(Reserve(v)) && !r.warning.Contains("hold still"), "do not order a dying worker to hold still");
        Check(r.items.First().key=="yield" && r.items.Single(x=>x.key=="yield").tone==2, "valid surrender precedes combat and log rows");
        Check(r.activity=="Deploying tool" && r.secondaryKey=="sidearm", "combat remains manual, job progress separate");
        v.Ui.Press("yield");
        v.Ui.Press("tab:8");
        v.Tick(3);
        var struck = v.See("colours struck");
        Need(v.Ship.mode==Mode.Surrendered && v.Me.job==drive.id, "surrender accepted while job still live");
        Check(struck.warning.Contains("Colours struck") && struck.warning.Contains(Clock(v,v.Ship)) && struck.foe==0, "defender deadline outranks pay / job");
        Check(Refill(struck) && Alerts(struck).Contains(Reserve(v)), "defenders still consume air under terms");
        v.Ui.Press("primary");
        var waiting = v.Ui.View();
        Check(waiting.tab==5 && waiting.items[0].text.Contains(Clock(v,v.Ship)) && waiting.items.All(x=>!new[]{"yield","execute","accept","sword"}.Contains(x.key)), "defender cannot award terms");
        int old = v.Ship.id;
        v.Act(raider,"execute",old);
        Need(v.Me.exiled && v.Me.respawn>0, "bounty earned, crew awaiting rescue");
        foreach (string input in new[]{"mine","gun:1","primary","repair","round","tab:8"}) {
            v.Ui.Press(input);
            v.Tick(35);
            var exile = v.Ui.View();
            Check(exile.warning=="Rescue skiff • "+Math.Ceiling(v.Me.respawn)+" s" && exile.primary=="Rescue pending" && exile.activity=="" && exile.advice=="", input+" masked rescue");
        }
        v.See("rescue pending");
        v.Until(()=>!v.Me.exiled,40);
        Check(v.Ship.id!=old && v.Me.hp==v.Me.MaxHealth() && !v.See("recovered").warning.Contains("Rescue"), "rescue retired on fresh hull");
    }

    static void PayAndMedbay() {
        var v = new Voyage();
        var seam = v.W.nodes[0];
        seam.p = v.Ship.p+v.Ship.f*44;
        v.Ui.Press("ore");
        v.Ui.View();
        v.Ui.Press("mine");
        v.Until(()=>v.Ship.cargo!=0);
        v.Ui.View();
        int before = v.Me.credits;
        v.Ui.Press("dock");
        v.Ui.Press("tab:8");
        var paid = v.See("paid");
        string pay = "Pay "+seam.worth+" cr";
        Need(v.Me.credits==before+seam.worth && paid.items[0].text.Contains(pay), "real receipt");
        v.Ui.Press("dock");
        v.Ui.Press("deck");
        v.Until(()=>v.Me.hp<9);
        v.W.nodes[1].p=v.Ship.p+v.Ship.f*44;
        v.Ui.Press("ore");
        v.Ui.Press("mine");
        v.Ui.Press("tab:8");
        v.Tick(2);
        var last = v.See("fatal EVA");
        Need(last.activity=="Extract gold" && last.items[0].text.Contains(pay) && v.Me.tank==0, "pay under cutter");
        Check(Refill(last), "fatal alert survives mining and receipts");
        v.Until(()=>v.Me.hp==0,20);
        var down = v.See("down");
        Check(down.warning.StartsWith("Medbay") && down.items[0].text.Contains(pay) && down.activity=="", "medbay replaces active cutter, keeps receipt");
        Check(!down.primary.Contains("lance") && down.secondaryKey!="volley" && !down.tip.Contains("throttle"), "medbay cannot advertise weapons or steering");
        var loop = new[]{"primary","mine","repair","gun:0","tab:3","tab:6","tab:8"};
        bool clock = true;
        int ticks=0;
        while (v.Me.hp==0 && ticks<350) {
            v.Ui.Press(loop[ticks++ % loop.Length]);
            var r=v.Ui.View();
            clock &= r.warning=="Medbay · "+Math.Ceiling(v.Me.respawn)+" s" && r.activity=="" && r.advice=="";
            v.Tick();
        }
        Check(clock && ticks>=330 && v.Me.hp>0 && !v.See("revived").warning.Contains("Medbay"), "all respawn ticks visible and then retired");
    }

    static void Wreck(bool air) {
        var v = new Voyage();
        var n = v.W.nodes[0];
        n.p=v.Ship.p+v.Ship.f*44;
        v.Ui.Press("ore");
        if (air) {
            v.W.Hit(v.Ship,Area.Hull,10);
            v.Until(()=>v.Ship.air<.2f);
        }
        v.Ui.Press("mine");
        v.Tick();
        Need(v.Me.mine==n.id, "cutter active at loss");
        if (air) {
            Check(Alerts(v.See("final reserve")).Contains("Reserve <1s"), "last breath before wreck");
            v.Until(()=>v.Ship.Lost(),10);
        } else v.W.Hit(v.Ship,Area.Hull,100);
        int old = v.Ship.id;
        Need(v.Ship.mode==(air?Mode.Suffocated:Mode.Split), "terminal cause");
        v.Ui.Press("tab:3");
        var lost = v.See("lost");
        Check(lost.warning.Contains(air?"Air depleted":"Split") && lost.primary=="Relaunch" && lost.activity=="" && lost.advice=="", "loss supersedes cutter and hints");
        Check(lost.secondaryKey!="volley" && lost.items.All(x=>x.key!="volley"), "wreck cannot order a volley");
        foreach (var input in new[]{"primary","mine","gun:0","repair","tab:8"}) {
            v.Ui.Press(input);
            v.Tick(21);
            Check(v.Ship.id==old && v.Ui.View().warning==lost.warning, input+" suppressed loss");
        }
        v.Until(()=>v.Ship.wreck<=25,60);
        v.Ui.Press("primary");
        Check(v.Ship.id!=old && !v.Ship.Lost() && v.See("relaunched").primary!="Relaunch", "relaunch works only after wait");
    }
}
