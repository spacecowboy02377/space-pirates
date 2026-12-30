# Portable guide check

From the development root, pass the **extracted folder containing `README.md` and `Docs/`**. Do not pass the ZIP, its parent or `Docs/` alone. The checker never changes the extraction.

```sh
python -B Tests/GuidePack/check.py "D:/your extracted folder" --browser
```

Omit `--browser` for the fast Python 3.11+ standard-library check. `--json` reports file digests, resolved routes and failures. Exit 0 means pass; 1 means a failed check, including a requested browser that could not run.

- The README must link directly to the seven cards, field guide and notices. First voyage must start at the beginning. Check the existing Handbook, First voyage and Private match shortcuts, the README's other linked files, and the shared Observatory credit pointers. Plain citation URLs in the notices are text, not requests.
- The checker enumerates exact path components even on Windows, validates local links, fragments, control/label and SVG references, checks card identity and embedded media, and flags unreviewed HTML in `Docs/`. A sibling file is never an acceptable rendering dependency. If `SHA256SUMS.txt` is present, the README and nine documents must each appear once. This is **not** a replacement for the package checksum check.
- `--browser` uses the workspace's existing Playwright Core and installed Chrome/Edge (`GAME_BROWSER` override). After static checks pass, it opens each digest-matched copy alone in a nested `file:` folder with spaces, Unicode, `#` and `%`. A disposable CPU-only offline context allows just that document, rejects other requests, decodes images/fonts, checks the initial heading and first step, compares actual browser URLs and visits every distinct HTML fragment. Scratch files stay under `Evidence/GuidePack` and are removed.

Run `python -B Tests/GuidePack/controls.py --browser --proof` for deliberate failures on temporary copies, including a hidden landing and an image with an intact header but undecodable pixels. This writes a fresh `Evidence/GuidePack/proof-*/results.json`, not a release ZIP. No game or server is needed.

Scope: the project's inline Markdown links and ATX headings, not a general Markdown renderer. The browser tests load and fragment navigation at 1366×768, not every interaction, delayed script or Markdown viewer. Use only trusted local builds. No game, editor, installation or player-state checks.
