#!/usr/bin/env bash
# Exports the type -> type and method -> method graph of an NDepend analysis result to JSON
# (input for cycles.py and method-loops.py).
# Runs in WSL, like ndepend/ndepend.sh: NDepend MultiOS + .NET SDK in ~/.dotnet (see ndepend/README.md).
# The exporter is built in a temporary directory, so nothing is written to the repo.
#
# Usage: export-graph.sh <out.json> [analysis.ndar]
#   analysis.ndar defaults to the newest ndepend/NDependOut/NDependAnalysisResult_*.ndar
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../../../../.." && pwd)"
NDEPEND_DIR="${NDEPEND_DIR:-/mnt/f/DevCode/10x/NDepend_2027.1.2.9818}"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

OUT="${1:?usage: export-graph.sh <out.json> [analysis.ndar]}"
NDAR="${2:-}"
if [ -z "$NDAR" ]; then
  NDAR="$(ls -t "$REPO"/ndepend/NDependOut/NDependAnalysisResult_*.ndar 2>/dev/null | head -1 || true)"
  [ -n "$NDAR" ] || { echo "No analysis result in ndepend/NDependOut - run ndepend/run-ndepend.ps1 -Build first" >&2; exit 1; }
fi
echo "Analysis: $NDAR" >&2

BUILD="$(mktemp -d)"
trap 'rm -rf "$BUILD"' EXIT
cp "$HERE/ndexport/Program.cs" "$HERE/ndexport/ndexport.csproj" "$BUILD/"
dotnet build "$BUILD/ndexport.csproj" -c Release -v q -nologo -p:NDependLib="$NDEPEND_DIR/Lib" -o "$BUILD/out" >&2
NDEPEND_LIB="$NDEPEND_DIR/Lib" dotnet "$BUILD/out/ndexport.dll" "$REPO/ndepend/Sonarr.ndproj" "$NDAR" "$OUT"
