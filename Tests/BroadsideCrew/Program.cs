using System.Globalization;
using System.Text.Json;
using Solar;

static partial class Crew {
    static readonly int[] Designs = {2, 5, 10, 24};
    static readonly int[] Sizes = {3, 4, 6, 12};
    static readonly HashSet<string> Wording = new();
    static int checks;

    static void Need(bool ok, string message) {
        ++checks;
        if (!ok) throw new InvalidOperationException(message);
    }

    static object Captain() {
        var m = new Battle(2, 1);
        var cap = m.Team[0];
        var victim = m.East;
        cap.Lock(victim);
        var helm = cap.UI.View();
        Need(World.Helm(cap.Hand, m.Home) && m.W.Count(m.Home.id) == 3, "single human, minimum crew");
        int ready = m.W.frame;
        int notice = cap.Peer.NoticeId;
        cap.Peer.Input(new Order {op="fire", n=victim.id, m=(int)Area.Hull, k=0});
        Need(cap.Peer.NoticeId > notice && m.W.shots.Count == 0 && m.Home.ammo == 70,
             "captain commanded a battery directly from helm");
        string refusal = cap.Peer.Notice;
        var lance = cap.Shoot(victim, 4);
        Need(m.Home.focus == 0 && m.Home.special > 0 && m.Home.ammo == 70, "Space needs no order/ammo");
        cap.UI.Press("gun");
        m.Tick(3);
        Need(cap.Hand.room == Room.Gun && !World.Helm(cap.Hand, m.Home), "4 did not leave helm");
        var post = cap.UI.View();
        var cannon = cap.Shoot(victim, 0);
        Need(m.Home.special > 0 && m.Home.focus == 0, "battery tied to lance or F");
        m.Tick(15);
        float hullLoss = 100 - victim.hull;
        Need(hullLoss == lance.damage + cannon.damage && m.Home.ammo == 69, "independent captain hits");
        cap.UI.Press("helm");
        m.Tick(3);
        Need(World.Helm(cap.Hand, m.Home), "captain not back on helm");
        while (m.W.PostDelay(m.Home, cap.Hand) > 0 && m.W.frame - ready < 600) m.Tick(1);
        int recharge = m.W.frame - ready;
        Need(recharge is 540 or 541 && m.W.shots.Count == 0, "lance clock or unexpected hired fire");
        return new { helm.primary, helmBatteryDenial = refusal, lance = lance.damage, gun = post.roomName, cannon = cannon.damage,
                     hullLoss, magazineSpent = 70 - m.Home.ammo, lanceClearTick = recharge };
    }

    // Fresh, stable lock only. No retargets, race cases, order binding or overrides.
    static object F(int humans) {
        var m = new Battle(2, humans);
        var cap = m.Team[0];
        for (int i = 1; i < humans; i++) m.Team[i].Station(Room.Gun, 2*i-1);
        m.Tick(6);
        cap.Lock(m.East);
        var shown = cap.UI.View();
        int start = m.W.frame;
        cap.UI.Press(shown.secondaryKey);
        Need(m.W.shots.Count == 0 && m.Home.special == 0, "F should not pull a trigger");
        var shots = new List<object>();
        for (int i = 1; i <= 90; i++) {
            m.Tick(1);
            foreach (var e in m.W.events.Where(e => e.ship == m.Home.id && e.frame == m.W.frame &&
                         e.kind is "cannon" or "missile" or "bullet" or "laser")) {
                Need(m.W.Player(e.who).bot && m.W.shots.Any(b => b.gunner == e.who && b.target == m.East.id), "F fired a human weapon");
                shots.Add(new { tick = i, e.kind, e.who });
            }
        }
        var after = cap.UI.View();
        float loss = 100 - m.East.hull;
        Need((humans == 1 ? shots.Count > 0 && loss > 0 : shots.Count == 0 && loss == 0)
             && m.W.frame-start == 90 && m.Home.ammo == 70-shots.Count, "F crew comparison");
        if (humans == 3 && shown.secondary == "Order volley" && after.secondary == "Hold fire") {
            // A crew signal is useful without automatic human shots only when both sides can read it.
            var officer = m.Team[1].UI;
            officer.Press("tab:3");
            var gun = officer.View();
            var instruction = gun.items.Any(q => q.sub == "Hull" && (q.text == "Matched #"+m.East.id && q.key == "" ||
                q.text == "Match #"+m.East.id && q.key.StartsWith("match:", StringComparison.Ordinal)));
            officer.Press("tab:3");
            cap.UI.Press("tab:7");
            var guide = cap.UI.View().items.Any(q => q.text.Contains("Hired") && q.text.Contains("Match") && q.text.Contains("Space"));
            cap.UI.Press("tab:7");
            if (!guide || !instruction || !gun.tip.Contains("#"+m.East.id) || !after.tip.Contains("Space"))
                Wording.Add("F does not fire human guns. Show the captain's order to gunners and explain hired vs manual fire.");
        }
        if (humans == 3) {
            m.Team[1].Shoot(m.East, 0);
            m.Tick(15);
            Need(100 - m.East.hull == 24, "ready human gun could not shoot independently");
        }
        return new { humans, hired = 3-humans, key = shown.secondary, after = after.secondary,
                     observedTicks = 90, shots, hullLossBeforeManual = loss, finalHullLoss = 100-m.East.hull };
    }

    static void Main() {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var captain = Captain();
        var order = new[] {F(1), F(3)};
        var openings = Openings();
        var busy = Designs.SelectMany(d => new[] {Busy(d, false), Busy(d, true)}).ToArray();
        var traverse = Designs.Select(Traverse).ToArray();
        var underway = Designs.SelectMany(d => Sizes.Select(n => Underway(d, n))).ToArray();
        Console.WriteLine(JsonSerializer.Serialize(new { captain, order, openings, busy, traverse, underway, wording = Wording, checks }));
    }
}
