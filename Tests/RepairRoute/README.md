# RepairRoute — command checks

From the project root in Git Bash, with the local .NET 8 SDK:

- `python -B Tests/RepairRoute/run.py --patch` applies `Evidence/RepairRoute/route.patch` with zero fuzz **only to a temporary copy** and checks it.
- `python -B Tests/RepairRoute/run.py` checks the current sources, e.g. after integration. Before integration it should fail on the Fore/Stern strip.

This uses the SDK compiler and installed reference packs directly. It copies Simulation, Session (without transport or save-file code), Triage checks and Session/DeckChecks into a disposable directory under `Evidence/RepairRoute`. It requires neither project restore nor a running client. This tests shared commands and readouts, not rendered layout.

The Keelwing fixture hits Fore before Stern, then walks to the Fore socket. The local `use` and an explicit Fore row must restore only Fore. `repair` and on-foot `primary` must restore only Stern. A separate two-leak fixture makes Triage prefer a different job from the first free row. Other checks cover reservations, moving to cancel, stale row IDs, equal rounded losses, short walk-up travel, keel access with and without the crawlway, the residual skin job, suit and reserve warnings, and independent placement and robot deadlines.
