#!/usr/bin/env bash
# Run from Git Bash: bash Tests/Muster/run.sh
set -euo pipefail
cd "$(dirname "$0")"
root=$(cd ../.. && (pwd -W 2>/dev/null || pwd))
out="$root/Evidence/Muster"
mkdir -p "$out/artifacts/tmp"
export DOTNET_CLI_HOME="$out/artifacts/cli" NUGET_PACKAGES="$out/artifacts/packages"
export TEMP="$out/artifacts/tmp" TMP="$out/artifacts/tmp" TMPDIR="$out/artifacts/tmp"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false MSBUILDDISABLENODEREUSE=1
dotnet build Muster.csproj -c Release --artifacts-path "$out/artifacts" --configfile NuGet.Config --disable-build-servers -m:1 --nologo | tee "$out/build.txt"
dotnet "$out/artifacts/bin/Muster/release/Muster.dll" | tee "$out/results.txt"
