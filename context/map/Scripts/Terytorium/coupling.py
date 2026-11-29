"""Sprzężenia zmian: pary i trójki obszarów, które najczęściej zmieniają się w tych samych commitach.

Użycie:
    python -I context/map/Scripts/Terytorium/coupling.py <hotspots.json> [--max-areas 10] [--min-support 5] [--top 15]
                                              [--focus 3] [--sensitivity 6,15]

Dane: te same commity i obszary co w rankingu (testy już doliczone do modułów, więc para "kod + jego testy"
nie powstaje; pliki-szum, np. en.json, odcięte wcześniej).
- commity dotykające więcej niż --max-areas obszarów są pomijane (wiążą wszystko ze wszystkim);
  commity z jednym obszarem nie tworzą par, ale liczą się do aktywności obszaru;
- dla pary: razem = liczba wspólnych commitów, % mniej aktywnego = razem / commity mniej aktywnego obszaru
  (w tym samym, odfiltrowanym zbiorze), x losowo = ile razy częściej niż przy niezależnych obszarach
  (razem / (nA * nB / N)), żeby odróżnić sprzężenie od zbiegu dwóch bardzo aktywnych obszarów;
- --focus N: dla N pierwszych obszarów rocznego rankingu wypisuje partnerów i przykładowe wspólne commity;
- --sensitivity: te same TOP pary przy innych progach --max-areas;
- --check-head: czy pliki, na których stoją TOP pary (pliki obu obszarów zmienione we wspólnych commitach), nadal
  są w HEAD. Dla brakujących: commit, który je usunął, i pliki o tej samej nazwie w HEAD (możliwe przeniesienie,
  którego wykrywanie zmian nazw nie złapało). Pary bez ani jednego żyjącego pliku są oznaczone jako historyczne.
"""
import argparse
import collections
import itertools
import json
import os
import subprocess

ap = argparse.ArgumentParser()
ap.add_argument("json")
ap.add_argument("--max-areas", type=int, default=10)
ap.add_argument("--min-support", type=int, default=5)
ap.add_argument("--top", type=int, default=15)
ap.add_argument("--focus", type=int, default=3)
ap.add_argument("--sensitivity", default="6,15")
ap.add_argument("--check-head", action="store_true")
ap.add_argument("--repo", default=".")
args = ap.parse_args()

r = json.load(open(args.json, encoding="utf-8"))
meta, fc, fa = r["commit_meta"], r["all_file_commits"], r["file_area"]
commit_areas = collections.defaultdict(set)
for p, hs in fc.items():
    for h in hs:
        commit_areas[h].add(fa[p])


def short(a):
    return (a.replace("frontend/src/Store + frontend/src/App/State (Redux)", "fe/Redux")
             .replace("frontend/src/", "fe/").replace("src/NzbDrone.Core/", "core/").replace("src/", ""))


def side(a):
    return "fe" if a.startswith("frontend/") else "be"


def analyse(max_areas):
    kept = {h: a for h, a in commit_areas.items() if len(a) <= max_areas}
    n = len(kept)
    act = collections.Counter(x for a in kept.values() for x in a)
    pairs = collections.Counter()
    triples = collections.Counter()
    pair_commits = collections.defaultdict(list)
    for h, a in kept.items():
        s = sorted(a)
        for p in itertools.combinations(s, 2):
            pairs[p] += 1
            pair_commits[p].append(h)
        for t in itertools.combinations(s, 3):
            triples[t] += 1
    return kept, n, act, pairs, triples, pair_commits


def pair_row(p, c, act, n):
    a, b = p
    lo = min(act[a], act[b])
    lift = c / (act[a] * act[b] / n)
    return c, c / lo, lift, lo


kept, n, act, pairs, triples, pair_commits = analyse(args.max_areas)
dropped = sorted((h for h in commit_areas if h not in kept), key=lambda h: -len(commit_areas[h]))
multi = sum(1 for a in kept.values() if len(a) >= 2)
print(f"# Sprzężenia (commity z <= {args.max_areas} obszarami)")
print(f"Commity: {len(commit_areas)}; pominięte jako przekrojowe: {len(dropped)}; pozostało {n}, "
      f"z czego {multi} dotyka >= 2 obszarów i tworzy pary.")
print("Pominięte (największe):", [f"{len(commit_areas[h])} obsz.: {meta[h]['subj'][:45]}" for h in dropped[:8]])

ranked = sorted(((p, *pair_row(p, c, act, n)) for p, c in pairs.items() if c >= args.min_support),
                key=lambda x: (-x[1], -x[2], x[0]))
print(f"\n## TOP {args.top} par wg liczby wspólnych commitów (min. {args.min_support})")
print("| # | Para | Razem | % mniej aktywnego | Commity A / B | x losowo | Warstwy |")
print("|---|---|---|---|---|---|---|")
for i, (p, c, pct, lift, lo) in enumerate(ranked[:args.top], 1):
    layers = "fe+be" if side(p[0]) != side(p[1]) else side(p[0])
    print(f"| {i} | `{short(p[0])}` + `{short(p[1])}` | {c} | {pct:.0%} | {act[p[0]]} / {act[p[1]]} | {lift:.1f} | {layers} |")

by_pct = sorted(((p, *pair_row(p, c, act, n)) for p, c in pairs.items() if c >= args.min_support),
                key=lambda x: (-x[2], -x[1], x[0]))
print(f"\n## TOP {args.top} par wg % mniej aktywnego (min. {args.min_support} wspólnych)")
print("| # | Para | Razem | % mniej aktywnego | Commity A / B | x losowo |")
print("|---|---|---|---|---|---|")
for i, (p, c, pct, lift, lo) in enumerate(by_pct[:args.top], 1):
    print(f"| {i} | `{short(p[0])}` + `{short(p[1])}` | {c} | {pct:.0%} | {act[p[0]]} / {act[p[1]]} | {lift:.1f} |")

print(f"\n## TOP 10 trójek (min. {args.min_support} wspólnych)")
print("| # | Trójka | Razem | % najmniej aktywnego |")
print("|---|---|---|---|")
tr = sorted(((t, c) for t, c in triples.items() if c >= args.min_support), key=lambda x: (-x[1], x[0]))
for i, (t, c) in enumerate(tr[:10], 1):
    lo = min(act[x] for x in t)
    print(f"| {i} | " + " + ".join(f"`{short(x)}`" for x in t) + f" | {c} | {c / lo:.0%} |")

# ---------- obszary z czołówki rankingu ----------
focus = [row["key"] for row in r["areas"][:args.focus]]
print(f"\n## Partnerzy obszarów z TOP {args.focus} rankingu")
for a in focus:
    alone = sum(1 for x in kept.values() if x == {a})
    total_a = sum(1 for x in commit_areas.values() if a in x)
    cross = total_a - act[a]
    print(f"\n### {a}: {total_a} commitów, z czego {cross} ({cross / total_a:.0%}) przekrojowych (pominiętych); "
          f"z pozostałych {act[a]}: {alone} ({alone / act[a]:.0%}) tylko w tym obszarze")
    partners = sorted(((p[1] if a == p[0] else p[0], c) for p, c in pairs.items() if a in p), key=lambda x: (-x[1], x[0]))
    for b, c in partners[:8]:
        p = tuple(sorted((a, b)))
        cnt, pct, lift, lo = pair_row(p, c, act, n)
        ex = [meta[h]["subj"][:55] for h in sorted(pair_commits[p], key=lambda h: meta[h]["date"])][-3:]
        auth = collections.Counter(meta[h]["an"] for h in sorted(pair_commits[p])).most_common(2)
        print(f"- {short(b)}: razem {c}, {pct:.0%} mniej aktywnego ({lo}), x{lift:.1f}; {auth}; np. {ex}")

# ---------- czułość progu ----------
print("\n## Czułość: TOP 8 par przy innych progach")
for t in [int(x) for x in args.sensitivity.split(",") if x]:
    k2, n2, act2, pairs2, _, _ = analyse(t)
    top2 = sorted(((p, c) for p, c in pairs2.items() if c >= args.min_support), key=lambda x: (-x[1], x[0]))[:8]
    print(f"- <= {t} obszarów ({n2} commitów): " +
          "; ".join(f"{short(p[0])}+{short(p[1])} {c} ({c / min(act2[p[0]], act2[p[1]]):.0%})" for p, c in top2))

# ---------- czy pliki za parami nadal są w repo ----------
if args.check_head:
    def git(*a):
        return subprocess.run(["git", "-C", args.repo, *a], capture_output=True, text=True,
                              encoding="utf-8", errors="replace").stdout

    def stem_name(p):
        b = os.path.basename(p)
        for suf in (".module.css", ".css", ".tsx", ".ts", ".jsx", ".js", ".cs"):
            if b.endswith(suf):
                return b[: -len(suf)]
        return b

    head_tree = set(git("ls-tree", "-r", "--name-only", "HEAD").splitlines())
    by_stem = collections.defaultdict(list)
    for f in head_tree:
        by_stem[stem_name(f)].append(f)
    commit_files = collections.defaultdict(set)
    for p, hs in fc.items():
        for h in hs:
            commit_files[h].add(p)

    check = [p for p, *_ in ranked[:args.top]]
    for a in focus:
        prt = sorted(((q[1] if a == q[0] else q[0], c) for q, c in pairs.items() if a in q), key=lambda x: (-x[1], x[0]))
        for b, _ in prt[:3]:
            q = tuple(sorted((a, b)))
            if q not in check:
                check.append(q)

    print("\n## Czy pliki za parami nadal są w HEAD")
    print("| Para | Wspólne commity | Pliki w tych commitach | W HEAD | Usunięte | Commity tylko na usuniętych plikach | Stan |")
    print("|---|---|---|---|---|---|---|")
    gone_all = collections.Counter()
    for q in check:
        hs = pair_commits[q]
        files = {p for h in hs for p in commit_files[h] if fa[p] in q}
        gone = sorted(p for p in files if p not in head_tree)
        gone_all.update(gone)
        only_gone = sum(1 for h in hs if all(p not in head_tree for p in commit_files[h] if fa[p] in q))
        side_alive = [any(p in head_tree for p in files if fa[p] == a) for a in q]
        if not gone:
            state = "aktualna"
        elif not all(side_alive):
            state = "HISTORYCZNA (jedna strona nie istnieje)"
        elif only_gone * 2 >= len(hs):
            state = "w większości historyczna"
        else:
            state = "aktualna, część plików usunięta"
        print(f"| `{short(q[0])}` + `{short(q[1])}` | {len(hs)} | {len(files)} | {len(files) - len(gone)} | {len(gone)} | "
              f"{only_gone} | {state} |")

    print("\n### Usunięte pliki za tymi parami (commit usuwający; pliki o tej samej nazwie w HEAD)")
    for p, n in sorted(gone_all.items(), key=lambda kv: (-kv[1], kv[0])):
        dele = git("log", "-1", "--diff-filter=D", "--format=%cs %h %s", "--", p).strip() or "nie znaleziono"
        cands = [c for c in by_stem.get(stem_name(p), []) if c != p][:3]
        print(f"- {p} (w {n} parach) | usunięty: {dele[:80]} | ta sama nazwa w HEAD: {cands or 'brak'}")
