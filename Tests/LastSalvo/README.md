# Last Salvo · offline check and optional fresh recording

[Selected take and timeline](../../Evidence/LastSalvo/README.md) · [Game release](../../Evidence/Release042/RESULTS.md)

Run in the project root, `D:/space pirates`. There is no need to start a game to check the delivered recording. Use normal Python (assertions on), NumPy, Pillow and FFmpeg/ffprobe. The lossless plate also needs PyAV and the Windows Bahnschrift and Consolas fonts. These checks never replace a capture.

```sh
python -B Tests/LastSalvo/check.py take-10-enbi0t0a
python -B Tests/LastSalvo/controls.py
python -B Tests/LastSalvo/detail.py --check
sha256sum --check --quiet Evidence/LastSalvo/SHA256SUMS.txt
```

The first command matches the shipped [ZIP](../../Builds/Milestones/Flight-04-2.zip), whitelisted player files, recorder, source capture timestamps, gameplay trace and verification report. It fails if the hero trigger, the Starboard 1 mounts, impact order, charge history or kill and salvage tick are wrong. It checks all decoded frames at 320 × 180 grayscale; a transition needs an absolute change ≥4 on ≥0.3% of pixels. Each full second must have ≥40 changes. Video gaps must stay under 85 ms and meaningful-change gaps under 120 ms. Ten negative controls use deliberately altered copies of the trace **in memory**, including a misattributed launch and salvage preceding the explosion. `detail.py` verifies the four full-resolution source crops and checks the timing against the observed game state. The plate is specific to the selected take and local decoder/font versions.

## Optional new performance

Only on this Windows setup: keep Chrome, the existing Playwright Core tree under `Playtest/node_modules`, Node, the PortProof Python dependencies, FFmpeg and the original ZIP. Use a dedicated, existing native scratch directory. Do not overlap another `PortProof`, `GunSignal`, `BattleRead` or similar run: these reserve loopback 39494. The harness refuses a borrowed listener. No game debugging, microphone, real user profile or human multiplayer participants are needed. Use a fresh result each time; real wall-clock play, GPU driver startup and weapon drift vary. The crew may fight back or reject a shot. Do not weaken the check to admit a different outcome.

```sh
# Replace SCRATCH with the path to an existing private directory, quoted for Git Bash.
python -B Tests/LastSalvo/film.py 10 --scratch "SCRATCH" --practice
python -B Tests/LastSalvo/film.py 10 --scratch "SCRATCH"
# Replace NEW-TAKE with the newly printed directory name, not its full path.
python -B Tests/LastSalvo/sheet.py --take NEW-TAKE --preview
python -B Tests/LastSalvo/sheet.py --take NEW-TAKE
python -B Tests/LastSalvo/check.py NEW-TAKE --save
```

`--practice` takes JPEGs and is **not** eligible for the film check. For a real take, `helm.mjs` reads whitelisted game fields from incoming frames and observes the HUD, but all play goes through ordinary DOM actions or Playwright keyboard and mouse events. The launcher supplies an isolated temporary profile. The pre-input leader gives first-use compilation a chance to settle; the recorded presentation cadence is preserved through H.264 encoding. No new frames are synthesized. This is a silent WebGL canvas recording, not a screen capture, Unity build or performance benchmark.

The choreography is for **10 vs 24**: fire the helm lance, approach with Y and Enter, take over with W, brake with C, turn with A, select the fore curtain with Z and use the 4 battery shortcut. Fire once, change back to Hull, fire twice more, then change to the missile with X. Return to 1 while the missile is flying. A free helm camera keeps the wreck in view when the computer selects another contact. Distinct frames in the approved contact sheet were selected with `sheet.py --take NEW-TAKE 0.41 1.50 6.70 10.49 11.29 14.33 18.32 20.09 21.94 22.84 24.52 26.36` instead of the default interval sample. Run sheet generation once per output name; `--save` refuses to replace the existing result.
