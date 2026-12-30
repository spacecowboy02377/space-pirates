using System;
using System.Linq;
using Solar;

static partial class Succession {
    // Aim at the hull; the damage has to travel via the real projectile solver and life support.
    static void Salvo(Match m, GameSession gunner, GameSession[] mates, Ship target) {
        Ship from = m.W.Find(m.H(gunner).ship);
        Penalty(from, "before shot");
        Check(target.hull == 100 && target.mode == Mode.Sailing && World.Enemy(from, target), "need intact, vulnerable rival");
        int side = V.Dot(target.p - from.p, from.Right()) > 0 ? 1 : 0;
        m.Do(gunner, "special", target.id, (int)Area.Hull);
        Near(m.W.shots.Single().damage, 33.6f, "deserter lance");
        for (int i = 0; i < mates.Length; i++) {
            m.RoomAt(mates[i], Room.Gun, side + i * 2);
            m.Do(mates[i], "fire", target.id, (int)Area.Hull, 1);
            Near(m.W.shots.Last().damage, 24.8f, "deserter missile");
        }
        Check(m.W.shots.All(s => s.owner == from.id && s.target == target.id), "wrong shooter/target");
        m.WaitFor(() => m.W.shots.Count == 0, 60, "salvo transit");
        m.Sync();
    }
    static string BoardingVictory() {
        var f = new Fleet();
        var m = f.M;
        var b = f.LeftCaptain;
        var s = f.Left;
        var mates = f.Appoint(s, b);
        Desert(m, b, s);
        Salvo(m, b, mates, m.Home);
        Check(m.Home.mode == Mode.Drifting, $"need disabled flagship; hull={m.Home.hull} mode={m.Home.mode}");
        Near(m.Home.hull, 16.8f, "combined real projectile damage");
        Penalty(b.Vessel, "disable");
        m.Do(b, "board", m.Home.id);
        m.No(b, "strike", f.Mate.Id, k: 1); // boarder cannot shoot into lower cabin
        m.RoomAt(f.FormerOfficer, Room.Lookout, 3);
        Check(m.H(f.FormerOfficer).rank == 0, "former officer must be a deckhand");
        m.Do(f.FormerOfficer, "strike", b.Id, k: 1); // the narrow anti-boarding exception
        Near(m.H(b).hp, 208, "lookout defence");
        m.Do(m.Host, "strike", b.Id, k: 1);
        Near(m.H(b).hp, 158.4f, "opposing captain sidearm");
        int shots = 0;
        while (m.Host.Self.hp > 0 && shots < 8) {
            if (shots > 0) m.Tick(21);
            m.Do(b, "strike", m.Host.Id, k: 1);
            shots++;
            if (shots == 1) Near(m.Host.Self.hp, 240 - 39.68f, "penalized captain shot");
            Penalty(s, "boarding duel");
        }
        m.Sync();
        Check(shots == 7 && m.Home.mode == Mode.Surrendered && b.Self.kills == 1 && s.claims == 0, "captain down must present terms, not reward early");
        Penalty(b.Vessel, "surrender before settlement");
        int held = m.Home.cargo;
        m.Do(b, "accept", m.Home.id);
        m.No(b, "accept", m.Home.id);
        m.Sync();
        Check(!b.Vessel.deserter && b.Vessel.Power() == 1 && s.claims == 1 && s.cargo == held + 105 &&
              m.Home.mode == Mode.Prize && m.Host.Self.rank == 0, "capture did not restore exactly once");
        m.Tick(21);
        m.Do(m.Host, "mutiny");
        m.RoomAt(b, Room.Cabin);
        m.Do(b, "strike", m.Host.Id, k: 1);
        Near(m.Host.Self.hp, 120 - 49.6f, "post-victory sidearm");
        return $"hull=16.8 boarderHP={m.H(b).hp:F1} shots={shots} sidearm=39.68->49.60 power={s.Power():F2} claims={s.claims} frame={m.W.frame}";
    }
    // Losing a ship must not be a shortcut to full power. The replacement must win under its own ID.
    static string LossAndRecovery(bool rescue) {
        var f = new Fleet();
        var m = f.M;
        var captain = f.LeftCaptain;
        var old = f.Left;
        var mates = f.Appoint(old, captain, 4);
        Desert(m, captain, old);
        if (rescue) {
            m.WaitFor(() => m.Home.special == 0, 550, "flagship reload");
            m.Do(m.Host, "special", old.id, (int)Area.Drive);
            m.WaitFor(() => old.mode == Mode.Drifting, 24, "second drive hit");
            m.Do(m.Host, "board", old.id);
            m.Do(captain, "yield");
            m.Do(m.Host, "execute", old.id);
            m.Sync();
            Check(captain.Self.exiled && mates.All(p => p.Self.exiled), "crew not awaiting rescue");
            m.No(captain, "relaunch");
            m.WaitFor(() => !m.H(captain).exiled, 245, "rescue");
        } else {
            var defenders = new[] { m.Host, f.Mate, f.Guard, f.FormerOfficer };
            for (int i = 0; i < defenders.Length; i++) {
                m.RoomAt(defenders[i], Room.Gun, 2 * i);
                m.Do(defenders[i], "fire", old.id, (int)Area.Hull, 1);
            }
            m.WaitFor(() => old.mode == Mode.Split, 40, "deserter loss to live broadside");
            m.No(captain, "relaunch");
            m.Tick(155);
            m.Do(captain, "relaunch");
        }
        m.Sync();
        var next = m.W.Find(captain.Self.ship);
        Check(next.id != old.id && mates.All(p => p.Self.ship == next.id) && next.claims == 0 && m.Home.claims == 1, "new hull or payout");
        Ranks(m, next, captain, 4);
        Penalty(captain.Vessel, "replacement");
        if (rescue) { // Rescue is astern of the flagship; turn for a broadside using helm inputs only.
            for (int n = 0; n < 6; n++) {
                m.Move(captain, 1, 0);
                m.Tick(12);
            }
            m.Do(captain, "brake");
        }
        Salvo(m, captain, mates, m.Home);
        Check(m.Home.mode == Mode.Split && next.claims == 1 && !captain.Vessel.deserter && captain.Vessel.Power() == 1,
              $"replacement did not win: enemy mode={m.Home.mode} hull={m.Home.hull} claims={next.claims} power={next.Power()}");
        return $"rescue={rescue} hull=#{old.id}->#{next.id} humans={m.W.Count(next.id)} power=0.80->1.00 claims={next.claims} frame={m.W.frame}";
    }
    static string GunneryVictory(bool previousPrize) {
        var f = new Fleet(true);
        if (previousPrize) f.TakeSecond();
        var m = f.M;
        var shooter = f.LeftCaptain;
        var winner = f.Left;
        var rival = f.Right;
        var mates = f.Appoint(winner, shooter, 4);
        if (previousPrize) {
            f.Appoint(rival, f.RightCaptain);
            Desert(m, f.RightCaptain, rival);
        }
        Desert(m, shooter, winner);
        m.Do(m.Host, "course", m.W.nodes[0].id);
        m.WaitFor(() => m.Home.p.z > 60, 210, "flagship clear of crossfire");
        m.Do(m.Host, "brake");
        Ranks(m, rival, f.RightCaptain, 3);
        Check(winner.claims == 0 && winner.cargo == 0 && rival.cargo == 0, "expected fresh engagement");
        Salvo(m, shooter, mates, rival);
        Check(rival.mode == Mode.Split && m.W.Count(rival.id) == 3, $"salvo failed to destroy rival: {rival.mode} HP={rival.hull}");
        string detail = $"previousPrize={previousPrize} victim=#{rival.id} mode={rival.mode} humans={m.W.Count(rival.id)} killer=#{winner.id} claims={winner.claims} cargo={winner.cargo} power={shooter.Vessel.Power():F2} frame={m.W.frame}";
        Check(winner.claims == (previousPrize ? 0 : 1) && winner.cargo == (previousPrize ? 0 : 26), "duplicate or missing payout " + detail);
        Check(!shooter.Vessel.deserter && shooter.Vessel.Power() == 1, "defeated crewed enemy but still penalized: " + detail);
        return detail;
    }
}
