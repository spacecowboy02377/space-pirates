#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
export DOTNET_PROCESSOR_COUNT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false
export DOTNET_CLI_HOME="$(pwd -W 2>/dev/null || pwd)/obj/cli-home"
config=${REACH_CONFIGURATION:-Release}
dotnet --version
dotnet build Reach.csproj -c "$config" --disable-build-servers -m:1 -nodeReuse:false
dotnet "bin/$config/net8.0/Reach.dll" "$@"
if [[ " $* " == *" --rules "* ]]; then
  # Compile linked sources in this lane. Never build a sibling's project or reuse its DLL.
  for suite in FrameTime Simulation Session Triage ShipLog FirstWatch Trials; do
    printf ':: %s\n' "$suite"
    dotnet build Rules/Rules.csproj -p:Suite="$suite" -c "$config" -t:Rebuild -v:q --disable-build-servers -m:1 -nodeReuse:false
    dotnet "Rules/bin/$config/net8.0/Rules.dll"
  done
fi
