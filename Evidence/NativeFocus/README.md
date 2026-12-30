# Native controller acceptance

**Two byte-identical offline replays: HelmPause 38/38, RadioWatch managed 21/21, NativeFocus 27/27.** `results.txt` and `replay.txt` include the Flight hash, separate linked-source fingerprints and process exits. `baseline.txt` reproduced 22 failing assertions and both open controller findings on the pre-fix Flight. The `red-*.txt` traces are incremental, pre-fix test runs for the named behaviors, not outstanding failures.

From `D:/space pirates` in Git Bash:

```sh
python -B Tests/NativeFocus/run.py --out check.txt
```

To run one suite add `--suite HelmPause`, `--suite RadioWatch` or `--suite NativeFocus`. The runner uses the local .NET 8 compiler directly (optimized, warnings as errors, no restore or shared build). Each run copies the RadioWatch C# harness privately, links the actual Flight, ProximityVoice, voice codec, Direct, session and simulation sources, and removes its own temporary build tree. The managed RadioWatch entry point runs in strict mode and links the real Bridge against in-memory peers. Solo checks inject an in-memory GameSession and Instruments; the lab fails if a save directory is requested.

- Controller and radio were driven in both orders. No partial speech crossed options, admission, a missing vessel, mute, blur, suspension, death or relaunch in the tested transitions. Admission requires a usable hand and vessel. A complete snapshot can restore the readout at the same frame number. The controller uses the radio's synchronous disable cleanup to discard partial capture; this also clears existing playback slots on that transition. The receiver is re-enabled for new incoming speech in online options.
- Host, guest and solo checks cover overlapping focus and suspension, a simulated input reset with regenerated key-downs, per-key release, station changes, immediate remote neutral, solo fractional time, and online polling. The host repays active time in batches of at most eight ticks. The four hulls matched the 60 Hz position and direction after six one-second stalls with held W+D and intervening catch-up pumps. The six-second clock reached 180 ticks at each of nine scripted rates. A guest gun order included the full 630 ms of held aim.
- No Unity editor/player, real devices, real transport, browser/JS, saves or services were used. The lab simulates callbacks, key states, microphone, DSP, rendering, preferences and Wire. Actual Unity scheduling, platform input and audio behavior, camera dragging, save I/O and network latency remain unverified. The native tests do not close or retest the separate browser audio finding.
