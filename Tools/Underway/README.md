# Underway — live, single-take Flight proof

Run from `D:/space pirates` with the existing Playtest dependencies, Chrome, .NET, FFmpeg/ffprobe and Python with PyAV, NumPy and Pillow. No installation or build step. The recording is from the WebGL Flight Test client, not a Unity player.

```sh
node Playtest/qa/underway.mjs 24
# Substitute the take-… directory printed by the recorder for NAME:
python -B Tools/Underway/sheet.py --take NAME --preview
python -B Tools/Underway/sheet.py --take NAME
python -B Tests/Underway/check.py NAME --save
```

The recorder checks Stage-M's asset manifest, starts a dedicated loopback server on 39478 with a fresh disposable `--saves`, waits for its own banner and uses an isolated headless Chrome profile. A busy port is a failure, not permission to reuse another process. It removes its own temporary tree after closing that browser and host. It does not launch multiplayer, send game messages directly, change the game's clock or load a saved position.

The first, unrecorded solo raid warms the boarding shaders. A fresh Solo → Raid run uses Cinema, Sound off, F2 and the player's wheel and right-drag camera. Canvas `captureStream` and `MediaRecorder` record only the WebGL pixels; the read-only HUD samples are independent corroboration. The encoder leader, including getting underway and trimming the sail clear of the dock, is discarded. These W and S inputs are retained with negative milliseconds in `take.json`. After that there are no cuts, added effects, speed changes, synthetic frames, extra audio or compositing. FFmpeg converts to standard video range, H.264 4:2:0 and fast-start MP4, passing timestamps through without a constant-frame-rate conversion.

Inspect the actual film and contact sheet. Combat and frame pacing depend on elapsed input, hardware and machine load; a fresh recording is not deterministic. To choose the contact frames, append twelve ascending seconds to the `sheet.py` command instead of using uniform sampling. Its labels are in the gutters, never on the video. `check.py` verifies a full FFmpeg decode, one video stream, every retained source timestamp, scene changes at reduced resolution, readout events and the stage hashes. It rejects long gaps even when average FPS looks good. The frame-change test is a visual threshold, not a count of simulation ticks. Check the delivered material offline with `python -B Tests/Underway/check.py` (no host). Do not combine runs to rescue a missed shot.

## Offline reproduction for the delivered take only

```sh
python -B Tools/Underway/sheet.py 0.86 2.93 4.65 6.45 7.78 8.68 10.10 12.66 15.35 17.18 20.07 21.32
python -B Tools/Underway/details.py
python -B Tests/Underway/check.py --save
ffmpeg -nostdin -v error -xerror -i Evidence/Underway/Underway.mp4 -enc_time_base demux -fps_mode passthrough -f null -
```

For a null-output decode use the demuxer time base as shown. The default null encoder can round the variable source intervals to whole nominal frame periods and report equal *output* DTS on consecutive frames.

These commands regenerate the two image sheets, `measurements.json` and `verification.json` from the selected MP4, `take.json` and `samples.json` in `Evidence/Underway`. Labels use zero-based decoded presentation order; each time selects the first frame at or after the requested second. The detail crops use `[left, top, right, bottom]` in 1920 × 1080 coordinates, right and bottom exclusive. `signal` and `star` are read-only measurement windows for this particular recording, not tracking marks in the film. If measuring another capture, choose new windows and review the crops; do not reuse the coordinates.
