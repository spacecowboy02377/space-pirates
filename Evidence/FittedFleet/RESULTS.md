# Fitted Fleet · independent ship art handoff

Open [Fleet.html](../../Art/FittedFleet/Fleet.html) directly. Read the [art index](../../Art/FittedFleet/README.md), [Blender guide](../../Art/FittedFleet/Studio-guide.md) and [rebuild instructions](../../Tools/FittedFleet/README.md). These are presentation and editing assets; **not gameplay captures**. Flight 04.1 remains a separate, unchanged Windows release. No Unity import or native rendering is claimed.

[Full fleet](../../Art/FittedFleet/Plates/Fleet.jpg) · [eight details](../../Art/FittedFleet/Plates/Castings.jpg) · [seven seconds into breakup](../../Art/FittedFleet/Plates/Breakup.jpg) · [all source images](Print-review.jpg)

## Models and animation

- The plain upstream meshes intentionally fail the complete-fit gate. The eight fitted assets pass all categories: **687,192 triangles** (622,724 near, 64,468 far) including 41,896 raised triangles, 136 embedded image records and 112 animation channels across both levels. Each original BIN prefix, source lock, root membership and UV stream is preserved. The casting compiler must reproduce each HCR1 mount exactly. Normal direction and the mask conversion are checked against the source artwork. Fine engraved casting texture, the far-tier relief and the softbox rig are study details. Never use these GLBs as a direct replacement for either client's runtime data.
- [Clean log](Clean.log): the real Flight ship code and the GLB animation agreed for **18,816** local root poses (331 frames plus five out-of-order seeks, seven roots, eight files). Maximum difference 0.000002596 m and 0.000017050 rad, rounded upward. Both roles of the test are explicit: Node omits browser image decoding here; Chrome actually loads and draws the textured models below. This describes a local-frame breakup only. Gameplay can add world motion, existing tears, fire and other effects.
- Blender 5.2.2 LTS re-opened the delivered scenes after extraction, and separately checked **all four regenerated scenes**. 51 / 48 / 51 / 50 meshes; 2,317 root poses per scene. Matched all embedded PNGs and HDR, packed non-absolute paths, assignments and geometry. Source scenes are edited as geometry, not a reversible replacement for the ship generator. `.blend` bytes and fresh Cycles render metadata are not presumed deterministic.
- All 16 transparent Cycles images passed size, content and framing checks. The three 3200 × 2380 JPEGs use every export once; [image index](../../Art/FittedFleet/Plates/Sources.json) records file hashes and destination rectangles. Files explicitly named `Draft` or `*-draft.jpg` are pre-final low-sample camera studies and are excluded from publication.

## Delivered file in actual offline browsers

| Check | Observed result |
|---|---|
| [Chrome / normal rendering](offline-jOcWIe/check.json) | All eight hull/tier pairs. 56/56 isolated colour draws match the source triangle counts. 40 standard and eight detail views, 37 screenshots and 17 downloads. The eight GLBs match exactly. Plus four detailed PNGs, three reversible-zoom exports and two loss/recovery exports. |
| [Edge / SwiftShader](offline-a0mAQh/check.json) | Shorter independent rendering run: keyboard, macro, model changes, turntable interruption, 10 responsive layouts and identical frames across context recovery. |
| [Chrome / WebGL disabled](offline-DupVx7/check.json) | Four distinct static posters with an explicit static message, no spinning loader, unavailable controls disabled and five exact GLB downloads including the far tier. |

All ran with networking disabled. Each trace requested the HTML itself and no other external resource or socket. No browser errors. The tested losses restored the **same PNG bytes** at t=3.10 s, not merely a new context. Sample frames: [Keelwing](offline-jOcWIe/02-Near.png) · [Silk Knife](offline-jOcWIe/05-Near.png) · [Shearwater](offline-jOcWIe/10-Near-split.png) · [Ghost](offline-jOcWIe/24-detail.png) · [compact view](offline-jOcWIe/size-320x568.png). Browser emulation does not certify mobile GPUs.

The final tests follow one harness correction (read the old tier **before** a new model clears its ready marker), fixes for a close-up mislabeled Quarter, shifted-plus keyboard zoom and stale static status, and forcing unavailable controls off while waiting for graphics recovery. Earlier `offline-*` attempts are diagnostic, not the final receipts.

## Rebuild and scope

`Workshop.zip` has 102 source payloads, `Studios.zip` five; each includes an additional checksum inventory. Two fresh-directory checks succeeded on this Windows machine with the project's installed, locked dependencies. The final [record](Clean.log) includes 14 exact rebuilds (eight GLBs, the HDR, viewer, three plates and index), reopening both sets of Blender scenes and a byte-for-byte second Workshop ZIP. It reuses the delivered full-resolution renders. No downloads, clean-registry install or second machine were used. Workshop includes its own snapshot of the player modules used for the comparison, not the complete game. Verify published bytes from the project root with `sha256sum --check --quiet Evidence/FittedFleet/SHA256SUMS.txt`.
