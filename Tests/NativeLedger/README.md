# Native solo ledger — managed controller checks

Run from the game root on Windows with the installed .NET 8 SDK:

```console
python -B Tests/NativeLedger/run.py --api --evidence
python -B Tests/NativeLedger/run.py --api --proposal --evidence
```

The first command tests current source. The second stages parent-review changes **only** in disposable copies of `Client/Flight.cs` and `Session/SoloSlot.cs`. It stops if the source anchors have changed. After integration use the first command, not `--proposal`. A failure in either compiled branch returns nonzero. `--evidence` writes `current.txt` or `proposal.txt` and, for the proposal only, both `*.cs.patch` diffs under `Evidence/NativeLedger`. `--api` adds a C# 9 / .NET Standard 2.1 compile against installed Unity 2022.3.57f1 managed references and the existing HDRP reference assemblies in `Tests/UnityCompile`; omit it if those are unavailable. The managed tests use Roslyn directly, without restore or Unity startup.

`NativeLedger.csproj` still runs the original low-level slot checks. The new files are gated by `NATIVE_LEDGER`. The separate runner links the actual `Flight.cs`, `Simulation`, `Session`, `Direct` and voice code. It reuses `Tests/RadioWatch/Lab.cs` for in-memory wire and device/renderer stand-ins. `Boundary.cs` supplies volatile preferences, an isolated `Application.persistentDataPath`, non-throwing exception logging and a **managed substitute** for `JsonUtility`. The two builds exercise the normal .NET and `UNITY_5_3_OR_NEWER` save validation branches on the same controller. They do not run a native serializer, Unity, player, browser, network service or real audio.

All saves and binaries live under a fresh `Evidence/NativeLedger/work-*` directory removed on exit. No save path is accepted. The cross-process check terminates only its own managed child after the second paid `Flight.Press` returns, while the lease is held. It tests restart durability, not power loss mid-write. Missing and malformed files, abandoned temporary files, real Windows read/replace locks, external restores, forced retry and private crew shopping are separate cases. Receipts are checked through `Flight.Toast` on the first controller update, not rendered pixels.

The `Flight.cs` proposal retries pending port writes before a subsequent action can leave port or change the purchase, and clears the stale cooldown on success. Background retries remain throttled. The `SoloSlot.cs` proposal touches only Unity-conditional validation. It retains the exact-serialization fast path; otherwise it checks the complete typed field set against the decoded canonical ledger, rejects duplicate keys, and permits compatible ordering, whitespace and extension metadata. It uses .NET Standard framework APIs, not a new package. No reset action, save location, controls or player options are added.
