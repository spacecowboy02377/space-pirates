#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
export DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_EnableDiagnostics=0
export DOTNET_CLI_HOME="$(pwd -W 2>/dev/null || pwd)/obj/local"
export TMP="$DOTNET_CLI_HOME/tmp" TEMP="$DOTNET_CLI_HOME/tmp" TMPDIR="$DOTNET_CLI_HOME/tmp"
mkdir -p "$TEMP"
dotnet build ClaimRace.csproj -c Release --disable-build-servers -m:1 -v:q
dotnet bin/Release/net8.0/ClaimRace.dll "$@"
