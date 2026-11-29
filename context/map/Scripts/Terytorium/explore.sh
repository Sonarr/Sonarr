#!/usr/bin/env bash
# Rozpoznanie historii przed analizą hotspotów: zakres historii, autorzy, boty, ślady agentów AI,
# kandydaci na masowe zmiany mechaniczne i zmiany nazw folderów.
# Wyniki służą do ustawienia BOT_AUTHORS / MASS_COMMITS w hotspots.py - kandydatów trzeba przejrzeć ręcznie.
#
# Użycie (z katalogu głównego repo, Git Bash):  bash context/map/Scripts/Terytorium/explore.sh [SINCE]
set -euo pipefail
S="${1:-$(date -d '-365 days' +%F 2>/dev/null || date -v-365d +%F)}"

echo "== zakres historii =="
echo "pierwszy commit: $(git log --reverse --format='%ad' --date=short | head -1)"
echo "ostatni commit:  $(git log -1 --format='%ad' --date=short)"
echo "wszystkie commity: $(git rev-list --count HEAD)"
echo "od $S (bez merge'y): $(git log --since="$S" --no-merges --format=%H | wc -l)"
echo "merge'e od $S: $(git log --since="$S" --merges --format=%H | wc -l)"

echo; echo "== commity wg miesiąca (data autora) =="
git log --since="$S" --no-merges --format='%ad' --date=format:'%Y-%m' | sort | uniq -c

echo; echo "== autorzy =="
git log --since="$S" --no-merges --format='%an <%ae>' | sort | uniq -c | sort -rn | head -40

echo; echo "== autorzy wyglądający na boty / agentów =="
git log --since="$S" --format='%an|%ae|%cn' | grep -iE '\[bot\]|weblate|copilot|claude|codex|agent|gpt|cursor|gemini|devin-ai|jules|openhands|sweep' | sort | uniq -c || true

echo; echo "== tematy commitów botów (Weblate, automatyczne docs API) =="
git log --since="$S" --no-merges --author='Weblate' --author='development@sonarr.tv' --author='dependabot' --format='%an: %s' \
  | sed -E 's/[0-9]+(\.[0-9]+)+/X/g' | sort | uniq -c | sort -rn | head

echo; echo "== trailery Co-authored-by (szukamy agentów AI) =="
git log --since="$S" --no-merges --format='%b' | grep -i 'co-authored-by' | sed -E 's/<[^>]*>//' | sort | uniq -c | sort -rn | head -30
echo "-- z nazwami agentów / stopkami 'Generated with':"
git log --since="$S" --no-merges --format='%h%x09%an%x09%s%x09%b' \
  | grep -iE 'co-authored-by:.*(claude|copilot|cursor|codex|gemini|devin|openai|anthropic|aider|jules|chatgpt)|generated with|claude code|🤖' \
  | cut -c1-200 || echo "(brak)"

echo; echo "== największe commity (liczba plików) =="
git log --since="$S" --no-merges --format='@@%h%x09%an%x09%s' --name-only -M \
  | awk -F'\t' '/^@@/{if(h)print n"\t"h; h=$0; n=0; next} NF{n++} END{print n"\t"h}' | sort -rn | head -40

echo; echo "== kandydaci na masowe zmiany mechaniczne: >=15 plików i >=80% plików z <=4 zmienionymi liniami =="
git log --since="$S" --no-merges --format='@@%h%x09%an%x09%s' --numstat -M \
  | awk -F'\t' '/^@@/{if(h && n>=15 && small/n>=0.8) printf "%d/%d\t%s\n", small,n,h; h=$0; n=0; small=0; next}
                NF==3{n++; if(($1+$2)<=4) small++}
                END{if(h && n>=15 && small/n>=0.8) printf "%d/%d\t%s\n", small,n,h}'

echo; echo "== tematy sugerujące formatowanie / przenosiny / podbicia =="
git log --since="$S" --no-merges --format='%h%x09%an%x09%s' -i -E \
  --grep='lint|format|prettier|eslint|stylelint|whitespace|renam|move|reorgan|bump|convert|migrat' | head -60

echo; echo "== zmiany nazw zmieniające folder (do sprawdzenia łączenia ścieżek) =="
git log --since="$S" --no-merges -M --format='@@%h %s' --name-status --diff-filter=R \
  | awk -F'\t' '/^@@/{c=$0; next} NF==3{o=$2; n=$3; sub(/\/[^\/]+$/,"",o); sub(/\/[^\/]+$/,"",n); if(o!=n) print c" | "o" -> "n}' \
  | sort | uniq -c | sort -rn | head -30
