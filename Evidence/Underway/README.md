# Underway · Secondhand Ghost vs Keelwing

[Watch the single take](Underway.mp4) · [12 full frames](Contact.jpg) · [Drive, sail, missile and wind crops](Details.png)

**23.70 s · 1920 × 1080 · silent H.264 MP4 · 49.51 MiB.** Stage-M WebGL Flight Test, Cinema, Solo / Raid. This is the existing local player, not Unity. Playwright supplied timed keyboard and mouse input in an isolated headless Chrome instance; it was not hand-played. The camera changes are the game's own views. The native HUD was hidden with F2. No in-video labels, cuts between events, retiming, frame interpolation, added effects, audio or music.

| Time in clip | What to look for |
|---|---|
| 00:00–00:05 | Twin illuminated stern drives, then a continuous right-drag around to the violet skull sail. |
| 00:05–00:08 | Crew volley: Battery 2, then Battery 4. The target's bow and hull hits leave it at 76% and 45% respectively. |
| 00:08–00:10 | Starboard 1 missile. Space at 8.410 s, ammunition 68 → 67, red projectile, then Keelwing disabled at 14% hull by the 9.969 s sample. |
| 00:11–00:19 | Helm, built-in approach via Enter, camera orbit. Range closes from 184 to 29 m, sail reaches 100%, speed peaks at 35.1 m/s. Look below the bows on the left for the wind streak. |
| 00:19–00:23.70 | B to board; close-quarters combat. Boarding is recorded at 19.326 s and Keelwing offers surrender at 22.208 s. The surrender text, like the rest of the HUD, is **not** drawn over the film. |

## What was measured

- **Image:** decoded RGB crops, no contrast boost. In three stern samples the 99th-percentile luma is 225–227/255; in the main-sail crops it is 202/255. The latter have 27,050–30,003 bright violet pixels each (B ≥ 165, B > G + 34, R ≥ 65). These are screen measurements, not engine power or physical luminance.
- **Wind:** the last row of `Details.png` shows the same rectangle at 18.282, 18.638 and 18.988 s. The silver streak moves 82.21 source pixels while the bright star below moves 2.05 pixels. Subtracting the star's displacement vector gives **84.15 pixels relative motion over 0.706 s**. Positions are luminance centroids, weighted by the excess above the local median plus 10. See [sample windows](samples.json) and [results](measurements.json).
- **Pacing:** [full FFmpeg decode](verification.json), 1,409 frames, 1,408 adjacent changes (59.41/s; 57–60 per complete second). A change means at least 0.3% of 320 × 180 area-averaged grayscale samples changed by ≥4/255. This is not a fixed-FPS or simulation-tick claim. The 95th-percentile interval was 17.9 ms. Seven intervals exceeded 1/30 s; the longest was 63.6 ms at 1.238 s. They were left intact.
- **Provenance:** [take.json](take.json) includes input times, sampled hidden readouts, stage hashes and retained recorder timestamps. Readout times are observations at approximately 120 ms intervals, not exact impact times. The 3.835 s encoder leader includes launch and trimming away from port; negative input times belong to that discarded lead-in. The remaining 23.711 s of wall time produced 23.700 s of video. All retained presentation times match the source after the leader offset at ffprobe precision.

[Recorder and offline verification instructions](../../Tools/Underway/README.md). The temporary save directory, recorder source and unselected takes were discarded.
