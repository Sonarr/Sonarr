#!/usr/bin/env bash
# Pobiera z GitHuba (TYLKO ODCZYT) dane do fixes.py: PR-y zamknięte bez merge'a, PR-y zmergowane
# (jako mianownik) i otwarte zgłoszenia, razem z listą plików PR-ów.
# Wymaga zalogowanego `gh` (gh auth status). Niczego nie tworzy ani nie zmienia na GitHubie.
#
# Użycie: bash context/map/Scripts/Terytorium/github_fetch.sh <katalog_wyjściowy> [REPO] [SINCE]
#   REPO  domyślnie Sonarr/Sonarr (upstream; fork ma własnych PR-ów niewiele)
#   SINCE domyślnie dziś minus 365 dni
set -euo pipefail
OUT="${1:?podaj katalog wyjściowy}"
REPO="${2:-Sonarr/Sonarr}"
SINCE="${3:-$(date -d '-365 days' +%F 2>/dev/null || date -v-365d +%F)}"
mkdir -p "$OUT"

PR_FIELDS=number,title,author,createdAt,closedAt,mergedAt,labels,files,headRefName,url

echo "PR-y zamknięte bez merge'a od $SINCE..."
gh pr list -R "$REPO" --state closed --search "is:unmerged closed:>=$SINCE" --limit 1000 \
  --json "$PR_FIELDS" > "$OUT/prs_closed_unmerged.json"

echo "PR-y zmergowane od $SINCE..."
gh pr list -R "$REPO" --state merged --search "merged:>=$SINCE" --limit 1000 \
  --json "$PR_FIELDS" > "$OUT/prs_merged.json"

echo "Otwarte zgłoszenia..."
gh issue list -R "$REPO" --state open --limit 1000 \
  --json number,title,labels,createdAt,updatedAt,url,body > "$OUT/issues_open.json"

for f in prs_closed_unmerged prs_merged issues_open; do
  printf '%s: %s pozycji\n' "$f" "$(python -I -c 'import json,sys; print(len(json.load(open(sys.argv[1], encoding="utf-8"))))' "$OUT/$f.json")"
done
