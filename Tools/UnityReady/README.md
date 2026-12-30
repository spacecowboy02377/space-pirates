# Making a native Windows build

**Double-click `READY.cmd` first.** It leaves the results on screen. This is a read-only developer check for a local source checkout, not the Flight release checker (`Tools/Preflight`) or a launcher. Requires Windows and Python 3.11+ as `python` on PATH; no pip packages, PowerShell or policy changes.

`No valid Unity Editor license found` means Unity couldn't make the Windows game on that attempt. It doesn't mean your game or saves are broken. A past error doesn't tell us whether you're activated today. **If you only want to play Flight Test, you don't need Unity.** Use the extracted Flight release or its own `Builds\Playtest\SolarCutthroats.exe`, not a stale native player.

## After a license failure

1. Sign in yourself in Unity Hub. In **Settings / Preferences → Licenses**, activate a license you're eligible for or ask your organization for a seat. Never send anyone your sign-in details, activation files or the full log.
2. Confirm **Unity 2022.3.57f1** with **Windows x64 Mono** player support in Hub. If missing, select the correct install or repair its Windows support. The wrapper checks for `Unity.exe` and Mono module files, not the executable's version. It uses the same `UNITY_EDITOR` override or `C:\Program Files\Unity 2022.3.57f1\Editor\Unity.exe` default as the builder. For a different install, use a temporary setting in the same Command Prompt, e.g. `set "UNITY_EDITOR=D:\Unity\2022.3.57f1\Editor\Unity.exe"`.
3. Open the `Unity` project in that Editor, let packages import and resolve any Console errors. See [rendering notes](../Rendering/README.md) for **Solar → Validate Rendering**. Save work and close the Editor. Close any old game and **move the whole existing `Builds\Windows` folder aside**. Even an empty destination blocks the wrapper. Never mix builds; `PLAY.cmd` prefers a native EXE even if it's old or incomplete.
4. In Command Prompt at the project root, run the following **only when you want an actual build**:

   ```bat
   Tools\UnityReady\READY.cmd --build
   ```

   This invokes the existing `Tools\Build-Unity.cmd` unchanged, not a substitute compiler. Unity can contact its own services and write normal imports, project settings, generated assets, `Evidence\Builds\Unity.log` and player output. Don't start another build, copy files into the destination or run `PLAY.cmd` while it works.
5. Only after **Verified new Windows build output**, open **`Builds\Windows\SolarCutthroats.exe`** directly. Keep its entire folder together. Confirm the native window reaches the menu, start a solo voyage, check Earth, lighting and ship movement, test the helm and exit normally. **The wrapper never starts a player.** Record a launch result separately. A C# or HLSL compile, Flight Test and the separate [probe player](../PlayerSmoke/README.md) don't test this EXE.

## What counts as a pass

- Default check: local source pins (Editor, HDRP, Burst, Mathematics), key scripts, shared haze shader and surface files, destination, Editor and module presence. `READY.cmd --project-only` skips the installation checks. Neither command accesses accounts, license stores or other logs. Only a fixed license-error filter is applied to `Evidence\Builds\Unity.log`; no raw log text is printed or saved. Neither checks package availability, activation, shader import or GPU support.
- Build: the wrapper exclusively creates a fresh `Builds\Windows`. It requires the same directory afterwards, successful builder exit, a new or updated nonempty log without the license error, x64 EXE/DLL headers and nonempty Mono runtime, boot, game data and managed assembly files. It doesn't rely on EXE timestamps: Unity can reuse binaries between builds. These are output checks, not full integrity or playability guarantees.
- Failed build: normally the wrapper removes its own empty destination or preserves newly written partial files under `Evidence\UnityReady\failed-*\Windows`. On interruption, folder replacement or a locked path, leave `PLAY.cmd` alone. Wait for Unity to finish, then move any remaining `Builds\Windows` aside manually. The wrapper never deletes an old build or changes activation.
- Exit `0` means **only the requested stage** passed; a historical license warning doesn't fail a static check. `1` means the Python prerequisite failed, `2` means usage or preflight stopped, `3` means the build attempt could not be verified. For noninteractive checks use `python -I -B -S Tools\UnityReady\ready.py`.

Regression tests (Windows, isolated temporary projects and a fixture builder only): `python -I -B -S -m unittest discover -s Tests/UnityReady -v`.
