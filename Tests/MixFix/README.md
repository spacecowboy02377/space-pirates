# MixFix — keep the opposite flank audible

From the game root with local Python/NumPy, Roslyn, .NET 8, Node and Flight's existing Playwright + Chrome:

```sh
python -B Tests/TraceMix/run.py --verify
python -B Tests/MixFix/check.py
python -B Tests/TraceMix/run.py --verify --strict
```

The first command verifies the archived commands and source hashes. Re-record with `python -B Tests/TraceMix/run.py` after a source change, when no other writer owns that evidence. The last command separately returns 2 for a confirmed upstream delivery loss; it is **not** the mixer gate. No editor, shared build, restore, hardware audio, live microphone, service, network game or save is involved. `GAME_BROWSER` can point to an installed Chromium. The private probes and browser profile are discarded. Only levels, hashes, gate results and voice metadata are retained, never speech or rendered PCM.

## Playback defect

`TraceMix` records new starts. To test which **earlier** voices survive, `check.py` selects listeners from the intact `broadside-fast` worlds at the device boundary. No event, listener position or world is rewritten. After a six-tick lead-in, frame 237 delivers the port breach, impact and missile. Starboard strikes arrive on frame 240, or 243 for the helm. `queued` delivers 237 and 240 together at the same audio time. `unskipped` uses the original three-tick tape throughout. The cabin is the recorded bot's listening position; the helm and batteries are human seats.

When the eight ordinary channels filled up, a second, stronger same-side hit could keep both copies while displacing a distinct port voice. `Evidence/MixFix/before.json` contains the two states captured from the original clients for each of six reproductions. Both clients lost the missile in every reproduction, and the breach at gun slots 1, 3, 5 and in the queued variant. Queuing could discard them before even one sample played. The test compares the unmodified pre-collision voices to that baseline and checks continuity by name, pan, pitch, start and positive non-increasing gain.

At capacity only, a hit that clears the existing same-side 75 ms / 1.2× gate now replaces its quieter cluster member rather than an unrelated voice, unless the weakest voice is already within 75 ms of its end. For the original TraceMix gunner, the weakest laser has just 22 ms left: all four new right-hand layers still survive. No extra channels, gain boost, fabricated events or changes to the pressure, radio and anti-replay paths.

## Measurement

`Evidence/MixFix/report.json` records the 84 Soundings cases and nine additional mixer checks per client plus the isolated RadioWatch results. `Radio.cs` drives two in-memory peers with 12 independent 20 ms filtered-noise blocks each. It compares the actual routed ADPCM decode sample-for-sample at managed `ProximityVoice.SetData` and in `Bridge.Hear`; the browser checks the 16 kHz PCM, timing and starts. These are controlled overlays, not speech from a recorded battle. They do not establish safety at arbitrary user microphone levels.

- `traceMix`: stereo 48 kHz pre-master reference using the real WAV bank, traced EQ, playback phase, settled gains and pan, plus scheduled radio. It measures the second delivery's next second with no new orders. `OverBeds50msDb` compares each stem's maximum 50 ms RMS with the maximum of the two ambient loops. `VsRest200msDb` compares concurrent RMS against **everything else**, including the synthetic radio. `estimated4xPeakDb` estimates intersample peaks. These are not captures of Unity's native DSP or proof of perceptual intelligibility.
- `flightOffline`: Chrome's actual stereo `OfflineAudioContext` after Flight's gain and compressor, 44.1 and 48 kHz. Compare matched renders with just the specified source silenced after allocation, or speech omitted. Measure the destination difference 8–208 ms after the collision; the compressor also responds to the change. The pre-collision differences must be negligible. Require no clipping and exact silence after starting a docked voyage over pending radio, live fire and warnings. SoundDeck supplies the browser clock and 4× meter.

## Outside the audio boundary

The 24-signal FIFO in `Unity/Assets/Scripts/Simulation/Damage.cs`, `World.Say`, still drops cannon #42 at frame 240 (`miss-ring`) and port impact #56 at frame 243 (`broadside`) before either client sees them. Ages are three and eight ticks. The TraceMix `priority` control restores selection for both listeners: on overflow, if the head is at most 12 ticks old, remove the oldest text-only `miss` (including the incoming one if necessary), otherwise use FIFO. This preserves order, cap and uncontested misses but trades a miss notice for a still-live cue. That policy belongs to the simulation owner and is **not applied here**.
