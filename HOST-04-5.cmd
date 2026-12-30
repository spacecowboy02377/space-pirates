@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0Builds\Milestones\Flight-04-5" || goto missing
if not exist "HOST.cmd" goto missing
.\HOST.cmd

:missing
echo Flight-04-5 is missing. Extract Builds\Milestones\Flight-04-5.zip to a fresh folder and open HOST.cmd inside it.
if "%~1"=="" pause
exit /b 1
