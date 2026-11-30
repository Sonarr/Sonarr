#!/usr/bin/env bash
# Commits and authors per file in the territory-map window (no merges, no bots), for files named in the analysis.
# Usage (repo root): bash context/map/Scripts/Structure/Backend/churn.sh src/NzbDrone.Core/Parser/Parser.cs ...
# Window: SINCE / UNTIL environment variables, default 2025-11-28 .. 2026-11-29 (same as artifact-1-territory.md).
set -euo pipefail
SINCE="${SINCE:-2025-11-28}"
UNTIL="${UNTIL:-2026-11-29}"
BOTS='weblate|dependabot|github-actions|\[bot\]'
for f in "$@"; do
  [ -e "$f" ] || { echo "missing  $f"; continue; }
  authors="$(git log --no-merges --since="$SINCE" --until="$UNTIL" --format='%an' -- "$f" | grep -viE "$BOTS" || true)"
  n=$(printf '%s' "$authors" | grep -c . || true)
  a=$(printf '%s' "$authors" | sort -u | grep -c . || true)
  printf '%3d commits  %2d authors  %s\n' "$n" "$a" "$f"
done
