using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Solar;

// Live host and clients, including Hello/Run/Denied packets and 10 Hz snapshots.
// No mocked orders, world mutations, simulated rejections, save files or sockets.
static class ClaimRace {
    static int checks, failures, cases;
    static void Require(bool ok, string text) {
        checks++;
        if (!ok) throw new InvalidOperationException(text);
    }
    static void Expect(bool ok, string text) {
        checks++;
        if (!ok) { failures++; Console.WriteLine("  FAIL "+text); }
    }
    static bool Says(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase);
    static bool Redirect(string text) => Says(text, @"\bN\b|chart|select|another|different|retry|wait|switch|try again|other deposit");
    static bool Contested(string text) => Says(text, @"\bclaimed|occupied|reserved|in use|taken|rival|another (ship|crew)|busy|contested|someone else");
    static bool Exhausted(string text) => Says(text, "recharg|cooldown|deplet|empty|spent|exhaust|recover");
    static string Describe(Readout r) => $"{r.target} {r.distance:F1}m {r.speed:F2}m/s";
    static int Hold(GameSession g) => g.Vessel.cargo+g.Vessel.gold;
    static bool Has(Readout r, string key) => r.items.Any(row=>row.key==key||row.key.StartsWith(key+":"));

    sealed class Race {
        public readonly GameSession[] g;
        public readonly Instruments[] ui;
        public readonly Deposit rock;
        public World W => g[0].State;
        public Race(int count, bool withShipmate=false) {
            g=Enumerable.Range(0,count+(withShipmate?1:0)).Select(_=>new GameSession()).ToArray();
            g[0].Begin(new Passage { name="A", design=2, crew=3 });
            g[0].Send=(peer,payload)=>g[peer].Receive(0,payload);
            for (int i=1;i<g.Length;i++) {
                int peer=i;
                g[i].Send=(_,payload)=>g[0].Receive(peer,payload);
                g[i].Request(new Passage { name="Crew"+peer, design=i==1?5:24, crew=3, join=i==count?-1:0 });
            }
            Require(g.All(c=>c.Self!=null) && g.Select(c=>c.Vessel.id).Distinct().Count()==count,"separate crews failed to launch");
            ui=g.Select(c=>new Instruments(c)).ToArray();
            foreach (var u in ui) u.Press("ore");
            rock=W.nodes.Single(n=>n.id==ui[0].Target);
            Require(ui.All(u=>u.Target==rock.id),"N did not yield a shared deposit at spawn");
        }
        public void Tick(int ticks) { for (int i=0;i<ticks;i++) g[0].Tick(); }
        public void Until(Func<bool> ready, int limit, string label) {
            while (!ready() && limit>0) { Tick(3); limit-=3; }
            Require(ready(),label+" timeout at frame "+W.frame);
        }
        public void Arrive() {
            for (int i=0;i<g.Length;i++) if (g[i].Self.rank==2) ui[i].Press("course");
            Tick(180);
            Require(g.All(c=>c.State.frame==W.frame && c.Vessel.nav==0 && c.Self.mine==0) && rock.owner==0,"pilot did not release helm");
            Require(ui.All(u=>u.View().distance<=54 && u.View().speed<.1f),"not stopped in cutter range");
        }
        public Readout Panel(int i, int tab) {
            if (ui[i].Tab!=tab) ui[i].Press("tab:"+tab);
            var r=ui[i].View(); Require(r.tab==tab,"panel not open"); return r;
        }
        public string Deny(int i, string key) {
            int before=g[i].NoticeId;
            ui[i].Press(key);
            Require(g[i].NoticeId>before && !string.IsNullOrWhiteSpace(g[i].Notice),$"crew {i}: {key} denial missing");
            Require(W.Player(g[i].Id).mine==0,"denial started extraction");
            return g[i].Notice;
        }
        public void Snapshot() {
            foreach (var client in g.Skip(1)) {
                var copy=client.State.nodes.Single(x=>x.id==rock.id);
                Require(client.State.frame==W.frame && copy.owner==rock.owner && copy.cool==rock.cool && copy.progress==rock.progress
                    && client.Self.mine==W.Player(client.Id).mine && client.Vessel.nav==W.Find(client.Vessel.id).nav,"host/client disagreement");
            }
        }
        public bool Available(int i) => W.nodes.Any(n=>n.id==ui[i].Target && n.cool<=0 && (n.owner==0 || n.owner==g[i].Vessel.id));
    }

    static void ThreeWay() {
        var a=new Race(3); a.Arrive(); var n=a.rock;
        var host=a.g[0]; var u=a.ui[1];
        Console.WriteLine($"  f{a.W.frame} "+string.Join(" | ",a.ui.Select(x=>Describe(x.View()))));
        a.ui[0].Press("mine");
        // Both guests still have the pre-claim snapshot when they act.
        Require(a.g.Skip(1).All(c=>c.State.nodes.Single(x=>x.id==n.id).owner==0),"missing snapshot race");
        string denied=a.Deny(1,"mine"), space=a.Deny(2,"primary");
        a.Tick(3); a.Snapshot();
        Require(n.owner==host.Vessel.id && host.Self.mine==n.id && host.NoticeId==0 && n.progress>0,"first cutter did not hold claim");
        Require(a.ui[0].View().fraction>0 && a.ui.Skip(1).All(x=>x.View().fraction==0 && x.View().activity==""),"progress attributed to wrong crew");
        var trade=a.Panel(1,6);
        if (Has(trade,"mine")) {
            // Replay the offered Trade action after the claimant snapshot arrived.
            string again=a.Deny(1,trade.items.Single(row=>row.key=="mine").key);
            Console.WriteLine($"  Post-snapshot Trade click: '{again}'");
        }
        var chart=a.Panel(1,1);
        string row=string.Join(" ",chart.items.Where(x=>x.key=="target:"+n.id).Select(x=>x.text+" "+x.sub));
        Console.WriteLine($"  M/Space denial: '{denied}' / '{space}'; helm={trade.primary}, Trade mine={Has(trade,"mine")}, Chart='{row}'");
        Expect(new[]{denied,space}.All(x=>Contested(x) && Redirect(x)),"busy denial must explain the rival claim and give an executable alternative");
        Expect(!Says(trade.primary,"^Mine( deposit)?$") && !Has(trade,"mine"),"confirmed rival claim still offers a dead Mine on helm/Trade");
        Expect(Contested(trade.details+" "+trade.warning+" "+trade.tip+" "+trade.advice+" "+row) || row=="","no claim indication on helm or selectable chart row");
        Require(a.W.nodes.Any(x=>x.id!=n.id && x.owner==0 && x.cool==0),"no alternate deposits");
        u.Press("ore");
        Expect(a.Available(1),$"N selected unavailable #{u.Target} again (owner ship #{n.owner})");
        // Do not let a bad shortcut mask whether a real chart click works.
        var next=a.W.nodes.Where(x=>x.id!=n.id && x.cool==0 && x.owner==0 && Has(chart,"target:"+x.id))
            .OrderBy(x=>V.Distance(x.p,a.g[1].Vessel.p)).First();
        u.Press("target:"+next.id); u.Press("course"); a.Tick(3);
        Require(a.g[1].Vessel.nav==next.id && u.View().locked==next.id,"chart replacement not accepted");
        a.Until(()=>a.g[1].Vessel.nav==0 && u.View().speed<1,1800,"alternate approach");
        Require(u.View().distance<=54,"alternate deposit out of range");
        u.Press("mine"); a.Tick(3);
        Require(next.owner==a.g[1].Vessel.id && a.g[1].Self.mine==next.id && u.View().fraction>0,"could not cut alternative");
        u.Press("mine"); a.Tick(3);
        Require(next.owner==0 && next.progress==0 && a.g[1].Self.mine==0,"alternate cutter did not stop");
        a.Until(()=>n.cool>0,600,"original completion");
        Require(Hold(host)==n.worth && a.g.Skip(1).All(c=>Hold(c)==0),"duplicate or missing payout");
        Console.WriteLine($"  Chart -> #{next.id}, Enter, M, M worked; original cargo A/B/C={string.Join("/",a.g.Select(Hold))}");
    }

    static void Release() {
        var a=new Race(2); a.Arrive(); var n=a.rock; var u=a.ui[0]; var peer=a.ui[1];
        peer.Press("mine"); string denied=a.Deny(0,"mine"); a.Tick(90); a.Snapshot();
        Require(n.owner==a.g[1].Vessel.id && n.progress>0 && a.g[0].Self.mine==0,"guest-first claim not respected");
        Expect(Contested(denied) && Redirect(denied),$"host busy denial: '{denied}'");
        peer.Press("target:"+a.W.nodes.First(x=>x.id!=n.id).id);
        Require(Says(peer.View().primary,"stop|cancel"),"retarget lost cancel control");
        peer.Press("primary"); a.Tick(3); a.Snapshot();
        Require(n.owner==0 && n.progress==0 && n.cool==0 && a.g.All(c=>c.Self.mine==0 && Hold(c)==0),"cancel left a stale claim or paid out");
        Require(u.View().locked==n.id && Has(a.Panel(0,6),"mine"),"release did not restore original lock and M");
        u.Press("mine"); a.Tick(3); a.Snapshot();
        Require(n.owner==a.g[0].Vessel.id && n.progress==3/30f && a.g[0].Self.mine==n.id,"takeover inherited old progress or failed");
        a.Tick(n.duration*30-3); a.Snapshot();
        Require(n.cool>0 && n.owner==0 && n.progress==0 && Hold(a.g[0])==n.worth && Hold(a.g[1])==0,"incorrect takeover settlement");
        peer.Press("target:"+n.id);
        var chart=a.Panel(1,1); var trade=a.Panel(1,6);
        Require(chart.spent && chart.locked==n.id && !Has(chart,"course") && !Has(trade,"course") && !Has(trade,"mine"),"spent rock still offers start actions");
        string dry=a.Deny(1,"mine"), blocked=a.Deny(1,"course");
        Console.WriteLine($"  Released via Space on another lock; takeover started at 0.1s. Spent M='{dry}', Enter='{blocked}'");
        Expect(Exhausted(dry) && Redirect(dry),"M at depleted rock does not explain recharge and recovery");
        Expect(Exhausted(blocked) && Redirect(blocked),"Enter at depleted rock does not explain recharge and recovery");
        peer.Press("primary"); Require(a.Available(1) && peer.Target!=n.id,"Next ore did not leave spent rock");
        peer.Press("target:"+n.id);
        a.Until(()=>n.cool==0,3000,"natural recharge"); a.Snapshot();
        Require(!peer.View().spent && peer.Target==n.id && Has(a.Panel(1,6),"mine"),"same lock did not reactivate");
        peer.Press("mine"); a.Tick(3); a.Snapshot();
        Require(n.owner==a.g[1].Vessel.id && n.progress==3/30f && peer.View().fraction>0,"recharge could not be reclaimed");
        peer.Press("mine"); a.Tick(3);
        Require(n.owner==0 && n.progress==0 && Hold(a.g[0])==n.worth && Hold(a.g[1])==0,"payout repeated on recharge");
        Console.WriteLine($"  f{a.W.frame}: original lock reactivated after natural recharge, M started and stopped again");
    }

    static Race InboundAtPayout(bool trace=false) {
        var a=new Race(2); var n=a.rock; var late=a.g[1]; var u=a.ui[1];
        // Both set course while the rock is still free. B first sails out to a distant berth.
        var far=a.W.nodes.OrderBy(x=>Math.Abs(V.Distance(x.p,n.p)-1200)).First();
        a.ui[0].Press("course"); u.Press("target:"+far.id); u.Press("course"); a.Tick(180);
        a.Until(()=>late.Vessel.nav==0 && late.Vessel.v.Length()<1,2400,"outbound leg");
        u.Press("target:"+n.id); u.Press("course"); a.Tick(3);
        Require(late.Vessel.nav==n.id && n.owner==0,"return course not set before claim");
        if (trace) Console.WriteLine($"  A to #{n.id}, B via #{far.id} -> #{n.id}, A presses M at f{a.W.frame}");
        a.ui[0].Press("mine");
        Require(n.owner==a.g[0].Vessel.id,"leader failed to start extraction");
        a.Tick(n.duration*30-3);
        Require(late.Vessel.nav==n.id && late.Vessel.throttle>0 && n.owner!=0,"late pilot not in motion");
        a.Tick(3); a.Snapshot();
        Require(n.cool>0 && u.View().spent && Hold(late)==0,"depletion not observed in flight");
        return a;
    }

    static void Approach() {
        var a=InboundAtPayout(true); var n=a.rock; var late=a.g[1]; var u=a.ui[1];
        float speed=late.Vessel.v.Length(); int nav=late.Vessel.nav; a.Tick(3); a.Snapshot();
        Require(late.Vessel.nav==0 && late.Vessel.throttle==0,"depletion did not release pilot by next snapshot");
        Require(u.View().locked==n.id && !Has(a.Panel(1,1),"course"),"stale course action");
        a.Tick(90);
        Require(late.Vessel.v.Length()<.2f,"pilot kept driving at spent deposit");
        u.Press("ore"); Require(a.Available(1),"N stuck on spent approach");
        u.Press("course"); a.Tick(3); Require(late.Vessel.nav==u.Target,"replacement course rejected after depletion");
        Console.WriteLine($"  Incoming ship {speed:F1}m/s; nav at payout={nav}, next snapshot=0, stopped; N/Enter -> #{u.Target}");
    }

    static void PayoutEnter() {
        // Same inbound leg as Approach. Vary only the time of Enter on the spent lock.
        bool stopped=true, informed=true;
        foreach (int delay in new[]{0,1,2,3}) {
            var a=InboundAtPayout(); var c=a.g[1]; var u=a.ui[1]; a.Tick(delay);
            var chart=a.Panel(1,1);
            Require(chart.spent && !Has(chart,"course") && chart.locked==a.rock.id,"expected a spent lock with no course action");
            int before=c.NoticeId, frame=a.W.frame, clientNav=c.Vessel.nav, serverNav=a.W.Find(c.Vessel.id).nav;
            u.Press("course"); a.Tick(90-delay); a.Snapshot();
            var notice=c.NoticeId==before?"(none)":c.Notice;
            Console.WriteLine($"  f{frame} Enter spent #{chart.locked}, client/host nav={clientNav}/{serverNav}, '{notice}'; payout+3s throttle={c.Vessel.throttle:F2} speed={c.Vessel.v.Length():F1}m/s");
            Require(c.Vessel.nav==0,"stale pilot resumed after depletion");
            stopped &= c.Vessel.throttle==0 && c.Vessel.v.Length()<.2f;
            informed &= Exhausted(notice) && Redirect(notice);
            u.Press("brake"); a.Tick(90);
            Require(c.Vessel.nav==0 && c.Vessel.throttle==0 && c.Vessel.v.Length()<.2f,"C failed to recover stale cancellation");
        }
        Expect(stopped,"Enter on a spent lock defeated the automatic depletion stop");
        Expect(informed,"spent lock has no visible course action but Enter silently consumed a stale pilot order");
    }

    static void Controls() {
        var a=new Race(2); a.Arrive(); var u=a.ui[1]; var c=a.g[1];
        a.ui[0].Press("mine"); a.Deny(1,"mine"); a.Tick(3);
        int id=a.W.nodes.Where(x=>x.id!=a.rock.id).OrderBy(x=>V.Distance(x.p,c.Vessel.p)).First().id;
        Require(Has(a.Panel(1,1),"target:"+id),"no replacement chart row");
        u.Press("target:"+id); u.Press("course");
        a.Until(()=>c.Vessel.throttle>.7f && c.Vessel.v.Length()>10,300,"pilot acceleration");
        Require(c.Vessel.nav==id && u.View().secondaryKey=="course" && Says(u.View().secondary,"stop|cancel|disengage"),"no cancel prompt while underway");
        u.Press(u.View().secondaryKey); a.Tick(60);
        Require(c.Vessel.nav==0,"Enter did not cancel pilot");
        Console.WriteLine($"  Enter cancelled nav; after 2s throttle={c.Vessel.throttle:F2} speed={c.Vessel.v.Length():F1}m/s");
        u.Press("course"); a.Tick(3); Require(c.Vessel.nav==id,"could not restart course");
        u.Press("target:-1"); u.Press("course"); a.Tick(3);
        Require(c.Vessel.nav==-1,"could not replace course with Anchorage");
        u.Press("target:"+id); u.Press("brake"); a.Tick(90); a.Snapshot();
        Require(c.Vessel.nav==0 && c.Vessel.throttle==0 && c.Vessel.v.Length()<.2f,"C did not stop after changing lock");
        u.Press("course"); a.Tick(3); Require(c.Vessel.nav==id,"could not restart after brake");
        c.Input(new Order { op="move", x=1 }); a.Tick(3);
        Require(c.Vessel.nav==0,"manual steering did not disengage pilot");
        Console.WriteLine("  Replot to Anchorage, change lock, C and manual helm override worked");
    }

    static void EmptyLock() {
        var a=new Race(2); a.Arrive(); var u=a.ui[1];
        u.Press("target:-1"); var none=a.Deny(1,"mine");
        Expect(Redirect(none) && Says(none,"ore|deposit|asteroid"),$"M without an ore lock gives no selection control: '{none}'");
        u.Press("ore"); u.Press("mine"); a.Tick(3);
        Require(a.rock.owner==a.g[1].Vessel.id,"N/M did not regain lock");
        u.Press("target:-1"); Require(Has(a.Panel(1,6),"mine"),"lost stop control after switching to port");
        u.Press("mine"); a.Tick(3); a.Snapshot();
        Require(a.rock.owner==0 && a.g[1].Self.mine==0,"M did not cancel on non-ore lock");
        Console.WriteLine("  N/M acquired from non-ore lock; M stopped after switching back to port");
    }

    static void StaleLock() {
        var a=new Race(2); a.Arrive(); var c=a.g[1]; var u=a.ui[1]; var n=a.rock;
        // Offset completion one 30 Hz tick beyond the last 10 Hz snapshot.
        a.Tick(1); a.ui[0].Press("mine"); a.Tick(n.duration*30);
        Require(n.cool>0 && !u.View().spent && c.State.frame==a.W.frame-1 && c.Vessel.nav==0,"missing stale pre-payout view");
        Require(World.Helm(c.Self,c.Vessel) && u.View().distance<=54 && u.View().speed<.1f,"not at helm in range");
        var route=a.Deny(1,"course");
        Console.WriteLine($"  Host f{a.W.frame} spent, guest f{c.State.frame} at helm: Enter='{route}'");
        Expect(Exhausted(route) && Redirect(route),"stale Enter should explain recharge and offer a new target, not blame the helm");
        a.Tick(2); a.Snapshot();
        Require(c.Vessel.nav==0 && u.View().spent && Hold(c)==0,"stale order latched");
        u.Press("ore"); u.Press("course"); a.Tick(3);
        Require(a.Available(1) && c.Vessel.nav==u.Target,"stale target not recoverable via N/Enter");
    }

    static void Shipmate() {
        var a=new Race(2,true); a.Arrive(); var n=a.rock; var mate=a.ui[2];
        Require(a.g[2].Vessel.id==a.g[0].Vessel.id && a.g[2].Self.id!=a.g[0].Id,"missing shipmate");
        a.ui[0].Press("mine"); a.Tick(3);
        mate.Press("ore");
        Require(mate.Target==n.id && Has(a.Panel(2,6),"mine"),"N or Trade incorrectly excluded own ship's deposit");
        mate.Press("mine"); a.Tick(3); a.Snapshot();
        Require(a.g[2].Self.mine==n.id && a.g[0].Self.mine==n.id,"second hand could not join own crew");
        a.ui[0].Press("mine"); a.Tick(3); a.Snapshot();
        Require(a.g[0].Self.mine==0 && n.progress>0 && n.owner==a.g[0].Vessel.id,"first stop dropped active shipmate");
        a.Deny(1,"mine"); mate.Press("mine"); a.Tick(3);
        Require(n.owner==0 && n.progress==0,"last stop did not release");
        a.ui[1].Press("ore"); a.ui[1].Press("mine"); a.Tick(3); a.Snapshot();
        Require(n.owner==a.g[1].Vessel.id && n.progress==3/30f,"waiting rival could not reclaim after last stop");
        Console.WriteLine("  Own crew could join; first stop retained claim, last released it, rival N/M reacquired");
    }

    static int Main(string[] args) {
        Console.OutputEncoding=new UTF8Encoding(false);
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Action[] tests={ThreeWay,Release,StaleLock,EmptyLock,Shipmate,Approach,PayoutEnter,Controls};
        if (args.Any(x=>!tests.Any(t=>t.Method.Name==x))) { Console.Error.WriteLine("Cases: "+string.Join(" ",tests.Select(t=>t.Method.Name))); return 2; }
        foreach (var test in tests.Where(t=>args.Length==0 || args.Contains(t.Method.Name))) {
            cases++; int start=failures; Console.WriteLine(test.Method.Name);
            try { test(); }
            catch (Exception e) { failures++; Console.WriteLine("  FAIL "+e.Message); }
            if (failures==start) Console.WriteLine("  PASS");
        }
        Console.WriteLine($"{cases} cases, {checks} checks, {failures} failures");
        return failures==0?0:1;
    }
}
