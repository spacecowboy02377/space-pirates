@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0" || exit /b 1
if not exist "Builds\Playtest\SolarCutthroats.exe" goto missing
"Builds\Playtest\SolarCutthroats.exe" --harbour --setup
if not errorlevel 1 exit /b 0
echo No match running. Reopen HOST.cmd to retry.
goto failed
:missing
echo Missing Flight player. Extract the complete Flight ZIP next to this launcher, then run CHECK.cmd.
:failed
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -Command "exit [int]([Console]::IsInputRedirected -or [Console]::IsOutputRedirected)" 2>nul && pause
exit /b 1
