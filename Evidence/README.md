# Test reports and captures

Start with the [Flight 04.5 results](Release045/RESULTS.md), [launch contact sheet](Release045/Contact.jpg) and [private-match guide](Release045/Harbour.png). For the actual build, use the [Flight 04.5 release](https://github.com/spacecowboy02377/space-pirates/releases/tag/flight-04.5).

These folders record individual development runs. Earlier failures, comparison builds and proposed patches are preserved for context. A patch or a result in this directory does not mean the change is in the player. Browser captures and managed Unity tests are not native HDRP screenshots.

## Additional files

The [archive release](https://github.com/spacecowboy02377/space-pirates/releases/tag/archive-04.5) holds earlier packages, source artwork, original planet maps, and additional test data. Look up a project-relative filename in [Archive-index.tsv](https://github.com/spacecowboy02377/space-pirates/releases/download/archive-04.5/Archive-index.tsv), then download the named `Evidence-*.zip`. Each ZIP extracts independently. Use a separate folder for review. The `Evidence/` paths match this repository, and the `Checksums/` folder contains a distinct SHA-256 list and notices for each ZIP.

For the numbered launchers, obtain the matching player ZIP from Releases and extract it to its own `Builds/Milestones/Flight-…/` directory. The archive is for reference; do not mix multiplayer versions or replace a folder containing saves.

## Interpreting old records

Local report paths refer to the original project root. Live saves and profiles, credentials, machine-specific logs, duplicated build directories, installed packages and compiler caches are not distributed. Some historical references therefore do not resolve in a clean clone. Historical manifests also record the *original* Blender scenes and kit hashes. Public copies omit a workstation directory from Blender metadata; use each release’s `SHA256SUMS.txt` to verify downloaded files. The Windows Flight and Unity 04.x ZIPs are unchanged.
