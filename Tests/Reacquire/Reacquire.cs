using Solar;
using static System.Math;

// Candidate, not compiled into either client. One instance per remote view; reset on voyage/stage reset.
// Offsets apply to copies AFTER the ordinary pose + follow update. Never feed them back into the filters.
public sealed class Reacquire
{
    readonly double ramp;
    public Reacquire(double rampMs = 200) { ramp = Max(100, Min(250, rampMs)); }
    int frame, vessel, design, viewer, slot, rank;
    Room room;
    V point, velocity, forward, debt;
    double seen, progress, start;
    float body, camera, localX, localZ;
    bool anchored, active;
    public bool Stale { get; private set; }
    public bool Active => active;

    // Shared world-side permit. Flight can receive this bit with the existing readout in a future trial.
    // There is no contact flag on the wire. Never guess that a multi-hull correction is just packet lag.
    public static bool Permit(bool remote, World w, Hand h, Ship s, Readout ui) =>
        remote && w != null && h != null && s != null && ui != null && w.ships.Count == 1 && w.ships[0] == s &&
        h.ship == s.id && h.aboard == 0 && h.room == Room.Deck && !ui.recovering &&
        h.hp > 0 && h.respawn == 0 && !h.exiled && !h.rebel && h.delay == 0 && h.mine == 0 &&
        s.mode == Mode.Sailing && !s.docked && s.wreck == 0 && s.protection == 0 &&
        s.combat == 0 && s.focus == 0 && w.shots.Count == 0 && !ui.defending && ui.foe == 0 &&
        string.IsNullOrEmpty(ui.sightNote) && ui.tab == 0 && s.p.Finite() && s.v.Finite() && s.f.Finite() &&
        s.p.Length() > Orbit.Floor + 72 && s.p.Length() < Orbit.Ceiling - 72;

    // now: monotonic display milliseconds, not simulation time. cut includes local fire/trim/focus,
    // pending action, camera changes, suspension, non-peer views and any lifecycle discontinuity.
    public (V root, V eye) Step(double now, int tick, Hand h, Ship s, bool permit, bool cut,
                               V rootBefore, float rootAlpha, float eyeAlpha)
    {
        Stale = false;
        bool same = anchored && permit && !cut && now >= seen && now - seen <= 75 && tick >= frame &&
            s.id == vessel && s.design == design && h.id == viewer && h.room == room &&
            h.rank == rank && h.slot == slot && h.x == localX && h.z == localZ;
        int ticks = tick - frame;
        if (same && ticks == 0 && V.Distance(point,s.p) > .001f) same = false;
        if (!same) active = false;
        if (!anchored || tick != frame)
        {
            double gap = now - progress;
            // Navigation transports altitude with pitch, not radial v. Check both components separately.
            bool coast = same && ticks <= 36 && V.Dot(forward, s.f) > .99f && V.Distance(velocity, s.v) < 9 &&
                Abs(s.p.Length() - point.Length()) < 2 &&
                V.Distance(s.p, point + (velocity.Plane(point.Unit()) + s.v.Plane(s.Up())) * (ticks / 60f)) < 2.5f;
            if (!coast) active = false;
            // Only snap-class raw jumps, independent of Flight’s existing lead.
            if (coast && !active && gap >= 300 && gap <= 1250 && ticks >= 9 &&
                V.Dot(s.p - point,s.p - point) > 2600)
            {
                debt = s.p - rootBefore;
                active = debt.Length() >= 12 && debt.Length() <= 72;
                start = seen;
                body = camera = 0;
            }
            anchored = true; frame = tick; progress = now;
            if (permit && !cut)
            {
                vessel = s.id; design = s.design; viewer = h.id; slot = h.slot; rank = h.rank; room = h.room;
                point = s.p; velocity = s.v; forward = s.f; localX = h.x; localZ = h.z;
            }
            else vessel = 0;
        }
        else if (!same) vessel = 0; // A cut on a duplicate poisons this whole tick.
        seen = now;
        Stale = vessel != 0 && now - progress >= 300;
        double age = now - start;
        if (!active || age >= ramp + 100) { active = false; return default; }
        // Remove each stock filter's response to *only* the held displacement and replace it with
        // the same finite ramp. The camera otherwise falls a full time constant behind the deck.
        body += (1 - body) * rootAlpha;
        camera += (body - camera) * eyeAlpha;
        // Integrate a trapezoidal speed curve (one fifth accelerating, three fifths cruising).
        float x = (float)Min(1, age / ramp), side = Min(x, 1-x);
        float half = side < .2f ? side*side*3.125f : (side-.1f)*1.25f;
        float q = x < .5f ? half : 1-half;
        float fade = (float)Min(1, (ramp + 100 - age) / 100);
        return (debt * ((q - body) * fade), debt * ((q - camera) * fade));
    }
}
