@echo off
setlocal EnableExtensions DisableDelayedExpansion
python -I -B -S -c "import sys; sys.exit(sys.version_info < (3, 11))" >nul 2>&1
if errorlevel 1 (
  echo Python 3.11 or later must be on PATH as python. No build started.
  echo See Tools\UnityReady\README.md for the Unity Hub steps.
  set "result=1"
  goto finish
)
python -I -B -S "%~dp0ready.py" %*
set "result=%errorlevel%"
:finish
if "%~1"=="" pause
exit /b %result%
