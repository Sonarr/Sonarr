"""Jak zmieniał się nacisk pracy: te same obszary co w rankingu rocznym, rozbite na kwartały
(albo miesiące, gdy okno jest krótsze niż 9 miesięcy), z etykietą trendu i kampaniami z opisów commitów.

Użycie:
    python -I context/map/Scripts/Terytorium/quarters.py <hotspots.json> [--by commit|author] [--top 10] [--period-top 5] [--files 10]

Okresy: kolejne 3-miesięczne odcinki liczone od początku okna (K1 = since .. since+3 mies.), a nie kwartały
kalendarzowe - dzięki temu wszystkie mają tę samą długość. --by commit (domyślnie) liczy datę wejścia na gałąź,
--by author datę napisania commita (commity napisane przed oknem trafiają do K1 i są raportowane osobno).

Etykiety liczone są z UDZIAŁU obszaru w commitach okresu (s = commity obszaru / aktywne commity okresu),
bo liczba commitów w okresach mocno się różni. E = średni udział w pierwszej połowie okna, L = w drugiej:
  wygasający - ostatni okres <= 0,5*E i L <= 0,6*E;
  rosnący    - L >= 1,5*E, a udział jest podwyższony już w przedostatnim okresie (>= 1,2*E, min. 2 commity)
               i nie spada w ostatnim o więcej niż 20%;
  sezonowy   - udział w okresie szczytu >= 2 x średnia pozostałych okresów (pojedynczy skok);
  stały      - wszystko inne (aktywność rozłożona w miarę równo).
Skok w OSTATNIM okresie oznaczany jest jako sezonowy z dopiskiem "(koniec okna)" - nie da się jeszcze
odróżnić, czy to fala, czy początek wzrostu. Obszary z mniej niż MIN_COMMITS commitami nie dostają etykiety.

Kampanie: rodziny tematów commitów (CAMPAIGNS). Dla okresu szczytu obszaru wypisywane są rodziny, które
pokrywają co najmniej 15% (i min. 3) commitów obszaru w tym okresie, wraz z przykładowymi tematami.
Jeden commit może należeć do kilku rodzin. Rodziny to regexy na tematach - nazwę kampanii nadaje człowiek
po przeczytaniu przykładów.
"""
import argparse
import collections
import datetime
import json
import re

CAMPAIGNS = [
    ("Migracja Redux -> react-query", re.compile(r"react-query|react query|redux|appstate|dispatch", re.I), None),
    ("API v5 (nowe endpointy)", re.compile(r"\bv5\b.*endpoints?|typedresults|v5 api|api v5", re.I), None),
    ("Redesign UI v5", re.compile(r"^v5 |redesign", re.I), None),
    ("Dostępność (a11y)", re.compile(r"screen reader|accessib|a11y|aria|landmark|skip link|keyboard|focus|descriptive names", re.I), "coopa11y"),
    ("Paczki wielosezonowe", re.compile(r"multi-season|season pack", re.I), None),
    ("Logowanie i bezpieczeństwo", re.compile(r"oidc|openid|authenticat|login|lockout|password|owasp|api key|constant time|secrets", re.I), None),
    ("Mobile / responsywność", re.compile(r"mobile|small screens?|touch|narrow|smaller|responsive|breakpoints?", re.I), None),
    ("Build i zależności", re.compile(r"^bump|^upgrade|\.net\b|vite|webpack|dependencies", re.I), None),
    ("Poprawki błędów i dopracowanie", re.compile(
        r"^(fixed?:?\s|fix\b)|styling|spacing|contrast|colou?rs?\b|alignment|icons?\b|layout|labels?\b|theme|tooltip|border|width|wrap",
        re.I), None),
]
MIN_COMMITS = 8

ap = argparse.ArgumentParser()
ap.add_argument("json")
ap.add_argument("--by", choices=["commit", "author"], default="commit")
ap.add_argument("--top", type=int, default=10, help="obszary z rocznego TOP N")
ap.add_argument("--period-top", type=int, default=5, help="dodatkowo obszary z TOP K każdego okresu")
ap.add_argument("--files", type=int, default=10)
args = ap.parse_args()

r = json.load(open(args.json, encoding="utf-8"))
meta, fc, fa = r["commit_meta"], r["all_file_commits"], r["file_area"]
DKEY = "date" if args.by == "commit" else "adate"
active = sorted({h for hs in fc.values() for h in hs}, key=lambda h: meta[h][DKEY])


# ---------- okresy ----------
def add_months(d, m):
    y, mo = divmod(d.month - 1 + m, 12)
    return datetime.date(d.year + y, mo + 1, min(d.day, 28))


start = datetime.date.fromisoformat(r["since"])
end = max(datetime.date.fromisoformat(m["date"]) for m in meta.values()) + datetime.timedelta(days=1)
span_months = (end.year - start.year) * 12 + end.month - start.month - (1 if end.day < start.day else 0)
step = 3 if span_months >= 9 else 1
# n równych odcinków od początku okna; końcówka krótsza niż pół odcinka dołącza do ostatniego
n_periods = max(1, round(span_months / step))
bounds = [add_months(start, step * i) for i in range(n_periods)] + [end]
labels = [f"{'K' if step == 3 else 'M'}{i + 1}" for i in range(len(bounds) - 1)]
P = len(labels)
before_window = sum(1 for h in active if meta[h][DKEY] < r["since"])


def period_of(h):
    d = datetime.date.fromisoformat(meta[h][DKEY])
    for i in range(P):
        if d < bounds[i + 1]:
            return i
    return P - 1


per = {h: period_of(h) for h in active}
total = collections.Counter(per.values())


def campaigns_of(h):
    m = meta[h]
    return [name for name, rx, author in CAMPAIGNS if rx.search(m["subj"]) or (author and m["an"] == author)]


def classify(counts):
    n = sum(counts)
    if n < MIN_COMMITS:
        return "za mało danych", None
    s = [counts[i] / total[i] if total[i] else 0 for i in range(P)]
    half = P // 2
    E = sum(s[:half]) / half
    L = sum(s[half:]) / (P - half)
    peak = max(range(P), key=lambda i: s[i])
    others = [s[i] for i in range(P) if i != peak]
    mean_others = sum(others) / len(others)
    if E > 0 and s[-1] <= 0.5 * E and L <= 0.6 * E:
        return "wygasający", peak
    if L >= 1.5 * max(E, 1e-9) and counts[-2] >= 2 and s[-2] >= 1.2 * E and s[-1] >= s[-2] * 0.8:
        return "rosnący", peak
    if s[peak] >= 2 * max(mean_others, 1e-9):
        return ("sezonowy (koniec okna)" if peak == P - 1 else "sezonowy"), peak
    return "stały", peak


def metrics(counts):
    s = [counts[i] / total[i] if total[i] else 0 for i in range(P)]
    half = P // 2
    E = sum(s[:half]) / half
    L = sum(s[half:]) / (P - half)
    peak = max(range(P), key=lambda i: s[i])
    rest = sum(s[i] for i in range(P) if i != peak) / (P - 1)
    return f"L/E={L / E if E else float('inf'):.2f} szczyt/reszta={s[peak] / rest if rest else float('inf'):.2f}"


def months_line(hs):
    c = collections.Counter(meta[h][DKEY][:7] for h in hs)
    return " ".join(f"{k[2:]}:{v}" for k, v in sorted(c.items()))


def campaign_report(hs_peak, indent="     "):
    fam = collections.Counter(f for h in hs_peak for f in campaigns_of(h))
    out = []
    for name, cnt in fam.most_common():
        if cnt >= max(3, 0.15 * len(hs_peak)):
            ex = [meta[h]["subj"][:70] for h in hs_peak if name in campaigns_of(h)][:3]
            out.append(f"{indent}kampania: {name} - {cnt}/{len(hs_peak)} commitów, np. {ex}")
    if not out:
        out.append(f"{indent}kampania: brak wspólnego wątku w tematach commitów")
    auth = collections.Counter(meta[h]["an"] for h in hs_peak).most_common(3)
    out.append(f"{indent}autorzy w szczycie: {auth}")
    return out


# ---------- nagłówek ----------
print(f"# Okresy ({'kwartały' if step == 3 else 'miesiące'}, data {'commita' if args.by == 'commit' else 'autora'})")
for i in range(P):
    hs = [h for h in active if per[h] == i]
    auth = collections.Counter(meta[h]["an"] for h in hs).most_common(4)
    fam = collections.Counter(f for h in hs for f in campaigns_of(h)).most_common(5)
    print(f"{labels[i]}: {bounds[i]} .. {bounds[i + 1] - datetime.timedelta(days=1)} | aktywne commity: {total[i]}")
    print(f"    autorzy: {auth}")
    print(f"    rodziny tematów: {fam}")
if before_window:
    print(f"(commity napisane przed początkiem okna, wliczone do {labels[0]}: {before_window})")
print("miesiące:", months_line(active))

print()
print("# Kampanie (rodziny tematów) w okresach: commity (udział w okresie)")
print("| Kampania | " + " | ".join(labels) + " |")
print("|---|" + "---|" * P)
for name, _, _ in CAMPAIGNS:
    cnt = [sum(1 for h in active if per[h] == i and name in campaigns_of(h)) for i in range(P)]
    print(f"| {name} | " + " | ".join(f"{c} ({c / total[i]:.0%})" if total[i] else "0" for i, c in enumerate(cnt)) + " |")

# ---------- obszary ----------
area_hs = collections.defaultdict(set)
for p, hs in fc.items():
    area_hs[fa[p]] |= set(hs)
annual = sorted(area_hs, key=lambda a: -len(area_hs[a]))
chosen = list(annual[:args.top])
for i in range(P):
    ranked = sorted(area_hs, key=lambda a: -sum(1 for h in area_hs[a] if per[h] == i))
    for a in ranked[:args.period_top]:
        if a not in chosen:
            chosen.append(a)

print("\n# Obszary: commity w okresach (udział w commitach okresu)")
print("| Obszar | Razem | " + " | ".join(labels) + " | Szczyt | Etykieta |")
print("|---|---|" + "---|" * P + "---|---|")
details = []
for a in chosen:
    hs = area_hs[a]
    counts = [sum(1 for h in hs if per[h] == i) for i in range(P)]
    label, peak = classify(counts)
    cells = [f"{counts[i]} ({counts[i] / total[i]:.0%})" if total[i] else "0" for i in range(P)]
    in_top = "" if a in annual[:args.top] else " *"
    print(f"| `{a}`{in_top} | {len(hs)} | " + " | ".join(cells) + f" | {labels[peak] if peak is not None else '-'} | {label} |")
    details.append((a, hs, peak, label))

print("\n(* = spoza rocznego TOP, ale w TOP okresu)")
print("\n# Szczegóły obszarów: miesiące i kampanie w okresie szczytu")
for a, hs, peak, label in details:
    counts = [sum(1 for h in hs if per[h] == i) for i in range(P)]
    print(f"- {a} [{label}; {metrics(counts)}]  miesiące: {months_line(hs)}")
    if peak is not None:
        for line in campaign_report([h for h in hs if per[h] == peak]):
            print(line)

# ---------- pliki ----------
print(f"\n# Pliki z rocznego TOP {args.files}")
print("| Plik | Razem | " + " | ".join(labels) + " | Etykieta | Miesiące |")
print("|---|---|" + "---|" * P + "---|---|")
for f in r["files"][:args.files + 1]:
    hs = set(fc[f["path"]])
    counts = [sum(1 for h in hs if per[h] == i) for i in range(P)]
    label, _ = classify(counts)
    mark = "" if f["at_head"] else " ✝"
    print(f"| `{f['path']}`{mark} | {len(hs)} | " + " | ".join(map(str, counts)) + f" | {label} | {months_line(hs)} |")
