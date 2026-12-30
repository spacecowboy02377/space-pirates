using System;
using System.Linq;
using System.Text;
using Solar;

static partial class AlarmWatch {
    static int checks, failures, scenarios;

    static void Need(bool ok, string message) {
        if (!ok) throw new InvalidOperationException("scenario setup: " + message);
    }

    static void Check(bool ok, string message) {
        checks++;
        if (ok) return;
        failures++;
        Console.WriteLine("  FAIL " + message);
    }

    static void Run(string name, Action body) {
        scenarios++;
        Console.WriteLine(name);
        int before = failures;
        try { body(); }
        catch (Exception e) { failures++; Console.WriteLine("  ERROR " + e); }
        if (failures == before) Console.WriteLine("  PASS");
    }

    sealed class Voyage {
        public readonly GameSession Game = new GameSession();
        public readonly Instruments Ui;
        public World W => Game.State;
        public Hand Me => Game.Self;
        public Ship Ship => Game.Vessel;

        public Voyage() {
            Game.Begin(new Passage {name="Wake", design=2, crew=3});
            W.automated = false; // Human orders only. Leave life support, combat and clocks running.
            Ui = new Instruments(Game);
        }

        public void Tick(int n=1) { while (n-- > 0) Game.Tick(); }
        public void Until(Func<bool> done, int limit=4000) {
            while (!done() && limit-- > 0) Tick();
            Need(done(), "transition timed out at " + W.frame);
        }
        public Ship Rival(int id=41, int offset=46) {
            var other = W.Launch(id, "Rival", 5, 3);
            other.p = Ship.p + Ship.Right() * offset;
            return other;
        }
        public void Act(Hand who, string op, int n=0, int k=0) {
            Need(W.Act(who.id, new Order {op=op,n=n,k=k}), who.name + ": " + op);
        }
        public void Offer(Ship other, Hand boarder) {
            Need(W.Hit(other, Area.Drive, 43, Ship.id) != null, "drive hit");
            Act(boarder, "board", other.id);
            Act(W.Captain(other.id), "yield");
            Need(other.mode == Mode.Surrendered && boarder.aboard == other.id, "live terms");
        }
        public Readout See(string label) {
            var r = Ui.View();
            Console.WriteLine($"  {label} @{W.frame} air={Ship.air:0.00} tank={Me.tank:0.00} hp={Me.hp:0.00} " +
                $"lock={r.locked} | {r.warning} | {r.advice} | {r.primary}/{r.secondaryKey} | {r.activity} | " +
                $"{r.heading}: {string.Join(',',r.items.Take(5).Select(x=>x.key=="" ? x.text : x.key))}");
            return r;
        }
    }

    static void RobotTerms() {
        var v = new Voyage();
        var rival = v.Rival();
        var officer = v.W.Enlist(15, "Mate", v.Ship.id);
        var leak = v.W.Hit(v.Ship, Area.Hull, 12, rival.id);
        v.Until(() => v.Ship.air < 10);
        v.Ui.Press("target:" + rival.id);
        v.Ui.Press("repair:" + leak.id);
        Need(v.Me.walk == leak.id, "walking to breach");
        v.Offer(rival, officer);
        foreach (string stage in new[]{"routing", "placing"}) {
            if (stage == "placing") v.Until(() => v.Me.job == leak.id, 60);
            v.Ui.Press("round");
            var r = v.See(stage);
            Check(r.warning.Contains("30 s") && r.primary == "Review terms", stage + " lost surrender deadline");
            Check(r.advice.Contains("Reserve "), stage + " lost fatal reserve clock");
            if (stage == "placing") Check(r.activity == "Deploying tool", "lost progress channel");
        }
        v.Ui.Press("primary");
        var crew = v.See("review");
        Check(crew.items.Take(3).Select(x=>x.key).SequenceEqual(new[]{"","accept","execute"}), "deadline then both decisions");
        bool clocks = true;
        int loss = v.W.frame + Triage.ReserveTicks(v.W,v.Ship);
        v.Ui.Press("tab:3");
        while (v.W.frame < loss) {
            v.Ui.Press("sector");
            var r=v.Ui.View();
            clocks &= Deadline(r,Clock(v,rival)) && r.advice.Contains(Reserve(v)) && r.primary=="Review terms";
            if (v.W.frame==leak.install || v.W.frame==loss-1) {
                var free = v.See("autonomous, seal too late");
                Check(free.activity.Contains("hands free") && free.advice.Contains("too late"), "autonomous robot cannot beat the deadline");
            }
            v.Tick();
        }
        Check(clocks && v.Ship.mode==Mode.Suffocated, "both clocks must survive placement and autonomous work to the exact loss tick");
        v.Ui.Press("tab:5");
        var lost=v.See("party recalled by loss");
        Check(lost.primary=="Relaunch" && lost.warning.Contains("Air depleted") && lost.items.All(x=>x.key!="execute" && x.key!="accept"), "wipe lapsed claims when hull is lost");
    }

    static int Main() {
        Console.OutputEncoding = new UTF8Encoding(false);
        Run("Live terms during robot route and placement", RobotTerms);
        Run("Empty suit, fatal leak, hurt miner, inbound lance and off-lock offer", Emergency);
        Run("Battery solution versus real incoming and outgoing fire", Gunner);
        Run("Wounded defender: yield, struck colours, bounty, rescue", Defenders);
        Run("Paid receipt, active cutter and suit death through medbay", PayAndMedbay);
        Run("Mine to last breath, air loss and relaunch", ()=>Wreck(true));
        Run("Active cutter, hull split and relaunch", ()=>Wreck(false));
        Run("Solo EVA job: refill beats hold still", EvaJob);
        Run("Medbay, crew-held terms and reserve deadline", MedbayTerms);
        Run("Remote full berths and last snapshot before withdrawal", Capacity);
        Run("Two parties, first deadline expires while aiming elsewhere", Expiry);
        Console.WriteLine($"{scenarios} scenarios, {checks} checks, {failures} failures");
        return failures == 0 ? 0 : 1;
    }
}
