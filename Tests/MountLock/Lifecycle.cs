using Solar;

static partial class Pay {
    static void WatchAndRepair() {
        var m = new Match(3, 4);
        var foe = m.Join(0); int target = foe.Vessel.id;
        var a = m.Team[1]; var b = m.Team[2]; var bot = m.Bots.Single();
        m.Tick(183); m.Order(m.Host, "focus", target, 1); m.Tick(6);
        var launch = m.W.events.Last();
        Check(launch.who == bot.id && launch.kind == "cannon" && bot.slot == 0, "watch did not open on port 1");
        m.Order(m.Host, "focus", target, 1);
        m.Press(a, "gun:0"); m.Press(b, "gun:0", false); m.Sync();
        Decline(m, a, target, 2);
        m.Press(a, "use"); m.Press(b, "gun:0");
        m.Press(foe, "gun:1"); m.Order(foe, "fire", m.S.id, 1, 3);
        m.Until(() => bot.job != 0, 70, "reloading watch did not respond to incoming fire");
        var hole = m.W.holes.Single(x => x.ship == m.S.id);
        Check(hole.open && hole.worker == bot.id && bot.room == Room.Cabin && bot.delay > 0,
              "watch must be able to install a seal before its gun is ready");
        m.Tick(launch.frame + 107 - m.W.frame); Decline(m, b, target, 1);
        m.Tick(1); m.Order(b, "fire", target, 1, 1);
        Check(m.S.ammo == 68 && m.W.events.Last().who == b.Id, "relief shot missing");
        m.Press(b, "use"); m.Order(m.Host, "focus", target, 1); m.Tick(203);
        Check(m.S.ammo == 68 && bot.room == Room.Gun && bot.slot == 0 && bot.delay == 0 && hole.done > 0,
              "watch bypassed human missile lock or lost the robot");
        m.Tick(1);
        Check(m.S.ammo == 67 && m.W.events.Last().who == bot.id, "watch did not fire on expiry");
        m.Order(m.Host, "focus", target, 1);
        m.Until(() => !hole.open, 450, "robot never finished");
        Check(m.S.air > 0 && m.S.air < 100 && m.S.hull == 83 && hole.skin && m.S.combat > 0,
              "incorrect emergency seal");
        Console.WriteLine("PASS watch → human → human → watch: launch at +0/108/312t; watch installed and robot sealed in combat");
    }

    static void DuelAndRespawn() {
        var m = new Match(3);
        var foe = m.Join(0); int id = foe.Vessel.id;
        var a = m.Team[1]; var b = m.Team[2];
        m.Tick(183); int start = m.W.frame;
        m.Press(a, "gun:2"); m.Order(a, "fire", id, 1, 1);
        m.Press(a, "cabin"); m.Press(b, "gun:2");
        m.Order(a, "mutiny"); Decline(m, b, id, 0);
        m.Order(a, "strike", b.Id, ok:false); // The original operator is still recovering.
        m.Order(b, "strike", a.Id, k:1);       // The hot battery must not block its new operator's pistol.
        m.Tick(20); m.Order(b, "strike", a.Id, ok:false);
        foreach (int ticks in new[]{1, 25, 25}) { m.Tick(ticks); m.Order(b, "strike", a.Id); }
        Check(m.Hand(a).hp == 0 && m.Hand(a).respawn > 0 && m.S.ammo == 69, "duel did not down original gunner");
        m.Tick(start + 203 - m.W.frame); Decline(m, b, id, 1);
        m.Tick(1); m.Order(b, "fire", id, 1, 1); m.Press(b, "cabin");
        m.Until(() => m.Hand(a).hp > 0, 203, "gunner did not respawn within the second reload");
        m.Sync(); m.Press(a, "gun:2"); Decline(m, a, id, 2);
        Check(m.Hand(a).delay == 0 && m.W.PostDelay(m.S, m.Hand(a)) > 0, "revival reset the hull clock");
        m.Tick(start + 408 - m.W.frame); m.Order(a, "fire", id, 1, 2);
        Check(m.S.ammo == 67, "wrong magazine after respawn");
        Console.WriteLine("PASS fresh relief fired pistol and blade at a hot post; revived gunner waited for second missile until +408t");
    }

    static void ReconnectAndDock() {
        var m = new Match(3);
        var foe = m.Join(0); int target = foe.Vessel.id;
        var gun = m.Team[1]; var mate = m.Team[2];
        m.Tick(183);
        string ledger = Codec.Print(Ledger.Capture(gun.Self, gun.Vessel));
        m.Press(gun, "gun:0"); m.Order(gun, "fire", target, 1, 1); m.Drop(gun);
        m.Press(mate, "gun:0"); Decline(m, mate, target, 2);
        var back = m.Join(-1, gun.Resume);
        Check(back.Id == gun.Id && back.Self.delay > 0, "reconnect lost personal recovery");
        m.Press(back, "gun:2"); Decline(m, back, target, 2);
        Check(m.W.PostDelay(m.S, Room.Gun, 2) == 0, "refusal poisoned a different barrel");
        m.Sync(); m.Press(mate, "look:0"); m.Order(mate, "fire", target, 1, 1);
        Check(m.W.events.Last().text == "Watch 1 • Repeater", "lookout mislabel or battery alias");
        m.Order(mate, "spot", target); m.Press(mate, "flare");
        m.Order(m.Host, "special", target, 1);
        Check(m.S.special == 18 && m.S.flares == 5 && m.S.ammo == 68 && m.W.shots.Count == 3,
              "independent lookout/field/lance");
        m.Press(mate, "gun:0"); m.Sync();
        Check(mate.State.PostDelay(mate.Vessel, mate.Self) > mate.Self.delay && mate.Self.delay > 0,
              "shorter personal timer masked the longer post lock");
        m.Order(m.Host, "dock", ok:false);
        m.Until(() => m.S.combat == 0, 970, "combat did not clear");
        m.Order(m.Host, "dock"); m.Sync(); Decline(m, mate, target, 0);
        Check(mate.Vessel.ammo == 70 && mate.Vessel.flares == 6 && mate.State.PostDelay(mate.Vessel, mate.Self) == 0,
              "stale reload after port service");
        m.Order(m.Host, "dock"); m.Order(mate, "fire", target, 1, 0);
        Check(m.S.ammo == 69 && Codec.Print(Ledger.Capture(m.Hand(back), m.S)) == ledger,
              "rearmed gun unavailable or transient state changed ledger");
        var reset = new GameSession();
        reset.Begin(new Passage { name="Reset", design=m.S.design, crew=3, raid=false }, Ledger.Capture(m.Hand(mate), m.S));
        Check(reset.Vessel.id == m.S.id && reset.Input(new Order { op="room", n=(int)Room.Gun, m=0 }) &&
              reset.Vessel.ammo == 70 && reset.State.PostDelay(reset.Vessel, reset.Self) == 0 &&
              m.W.PostDelay(m.S, Room.Gun, 0) > 0, "same hull ID after session reset leaked or erased a live reload");
        Console.WriteLine("PASS reconnect, longer of hand/post, independent lookout/mark/field/lance, dock denial, restock and cast off; ledger unchanged, new session ready");
    }

    static void CaptureAndRescue() {
        var m = new Match(3);
        var rival = m.Join(0); var third = m.Join(0); int target = third.Vessel.id;
        var pick = m.Team[1]; var prize = m.W.Find(rival.Vessel.id);
        m.Tick(183); m.Press(rival, "assist"); m.Press(rival, "gun:1");
        int fired = m.W.frame;
        m.Order(rival, "fire", m.S.id, 1, 1); m.Order(m.Host, "special", prize.id, (int)Area.Drive);
        m.Tick(18); m.Order(m.Host, "board", prize.id); m.Order(rival, "yield");
        m.Order(m.Host, "execute", prize.id); m.Order(m.Host, "appoint", prize.id, pick.Id);
        m.Order(m.Host, "command", prize.id, 0); // release the escort; keep its broadside on the third ship
        m.Sync(); m.Press(pick, "gun:1"); m.Sync();
        Check(pick.Vessel.id == prize.id && pick.Self.rank == 2 && pick.Self.delay == 0 &&
              pick.State.PostDelay(pick.Vessel, pick.Self) > 0 && rival.Self.exiled, "prize lost its reload");
        var mount = World.Muzzle(prize.design, 1);
        Check(World.InBatteryArc(prize, mount, m.W.Find(target).p - prize.At(mount.x, mount.y, mount.z)),
              "prize must have a legal firing solution before the denial");
        Decline(m, pick, target, 0);
        m.Tick(fired + 203 - m.W.frame); Decline(m, pick, target, 2);
        m.Tick(1); m.Order(pick, "fire", target, 1, 1);
        m.Until(() => !m.Hand(rival).exiled, 70, "rescued crew did not return"); m.Sync();
        Check(rival.Vessel.id != prize.id && rival.Vessel.ammo == 70 && rival.Self.delay == 0 &&
              rival.State.PostDelay(rival.Vessel, Room.Gun, 1) == 0 && pick.State.PostDelay(pick.Vessel, pick.Self) > 0,
              "rescue inherited a lock or unlocked the captured battery");
        m.Press(rival, "gun:1"); m.Order(rival, "fire", target, 1, 2);
        Check(m.W.Find(rival.Vessel.id).ammo == 69 && prize.ammo == 68, "cross-hull charge");
        Console.WriteLine("PASS capture: inherited missile lock until +204t; same post on the rescue hull independently usable");
    }

    static void RelaunchWhileHot() {
        var m = new Match(3); var old = m.S;
        var enemy = m.Join(0); int target = enemy.Vessel.id;
        var guns = new[]{enemy, m.Join(target), m.Join(target), m.Join(target)};
        var gunner = m.Team[1]; m.Tick(183);
        m.Press(gunner, "gun:0"); m.Order(gunner, "fire", target, 1, 1);
        for (int i = 0; i < guns.Length; ++i) {
            m.Press(guns[i], "gun:" + (2*i+1)); m.Order(guns[i], "fire", old.id, 1, 1);
        }
        m.Until(() => old.Lost(), 25, "four missiles did not split hull");
        m.Order(m.Host, "relaunch", ok:false);
        m.Until(() => old.wreck <= 25, 160, "wreck timer");
        m.Order(m.Host, "relaunch"); m.Sync();
        Check(m.W.PostDelay(old, Room.Gun, 0) > 0 && gunner.Vessel.id != old.id && gunner.Self.delay == 0 &&
              gunner.State.PostDelay(gunner.Vessel, Room.Gun, 0) == 0 && gunner.Vessel.ammo == 70,
              "recommission inherited the lost hull clock");
        m.Press(gunner, "gun:0"); m.Order(gunner, "fire", target, 1, 2);
        Check(m.S.ammo == 69 && m.S.protection == 0, "fresh shot did not commit new life");
        Console.WriteLine("PASS split and relaunch before old missile lock elapsed: fresh hull and gunner fired immediately");
    }
}
