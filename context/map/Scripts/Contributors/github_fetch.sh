#!/usr/bin/env bash
# Pobiera z GitHuba (TYLKO ODCZYT) dane do contributors.py: PR-y zmergowane z recenzjami i plikami oraz PR-y
# zamknięte bez merge'a. Wymaga zalogowanego `gh` (gh auth status). Niczego nie tworzy ani nie zmienia na GitHubie.
#
# - Pobiera miesiącami: jedno zapytanie o cały rok (strony po 100 PR-ów z plikami i recenzjami) GitHub potrafi
#   kończyć błędem `502 Bad Gateway`. Miesiąc to ok. 50 PR-ów. Każdy miesiąc ma do 3 prób.
# - Pola `commits` nie da się pobrać razem z `reviews` i `files`: GraphQL odrzuca zapytanie (limit 500 000 węzłów).
#   Login -> osoba contributors.py ustala więc z tytułów PR-ów i dat merge'a.
#
# Użycie: bash context/map/Scripts/Contributors/github_fetch.sh <katalog_wyjściowy> [REPO] [SINCE]
#   REPO  domyślnie Sonarr/Sonarr (upstream)
#   SINCE domyślnie dziś minus 365 dni
set -euo pipefail
OUT="${1:?podaj katalog wyjściowy}"
REPO="${2:-Sonarr/Sonarr}"
SINCE="${3:-$(date -d '-365 days' +%F 2>/dev/null || date -v-365d +%F)}"
mkdir -p "$OUT/parts"
rm -f "$OUT"/parts/*.json

fetch() { # fetch <plik> <qualifier> <pola>
  local file="$1" query="$2" fields="$3" try
  for try in 1 2 3; do
    if gh pr list -R "$REPO" --state "$STATE" --search "$query" --limit 1000 --json "$fields" > "$file"; then
      return 0
    fi
    echo "  próba $try nieudana: $query" >&2
    sleep $((try * 5))
  done
  return 1
}

# Zakresy miesięczne od SINCE do dziś: "YYYY-MM-DD..YYYY-MM-DD"
RANGES=$(python -I -c '
import datetime, sys
d = datetime.date.fromisoformat(sys.argv[1]); today = datetime.date.today()
while d <= today:
    nxt = (d.replace(day=1) + datetime.timedelta(days=32)).replace(day=1)
    print(f"{d}..{min(nxt - datetime.timedelta(days=1), today)}")
    d = nxt
' "$SINCE")

for r in $RANGES; do
  echo "Miesiąc $r..."
  STATE=merged fetch "$OUT/parts/merged_${r%%..*}.json" "merged:$r" number,title,author,mergedBy,reviews,files,mergedAt,headRefName
  STATE=closed fetch "$OUT/parts/unmerged_${r%%..*}.json" "is:unmerged closed:$r" number,title,author,files,closedAt,reviews
done

python -I -c '
import glob, json, os, sys
out = sys.argv[1]
for kind, name in (("merged", "prs_merged.json"), ("unmerged", "prs_unmerged.json")):
    seen, items = set(), []
    for p in sorted(glob.glob(os.path.join(out, "parts", kind + "_*.json"))):
        for pr in json.load(open(p, encoding="utf-8")):
            if pr["number"] not in seen:
                seen.add(pr["number"]); items.append(pr)
    json.dump(items, open(os.path.join(out, name), "w", encoding="utf-8"), ensure_ascii=False)
    print(f"{name}: {len(items)} pozycji")
' "$OUT"
