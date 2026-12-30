using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Solar;

static partial class Drill {
    static readonly int[] Hulls = [2, 5, 10, 24];
    static readonly int[] Reload = [108, 204, 33, 93, 540];
    static readonly int[] Speed = [151, 116, 295, 480, 222];
    static readonly int[] Damage = [24, 31, 9, 17, 42];
    static readonly Dictionary<string,object> Cases = new();
    static readonly Dictionary<string,string> Findings = new(), Errors = new();
    static int ticks, shots, denied, checks;
    static float worstOrigin;
    static JsonElement anchors;

    static void Main(string[] args) {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(args.Single()));
        anchors = doc.RootElement;
        Run("stations", Stations);
        Run("battery", Battery);
        Run("cadence", Cadence);
        Run("axes", Axes);
        Run("lookouts", Lookouts);
        Run("salvoes", Salvoes);
        Run("mixed", Mixed);
        Run("relay", Relay);
        Run("marks", Marks);
        Console.WriteLine(JsonSerializer.Serialize(new {
            runtime = Environment.Version.ToString(), ticks, auditedLaunches = shots, auditedRefusals = denied, checks,
            maxMuzzleErrorM = worstOrigin, cases = Cases, findings = Findings, errors = Errors
        }));
    }

    static void Run(string name, Func<object> probe) {
        try { Cases.Add(name, probe()); }
        catch (Exception ex) { Errors.Add(name, ex.ToString()); }
    }

    static void Need(bool pass, string why) {
        checks++;
        if (!pass) throw new InvalidOperationException(why);
    }

    static V Vector(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    static JsonElement Hull(int design) => anchors.GetProperty(design.ToString("00"));
    static V Mount(Hand h, int design, bool lance) {
        var hull = Hull(design);
        if (lance) return Vector(hull.GetProperty("lance").GetProperty("center"));
        if (h.room == Room.Lookout) return Vector(hull.GetProperty("deck").GetProperty("lookouts")[h.slot].GetProperty("seat"));
        return Vector(hull.GetProperty("guns")[h.slot].GetProperty("center"));
    }

    // All peers live in memory. Forward only what GameSession itself emits, unchanged.
    sealed class Rig {
        public readonly GameSession Host = new();
        public readonly Instruments Keys;
        public readonly List<GameSession> Foes = new();
        readonly Dictionary<int,GameSession> clients = new();
        int peer;
        public World W => Host.State;
        public Ship S => Host.Vessel;
        public Hand Captain => Host.Self;
        public Ship Target(int slot) => W.Find(Foes[slot % 2].Vessel.id);
        public Hand HandOf(GameSession client) => W.Player(client.Id);

        public Rig(int design, int rivals = 2) {
            Host.Begin(new Passage { name = "Captain", design = design, crew = 3, raid = false });
            Host.Send = (id, data) => clients[id].Receive(0, data);
            Keys = new Instruments(Host);
            for (int i = 0; i < rivals; i++) Foes.Add(Join(false));
            if (rivals == 0) return;
            Step(183); // Wait out the real launch protection; never reset game clocks.
            for (int i = 0; i < Math.Min(2, rivals); i++) {
                var t = Target(i);
                Need(World.Enemy(S, t) && Math.Sign(V.Dot(S.Right(), t.p-S.p)) == (i == 0 ? -1 : 1), "rival on wrong beam");
            }
        }

        public GameSession Join(bool crew = true) {
            int id = ++peer;
            var c = new GameSession();
            clients.Add(id, c);
            c.Send = (_, data) => Host.Receive(id, data);
            c.Request(new Passage { name = "Hand"+id, join = crew ? -1 : 0, design = 5, crew = 3 });
            Need(c.Self != null && (c.Vessel.id == S.id) == crew, "normal sign-on failed: "+c.Notice);
            return c;
        }

        // Missiles turn back after even a deliberately wide shot. Keep the stationary
        // range open with real enemy countermeasures, never artificial invulnerability.
        public void ScreenTarget(int slot) {
            var foe = Foes[slot%2];
            Seat(foe, Room.Lookout);
            foe.Input(new Order { op = "flare" });
            Need(Target(slot).shield > 0, "target has no intercept screen");
        }

        public void Leave(GameSession client) {
            int id = clients.Single(p => p.Value == client).Key;
            Host.Disconnect(id);
            clients.Remove(id);
        }

        public void Step(int count = 1) {
            for (int i = 0; i < count; i++) { Host.Tick(); ticks++; }
        }

        public void Seat(GameSession client, Room room, int slot = 0) {
            client.Input(new Order { op = "room", n = (int)room, m = slot });
            var h = HandOf(client);
            Need(h.room == room && h.slot == slot, $"{S.design} t{W.frame} {h.name} blocked at {room}/{slot}: {client.Notice}");
        }

        // A peer's Input return indicates dispatch, not acceptance. Count the authoritative
        // bolt and resource deltas. Aim low at the keel to sustain firing without repairs.
        public bool Fire(GameSession who, Ship target, int round, Action press = null, float trim = -1, Area area = Area.Keel) {
            var h = HandOf(who);
            int count = W.shots.Count, ammo = S.ammo, eventId = W.events.LastOrDefault()?.id ?? 0;
            float delay = h.delay, special = S.special, combat = S.combat, other = target.combat;
            bool lance = round == 4;
            int kind = !lance && h.room == Room.Lookout ? 2 : round;
            if (press != null) press();
            else who.Input(new Order { op = lance ? "special" : "fire", n = target.id, k = round, m = (int)area, y = trim });
            if (W.shots.Count == count) {
                denied++;
                Need(S.ammo == ammo && h.delay == delay && S.special == special && S.combat == combat &&
                    target.combat == other && (W.events.LastOrDefault()?.id ?? 0) == eventId, "refusal changed weapons, combat or events");
                return false;
            }
            shots++;
            var b = W.shots.Last();
            var e = W.events.Last();
            Need(W.shots.Count == count+1 && b.owner == S.id && b.kind == kind && b.target == target.id &&
                b.area == (int)area && e.ship == S.id && e.frame == W.frame && e.who == h.id, "wrong bolt or attribution");
            Need(Math.Abs(b.v.Length()-Speed[kind]) < .002f && b.damage == Damage[kind], "unequal speed or damage");
            Need(S.ammo == ammo-(lance ? 0 : 1) && S.combat == 32 && target.combat == 32 &&
                (lance ? special == 0 && h.delay == delay : delay == 0 && S.special == special) &&
                Math.Abs((lance ? S.special : h.delay)*30-Reload[kind]) < .001f, "wrong weapon charge or reload");
            var m = Mount(h, S.design, lance);
            var from = S.At(m.x, m.y, m.z);
            worstOrigin = Math.Max(worstOrigin, Math.Max(V.Distance(b.p, from), V.Distance(e.at, from)));
            Need(worstOrigin <= .001f, "bolt or signal missed the measured muzzle by >1 mm");
            if (h.room == Room.Gun) Need(V.Dot(b.v.Unit(), S.Right())*Math.Sign(m.x) >= .12f, "launch outside traverse");
            return true;
        }
    }
}
