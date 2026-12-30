# Solar Cutthroats — silent review reel

From `D:/space pirates`, check the delivered film **without writing anything**:

```console
python -B Tools/ReviewReel/verify.py
python -B Tools/ReviewReel/test_reel.py
```

`Evidence/ReviewReelFinal/` contains `Solar-Cutthroats.mp4`, `Contact.jpg` (16 decoded frames), `shots.json`, `SHA256SUMS` and `Sources/`. The original `Evidence/ReviewReel/` is an untouched historical cut. Its old source hashes refer to QA filenames that can be reused; do not update those hashes or use the old cut as a source.

## Making another cut

`make.py` with no arguments creates the default cut once. It refuses to replace any existing deliverable. Each subsequent cut gets a fresh directory and its own media:

```console
python -B Tools/ReviewReel/make.py --cut review-02
python -B Tools/ReviewReel/verify.py --cut review-02
```

These commands use `Evidence/ReviewReelFinal/Cuts/review-02/`. Optional `make.py --proof` renders layout checks in a new `Proof-*` subdirectory, not over the delivered contact sheet. Requires Windows, Python 3.10+, Pillow with animated WebP, Times New Roman, Constantia, Segoe UI Semibold, Consolas, `ffmpeg` (libx264) and `ffprobe` on PATH. Allow about 550 MB for local staging. The CPU-only source decodes, two-thread encode and verification are sequential. No game, browser, network, audio or external media.

## Provenance and checks

- `shots.json` uses zero-based frame numbers. Each `sources` entry and `sha256` key is both the original project-relative name and the path **under this cut's `source_root`**. For example, the cutter still is `Sources/Evidence/BridgeDeck/release/05-Cutting.png` beside the manifest. Copy the whole cut to retain its proof.
- The builder hashes its picks, copies the original bytes (no links or conversions), rejects a rewrite during copying and sets the copies read-only. It renders both stills and motion from those private paths. A later QA run can change or remove the originals without affecting verification. The four approved concept hashes are checked separately against `Art/Locked/approved.json`.
- `SHA256SUMS` binds the MP4, manifest and proof sheet. Verification checks those digests and every private source, shot ranges, study labels, clip trims, WebP delays, presentation timestamps and codec. It fully decodes the single silent 1280×720 H.264 / 30 fps / yuv420p stream, checks proof contrast and compares the decoded sheet with the saved one. `proof_luma_psnr_db` records the build-time comparison of each native-size decoded proof with its pre-encode grayscale frame (minimum 30 dB). Hashes detect drift, not authorship.

## What is shown

The four locked paintings and shipyard renders depict Keelwing (02), Silk Knife (05), Shearwater (10) and Secondhand Ghost (24). **Flight Test still** means an actual HUD screenshot with a small editorial camera move, not continuous gameplay or a Unity recording. The broadside and closing hull come from `Playtest/qa/voyage.mjs`, interception and cutting from `bridge-deck.mjs`, the contested claim and drive hit from the Plunder match, and boarding, terms and the captured ship from `prize.mjs`. These are different encounters. The closing title uses the HUD-hidden hull still.

Only the isolated **Effects test** clips (`Wakes`, `Wreckage`) and **Animation test** (`Fencing`) supply moving source footage. MP4 in-points refer to the original 30 fps clips, and the animation uses the recorded WebP delays. Captions, matte, wipes and title lettering are editorial graphics, not game UI.
