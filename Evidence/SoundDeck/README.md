# SoundDeck 33 — Flight browser SFX

**Pass at 48 and 44.1 kHz. No runtime fix proposed.** Flight has a persisted **Sound on/off** switch (`sc-muted`), not a variable volume control. Both labels, stored states and initial master gains (0.67 / 0) agreed after reload. Changing graphics did not unmute. With sound off at launch, all 20 bank clips were exercised with **zero nonzero output samples**. Muting during fire fades rather than hard-cuts: below −60 dBFS after about 162 ms; digital silence by about 344 ms, including subsequent rounds.

| Final stereo destination | 48 kHz | 44.1 kHz |
|---|---:|---:|
| 12-ship combat peak, dBFS | −9.456 | −9.425 |
| Highest sample in all scenarios, dBFS | −9.237 | −9.217 |
| Highest estimated 4× intersample peak, dB | −9.192 | −9.201 |
| Same tear + impact: gun / cabin / near-vacuum cabin, RMS dBFS | −28.81 / −31.69 / −38.87 | −28.83 / −31.70 / −38.88 |
| Critical warning contribution vs combat without it, dB RMS | −8.16 | −8.23 |

- No non-finite or clipped samples among 15,288,600 channel samples. The packed recording contains 103 distinct events across 80 ticks, including 15 initial history entries. The mixer started 40 fresh cues, capped ordinary effects at eight and kept the warning separate. Repeated copies of a recorded moving-gunner sequence following Space → `primary` produced one cannon, one breach and one impact.
- Helm → cabin → helm changed the ambient low-pass from 6,267 to 1,676 Hz and back. At 2.97 kPa the same cabin’s ambience fell 12.96 dB; the strike remained 30.57 dB above it. The warning changed the actual compressed output (−39.09 dBFS RMS difference); it sat below the concurrent barrage. This is a measurement, not a claim about perceived audibility.
- Solo pause left wind/engine running near −52.3 dBFS RMS; frozen snapshots did not retrigger shots. Resume played fresh fire once. The split went quiet, rescue restored ambience without replaying history, and leave/disconnect settled to exact zero. Per rate, the main context handled **19 launches, 398 starts, 398 ended events**. All 15 post-GC checks retained only the master gain and compressor, no effect-node wrappers. Mute attenuates output; it does not prevent node creation.

## Scope and reproduction

`node Tests/SoundDeck/check.mjs` from the game root. Chrome 159.0.8154.113, installed Playwright, native stereo `OfflineAudioContext` after the actual Flight master/compressor. Real menu, keyboard and pause events; in-memory replay transport and inert renderer. No server, device, voice, live game, save, build, exported waveform or runtime edit. File hashes and recording dependencies: `inputs.json`. Measurements: `mix-48000.json`, `mix-44100.json`; null level means digital zero. The 4× estimate uses 32-tap windowed sinc, not a certified meter.

FleetPerf supplies the original .NET battle, split and rescue packets. Salvos supplies the swept shot; its priming view withholds the cannon event until the command. BreachFX supplies the room change and seal at **14.34 kPa**; Wreckage supplies the **0 kPa** loss. The **2.97 kPa** case is a controlled overlay, not a captured live low-pressure fight: the one-leak float32 rule matched 110 recorded steps, then ran 220 additional unsealed ticks. For the warning A/B, only listener HP changes to suppress the alarm. Both copies use matching 128-sample boundaries, checked at every packet; pre-warning difference was over 142 dB below the control. Startup `resume` / final `close` requests are observed, not hardware-device lifecycle tests.
