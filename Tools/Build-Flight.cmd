@echo off
setlocal
cd /d "%~dp0.."
if not exist "Playtest\node_modules\three" (
  call npm ci --prefix Playtest --ignore-scripts --no-audit --no-fund || exit /b 1
)
dotnet run --project Tools\Fitout -c Release -- Art\Fitout\cabin.json || exit /b 1
node Playtest\build.mjs || exit /b 1
dotnet publish Playtest\Host -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:IsTransformWebConfigDisabled=true -o Builds\Playtest -nologo || exit /b 1
if not exist "Builds\Playtest\Flight\flight.js" exit /b 1
if not exist "Builds\Playtest\SolarCutthroats.exe" exit /b 1
