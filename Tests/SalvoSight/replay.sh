#!/usr/bin/env bash
# From the game root, in Git Bash. Scratch must use a native Windows path.
set -euo pipefail
: "${TMPDIR:?Set TMPDIR to a private native Windows scratch path containing SalvoSight}"
[[ $TMPDIR == *SalvoSight* ]] || exit 2
export TEMP="$TMPDIR" TMP="$TMPDIR" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
mkdir -p "$TMPDIR"
dotnet build Tests/SalvoSight -c Release --disable-build-servers --artifacts-path "$TMPDIR/artifacts" -v:q
dotnet "$TMPDIR/artifacts/bin/SalvoSight/release/SalvoSight.dll" "$TMPDIR/takes.jsonl"
node Tests/SalvoSight/run.mjs
python -B Tests/SalvoSight/report.py
