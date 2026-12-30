using System;
using System.Linq;
using Solar;

static partial class Race
{
    // Host is the opposing ship so the actual captain can disconnect. No hull, hand,
    // damage, cooldown or clock fields are seeded: even the breach comes from a bolt.
    sealed class Fight
    {
        public readonly Table T = new(2, 3);
        public readonly Sailor Captain, First, Second, Scout;
        public readonly Ship Ship, Rival;
        public readonly Breach Hole;
        public readonly Post Gun;
        public readonly int Bot;

        public Fight(int design)
        {
            Captain = T.Join("Aster", 0, 8, design: design);
            Ship = Captain.S;
            Rival = T.Host.Vessel;
            First = T.Join("Iris", Ship.id);
            Second = T.Join("Noor", Ship.id);
            Scout = T.Join("Pax", Ship.id);
            T.Sync();
            Check(First.H.rank == 1 && Second.H.rank == 1 && Scout.H.rank == 0 &&
                  T.W.people.Count(h => h.ship == Ship.id && h.bot) == 4, "not a mixed crew");
            foreach (var p in new[] { Captain, First, Second, Scout }) p.Target(Rival.id);
            Captain.Press("assist"); // manual while the two humans are contesting duty
            First.Press("gun:3");
            Second.Press("look:0");
            Scout.Press("look:2");
            T.Sync();
            Second.Press("spot"); // engagement ends launch protection
            Check(Ship.hold && Rival.spot > 0 && Ship.protection == 0, "lookout did not commit to battle");
            Captain.Press("volley");
            T.Until(() => T.W.events.Any(e => e.ship == Ship.id && e.who < 0 && e.kind == "cannon"), 12, "AI broadside");
            Captain.Press("volley");
            Bot = T.W.events.Last(e => e.ship == Ship.id && e.who < 0 && e.kind == "cannon").who;
            var ai = T.W.Player(Bot);
            Gun = new Post(ai.room, ai.slot);
            Check(Gun.Gun && Gun.Index % 2 == 1 && Ship.focus == 0, "AI did not man the broadside");
            T.Bridge.Press("target:" + Ship.id);
            T.Bridge.Press("gun:0");
            T.Bridge.Press("kind:2");
            T.Bridge.Press("primary");
            Check(T.W.shots.Any(b => b.owner == Rival.id && b.target == Ship.id), "no counterfire");
            T.Until(() => T.W.holes.Any(b => b.ship == Ship.id && b.open), 30, "incoming hull hit");
            Hole = T.W.holes.Single(b => b.ship == Ship.id && b.open);
            T.Sync();
            Check(Ship.combat > 0 && Ship.hull < 100 && Ship.lastHit == Rival.id && Hole.worker == 0 &&
                  Hole.zone != Area.Keel && T.W.Leaks(Ship) == 1, "not an accessible battle wound");
            T.CheckViews(Ship.id);
        }

        public void Snapshot(string phase)
        {
            T.Sync();
            T.CheckViews(Ship.id);
            Check(!Ship.Lost() && Ship.combat > 0 && !Rival.Lost(), "engagement ended during " + phase);
            var assignments = string.Join(" ", T.W.people.Where(h => h.ship == Ship.id && !h.bot)
                .Select(h => h.name + ":" + (h.job != 0 ? "placing" : h.walk != 0 ? "routing" :
                    h.room is Room.Gun or Room.Lookout ? h.room + h.slot.ToString() : h.room.ToString())));
            Trace($"{Ship.design:00} f{T.Frame} {phase}: {assignments}; worker={Hole.worker} seal={Hole.done} hull={Ship.hull:0.#}");
        }
    }

    static void MixedFight()
    {
        foreach (int design in Hulls) ReliefWatch(new Fight(design));
    }

    static void ReliefWatch(Fight f)
    {
        var t = f.T;
        var w = t.W;
        var s = f.Ship;
        var c = f.Captain;
        var a = f.First;
        var b = f.Second;
        var d = f.Scout;
        var leak = f.Hole;
        var gun = f.Gun;
        var repair = "repair:" + leak.id;
        var oldWatch = new Post(Room.Lookout, 0);
        f.Snapshot($"AI {f.Bot} fired {gun.Key}, hull breached");
        var left = a.Panel(2).items.Single(x => x.key == gun.Key);
        var right = b.Panel(2).items.Single(x => x.key == gun.Key);
        Check(left.sub == Callsigns.Pirate(w.Player(f.Bot), 13) && right.sub == left.sub, "AI occupancy not visible to both challengers");
        var aClaim = a.Queue(left.key);
        var bClaim = b.Queue(right.key);
        a.Deliver(aClaim);
        b.Deliver(bClaim, "occupied");
        Check(gun.Has(a.H) && oldWatch.Has(b.H) && w.Player(f.Bot).room == Room.Cabin, "AI relief race wrong owner");
        f.Snapshot("Iris beats Noor to AI battery");
        a.Keys.Press("kind:2");
        void ShootAfterReload(Sailor who) {
            if (w.PostDelay(s, who.H) > 0) {
                int ammo = s.ammo;
                who.Press("primary", "Reloading");
                Check(s.ammo == ammo, "handoff bypassed mount delay");
                t.Until(() => w.PostDelay(s, who.H) <= 0, 205, "post never finished reloading");
                t.Sync();
            }
            who.Press("primary");
        }
        ShootAfterReload(a);
        Check(w.events.Last().who == a.Id && a.H.delay > 0, "relief gunner unable to fire");
        var off = a.Queue("use");
        var relief = b.Queue(gun.Request());
        a.Deliver(off);
        b.Deliver(relief);
        d.Press(oldWatch.Key);
        Check(a.H.room == Room.Cabin && gun.Has(b.H) && oldWatch.Has(d.H), "failed voluntary handoff");
        f.Snapshot("E release, Noor takes gun, Pax covers watch");
        b.Input(oldWatch.Request(), "occupied");
        b.Press("flare", "lookout");
        Check(gun.Has(b.H) && oldWatch.Has(d.H) && s.flares == 6, "former lookout retained authority");
        b.Keys.Press("kind:2");
        ShootAfterReload(b);
        Check(w.events.Last().who == b.Id, "second gunner did not fire");
        Check(a.Panel(4).items.Any(x => x.key == repair), "real breach missing from repair panel");
        a.Press(repair);
        t.Until(() => leak.worker == a.Id, 95, "first officer placing tool");
        Check(a.H.job == leak.id && leak.inside, "officer not installing interior seal");
        a.Input(gun.Request(), "occupied");
        Check(leak.worker == a.Id && a.H.job == leak.id, "failed seat claim canceled a live job");
        c.Press("look:3");
        f.Snapshot("captain on watch, first officer placing seal");
        string ticket = c.Game.Resume;
        int id = c.Id;
        var abandoned = c.Queue("assist");
        t.Leave(c);
        c.Deliver(abandoned);
        Check(World.Helm(a.H, s) && s.hold && a.H.job == 0 && leak.worker == 0 && leak.install == 0 &&
              !Occupancy(w, s.id).ContainsKey(new Post(Room.Lookout, 3)), "handover retained authority, station or tool");
        d.Press("look:3");
        f.Snapshot("Iris promoted; Pax relieves departing skipper");
        a.Press("brake");
        var back = t.Join("Aster", s.id, ticket: ticket);
        Check(back.Id == id && back.Game.Resume != ticket && back.H.rank == 1 && back.H.room == Room.Cabin &&
              !back.H.relief && !back.H.bot && w.Captain(s.id).id == a.Id, "returning skipper inherited authority");
        back.Press("helm", "captain");
        back.Press("look:3", "occupied");
        back.Press("assist", "unavailable");
        Check(back.H.room == Room.Cabin && d.H.room == Room.Lookout && d.H.slot == 3 && s.hold, "return stole watch or authority");
        f.Snapshot("Aster rejoined; occupied watch and helm denied");
        foreach (var p in new[] { back, b }) Check(p.Panel(4).items.Any(r => r.key == repair), "unreleased tool grant");
        var r1 = back.Queue(repair);
        var r2 = b.Queue(repair);
        back.Deliver(r1);
        b.Deliver(r2, "claimed");
        t.Until(() => leak.worker != 0, 95, "human seal race");
        var winner = leak.worker == back.Id ? back : b;
        var free = winner == back ? b : back;
        Check(leak.worker == winner.Id && winner.H.job == leak.id && free.H.job == 0 && free.H.walk == 0 &&
              !w.people.Any(h => h.walk == leak.id), "repair socket not exclusive");
        f.Snapshot("one human installer after two repair claims");
        free.Press(gun.Key);
        winner.Press(oldWatch.Key);
        Check(leak.worker == 0 && leak.install == 0 && oldWatch.Has(winner.H) && gun.Has(free.H), "station did not release repair");
        a.Press("assist");
        t.Until(() => leak.worker < 0, 100, "AI replacing departing repairer");
        Check(w.Player(leak.worker).bot && leak.inside && !s.hold, "no AI tool placement");
        f.Snapshot("AI takes canceled seal, humans cover both stations");
        int worker = leak.worker;
        t.Until(() => leak.done > 0, 95, "AI deploy completion");
        Check(w.Player(worker).job == 0 && leak.worker == 0 && leak.open, "installer did not hand off to robot");
        a.Press("assist");
        t.Until(() => !leak.open, 455, "completed cabin seal");
        f.Snapshot("sealed; skin still damaged");
        Check(s.hull < 100 && s.air < 100 && w.Leaks(s) == 0, "interior seal improperly restored hull or air");
        winner.Press("spot");
        Check(f.Rival.spot > 0, "replacement lookout cannot mark");
        d.Press("flare");
        Check(s.flares == 5 && s.shield > 0, "occupied watch unusable after return");
        Check(free.Panel(4).items.Any(x => x.key == repair), "skin repair not actionable");
        free.Press(repair);
        t.Until(() => leak.worker == free.Id, 100, "human outer repair");
        Check(!leak.inside && free.H.room == Room.Deck, "skin repair did not free battery and route topside");
        winner.Press(gun.Key);
        f.Snapshot("human exterior tool, lookout moves to battery");
        t.Until(() => leak.done > 0, 95, "human deployed tool");
        free.Press(oldWatch.Key);
        t.Until(() => !w.holes.Contains(leak), 455, "skin restored");
        f.Snapshot("restored and re-staffed under combat lock");
        Check(gun.Has(winner.H) && oldWatch.Has(free.H) && free.H.job == 0 && Math.Abs(s.hull - 100) < .01f &&
              World.Helm(a.H, s) && w.Count(s.id) == 8 && w.people.Count(h => h.ship == s.id && h.bot) == 4,
              "final mixed watch, leadership or repairs inconsistent");
    }
}
