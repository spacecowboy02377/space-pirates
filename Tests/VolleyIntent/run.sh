#!/usr/bin/env bash
# Git Bash, .NET 8, no shared output or build servers. Only patch an ephemeral copy.
set -euo pipefail
cd "$(dirname "$0")"
root=$(cd ../.. && pwd -W)
out="$root/Evidence/VolleyIntent"
mkdir -p "$out"
tmp=$(mktemp -d "$out/private-XXXXXXXX")
trap 'rm -rf -- "$tmp"' EXIT
export DOTNET_NOLOGO=1 DOTNET_PROCESSOR_COUNT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 DOTNET_EnableDiagnostics=0
export MSBUILDDISABLENODEREUSE=1 MSBuildEnableWorkloadResolver=false
for key in DOTNET_CLI_HOME APPDATA LOCALAPPDATA TMP TEMP TMPDIR NUGET_PACKAGES NUGET_HTTP_CACHE_PATH NUGET_PLUGINS_CACHE_PATH NUGET_SCRATCH; do
    mkdir -p "$tmp/$key"; export "$key=$tmp/$key"
done
src="$root/Unity/Assets/Scripts"
for group in Simulation Session; do
    mkdir -p "$tmp/base/$group"; cp "$src/$group/"*.cs "$tmp/base/$group/"
done
rm "$tmp/base/Session/Direct.cs"
(cd "$tmp/base" && sha256sum Simulation/*.cs Session/*.cs) > "$tmp/inputs.sha256"
sdk=$(dotnet --version)
[[ $sdk == 8.* ]] || { printf 'Need .NET 8 SDK\n'; exit 2; }
flags=(-c Release --disable-build-servers --configfile "$root/Tests/VolleyIntent/NuGet.Config" -m:1 -nr:false -p:UseAppHost=false -v:q)
lane() {
    local tag=$1 status=0 again=0
    dotnet build VolleyIntent.csproj "${flags[@]}" --artifacts-path "$tmp/$tag-build" -p:Scripts="$tmp/$tag"
    local dll="$tmp/$tag-build/bin/VolleyIntent/release/VolleyIntent.dll"
    dotnet "$dll" > "$tmp/$tag.jsonl" 2> "$tmp/$tag.log" || status=$?
    dotnet "$dll" > "$tmp/repeat.jsonl" 2> "$tmp/repeat.log" || again=$?
    cmp "$tmp/$tag.jsonl" "$tmp/repeat.jsonl"; cmp "$tmp/$tag.log" "$tmp/repeat.log"
    printf '%s: exit %s; repeated output byte-identical\n' "$tag" "$status"
    if [[ $status != "$again" || $status -gt 1 || ( "$tag" == proposal && $status != 0 ) ]]; then
        while IFS= read -r line; do printf '%s\n' "$line"; done < "$tmp/$tag.log"
        exit 2
    fi
}
lane base
cp -R "$tmp/base" "$tmp/proposal"
patch --batch --fuzz=0 --forward -p1 -d "$tmp/proposal" < proposal.patch
lane proposal
# Use the existing focus-only guards. Match WatchFix's selector adaptation on a disposable helper.
cp ../WatchAudit/FleetOrders.cs "$tmp/"
patch --batch --fuzz=0 --forward -p1 -d "$tmp" < watch-adapter.patch
for suite in WatchAudit WatchFix; do
    dotnet build ../WatchFix/WatchFix.csproj "${flags[@]}" --artifacts-path "$tmp/$suite-build" \
        -p:Scripts="$tmp/proposal" -p:Suite="$suite" -p:BoundFleet="$tmp/FleetOrders.cs"
    if [[ $suite == WatchAudit ]]; then names=(focus-bot focus-human focus-disabled); else names=(drift-retask drift-human); fi
    dotnet "$tmp/$suite-build/bin/WatchFix/release/WatchFix.dll" "${names[@]}" >> "$tmp/guard.jsonl"
done
(cd "$src" && sha256sum --check --quiet "$tmp/inputs.sha256")
{ printf '.NET SDK %s\n' "$sdk"; dotnet "$tmp/base-build/bin/VolleyIntent/release/VolleyIntent.dll" --verify "$tmp"; } | tee "$tmp/summary.txt"
cp "$tmp/inputs.sha256" "$tmp/base.jsonl" "$tmp/proposal.jsonl" "$tmp/summary.txt" "$out/"
