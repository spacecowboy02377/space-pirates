#!/usr/bin/env bash
# From the game root in Git Bash. Use a fresh directory for every obj/bin and trace.
set -euo pipefail
cd "$(dirname "$0")/../.."
base=${1:?Pass an existing private scratch directory}
work=$(mktemp -d "$base/anchor-proof.XXXXXXXX")
trap 'rm -rf -- "$work"' EXIT
if command -v cygpath >/dev/null; then work=$(cygpath -m "$work"); else work=$(cd "$work" && pwd); fi
export TEMP="$work" TMP="$work" TMPDIR="$work" DOTNET_CLI_HOME="$work/home"
export NUGET_PACKAGES="$work/packages" NUGET_HTTP_CACHE_PATH="$work/http" NUGET_SCRATCH="$work/nuget"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false

# Pin the installed 8.x SDK without changing SDK resolution elsewhere in the game.
build() {
    local project=$1 out=$2
    shift 2
    printf '\n== %s [%s] ==\n' "$project" "$out"
    (cd Tests/AnchorProof && dotnet build "../../$project" -c Release --artifacts-path "$work/$out" \
        --disable-build-servers -v:q -m:1 "$@")
}
(cd Tests/AnchorProof && dotnet --version)
build Tests/AnchorProof/AnchorProof.csproj proof
dotnet "$work/proof/bin/AnchorCheck/release/AnchorCheck.dll" Art/Anchors/fleet.json
dotnet "$work/proof/bin/AnchorProof/release/AnchorProof.dll"
build Tools/Anchors/AnchorCheck.csproj loader -p:StartupObject=Solar.LoaderContract
dotnet "$work/loader/bin/AnchorCheck/release/AnchorCheck.dll"
for suite in Geometry ArcSafety GunDirector; do
    build "Tests/$suite/$suite.csproj" "$suite"
    dotnet "$work/$suite/bin/$suite/release/$suite.dll"
done

# Optional client maths require existing managed references, never an editor.
if [[ ${2:-} == --managed ]]; then
    build Tests/Wakes/UnityCheck.csproj wakes
    dotnet "$work/wakes/bin/UnityCheck/release/UnityCheck.dll" Art/Anchors/fleet.json
    # Both programs write traces relative to cwd. Never run them in the working tree.
    mkdir -p "$work/Art/Anchors" "$work/Unity/Assets/Resources/Fleet" "$work/Tests/"{CanvasWind,Salvos}/obj
    cp Art/Anchors/fleet.json "$work/Art/Anchors/"
    cp Unity/Assets/Resources/Fleet/{02,05,10,24}.bytes "$work/Unity/Assets/Resources/Fleet/"
    build Tests/CanvasWind/Check.csproj wind
    (cd "$work" && dotnet "$work/wind/bin/Check/release/Check.dll")
    build Tests/Salvos/Check.csproj salvos -f net8.0
    (cd "$work" && dotnet "$work/salvos/bin/Check/release_net8.0/Check.dll")
fi
