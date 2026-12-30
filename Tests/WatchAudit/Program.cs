using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Solar;

// Orders enter via the same Instruments, GameSession or World.Act as play.
// No Hit, fabricated projectiles, direct field changes or time jumps.
sealed partial class Audit {
    const int Place = 90, Fill = 450, Watch = 6;
    readonly GameSession game = new GameSession();
    readonly Instruments ui;
    World W => game.State;
    Ship S => game.Vessel;
    Hand H => game.Self;
    readonly Ship rival;
    Hand Enemy => W.Captain(rival.id);
    int Now => W.frame;
    IEnumerable<Hand> Crew => W.people.Where(h => h.ship == S.id && !h.exiled);
    IEnumerable<Breach> Ours => W.holes.Where(b => b.ship == S.id);
    readonly List<object> trace = new List<object>();
    readonly List<string> failures = new List<string>();
    static int bad;

    Audit(int design, int crew, bool raid) {
        game.Begin(new Passage { design=design, name="Flag", crew=crew, raid=raid });
        ui = new Instruments(game);
        rival = raid ? W.Find(ui.View().locked) : W.Launch(100,"Red",design,4);
        Need(W.automated && W.Count(S.id) == crew && rival != null && World.Enemy(S,rival), "launch");
        ui.Press("target:" + rival.id);
    }
    void Need(bool ok, string reason) {
        if (!ok) throw new InvalidOperationException($"t={Now} {reason}");
    }
    void Expect(bool ok, string reason) { if (!ok) failures.Add(reason); }
    void Mark(string name, object data) => trace.Add(new { frame=Now, name, data });
    void Step(int ticks=1) {
        Need(ticks >= 0,"backwards clock");
        while (ticks-- > 0) game.Tick();
    }
    void Until(Func<bool> check, int ticks, string reason) {
        while (!check() && ticks-- > 0) game.Tick();
        Need(check(),reason);
    }
    void Act(Hand h, string op, int n=0, int m=0, int k=0) {
        Need(h != null && !h.bot && W.Act(h.id,new Order { op=op,n=n,m=m,k=k }),$"{h?.id}: {op} {n}/{m}/{k}");
    }
    void Volley(Area zone, bool on) {
        ui.Press("area:"+(int)zone); ui.Press("volley");
        Need(S.focus == (on ? rival.id : 0) && S.aim == (int)zone,"focus/hold");
    }
    void Assist(bool standby) {
        if (ui.Tab != 4) ui.Press("tab:4");
        Need(ui.View().items.Any(x => x.key == "assist"),"missing watch control");
        ui.Press("assist");
        Need(S.hold == standby && ui.View().items.Single(x => x.key == "assist").sub == (standby?"Standby":"Auto"),"watch toggle");
    }
    void Fire(Hand actor, Area zone, int slot=1, int kind=3) {
        Act(actor,"room",(int)Room.Gun,slot);
        Act(actor,"fire",S.id,(int)zone,kind);
        Need(W.shots.Any(x => x.owner == actor.ship && x.target == S.id && x.area == (int)zone && x.kind == kind),"no inbound bolt");
    }
    Breach Impact(Area zone, int slot=1, int kind=3) {
        int count=Ours.Count(); Fire(Enemy,zone,slot,kind);
        Until(()=>Ours.Count()>count,40,"missing impact "+zone);
        var b=Ours.Last();
        Need(b.zone==zone && S.lastHit==rival.id && S.combat>0,$"{zone} struck {b.zone}");
        return b;
    }
    Hand Assigned(Breach b) => W.people.SingleOrDefault(q => q.walk==b.id || q.job==b.id);
    bool Free(Breach b) => b.done==0 && b.worker==0 && b.install==0 && Assigned(b)==null;
    int NextDecision() => Watch - Now%Watch;
    void HumanPatch(Breach b) {
        string key="repair:"+b.id;
        Need(ui.View().items.Any(x=>x.key==key),"no targeted row");
        ui.Press(key);
        Need(H.walk==b.id || H.job==b.id,"captain not routed");
        Until(()=>b.worker==H.id,170,"captain did not place");
        Need(b.install==Now+Place && H.job==b.id,"captain inherited bot progress");
    }
    void Complete(Breach b, Hand worker) {
        int due=b.install;
        Step(due-Now-1);
        Need(b.worker==worker.id && worker.job==b.id && b.done==0,"early handoff");
        Step();
        Need(b.done==Now+Fill && b.worker==0 && worker.job==0 && b.install==Now,"handoff");
    }
    void Seal(Breach b) {
        int due=b.done;
        Step(due-Now-1);
        Need(b.open && b.done==due && b.worker==0 && Assigned(b)==null,"robot interrupted");
        Step();
        Need(!S.Lost() && Ours.Contains(b) && !b.open && b.skin && b.inside && b.done==0 && b.install==0,"seal deadline");
    }
    static void Run(string test, int design, int crew, Action<Audit> body, bool raid=false) {
        Audit a=null; string error=null;
        try { a=new Audit(design,crew,raid); body(a); }
        catch (Exception e) { error=e.Message; }
        string status=error!=null?"error":a.failures.Count!=0?"fail":"pass";
        if (status != "pass") bad++;
        Console.WriteLine(JsonSerializer.Serialize(new { test,design,crew,status,error,failures=a?.failures,trace=a?.trace }));
    }
    static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        foreach (var design in new[]{2,5,10,24}) foreach (int crew in Enumerable.Range(3,10)) {
            void Test(string name, Action<Audit> body, bool raid=false) {
                if (args.Length==0 || args.Contains(name)) Run(name,design,crew,body,raid);
            }
            Test("recall-walk",a=>a.Recall(-1));
            Test("recall-89",a=>a.Recall(89));
            Test("robot-90",a=>a.Recall(90));
            Test("standby-first",a=>a.Recall(-2));
            Test("manual-first",a=>a.ManualFirst());
            Test("drive-relief",a=>a.DriveRelief());
            Test("duel",a=>a.Duel());
            Test("battery",a=>a.Battery());
            Test("priority",a=>a.Mixed());
            Test("critical",a=>a.Critical());
            Test("fleet-bot",a=>a.FleetOrders(false),true);
            Test("fleet-human",a=>a.FleetOrders(true),true);
            Test("focus-bot",a=>a.FleetFocus(false),true);
            Test("focus-human",a=>a.FleetFocus(true),true);
            Test("focus-disabled",a=>a.FleetFocus(false,true),true);
            Test("pressure-walk",a=>a.Pressure(false,24));
            Test("pressure-place",a=>a.Pressure(false,72));
            if (crew==3) {
                Test("pressure-control-walk",a=>a.Pressure(true,24));
                Test("pressure-control-place",a=>a.Pressure(true,72));
            }
        }
        return bad==0?0:1;
    }
}
