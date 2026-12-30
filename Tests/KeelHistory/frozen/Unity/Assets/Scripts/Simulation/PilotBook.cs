using static Solar.Orbit;
using M = System.MathF;

namespace Solar {
    public static class PilotBook {
        // Action ranges from Exchange; the helm's braking distances are shorter.
        const int PortReach = 99, MineReach = 54;
        const int Width = 68;

        // A zero lock is the standalone chart (no Instruments snapshot). It can
        // estimate a suggested leg, but cannot assert that M targets that rock.
        public static string Report(World w, Ship s, Hand h, int locked = 0) {
            if (w == null || s == null || h == null || s.docked || s.mode != Mode.Sailing ||
                h.ship != s.id || h.exiled || h.hp <= 0 || h.aboard != 0 || h.contract < 1 || h.contract > 3) return "";
            bool earned = h.progress > 0;
            if (!earned && (h.contract == 3 || h.job != 0 || h.room == Room.Boarding)) return "";
            int assigned = s.leader == 0 ? 0 : s.order;
            int course = assigned != 0 ? assigned : s.nav;
            if (assigned != 0 && earned != (assigned == -1)) return "";
            if (course == -1 || course == 0 && (earned || locked == -1 && w.Leaks(s) > 0))
                return Leg(w, s, h, locked, course, null);

            // A new lock does not change the helm or interrupt an existing cut.
            int target = course != 0 ? course : h.mine != 0 ? h.mine : locked;
            var node = w.nodes.Find(n => n.id == target);
            if (course != 0 && node == null) return ""; // Ship intercept, not a deposit.
            // The pilot can still be easing into a berth after the tether holds.
            if (earned && s.v.Length() <= 8 && V.Distance(s.p, node.p) <= MineReach)
                return Leg(w, s, h, locked, course, null);
            bool gold = h.contract == 2;
            bool available = Available(node, s);
            if (assigned != 0 && (!available || node.gold != gold)) return "";
            if (course != 0) {
                // A claimed deposit is still a valid intercept. Keep its own ETA
                // and exposure until the captain actually replots.
                if (!available && !Claimed(node, s)) return Replot(w, s, h, "Unavailable");
            } else {
                if (Claimed(node, s)) return Replot(w, s, h, "#" + node.id + " claimed");
                if (!available || node.gold != gold) node = Nearest(w, s, gold);
                if (node == null || h.mine != 0 && !Cutting(w, s, node)) return "";
            }
            return Leg(w, s, h, locked, course, node);
        }

        static string Leg(World w, Ship s, Hand h, int locked, int course, Deposit node) {
            bool home = node == null;
            bool claimed = Claimed(node, s);
            bool detour = !home && (claimed || node.gold != (h.contract == 2) || h.progress > 0);
            bool cutting = !home && !detour && Cutting(w, s, node);
            if (!w.Destination(s, home ? -1 : node.id, out V point, out float stop)) return "";
            string dest = home ? "Anchorage" : claimed ? "#" + node.id + " claimed" : Label(node);
            bool close = V.Distance(s.p, point) <= (home ? PortReach : MineReach);
            var risk = Exposed(w, s, s.p, 0);
            V berth = s.p;
            float seconds = 0;
            string wind = "";
            if (!close) {
                seconds = M.Ceiling(SailingTime(w, s, point, home, stop, ref risk, out wind, out berth));
                dest += " / ETA ~" + (int)seconds + "s";
            }
            float cut = home || detour ? 0 : node.duration - (cutting ? node.progress : 0);
            float exposed = home ? M.Max(seconds, s.combat) : seconds + cut;
            if (risk == Threat.None) risk = Exposed(w, s, berth, exposed);
            bool air = AirRisk(w, s, seconds + cut, home ? s.combat : 0);
            string status, detail = "";
            if (home) {
                status = DockStatus(w, s, h, close);
                if (course > 0 && status == "" && World.Helm(h, s)) status = " / P to return";
            } else if (detour) {
                if (h.progress == 0) status = Alternative(w, s, h);
                else status = World.Helm(h, s) ? " / P for Anchorage" : " / delivery due";
            } else {
                detail = cutting ? " / cutting / " + (int)M.Ceiling(cut) + "s left" : " / " + node.duration + "s cut";
                if (h.Outside() && h.tank < exposed + 2) status = " / 2 refill";
                else if (cutting || h.walk != 0 || h.Outside()) status = "";
                else if (locked != 0 && locked != node.id) status = course == 0 ? " / select" : " / reselect";
                else if (close && !air && risk == Threat.None && w.Leaks(s) == 0) status = MineStatus(w, s, h, node, locked);
                else status = "";
            }
            return Line(dest, status, detail, wind, air, risk);
        }

        static string MineStatus(World w, Ship s, Hand h, Deposit n, int locked) {
            if (s.leader != 0 && s.order != 0 || h.mine != 0 || h.rank == 2 && !World.Helm(h, s)) return "";
            if (Holding(w, s, n)) return locked == 0 ? " / If locked: Mine now" : " / Mine now";
            if (s.nav == n.id) return " / braking";
            return h.rank == 2 ? " / Brake to 8 m/s" : " / wait for stop";
        }

        static string Label(Deposit n) => (n.gold ? "Gold #" : "Iron #") + n.id;

        static string Alternative(World w, Ship s, Hand h) {
            bool gold = h.contract == 2;
            var other = Nearest(w, s, gold);
            if (other == null) return " / no free " + (gold ? "gold" : "iron");
            return (World.Helm(h, s) ? " / replot " : " / job: ") + Label(other);
        }

        static string Replot(World w, Ship s, Hand h, string problem) =>
            Line(problem, Alternative(w, s, h), "", "", false, Exposed(w, s, s.p, 0));

        static string Line(string dest, string status, string detail, string wind, bool air, Threat risk) {
            string warnings = air ? " / air risk" : "";
            int room = Width - dest.Length - status.Length - warnings.Length;
            if (risk != Threat.None)
                warnings += risk == Threat.Intercept && room >= " / intercept risk".Length ? " / intercept risk" : " / gun risk";
            room = Width - dest.Length - warnings.Length;
            if (status.Length > room) status = status.StartsWith(" / replot") ? " / replot" : "";
            if (status.Length + detail.Length <= room) status += detail;
            if (wind != "" && 3 + wind.Length + status.Length <= room) dest += " / " + wind;
            return dest + status + warnings;
        }

        // LifeSupport drains before each robot seals. Mirror its per-tick float
        // rounding and the combat countdown: the last live tick must permit O.
        static bool AirRisk(World w, Ship s, float seconds, float combat) {
            int tick = 0, end = (int)M.Round(seconds / World.Dt);
            float air = s.air;
            while (tick < end || combat > 0) {
                int leaks = 0, next = int.MaxValue;
                foreach (var hole in w.holes) {
                    if (hole.ship != s.id || !hole.open) continue;
                    if (hole.done != 0) {
                        int seal = System.Math.Max(1, hole.done - w.frame);
                        if (seal <= tick) continue;
                        next = System.Math.Min(next, seal);
                    }
                    leaks++;
                }
                if (leaks == 0) return false;
                float drain = World.Dt * .83f * leaks;
                while (tick < next && (tick < end || combat > 0)) {
                    air -= drain;
                    if (air <= 0) return true;
                    combat -= World.Dt;
                    tick++;
                }
            }
            return false;
        }

        // A protected attacker drops its own grace on firing. A drifting hull
        // can still fire batteries, but only a sailing helm can launch a lance.
        enum Threat { None, Guns, Intercept }

        static Threat Exposed(World w, Ship s, V position, float seconds) {
            if (s.protection > seconds) return Threat.None;
            foreach (var rival in w.ships) {
                if (rival.docked || rival.Faction() == s.Faction() ||
                    rival.mode != Mode.Sailing && rival.mode != Mode.Drifting) continue;
                if (rival.ammo < 1 && (rival.mode != Mode.Sailing || rival.special > seconds)) continue;
                if (V.Distance(position, rival.p) > 510 || !World.Sight(position, rival.p)) continue;
                return rival.mode == Mode.Drifting || rival.protection > 0 || s.protection > 0 ? Threat.Guns : Threat.Intercept;
            }
            return Threat.None;
        }

        // Estimate along the orbital arc, not the chord through Earth. Sample the
        // changing wind in the local direction of travel as the ship advances.
        static float SailingTime(World w, Ship s, V point, bool home, float stop, ref Threat risk, out string wind, out V berth) {
            V up = s.Up(), horizontal = point.Plane(up);
            // An exact antipode has no unique tangent. The pilot holds its bow.
            V tangent = horizontal.Length() < .01f ? s.f : horizontal.Unit();
            float alignment = V.Dot(Wind(s.p, w.Time()), tangent);
            wind = alignment > .25f ? "tailwind" : alignment < -.25f ? "headwind" : "crosswind";
            float rig = w.Rigging(s);
            float speed = s.Cruise() * rig * s.Power() * (1 + s.rig * .06f) * M.Max(.65f, 1 - w.Loss(s, Area.Drive) * .01f);
            float yaw = (s.design == 10 ? .79f : .99f) * (.4f + .6f * rig) * s.Power();
            float turn = M.Acos(Clamp(V.Dot(s.f, tangent), -1, 1));
            float elapsed = M.Max(0, turn - 1) / yaw + M.Max(0, 1 - V.Dot(s.v, tangent) / speed) / 2.6f;
            float radius = point.Length();
            float angle = M.Atan2(horizontal.Length(), V.Dot(up, point));
            float arc = M.Max(0, angle - (home ? PortReach : stop) / radius);
            // Limit spacing in both metres and time so damaged ships still sample gusts.
            int steps = 1 + (int)(arc * radius / M.Min(180, speed * 5));
            float segment = arc * radius / (steps * speed);
            for (int i = 0; i < steps; ++i) {
                float a = arc * (i + .5f) / steps;
                float c = M.Cos(a), t = M.Sin(a);
                V pos = (up * c + tangent * t) * radius;
                V course = tangent * c - up * t;
                float mid = elapsed + segment * .5f;
                float force = 1 + .16f * V.Dot(Wind(pos, w.Time() + mid), course);
                elapsed += segment / force;
                if (risk == Threat.None) risk = Exposed(w, s, pos, mid);
            }
            // Docking needs only the 99 m envelope, not zero speed or matching
            // altitude. The helm brakes 81 m short of port in the tangent plane.
            // Horizontal projection also vanishes at the antipode. Only a short
            // approach should reduce the stand-off used for docking clearance.
            float offset = M.Min(stop, angle * radius);
            float clearance = home ? M.Sqrt(PortReach * PortReach - offset * offset) : 0;
            float climb = M.Max(0, M.Abs(radius - s.p.Length()) - clearance) / (17 * rig);
            elapsed = M.Max(climb, elapsed) + (home ? 0 : .6f);
            // The pilot holds off the centre of the deposit. A rival can cover
            // the working berth but not the rock when our grace ends mid-cut.
            float hold = M.Max(0, angle - stop / radius);
            berth = (up * M.Cos(hold) + tangent * M.Sin(hold)) * radius;
            return elapsed;
        }

        static string DockStatus(World w, Ship s, Hand h, bool close) {
            foreach (var p in w.people) {
                if (p.aboard == s.id) return " / boarders";
                if (p.ship == s.id && p.aboard != 0) return " / crew away";
            }
            if (s.combat > 0) return " / dock locked " + (int)M.Ceiling(s.combat) + "s";
            if (!close) return "";
            return World.Helm(h, s) ? " / Dock now" : " / captain to helm";
        }

        internal static bool Available(Deposit n, Ship s) => Live(n) && !n.ClaimedByOther(s);
        internal static bool Claimed(Deposit n, Ship s) => Live(n) && n.ClaimedByOther(s);

        static bool Live(Deposit n) {
            if (n == null || n.cool != 0 || n.worth <= 0 || n.duration <= 0) return false;
            float radius = n.p.Length();
            return radius >= Floor - .001f && radius <= Ceiling + .001f;
        }

        // Ownership lasts until Extract runs again after a cancellation or disconnect.
        internal static bool Cutting(World w, Ship s, Deposit n) {
            if (n.owner != s.id || s.v.Length() >= 9 || V.Distance(s.p, n.p) > MineReach) return false;
            foreach (var p in w.people)
                if (p.ship == s.id && p.mine == n.id && p.hp > 0 && !p.exiled && p.aboard == 0) return true;
            return false;
        }

        internal static bool SafeCut(World w, Ship s, float remaining) =>
            w.Leaks(s) == 0 && Exposed(w, s, s.p, remaining) == Threat.None;

        internal static bool Holding(World w, Ship s, Deposit n) {
            if (s.nav != 0 || s.throttle != 0 || s.v.Length() > 8) return false;
            var pilot = w.Captain(s.id);
            if (pilot != null && World.Helm(pilot, s) && pilot.until > w.frame && (pilot.axes.z != 0 || pilot.axes.y != 0)) return false;
            // Even at legal speed, coasting out through the tether cancels the cut.
            return V.Distance(s.p + s.v * (1 / 2.6f - World.Dt), n.p) <= MineReach;
        }

        internal static Deposit Nearest(World w, Ship s, bool gold) {
            Deposit best = null;
            float range = float.PositiveInfinity;
            foreach (var n in w.nodes) {
                if (n.gold != gold || !Available(n, s)) continue;
                if (Cutting(w, s, n)) return n;
                float d = V.Distance(s.p, n.p);
                if (d < range || d == range && n.id < best.id) {
                    best = n;
                    range = d;
                }
            }
            return best;
        }
    }
}