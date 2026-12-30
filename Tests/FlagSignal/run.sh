#!/usr/bin/env bash
# Offline v4 replay. All writes, including SDK caches, stay under Evidence/FlagSignal.
set -euo pipefail
cd "$(dirname "$0")/../VolleyIntent"
root=$(cd ../.. && pwd -W)
out="$root/Evidence/FlagSignal"; suite="$root/Tests/FlagSignal"
mode=${1:-handoff}
case "$mode" in
    red|handoff|integrated|world) src="$root/Unity/Assets/Scripts"; web="$root/Playtest/src";;
    *) printf 'Usage: bash Tests/FlagSignal/run.sh [red|world|handoff|integrated]\n'; exit 2;;
esac
mkdir -p "$out"
tmp=$(mktemp -d "$out/private-XXXXXXXX")
trap 'rm -rf -- "$tmp"' EXIT
export DOTNET_NOLOGO=1 DOTNET_PROCESSOR_COUNT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 DOTNET_EnableDiagnostics=0
export MSBUILDDISABLENODEREUSE=1 MSBuildEnableWorkloadResolver=false
for var in DOTNET_CLI_HOME APPDATA LOCALAPPDATA TMP TEMP TMPDIR NUGET_PACKAGES NUGET_HTTP_CACHE_PATH NUGET_PLUGINS_CACHE_PATH NUGET_SCRATCH; do
    mkdir -p "$tmp/$var"; export "$var=$tmp/$var"
done
build="$tmp/input/Unity/Assets/Scripts"
for group in Simulation Session; do
    mkdir -p "$build/$group"; cp "$src/$group/"*.cs "$build/$group/"
done
mkdir -p "$build/Client" "$tmp/input/Playtest/src"
cp "$src/Client/"{Flight,CanvasHud}.cs "$build/Client/"; cp "$web/"{flight,hud}.js "$tmp/input/Playtest/src/"
rm -f "$build/Session/Direct.cs"
(cd "$build" && sha256sum Simulation/*.cs Session/*.cs Client/*.cs) > "$tmp/$mode-source.sha256"
(cd "$tmp/input/Playtest/src" && sha256sum *.js) > "$tmp/$mode-web.sha256"
if [[ $mode == handoff ]]; then
    patch --batch --fuzz=0 --forward -p1 -d "$tmp/input" < "$suite/caller.patch"
elif [[ $mode == red ]]; then
    # Isolate just this fix against today's sources, including any concurrent simulation changes.
    patch --force --fuzz=0 --reverse -p1 -d "$tmp/input" < "$out/world.diff"
    if ! patch --dry-run --force --fuzz=0 -p1 -d "$tmp/input" < "$suite/caller.patch" >/dev/null; then
        patch --force --fuzz=0 --reverse -p1 -d "$tmp/input" < "$suite/caller.patch"
    fi
fi
(cd "$tmp/input" && sha256sum Unity/Assets/Scripts/*/*.cs Playtest/src/*.js) > "$tmp/$mode-build.sha256"
sdk=$(dotnet --version); [[ $sdk == 8.* ]] || { printf 'Need .NET 8 SDK\n'; exit 2; }
mkdir "$tmp/test"; cp *.cs *.csproj "$tmp/test/"
flags=(-c Release --disable-build-servers --configfile "$root/Tests/VolleyIntent/NuGet.Config" -m:1 -nr:false -p:UseAppHost=false -v:q)
cp "$suite/Guards.cs" "$tmp/test/"; flags+=(-p:StartupObject=FlagSignal)
node "$suite/native.mjs" "$build/Client" "$tmp/test/FlightDispatch.cs"
dotnet build "$tmp/test/VolleyIntent.csproj" "${flags[@]}" --artifacts-path "$tmp/build" -p:Scripts="$build"
dll="$tmp/build/bin/VolleyIntent/release/VolleyIntent.dll"
status=0; again=0; args=(); if [[ $mode == world ]]; then args=(--world); fi
dotnet "$dll" "${args[@]}" > "$tmp/$mode.jsonl" 2> "$tmp/$mode.log" || status=$?
dotnet "$dll" "${args[@]}" > "$tmp/repeat.jsonl" 2> "$tmp/repeat.log" || again=$?
cmp "$tmp/$mode.jsonl" "$tmp/repeat.jsonl"; cmp "$tmp/$mode.log" "$tmp/repeat.log"
printf '.NET %s; %s: exit %s; repeated output byte-identical\n' "$sdk" "$mode" "$status"
while IFS= read -r line; do printf '%s\n' "$line"; done < "$tmp/$mode.log"
[[ $status == "$again" && $status -le 1 ]] || exit 2
(cd "$src" && sha256sum --check --quiet "$tmp/$mode-source.sha256")
(cd "$web" && sha256sum --check --quiet "$tmp/$mode-web.sha256")
cp "$tmp/$mode"{.log,-source.sha256,-build.sha256,-web.sha256} "$out/"
if [[ $mode == world ]]; then exit "$status"; fi
cp "$tmp/$mode.jsonl" "$out/"
if [[ $mode != red ]]; then
    dotnet "$dll" --paint | node "$suite/keys.mjs" "$tmp/input/Playtest/src" | tee "$out/$mode-keys.log"
fi
if [[ $status == 0 && -e $out/red.jsonl ]]; then
    cp "$out/red.jsonl" "$tmp/base.jsonl"; cp "$tmp/$mode.jsonl" "$tmp/proposal.jsonl"
    dotnet "$dll" --verify "$tmp" | tee "$out/$mode-summary.txt"
fi
exit "$status"
