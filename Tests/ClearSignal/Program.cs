using System;
using System.Linq;
using System.Text;
using Solar;

static class ClearSignal {
    static int passed, failed, errors, samples, sampleFailures;
    static void Sample(bool ok, string proof) {
        if (ok) samples++; else sampleFailures++;
        Console.WriteLine($"SAMPLE {(ok ? "PASS" : "FAIL")} {proof}");
    }
    public static void Need(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    static void Check(bool ok, string name, string proof) {
        if (ok) passed++; else failed++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}: {proof}");
    }
    const string Recovery = "Recovered solo design 02 from backup.";

    static void Shop() {
        var m = new Match(); var a = m.Join("Wren"); var b = m.Join("Wren");
        m.Host.Press("dock"); m.Step();
        m.Visit(a, 1); m.Visit(b, 1);
        // A row drawn at the stall can arrive after the buyer walks off it.
        Need(a.Read().items.Any(r => r.key == "buy:4"), "missing suit row");
        for (int i = 0; i < 2; i++) { a.G.Input(new Order { op = "move", z = -1 }); m.Step(12); }
        Need(World.Vendor(a.H) < 0, "still at stall");
        a.Press("buy:4");
        Need(a.Notice == "Visit the armourer • centre stall" && a.H.kit == 0, "missing stall denial: " + a.Notice);
        string old = a.Notice;
        var fit = new Pending(a, m.W, "buy", 4);
        m.Visit(a, 1);
        b.G.Warn(Recovery); int saved = b.G.NoticeId;
        b.Offered("buy:4"); m.Step();
        Check(a.Notice == old && a.H.kit == 0 && b.Notice == Recovery && b.G.NoticeId == saved,
              "namesake purchase is not my success; recovery preserved", $"P{a.Id} '{a.Notice}', P{b.Id} '{b.Notice}'");
        bool namesake = fit.CanDismiss(a, a.G.State);
        a.Offered("buy:4"); m.Step();
        var fits = a.Events("buy").Where(e => e.text.Contains("suit")).ToArray();
        Need(a.H.credits == 165 && a.H.kit == 1 && b.H.credits == 165 && b.H.kit == 1 &&
             fits.Length == 2 && fits.Select(e => e.who).Distinct().Count() == 2, "debits or fitting signals");
        Check(fits.All(e=>Callsigns.SignalText(e)==Pending.Rail(e)), "each fit shows its buyer", string.Join(" / ",fits.Select(Callsigns.SignalText)));
        Check(a.Notice == "", "confirmed guest fit retires its refusal without a second toast", $"kit={a.H.kit}, credits={a.H.credits}, notice='{a.Notice}'");
        // Both current HUDs print e.text verbatim. Diagnose ambiguity, but don't require
        // a change to the canonical text: ShipLog uses its purchase/payout prefixes.
        Console.WriteLine("RAIL " + string.Join(" / ", fits.Select(e => $"#{e.id} who={e.who} '{e.text}'")));
        Sample(!namesake && fit.Matches(a.G.State) && fits.Select(Pending.Rail).Distinct().Count() == 2,
               "only buyer's fit resolves: " + string.Join(" / ", fits.Select(Pending.Rail)));
        m.Replay(a);
        a.Press("quest:1");
        Need(a.Notice.Contains("factor") && a.H.contract == 0, "missing factor refusal");
        var signature = new Pending(a, m.W, "quest");
        m.Visit(a, 2); a.Offered("quest:1"); m.Step();
        Need(a.H.contract == 1 && a.Events("buy").Count(e => e.who == a.Id && e.text.Contains("signed")) == 1,
             "missing signed contract");
        Check(a.Notice == "", "confirmed guest signature retires its refusal", $"contract={a.H.contract}, notice='{a.Notice}'");
        bool signed = signature.Matches(a.G.State);
        m.Replay(a);
        a.Press("quest:2"); m.Step();
        Check(a.H.contract == 1 && a.Notice.Contains("Finish"), "old signature cannot erase fresh rejection", a.Notice);
        Sample(signed && !signature.CanDismiss(a, a.G.State), "resolve factor refusal, never its successor");
    }

    static void Burst() {
        var m = new Match(); var p = m.Join("Wren");
        m.Host.Press("dock"); m.Step(); m.Visit(p, 1);
        // Two valid identical purchases then a denial, all before the same snapshot.
        for (int i = 0; i < 3; i++) p.G.Input(new Order { op = "buy", n = 4 });
        Need(p.Notice == "Need 85 cr", "expected a third-purchase denial");
        var pending = new Pending(p, m.W, "buy", 4);
        int denied = p.G.NoticeId;
        m.Step(); m.Replay(p);
        var fits = p.Events("buy").Where(e => e.who == p.Id).ToArray();
        Check(fits.Length == 2 && fits[0].id != fits[1].id && p.H.credits == 80 && p.H.kit == 2 &&
              p.G.NoticeId == denied && p.Notice == "Need 85 cr", "two legitimate fits, later refusal survives",
              $"kit={p.H.kit}, credits={p.H.credits}, signals={fits.Length}, notice='{p.Notice}'");
        Sample(!pending.CanDismiss(p, p.G.State), "older same-frame fits do not cancel newer shortage");
    }

    static void Succession() {
        var m = new Match(); var cap = m.Join("Flint", 0);
        var one = m.Join("One", cap.S.id); var two = m.Join("Two", cap.S.id); var p = m.Join("Pip", cap.S.id);
        cap.Press("home"); m.Until(() => V.Distance(cap.S.p, Orbit.Port()) <= 90);
        cap.Press("dock"); m.Step(); m.Visit(p, 1);
        p.Press("buy:6");
        Need(p.H.rank == 0 && p.Notice == "Officer only" && p.H.gun == 0, "missing rank gate");
        var rankGate = new Pending(p, m.W, "buy", 6);
        m.Leave(one); m.Leave(two); m.Leave(cap); m.Step();
        Need(p.H.rank == 2 && p.S.docked, "handover failed");
        m.Visit(p, 1); p.Offered("buy:6"); m.Step(); m.Replay(p);
        Need(p.H.gun == 1 && p.H.credits == 130 && p.Events("buy").Count(e => e.who == p.Id) == 1, "sidearm debit");
        Check(p.Notice == "", "promoted buyer is no longer rank-blocked",
              $"rank={p.H.rank}, gun={p.H.gun}, credits={p.H.credits}, notice='{p.Notice}'");
        Sample(rankGate.Matches(p.G.State), "same hand after promotion, acknowledged sidearm");
    }

    static void GoldRun(Match m, Seat p) {
        var cap = m.Host;
        var gold = m.W.nodes.First(n => n.gold);
        cap.Press("target:" + gold.id); cap.Press("course");
        m.Until(() => cap.S.nav == 0 && cap.S.v.Length() < 4 && V.Distance(cap.S.p, gold.p) <= 54);
        p.Press("target:" + gold.id); p.Press("mine"); m.Step(gold.duration * 30);
        Need(p.S.gold == 185 && p.H.credits == 250, "unbanked gold");
        cap.Press("home"); m.Until(() => cap.S.nav == 0 && V.Distance(cap.S.p, Orbit.Port()) <= 99);
        p.Read(); cap.Read();
    }

    static void Payday() {
        var m = new Match(); var cap = m.Host; var p = m.Join("Wren");
        cap.Press("dock"); m.Step(); m.Visit(p, 2); p.Offered("quest:2"); m.Step();
        Need(p.H.contract == 2 && cap.H.contract == 0, "contract ownership");
        cap.Press("dock"); m.Step(); p.Read(); cap.Read();
        GoldRun(m, p); Need(p.H.progress == 1, "guest contract did not progress"); p.Press("dock");
        Need(p.Notice.Contains("captain") && !cap.S.docked, "missing officer refusal");
        int denied = p.G.NoticeId;
        cap.Press("dock"); m.Step();
        var guest = p.Log(); var captain = cap.Log();
        Check(p.S.docked && p.Notice == "" && p.G.NoticeId > denied, "ordinary guest denial cleared after captain docks",
              $"'{p.Read().warning}', notice='{p.Notice}'");
        Check(p.H.credits == 517 && cap.H.credits == 343 && p.S.gold == 0 &&
              guest.Contains("Your share 92 · Contract 175 cr") && captain.Contains("Your share 93 · Contract 0 cr") &&
              guest.Contains("Deliveries 1 · Pay 267 cr") && captain.Contains("Deliveries 1 · Pay 93 cr"),
              "Voyage log attributes odd share and contract", $"captain {cap.H.credits}, guest {p.H.credits} | {guest[0]} | {captain[0]}");
        var dock = cap.Events("dock").Last(); var paid = cap.Events("buy").Single(e => e.text.Contains("paid"));
        Need(paid.who == p.Id && p.Events("buy").Single(e => e.id == paid.id).text == paid.text &&
             p.Events("dock").Single(e => e.id == dock.id).text == dock.text, "payment attribution or copy mismatch");
        Console.WriteLine($"RAIL on both copies: '{dock.text}', who={paid.who} '{paid.text}'");
        Check(Callsigns.SignalText(paid)==Pending.Rail(paid)&&Callsigns.SignalText(dock)==Pending.Rail(dock), "separate personal pay and general service share", Callsigns.SignalText(dock));
        Sample(Pending.Rail(paid).StartsWith("P" + p.Id + " · ") && Pending.Rail(dock).Contains("Base 92 cr"),
               $"'{Pending.Rail(dock)}', '{Pending.Rail(paid)}'");
        m.Replay(p);
        p.G.Warn(Recovery); int save = p.G.NoticeId;
        cap.Press("dock"); m.Step(); p.Read(); cap.Press("dock"); m.Step(); m.Replay(p);
        Check(p.H.credits == 517 && p.Log().Contains("Service only · no payout") && p.Log().Contains("Deliveries 1 · Pay 267 cr") &&
              p.G.NoticeId == save && p.Notice == Recovery, "repeated frames and empty redock", $"credits={p.H.credits}, '{p.Notice}'");
    }

    static void NewerRefusal() {
        var m = new Match(); var p = m.Join("Wren");
        m.Host.Press("dock");
        // The server has docked. Its refusal of a later cast-off arrives before the next snapshot.
        Need(m.Host.S.docked && !p.S.docked, "expected different views of port");
        p.G.Input(new Order { op = "dock" }); string fresh = p.Notice;
        Need(fresh.Contains("cast off"), "wrong-direction refusal not established: " + fresh);
        var later = new Pending(p, m.W, "dock");
        Sample(!later.CanDismiss(p, m.W), "service predates cast-off refusal");
        m.Step();
        Check(p.Notice == fresh && p.S.docked, "earlier service cannot cancel newer cast-off refusal", $"'{fresh}' -> '{p.Notice}'");
    }

    static void Insurrection() {
        var m = new Match(); var gale = m.Host; var rook = m.Join("Rook"); var vale = m.Join("Vale");
        GoldRun(m, rook); vale.Read();
        rook.Press("mutiny"); m.Step(); rook.Press("pick:" + gale.Id); rook.Press("sidearm");
        Need(rook.Notice.Contains("another deck") && gale.H.hp == 240, "wrong-deck attack not blocked");
        var deck = new Pending(rook, rook.G.State, "wrong deck", gale.Id);
        rook.Press("deck"); m.Step(); rook.Press("sidearm"); m.Step();
        var hit = rook.Events("bullet").Single(e => e.who == rook.Id && e.victim == gale.Id);
        Need(gale.H.hp == 208 && rook.G.State.Player(gale.Id).hp == 208, "missing first hit");
        Check(rook.Notice == "", "guest hit retires wrong-deck hint", $"#{hit.id} '{hit.text}', {rook.Read().duel}, notice='{rook.Notice}'");
        Sample(deck.Matches(rook.G.State), "confirmed personal sidearm hit, same target");
        m.Replay(rook);
        for (int i = 0; i < 7; i++) { m.Until(() => rook.H.delay <= 0); rook.Press("sidearm"); m.Step(); }
        Need(rook.H.rank == 2 && gale.H.rank == 0 && gale.H.hp == 0, "mutiny did not transfer command");
        // Readout records the loss while recovering; opening the panel requires a live hand.
        gale.Read(); m.Until(() => gale.H.hp > 0 && gale.S.combat == 0);
        Check(rook.Log().Contains("Boardings 0 · Takedowns 1") && vale.Log().Contains("Boardings 0 · Takedowns 0") &&
              gale.Log().Contains("Ships lost 0 · Times down 1"), "personal takedown across a coup", $"P{rook.Id} kills={rook.H.kills}, P{vale.Id} kills={vale.H.kills}");
        gale.Press("dock"); vale.Press("dock");
        Need(gale.Notice.Contains("captain") && gale.Notice == vale.Notice, "expected two refused former/non-captains");
        var service = new Pending(gale, m.W, "dock");
        rook.Press("dock"); m.Step();
        Need(gale.S.docked && vale.S.docked && rook.S.docked, "legitimate guest captain refused: " + rook.Notice);
        Check(gale.Notice == "" && vale.Notice == "", "demoted host and peer clear the same obsolete dock refusal",
              $"{gale.Read().warning}, host='{gale.Notice}', peer='{vale.Notice}'");
        Sample(service.Matches(m.W), "same-hull service confirmed under guest captain");
        Check(gale.H.credits == 312 && rook.H.credits == 312 && vale.H.credits == 311 &&
              gale.Log().Contains("Deliveries 1 · Pay 62 cr") && rook.Log().Contains("Deliveries 1 · Pay 62 cr") &&
              vale.Log().Contains("Deliveries 1 · Pay 61 cr"), "cargo paid once under new command",
              $"former captain={gale.H.credits}, new captain={rook.H.credits}, officer={vale.H.credits}");
    }

    static void HostHit() {
        var m = new Match(); var cap = m.Host; var p = m.Join("Rook");
        p.Press("mutiny"); cap.Press("pick:" + p.Id); cap.Press("sword");
        Need(cap.Notice.Contains("another deck"), "missing wrong-deck refusal");
        var deck = new Pending(cap, m.W, "wrong deck", p.Id);
        cap.Press("cabin"); cap.Press("sword");
        Need(cap.Events("cutlass").Single().victim == p.Id, "host cutlass did not hit");
        Check(cap.Notice == "", "host cutlass retires wrong-deck hint", $"HP={m.W.Player(p.Id).hp}, notice='{cap.Notice}'");
        Sample(deck.Matches(m.W), "local cutlass hit");
    }

    static void LaterAlert() {
        var m = new Match(); var p = m.Join("Rook"); var other = m.Join("Rook");
        p.Press("mutiny"); other.Press("mutiny"); m.Step();
        p.Press("pick:" + m.Host.Id); p.Press("sidearm");
        Need(p.Notice.Contains("another deck"), "missing guest warning");
        var pending = new Pending(p, p.G.State, "wrong deck", m.Host.Id);
        other.Press("deck"); m.Step(); other.Press("sidearm"); m.Step();
        Need(m.Host.H.hp == 208, "namesake hit missing");
        bool wrongActor = pending.Matches(p.G.State);
        Check(p.Notice.Contains("another deck"), "namesake hit leaves original deck warning alone", p.Notice);
        p.Press("deck"); m.Step(); p.Press("sidearm");
        p.G.Warn(Recovery); int revision = p.G.NoticeId;
        m.Step(); m.Replay(p);
        var hits = p.Events("bullet");
        Need(m.Host.H.hp == 176 && hits.Length == 2 && hits.All(e => e.victim == m.Host.Id) &&
             hits.Select(e => e.who).Distinct().Count() == 2, "second hit missing or misattributed");
        Console.WriteLine("RAIL " + string.Join(" / ", hits.Select(e => $"#{e.id} who={e.who} '{e.text}'")));
        Sample(hits.Select(Pending.Rail).Distinct().Count() == 2, string.Join(" / ", hits.Select(Pending.Rail)));
        Check(hits.All(e=>Callsigns.SignalText(e)==$"P{e.who} Rook hit Gale P{e.victim}"), "rail preserves victim and actor IDs", string.Join(" / ", hits.Select(Callsigns.SignalText)));
        Check(p.Notice == Recovery && p.G.NoticeId == revision, "later recovery alert survives hit confirmation", p.Notice);
        Sample(!wrongActor && pending.Matches(p.G.State) && !pending.CanDismiss(p, p.G.State),
               "ignore namesake hit and never retire a newer alert");
    }

    static int Main() {
        Console.OutputEncoding = Encoding.UTF8;
        foreach (Action scenario in new Action[] { Shop, Burst, Succession, Payday, NewerRefusal, Insurrection, HostHit, LaterAlert }) {
            try { scenario(); }
            catch (Exception e) { errors++; Console.WriteLine($"SETUP {scenario.Method.Name}: {e}"); }
        }
        Console.WriteLine($"Live sources: {passed} passed, {failed} failed, {errors} setup errors");
        Console.WriteLine($"Sample policy only (not wired): {samples} passed, {sampleFailures} failed");
        return errors != 0 ? 2 : failed != 0 || sampleFailures != 0 ? 1 : 0;
    }
}
