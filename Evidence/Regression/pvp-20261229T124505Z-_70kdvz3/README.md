# PvP compatibility probe — not the final tier

The [initial run](summary.json) correctly returned 1. [MountLock](MountLock.log) passed its fire-boundary cases but failed three independent lifecycle setups. A separate [in-memory diagnostic](MountCompatibility.log) issued the same station commands before and after the next ordinary snapshot, without modifying the suite or game:

- `DuelAndRespawn`: at host tick 587, the guest was still on 585 with zero HP. No station packet was sent.
- `ReconnectAndDock`: at tick 186 the host's station revision was 1 and the guest's was 0. The old room precondition failed.
- `CaptureAndRescue`: at tick 204 the host had assigned ship 36 and the guest still saw ship 1. The old room precondition failed.

All three commands succeeded after the next published snapshot. This does **not** turn the original red result green. The final plan leaves that unfiltered suite out and tests actual guest readiness at the handover boundary with `ReadyTiming`. No network or client display was involved.
