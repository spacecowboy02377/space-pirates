@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "ERRORLEVEL="
set "rc=1"
set "manual="
if "%~1"=="" set "manual=1"
set "checker=CHECK.cmd"
cd /d "%~dp0" || goto recover
if not exist "CHECK.cmd" if exist "Tools\Preflight\CHECK.cmd" set "checker=Tools\Preflight\CHECK.cmd"
rem Only a normal double-click prefers Unity. Flight arguments must never start it.
if defined manual if exist "Builds\Windows\SolarCutthroats.exe" (
    start "Solar Cutthroats" "Builds\Windows\SolarCutthroats.exe"
    exit /b
)
if not exist "Builds\Playtest\SolarCutthroats.exe" (
    echo Missing Flight player: Builds\Playtest\SolarCutthroats.exe
    goto recover
)
if exist "Builds\Playtest\Flight\index.html" goto launch
rem Avoid the old host's developer-only packaging advice. SHIFT leaves %%* intact.
:site
if "%~1"=="--site" goto launch
if "%~1"=="" (
    echo Missing Flight page: Builds\Playtest\Flight\index.html
    goto recover
)
shift /1
goto site

:launch
"Builds\Playtest\SolarCutthroats.exe" %*
set "rc=%errorlevel%"
if "%rc%"=="0" exit /b 0
echo Flight stopped with exit code %rc%.
echo If the files pass the check, make sure your Windows temporary folder is writable and has free space.

:recover
echo Run %checker% to check the game files.
echo If files are missing or damaged, right-click the Flight ZIP and choose Extract All
echo to a new writable local folder. Keep your old copy and saves separate.
if not defined manual exit /b %rc%
rem Only wait for a key when both input and output are attached to a console.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -Command "exit [int]([Console]::IsInputRedirected -or [Console]::IsOutputRedirected)" 2>nul && pause
exit /b %rc%
