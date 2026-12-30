# Battlewake — private mix candidate

**Integrate [battlewake.patch](battlewake.patch) as one change** to `Simulation/Damage.cs`, `Client/Soundings.cs` and `Playtest/src/audio.js`. The existing handoff signal carries `kind=robot` and the installer’s `who`; no new packet field, event, asset or channel. The installer gets the existing tool at 0.74× speed, not the UI click or the repair-complete seal. Other crew keep the click. Cluster by cue so a crewmate starting placement cannot swallow the latch. Suit warnings use faster versions of the existing double shutter at 7 and 3 seconds; cabin and world warnings keep their pitch and cadence.

**Listen:** [before](../../Evidence/Battlewake/Trial/before.wav) · [after](../../Evidence/Battlewake/Trial/after.wav) · [measurements](../../Evidence/Battlewake/Trial/report.json). Unnormalized stereo Flight output, 48 kHz, effects only. At **1 s** the robot takes over as two cannon rounds hit on the same side, with 7 s of suit air left. At **5 s** two more hit opposite sides with 3 s left. Hull leak and fore-curtain tear both sounded in each pair; the 75 ms rule deliberately merges only the duplicate same-side thump. No reason to boost impacts: unchanged battery rolloff from 6 to 250 m was 10.67 dB, low-pass 8565 → 1301 Hz. Eight ordinary sources, summed gain cap of one, separate alarm and per-talker routing stay intact.

| Trial, 48 kHz | Before | Candidate |
| --- | ---: | ---: |
| Flight handoff vs rest, dB | −27.45 | −11.19 |
| Unity managed reference handoff vs rest, dB | −26.77 | −11.29 |
| Suit alarm peaks at 7 / 3 s, Hz | 426 / 470 | 512 / 572 |
| Flight estimated 4× peak including radio, dBFS | −8.899 | −8.779 |

One in-memory three-ship fight, stock spawns, actual controls, swept cannon contacts, life support and repair timers. Only the handoff kind and actor differed across 254 decoded snapshots. The original leak closed at frame 1140, **15 seconds after** the hands-free signal. Supplemental overlap and archived MixFix cases are controls, not the live fight.

The meter overlays 24 routed synthetic noise blocks from two nearby crew at each pair. No speech, music, input devices or server. Flight compares the real Chrome offline destination to a second pass with one contribution disconnected after allocation (8–508 ms after contact, including compressor response). At 44.1 and 48 kHz, no clipping; radio contribution changed by at most 0.03 dB. Both clients preserved gains 0.9331 / 0.9096 and flushed queued packets on mute. Master on → mute → on: Flight 0.67 → 0 → 0.67, Unity 0.83 → 0 → 0.83. Unity uses a managed API compile, actual mixer and radio code at separate device sinks, and a 0–500 ms linear WAV reference, **not native DSP or a listening study**.

From the project root, `python -B Tests/Battlewake/run.py` checks unmodified vs private patch. `--out FreshName` keeps a new evidence directory; never reuse `Trial`. **After integration** use `python -B Tests/Battlewake/run.py --live` to verify current sources without applying the patch again. It intentionally fails on the original click. Requires installed NumPy, .NET 8 reference pack and Roslyn, existing Wreckage managed references, Node, Playwright Core and Chrome. No restore or Editor.
