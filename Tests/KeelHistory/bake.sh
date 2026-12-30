#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")/Tape"
e="$(cd ../../../Evidence/KeelHistory && pwd -W)"
export TMPDIR="$e/scratch" TMP="$e/scratch" TEMP="$e/scratch" DOTNET_CLI_HOME="$e/scratch" NUGET_PACKAGES="$e/scratch/packages" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 MSBUILDDISABLENODEREUSE=1
# No direct-session adapter, host or profile code is launched. No package sources.
dotnet build Tape.csproj -c Release -p:UseSharedCompilation=false --disable-build-servers -o "$e/scratch/bin"
dotnet "$e/scratch/bin/Tape.dll" "$e/tape.jsonl.gz"
