#!/usr/bin/env bash
# NDepend runner for Sonarr (runs inside WSL / Linux via NDepend.Console.MultiOS.dll).
# Usage: ndepend.sh <regeval|build|create|analyze|gate|issues|help> [extra NDepend args]
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_DIR="$(dirname "$SCRIPT_DIR")"
NDEPEND_DIR="${NDEPEND_DIR:-/mnt/f/DevCode/10x/NDepend_2027.1.2.9818}"
NDPROJ="$SCRIPT_DIR/Sonarr.ndproj"
OUT_DIR="$SCRIPT_DIR/NDependOut"

export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

nd() { dotnet "$NDEPEND_DIR/net10.0/NDepend.Console.MultiOS.dll" "$@"; }

# Written by 'build'; analysis warns when _output/net10.0 doesn't come from that build.
BUILD_MARKER="$REPO_DIR/_output/net10.0/.ndepend-wsl-build"
head_commit() { git -C "$REPO_DIR" rev-parse HEAD 2>/dev/null || echo unknown; }
check_build() {
  if [ ! -f "$BUILD_MARKER" ]; then
    echo "WARNING: _output/net10.0 was not built by 'ndepend.sh build'; source files may be missing from the results" >&2
  elif [ "$(cat "$BUILD_MARKER")" != "$(head_commit)" ]; then
    echo "WARNING: _output/net10.0 was built from commit $(cat "$BUILD_MARKER"), HEAD is $(head_commit)" >&2
  elif [ "$REPO_DIR/_output/net10.0/Sonarr.Core.dll" -nt "$BUILD_MARKER" ]; then
    echo "WARNING: _output/net10.0 changed after the last WSL build (rebuilt from Windows?); source files may be missing" >&2
  fi
}

cmd="${1:-analyze}"
[ $# -gt 0 ] && shift

case "$cmd" in
  regeval) nd --RegEval ;;
  # src/Directory.Build.props sets PathMap, which writes relative source paths (./NzbDrone.Core/...)
  # into the PDBs. NDepend can't resolve them (no source files, no comment metrics, issues without
  # file/line), so the analysis build clears PathMap and the PDBs keep the absolute /mnt/f/... paths.
  build)   dotnet build "$REPO_DIR/src/Sonarr.sln" -c Debug -p:PathMap= "$@"
           head_commit > "$BUILD_MARKER" ;;
  # Sonarr overrides OutputPath (Directory.Build.props -> _output/), which NDepend can't
  # resolve from the .sln, so the project is created from the built application assemblies.
  create)  shopt -s nullglob
           dlls=("$REPO_DIR"/_output/net10.0/Sonarr*.dll)
           [ ${#dlls[@]} -gt 0 ] || { echo "No assemblies in _output/net10.0 - run 'build' first" >&2; exit 1; }
           rm -f "$NDPROJ"
           nd --CreateProject "$NDPROJ" "${dlls[@]}"
           # NDepend picks NDependOut1, 2... when NDependOut already exists; keep it stable.
           sed -i -E 's#(<OutputDir[^>]*>)\./NDependOut[0-9]*(</OutputDir>)#\1./NDependOut\2#' "$NDPROJ" ;;
  analyze) check_build
           code=0
           nd "$NDPROJ" --OutDir "$OUT_DIR" "$@" || code=$?
           echo "Report: $OUT_DIR/NDependReport.html"
           exit "$code" ;;
  gate)    check_build
           nd "$NDPROJ" --OutDir "$OUT_DIR" --QualityGateCheck \
              --OutJson "$OUT_DIR/QualityGateCheck.json" --OutSarif "$OUT_DIR/QualityGateCheck.sarif" "$@" ;;
  issues)  check_build
           nd "$NDPROJ" --OutDir "$OUT_DIR" --IssueCheck \
              --OutJson "$OUT_DIR/IssueCheck.json" --OutSarif "$OUT_DIR/IssueCheck.sarif" "$@" ;;
  help)    nd --help ;;
  *) echo "Unknown command: $cmd (use regeval|build|create|analyze|gate|issues|help)" >&2; exit 1 ;;
esac
