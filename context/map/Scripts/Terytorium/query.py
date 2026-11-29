"""Szczegóły wybranych obszarów na podstawie JSON-a z hotspots.py.

Użycie:
    python -I context/map/Scripts/Terytorium/query.py <hotspots.json> "Etykieta=prefiks1,prefiks2" ["Inna=prefiks"] ...

Przykład (moduł parsera razem z jego testami):
    python -I context/map/Scripts/Terytorium/query.py hotspots.json "Parser=src/NzbDrone.Core/Parser,src/NzbDrone.Core.Test/ParserTests"

Dla każdego obszaru: liczba commitów (unia po wszystkich prefiksach), plików, plików żyjących na HEAD,
commitów AI, główni autorzy, rozkład miesięczny, najczęściej zmieniane pliki (DEL = usunięty) i ostatnie tematy commitów.
Ścieżki w JSON-ie są już przepięte na obecne nazwy, więc prefiksy podaje się w obecnej postaci.
"""
import collections
import json
import sys

r = json.load(open(sys.argv[1], encoding="utf-8"))
fc = r["all_file_commits"]
meta = r["commit_meta"]
head = set(r["head_files"])


def area(prefixes, label, nfiles=6, nsubj=12):
    cs = set()
    files = collections.Counter()
    for p, hs in fc.items():
        if any(p == pre or p.startswith(pre + "/") for pre in prefixes):
            cs |= set(hs)
            files[p] = len(hs)
    alive = sum(1 for p in files if p in head)
    auth = collections.Counter(meta[h]["an"] for h in cs)
    months = collections.Counter(meta[h]["date"][:7] for h in cs)
    print(f"### {label}: commits={len(cs)} files={len(files)} alive_at_HEAD={alive} "
          f"authors={len(auth)} ai={sum(meta[h]['ai'] for h in cs)}")
    print("   authors:", auth.most_common(4))
    print("   months:", sorted(months.items()))
    for p, n in files.most_common(nfiles):
        print(f"   {n:3d} {'   ' if p in head else 'DEL'} {p}")
    for h in sorted(cs, key=lambda h: meta[h]["date"], reverse=True)[:nsubj]:
        print("     -", meta[h]["date"], meta[h]["an"][:14], "|", meta[h]["subj"][:95])


for spec in sys.argv[2:]:
    label, _, prefs = spec.partition("=")
    area(prefs.split(","), label)
