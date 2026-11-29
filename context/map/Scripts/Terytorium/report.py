"""Rankingi TOP N (moduły i pliki) jako tabele Markdown, na podstawie JSON-a z hotspots.py.

Użycie:
    python -I context/map/Scripts/Terytorium/report.py <hotspots.json> [--top 10]

Moduły: poziom feat_fe4_be3 (frontend: 2 poziomy pod frontend/src, backend: 1 poziom pod projektem,
testy doliczone do modułu). Foldery z MERGE_GROUPS (zdefiniowane w hotspots.py, zapisane w JSON-ie) są
łączone w jeden wiersz (unia commitów), bo tworzą jedną warstwę wygaszaną w jednej migracji.
Opisy funkcji produktu dopisuje człowiek - skrypt daje tylko liczby.
"""
import argparse
import collections
import json

ap = argparse.ArgumentParser()
ap.add_argument("json")
ap.add_argument("--top", type=int, default=10)
args = ap.parse_args()

r = json.load(open(args.json, encoding="utf-8"))
fc, meta, head = r["all_file_commits"], r["commit_meta"], set(r["head_files"])
MERGE_GROUPS = r["merge_groups"]


def under(path, prefixes):
    return any(path == p or path.startswith(p + "/") for p in prefixes)


print(f"## Podsumowanie (od {r['since']})")
print(f"- commity w oknie (bez merge'y): {r['total_commits_window']}")
print(f"- po odrzuceniu botów i masowych zmian: {r['kept_commits']} "
      f"(w tym {r['noise_only_commits']} dotyka wyłącznie szumu)")
print(f"- commity z oznaczeniami agenta AI: {r['ai_commits']}")
print(f"- odrzucone: {r['excluded']}")
print(f"- zmiany plików-szumu wg kategorii: {r['noise_files']}")
print(f"- ścieżki przepięte na obecne nazwy: {r['renames_tracked']} "
      f"(pary folder+rdzeń: {r['pair_renames']}, odrzucone pary gita: {r['bogus_git_pairs']})")
print()

# ---------- moduły ----------
rows = []
for row in r["feat_fe4_be3"]:
    if any(under(row["key"], prefs) for prefs in MERGE_GROUPS.values()):
        continue
    rows.append(dict(key=row["key"], commits=row["commits"], authors=row["authors"], files=row["files"],
                     tests=row.get("test_commits", 0), alive=None, ai=row["ai"]))
for label, prefs in MERGE_GROUPS.items():
    cs, files = set(), set()
    for p, hs in fc.items():
        if under(p, prefs):
            cs |= set(hs)
            files.add(p)
    rows.append(dict(key=label, commits=len(cs), authors=len({meta[h]["an"] for h in cs}), files=len(files),
                     tests=0, alive=sum(1 for p in files if p in head), ai=sum(meta[h]["ai"] for h in cs)))
rows.sort(key=lambda x: -x["commits"])

print(f"## a) TOP {args.top} modułów")
print("| # | Obszar | Commity | Autorzy | Pliki | Commity z testami | AI |")
print("|---|---|---|---|---|---|---|")
for i, x in enumerate(rows[:args.top + 2], 1):
    alive = f" (żyje {x['alive']}/{x['files']})" if x["alive"] is not None else ""
    print(f"| {i} | `{x['key']}`{alive} | {x['commits']} | {x['authors']} | {x['files']} | {x['tests']} | {x['ai']} |")
print()

# ---------- pliki ----------
print(f"## b) TOP {args.top} plików (✝ = usunięty na HEAD)")
print("| # | Plik | Commity | Autorzy | AI |")
print("|---|---|---|---|---|")
for i, f in enumerate(r["files"][:args.top + 1], 1):
    mark = "" if f["at_head"] else " ✝"
    print(f"| {i} | `{f['path']}`{mark} | {f['commits']} | {f['authors']} | {f['ai']} |")
print()
print(f"## b') TOP {args.top} plików istniejących na HEAD")
alive = [f for f in r["files"] if f["at_head"]]
for i, f in enumerate(alive[:args.top + 3], 1):
    print(f"{i}. `{f['path']}` - {f['commits']} commitów, {f['authors']} autorów")

# ---------- kontekst: najwyższe poziomy ----------
print()
print("## Poziom ogólny (dla porównania)")
for row in r["modules_d2"][:6]:
    print(f"- `{row['key']}`: {row['commits']}")
months = collections.Counter(m["date"][:7] for m in meta.values())
print("## Commity (po odfiltrowaniu) wg miesiąca:", sorted(months.items()))
