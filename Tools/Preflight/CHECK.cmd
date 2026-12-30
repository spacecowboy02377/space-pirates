@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "PF_ROOT=%~dp0"
if /i "%~1"=="/here" set "PF_ROOT=%CD%"
echo Solar Cutthroats  /  Offline player check
echo Read-only. No game or browser will open.
rem Flight list follows Tools/package.py expected(); the ZIP does not include the builder.
set "PF_FILES=index.html flight.js style.css mark.svg pcm.js licenses/three.txt hull/cabin.json hull/deck.json hull/robot.json"
set "PF_FILES=%PF_FILES% surface/Earth.png surface/Moon.png surface/Clouds.png surface/Night.png surface/Sky.hdr"
set "PF_FX=cannon missile laser bullet impact tear explosion breach alarm patch seal dock cutlass hurt flare ore buy click wind engine"
rem PLAY.cmd: Flight-03 and earlier, then current (LF and CRLF). Double-click prefers native.
set "PF_LAUNCH=150348bfb40f38020223a057934063b9ea8c7e33d9b680562f8b4c4330cd5b01 d87a46467d452b98d6eed65fedf0e93510475f3bc5fc9eac2882ef947f2733cf"
set "PF_LAUNCH=%PF_LAUNCH% a09f14f1b6930bcfbb20bfc3f494377fb398236b7e1c52bddb883c96f49815ee 3da857641b208ee7d5948b4f5fe4ad14de3234d6577d6a1470690518bbb5a25b"
set "PF_EXTRAS=HOST.cmd README.md Docs/Architecture.md Docs/Field-guide.md Docs/Shipyard.html Docs/Damage-control.html Docs/Private-match.html Docs/First-voyage.html Docs/Notices.txt Docs/Fire-control.html Docs/Handbook.html Tools/Preflight/CHECK.cmd Tools/Preflight/README.md"
set "PF_EXTRAS=%PF_EXTRAS% Art/Observatory/Proof.png Art/Observatory/README.md Art/Observatory/inputs.json Art/Observatory/citations.json Art/Observatory/verified.json"
rem Reparse points, offline files and files needing a recall must not trigger remote reads.
rem A copied CHECK.cmd alone must not turn a historical 71-file ZIP into a 75-file one.
rem All commands below are fixed. Paths and manifest text are data, never commands.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -Command ^
 "$ErrorActionPreference='Stop'; $root=$env:PF_ROOT;" ^
 "if($root.EndsWith('\Tools\Preflight\',[StringComparison]::OrdinalIgnoreCase)){ $root=[IO.Path]::GetFullPath($root+'..\..') };" ^
 "function Size($p){ try {" ^
 "  if($p -notmatch '^[a-z]:[\\/]' -or [IO.DriveInfo]::new($p).DriveType -notin 'Fixed','Removable','Ram'){return -2};" ^
 "  $part=$p.Substring(0,3); foreach($n in $p.Substring(3).Split('\/',[StringSplitOptions]::RemoveEmptyEntries)){" ^
 "    $part=[IO.Path]::Combine($part,$n); if([IO.File]::GetAttributes($part) -band 0x441400){return -2} };" ^
 "  if([IO.Directory]::Exists($p)){return -2}; return [IO.FileInfo]::new($p).Length" ^
 "} catch [IO.FileNotFoundException],[IO.DirectoryNotFoundException] {return -1} catch {return -2} };" ^
 "function PathOf($n){ [IO.Path]::Combine($root,$n) };" ^
 "$sha=[Security.Cryptography.SHA256]::Create(); function Digest($p){ $stream=[IO.File]::OpenRead($p);" ^
 "  try { [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') } finally { $stream.Dispose() } };" ^
 "if(![Environment]::Is64BitOperatingSystem){'Windows x64 is required.';exit 5};" ^
 "$app='Builds/Playtest/'; $exe=$app+'SolarCutthroats.exe'; $flight=Size (PathOf $exe);" ^
 "$win='Builds/Windows/'; $native=(Size (PathOf ($win+'SolarCutthroats.exe'))) -ne -1; $status=0;" ^
 "if(!$native -and $flight -eq -1 -and ((Size (PathOf 'Unity/ProjectSettings/ProjectVersion.txt')) -gt 0 -or (Size (PathOf 'Unity/Packages/manifest.json')) -gt 0)){" ^
 "  'Unity source project, not a Windows player. To play, extract the Flight ZIP instead.';exit 3 };" ^
 "$play=PathOf 'PLAY.cmd'; if((Size $play) -le 0){'Missing, empty or inaccessible: PLAY.cmd';exit 2};" ^
 "if((Digest $play) -notin $env:PF_LAUNCH.Split(' ')){ 'Unexpected PLAY.cmd. Use the original launcher.'; exit 2 };" ^
 "if($native){ 'PLAY.cmd selects native Unity first, not Flight.';" ^
 "  foreach($id in 'SolarCutthroats.exe','UnityPlayer.dll','SolarCutthroats_Data/boot.config','SolarCutthroats_Data/globalgamemanagers'){" ^
 "    if((Size (PathOf ($win+$id))) -le 0){'Missing, empty or inaccessible: '+$win+$id; $status=2} };" ^
 "  if(!$status){'[OK] Basic native Unity files present. Not verified by Flight checksums.'};" ^
 "  if($flight -eq -1){if(!$status){'Double-click PLAY.cmd for native Unity.'}else{'Restore the complete Windows build.'};exit $status} };" ^
 "if($flight -le 0){ 'Missing, empty or inaccessible: '+$exe; exit 2 };" ^
 "$assets=$env:PF_FILES.Split(' '); $ids='02','05','10','24';" ^
 "foreach($id in $ids){$assets+='cards/'+$id+'.jpg'};" ^
 "foreach($id in $ids+@('Captain','Officer','Crew','Port','Market')){$assets+='hull/'+$id+'.glb'};" ^
 "foreach($id in 'cinzel','barlow-condensed','ibm-plex-mono'){$assets+='fonts/'+$id+'.woff2';$assets+='licenses/'+$id+'.txt'};" ^
 "foreach($id in 'metal','gold','wood','cloth','rock','glass'){foreach($s in '','_M','_N'){$assets+='surface/'+$id+$s+'.png'}};" ^
 "foreach($id in $env:PF_FX.Split(' ')){$assets+='fx/'+$id+'.wav'};" ^
 "$web=$app+'Flight/'; $required=@('PLAY.cmd',$exe); foreach($id in $assets){$required+=$web+$id};" ^
 "$lod=@(); $new=@('CHECK.cmd','Docs/Stations.html'); $current=(Size (PathOf 'Docs/Stations.html')) -ne -1;" ^
 "foreach($id in $ids){$name='hull/lod/'+$id+'.glb'; $lod+=$name; $new+=$web+$name; if((Size (PathOf ($web+$name))) -ne -1){$current=$true}};" ^
 "$list=PathOf 'SHA256SUMS.txt'; $len=Size $list;" ^
 "if($len -ne -1){" ^
 "  if($len -le 0 -or $len -gt 128KB){'Invalid SHA256SUMS.txt: empty, too large or inaccessible.';exit 2};" ^
 "  $allowed=$required+$new+$env:PF_EXTRAS.Split(' '); $sums=@{};" ^
 "  foreach($row in [IO.File]::ReadLines($list)){" ^
 "    if($row -cnotmatch '^([a-fA-F0-9]{64})  ([a-zA-Z0-9._/-]+)$'){'Invalid SHA256SUMS.txt line.';exit 2};" ^
 "    $n=$Matches[2]; $hash=$Matches[1];" ^
 "    if($sums.ContainsKey($n) -or ($n -notin $allowed -and $n -notmatch '^Notices/Microsoft\.(AspNetCore|NETCore)\.App\.Runtime\.win-x64-[0-9]+\.[0-9]+\.[0-9]+/(LICENSE(\.TXT)?|THIRD-PARTY-NOTICES\.TXT)$')){ 'Invalid SHA256SUMS.txt: duplicate or unrecognized file.'; exit 2 };" ^
 "    if($n -in $new -and $n -ne 'CHECK.cmd'){$current=$true}; $sums[$n]=$hash } };" ^
 "if($current){$assets+=$lod; $required+=$new};" ^
 "$bad=0; foreach($id in $assets){ $file=$web+$id;" ^
 "  if((Size (PathOf $file)) -le 0){ if($bad -lt 12){'Missing, empty or inaccessible: '+$file}; $bad++ } };" ^
 "if($bad){if($bad -gt 12){'First 12 shown. '+$bad+' Flight files need attention.'};exit 2}; '[OK] PLAY.cmd, Flight player and '+$assets.Count+' Flight files present.';" ^
 "if($len -eq -1){ '[NOTE] No SHA256SUMS.txt: Flight files checked for presence, not integrity.' }else{" ^
 "  foreach($n in $required){if(!$sums.ContainsKey($n)){'Incomplete SHA256SUMS.txt: missing '+$n; exit 2}};" ^
 "  'Verifying archive files...'; foreach($n in $sums.Keys){ $path=PathOf $n;" ^
 "    if((Size $path) -le 0){ 'Missing, empty or inaccessible: '+$n; $bad++; continue };" ^
 "    try{ if((Digest $path) -ne $sums[$n]){'SHA-256 mismatch: '+$n; $bad++} }catch{'Cannot read: '+$n; $bad++} };" ^
 "  if($bad){exit 2}; '[OK] SHA-256: '+$sums.Count+' files match SHA256SUMS.txt.' };" ^
 "$browsers=@(); foreach($b in 'Edge','Chrome'){" ^
 "  $rel=if($b -eq 'Edge'){'Microsoft/Edge/Application/msedge.exe'}else{'Google/Chrome/Application/chrome.exe'};" ^
 "  foreach($base in $env:ProgramFiles,${env:ProgramFiles(x86)},$env:ProgramW6432,$env:LOCALAPPDATA){" ^
 "    if($base -and (Size ([IO.Path]::Combine($base,$rel))) -gt 0){$browsers+=$b;break} } };" ^
 "if($browsers){ '[OK] Browser found: '+($browsers -join ', ') }else{'[NOTE] Edge and Chrome not found in standard locations. Check for a custom installation.';if(!$status){$status=4}};" ^
 "'Flight needs a current Edge or Chrome with hardware acceleration and WebGL 2 (not tested).';" ^
 "if($native){'For Flight, open '+$exe+' directly.'}else{'Double-click PLAY.cmd in the extracted folder.'};" ^
 "'Keep the console open. No game tab? Copy the entire 127.0.0.1 address from the console into Edge or Chrome. Do not open index.html.';exit $status"
set "result=%errorlevel%"
if "%result%"=="2" echo Right-click the Flight ZIP, choose Extract All to a new writable local folder, then run CHECK.cmd again.
if "%result%"=="2" echo Keep the old copy separate. Do not overwrite your saves.
if not "%result%"=="0" if not "%result%"=="2" if not "%result%"=="3" if not "%result%"=="4" if not "%result%"=="5" (
  echo Check could not finish. Leave Windows security settings in place. See README.md.
  set "result=1"
)
if /i not "%~1"=="/here" pause
exit /b %result%
