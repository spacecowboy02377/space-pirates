@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0Builds\Milestones\Flight-04-5" || goto missing
if not exist "PLAY.cmd" goto missing
.\PLAY.cmd %*

:missing
echo Flight-04-5 is missing. Extract Builds\Milestones\Flight-04-5.zip to a fresh folder and open PLAY.cmd inside it.
if "%~1"=="" pause
exit /b 1
