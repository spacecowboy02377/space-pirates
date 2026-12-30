@echo off
setlocal
cd /d "%~dp0.."
if not defined UNITY_EDITOR set "UNITY_EDITOR=C:\Program Files\Unity 2022.3.57f1\Editor\Unity.exe"
if not exist "%UNITY_EDITOR%" (
  echo Set UNITY_EDITOR to the Unity 2022.3.57f1 editor executable, or open Unity with Unity Hub.
  exit /b 1
)
if not exist "Evidence\Builds" mkdir "Evidence\Builds"
"%UNITY_EDITOR%" -batchmode -quit -projectPath "%CD%\Unity" -executeMethod Solar.BuildGame.Windows -logFile "%CD%\Evidence\Builds\Unity.log"
if errorlevel 1 (
  echo Unity failed. Check Unity Hub license, project import and Evidence\Builds\Unity.log.
  exit /b 1
)
if not exist "Builds\Windows\SolarCutthroats.exe" exit /b 1
