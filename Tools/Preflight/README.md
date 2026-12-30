# Solar Cutthroats: Windows start check

1. Right-click the **Flight ZIP** and choose **Extract All** to a new, writable local folder. Keep your old copy and saves separate. Do not run the game from inside the ZIP.
2. Double-click **CHECK.cmd**. It pauses so you can read the result. If files are missing, empty, inaccessible or different, extract a complete, trusted copy into a fresh folder. Keep `PLAY.cmd`, `Builds` and the other folders together.
3. For Flight, double-click **PLAY.cmd** and keep the console open. If the game tab doesn't appear, copy the full `127.0.0.1` address it prints into a current Edge or Chrome. Do not open `index.html`. Flight needs hardware acceleration and WebGL 2; the check only looks for those browsers in standard installation folders.
4. Open **`Docs/Stations.html`** directly for the standalone station manual. Unlike the game, it doesn't need the local server.

**If Flight stops:** run `CHECK.cmd` beside `PLAY.cmd` (in the project tree, use `Tools\Preflight\CHECK.cmd`). If either file is missing, use **Extract All** on the complete Flight ZIP in a new writable local folder. Don't merge builds or overwrite saves. If the files pass but the console reports a bundle extraction failure, check that your Windows temporary folder is writable and has free space. The checker doesn't test temporary storage or save permissions. You don't need to compile or install anything to play.

Double-clicking `PLAY.cmd` prefers a native Unity player in `Builds/Windows`. If both players are present, open `Builds/Playtest/SolarCutthroats.exe` directly for Flight. The Unity **source** archive alone isn't a playable Windows build.

The checker runs fixed commands using built-in Windows PowerShell. It doesn't launch the game, open a browser, test graphics, read saves, install, change settings or connect to anything. No administrator access is required. If blocked, leave Windows security settings in place. Matching `SHA256SUMS.txt` detects damaged files, not who published them. Without the list the Flight payload check is limited to presence and nonzero size.

**Older releases:** Run the current checker with `/here` from an older extracted folder, or copy just `CHECK.cmd` beside its original `PLAY.cmd`. A historical 71-asset Flight archive is still valid. In a current archive the checker expects all 75 web assets, including the four distant hulls, and checksum entries for the checker and manual. A partial distant fleet is an error, not a historical release. Don't combine extractions.

## Packaging and QA

`Tools/package.py` installs the checker beside `PLAY.cmd` in the Flight ZIP, not inside the web root. Both ZIPs include `Docs/Stations.html`, credits and a checksum list. The Unity ZIP contains source, including `Fleet`, `FleetLOD`, `Heraldry` and the editor icons, not a player. The packager checks the locked references and near/distant ship digests against the LOD proof; the reference images and proof files themselves aren't shipped. Unexpected Unity file types require review. If release contents change, review the checker allowlist and `Tools/package.py` together. When changing the launcher, review its routing and add both `PF_LAUNCH` digests (LF and CRLF) without removing verified historical pairs. The archive manifest must still match the exact bytes shipped; never replace a launcher or checker covered by an older manifest.

The current `PLAY.cmd` treats command-line arguments as Flight options and forwards them unchanged, including `--site` and `--no-browser`. It only waits for a key after a no-argument failure with console input and output. A missing Flight player or default index returns `1`; if the player ran, its exit code is preserved, including signed Windows errors. Older launchers can hide failures; use the current checker with `/here` rather than relying on their exit codes.

From the project root in Command Prompt, test without publishing to `Builds`:

```bat
python -B Tests\Preflight\test_preflight.py
python -B -X utf8 Tests\Portability\test_launcher.py
python -B -m unittest discover -s Tests\Packaging -v
python -B Tests\Packaging\check_release.py
```

The launcher controls use a disposable copy of the pinned Flight-03 EXE with no valid site, so they cannot start a game. The last command uses the existing Windows SDK toolchain, local Node dependencies and cached .NET runtime packages. It copies the source inputs into a temporary test directory, publishes a fresh self-contained host with remote feeds disabled, builds each ZIP twice, compares hashes, runs the extracted Flight checker and deletes its outputs. That packaging check launches neither player nor the Unity editor.

To package an **already published** isolated release, substitute the actual source and destination folders:

```bat
python -B Tools\package.py both --flight-dir Evidence\Builds\Stage-Release --output Evidence\Packages\Release
```

The input must contain `SolarCutthroats.exe` from a self-contained win-x64 single-file publish, a full `Flight` directory and its sibling `flight-build.json`. Package immediately after publishing: a later framework-dependent `dotnet build` can replace the restore metadata used for .NET notices. `--flight-dir` requires an explicit output folder. Without either option the usual `python -B Tools\package.py` reads `Builds\Playtest` and replaces the release ZIPs in `Builds`. Never point a test at those outputs.

For a noninteractive check, change to a freshly extracted Flight folder and run `CHECK.cmd /here`. For an older ZIP without a checker, run `"D:\space pirates\Tools\Preflight\CHECK.cmd" /here` from that extraction.

Exit codes: `0` checks passed within reported limits; `1` checker unavailable; `2` incomplete, inaccessible or inconsistent package; `3` source only; `4` browser not found in standard locations; `5` unsupported 32-bit Windows. Native checks cover basic player files only, not a Unity or graphics test.
