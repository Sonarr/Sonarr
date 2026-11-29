"""Ważny czy psujący się? Udział poprawek i revertów w najaktywniejszych obszarach, z kontekstem z GitHuba.

Użycie:
    python -I context/map/Scripts/Terytorium/fixes.py <hotspots.json> [--top 5] [--repo .] [--gh <katalog z github_fetch.sh>]

Na commitach (te same, co w rankingu rocznym):
- poprawka = temat z "fix/fixed/fixes/fixing/hotfix/bugfix"; dzielona na "Fixed:" (prefiks z changelogu
  Sonarra = błąd widoczny dla użytkownika) i pozostałe "Fix ..." (poprawki wewnętrzne, często świeżego kodu);
- revert = temat "Revert ..." albo treść "This reverts commit <sha>". Revert przypisywany jest do JEDNEGO
  obszaru: głównego obszaru commita, który cofa (najwięcej plików), a nie do wszystkich ruszonych obszarów;
- tagi do czytania tematów: [świeże] poprawka pliku, który niepoprawkowy commit zmienił w ciągu FRESH_DAYS dni
  (stabilizacja nowej zmiany), [kosmetyka] wygląd UI, [#zgł.] odwołanie do zgłoszenia, [poboczny] obszar nie jest
  głównym obszarem commita.
Z GitHuba (opcjonalnie, dane z github_fetch.sh):
- PR-y zamknięte bez merge'a vs zmergowane, przypisane do obszarów po plikach (te same reguły co commity);
- otwarte zgłoszenia błędów (etykieta bug/suboptimal albo needs-triage z formularzem błędu), przypisane do obszarów
  po etykietach i słowach w tytule (ISSUE_HINTS) - heurystyka, wynik trzeba przeczytać.
"""
import argparse
import collections
import datetime
import json
import os
import re
import subprocess
import sys

sys.dont_write_bytecode = True  # bez __pycache__ w folderze skryptów
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import maplib  # noqa: E402

FIX_RX = re.compile(r"\b(fix(e[sd])?|fixing|hotfix(es)?|bugfix(es)?)\b", re.I)
HOTFIX_RX = re.compile(r"\bhotfix", re.I)
REVERT_SUBJ_RX = re.compile(r"^revert\b", re.I)
COSMETIC_RX = re.compile(
    r"styl(e|ing)|spacing|align|colou?rs?\b|icons?\b|width|height|overlap|wrap|border|scroll|tooltip|layout|position|"
    r"padding|margin|contrast|font|overflow|truncat|z-index|hover|outline|small screens?|mobile|sticky|popover|dropdown",
    re.I)
# Poprawki opisane bez słowa "fix" (czułość klasyfikacji; nie wliczane do udziału poprawek)
HIDDEN_FIX_RX = re.compile(r"^(don't|do not|prevent|avoid|correct(ly)?|ensure|handle|restore|repair|resolve)\b", re.I)
FRESH_DAYS = 21
BOT_LOGINS = {"ServarrAdmin", "SonarrBot", "dependabot", "github-actions"}
BUG_LABELS = {"bug", "suboptimal", "external-bug", "mono-bug"}
ISSUE_HINTS = {
    "src/NzbDrone.Core/Parser": (
        {"parsing"},
        re.compile(r"pars(e|ed|es|ing|er)\b|not matched|isn't matched|match(ed)? to the series|season pack|"
                   r"multi-season|digit numbers|absolute (episode|number)", re.I)),
    "src/NzbDrone.Core/Download": (
        {"download-client"},
        re.compile(r"download client|usenet client|torrent|\bnzb|blocklist|download attempts|import the same file|"
                   r"\bqueue\b|qbit|sabnzbd|nzbget|transmission|deluge", re.I)),
    "frontend/src/Series/Index": (
        set(), re.compile(r"series (list|index|overview|posters?|table)|library (view|page)|poster|mass edit|"
                          r"bulk edit|series editor", re.I)),
    "frontend/src/Components/Page": (
        set(), re.compile(r"\bheader\b|sidebar|navigation|search bar|global search|\bmenu\b", re.I)),
    "frontend/src/Components/Form": (
        set(), re.compile(r"\b(input|dropdown|select box|form field|checkbox|toggle)\b", re.I)),
}

ap = argparse.ArgumentParser()
ap.add_argument("json")
ap.add_argument("--top", type=int, default=5)
ap.add_argument("--repo", default=".")
ap.add_argument("--gh", default=None)
args = ap.parse_args()

r = json.load(open(args.json, encoding="utf-8"))
meta, fc, fa = r["commit_meta"], r["all_file_commits"], r["file_area"]
rename = r["rename_map"]
head_dirs = maplib.head_dirs_of(r["head_files"])

commit_files = collections.defaultdict(set)
for p, hs in fc.items():
    for h in hs:
        commit_files[h].add(p)
active = sorted(commit_files, key=lambda h: (meta[h]["date"], h))


def areas_of_files(files):
    return collections.Counter(fa.get(p) or maplib.area_key(p, head_dirs) for p in files)


def primary_area(files):
    c = areas_of_files(files)
    return sorted(c.items(), key=lambda kv: (-kv[1], kv[0]))[0][0] if c else None


def is_revert(h):
    return bool(REVERT_SUBJ_RX.search(meta[h]["subj"]) or meta[h]["reverts"])


def is_fix(h):
    return bool(FIX_RX.search(meta[h]["subj"])) and not is_revert(h)


def date(h):
    return datetime.date.fromisoformat(meta[h]["date"])


# ---------- reverty: przypisanie do jednego obszaru ----------
def git(*a):
    return subprocess.run(["git", "-C", args.repo, *a], capture_output=True, text=True, encoding="utf-8",
                          errors="replace").stdout


full_to_short = {m["full"]: h for h, m in meta.items()}
revert_area = {}
for h in active:
    if not is_revert(h):
        continue
    target_area = None
    for sha in meta[h]["reverts"]:
        short = next((s for f, s in full_to_short.items() if f.startswith(sha)), None)
        if short:
            target_area = primary_area(commit_files[short])
        else:  # cofnięty commit spoza okna albo pominięty - pliki z gita
            files = [maplib.resolve(p, rename) for p in git("show", "--format=", "--name-only", sha).split()]
            target_area = primary_area([p for p in files if not maplib.noise_kind(p)])
    revert_area[h] = target_area or primary_area(commit_files[h])

# ---------- obszary ----------
area_hs = collections.defaultdict(set)
for p, hs in fc.items():
    area_hs[fa[p]] |= set(hs)
top = [row["key"] for row in r["areas"][:args.top]]

n_all = len(active)
fix_all = [h for h in active if is_fix(h)]
print(f"# Poprawki i reverty (okno od {r['since']}, {n_all} aktywnych commitów)")
print(f"Bazowo w całym projekcie: poprawki {len(fix_all)} ({len(fix_all) / n_all:.0%}), "
      f"w tym 'Fixed:' {sum(1 for h in fix_all if meta[h]['subj'].lower().startswith('fixed:'))}; "
      f"reverty {sum(1 for h in active if is_revert(h))}; hotfixy {sum(1 for h in active if HOTFIX_RX.search(meta[h]['subj']))}")
all_time = git("log", "--no-merges", "-i", "--grep=^Revert", "--grep=This reverts commit", "--format=%cs").split()
print(f"Reverty w całej historii repo: {len(all_time)}" + (f" (ostatni: {max(all_time)})" if all_time else ""))
print()

print("| Obszar | Commity | Poprawki | 'Fixed:' (dla użytkownika) | 'Fix' (wewnętrzne) | Reverty | "
      "[świeże] | [kosmetyka] | [#zgł.] | Obszar główny poprawki | Możliwe ukryte poprawki |")
print("|---|---|---|---|---|---|---|---|---|---|---|")
details = {}
for a in top:
    hs = sorted(area_hs[a], key=lambda h: (meta[h]["date"], h))
    fixes = [h for h in hs if is_fix(h)]
    fixed_user = [h for h in fixes if meta[h]["subj"].lower().startswith("fixed:")]
    reverts = [h for h, ra in revert_area.items() if ra == a]
    rows = []
    fresh = cosm = linked = primary = 0
    for h in fixes:
        files_a = [p for p in commit_files[h] if fa[p] == a]
        tags = []
        recent = None
        for p in files_a:
            prior = [x for x in fc[p] if x != h and not is_fix(x) and 0 <= (date(h) - date(x)).days <= FRESH_DAYS
                     and (meta[x]["date"], x) < (meta[h]["date"], h)]
            if prior:
                recent = max(prior, key=lambda x: (meta[x]["date"], x))
                break
        if recent:
            tags.append("świeże")
            fresh += 1
        if COSMETIC_RX.search(meta[h]["subj"]):
            tags.append("kosmetyka")
            cosm += 1
        if meta[h]["issues"]:
            tags.append("#" + ",#".join(meta[h]["issues"]))
            linked += 1
        if primary_area(commit_files[h]) == a:
            primary += 1
        else:
            tags.append("poboczny")
        rows.append((h, tags, recent))
    hidden = [h for h in hs if not is_fix(h) and not is_revert(h) and HIDDEN_FIX_RX.search(meta[h]["subj"])]
    details[a] = (hs, fixes, rows, hidden)
    n = len(hs)
    print(f"| `{a}` | {n} | {len(fixes)} ({len(fixes) / n:.0%}) | {len(fixed_user)} | {len(fixes) - len(fixed_user)} | "
          f"{len(reverts)} | {fresh} | {cosm} | {linked} | {primary} | {len(hidden)} |")

print("\n# Tematy poprawek (do przeczytania)")
for a in top:
    hs, fixes, rows, hidden = details[a]
    print(f"\n## {a} - {len(fixes)} poprawek")
    for h, tags, recent in rows:
        t = f" [{', '.join(tags)}]" if tags else ""
        after = f"  <- po: {meta[recent]['date']} {meta[recent]['subj'][:55]}" if recent else ""
        print(f"- {meta[h]['date']} {meta[h]['an'][:12]:12} | {meta[h]['subj'][:88]}{t}{after}")
    if hidden:
        print("  możliwe ukryte poprawki:", [meta[h]["subj"][:60] for h in hidden])
    sub = collections.Counter()
    for h in fixes:
        sub.update({maplib.feature_key(p, head_dirs, fe_depth=5, be_depth=4) for p in commit_files[h] if fa[p] == a})
    print("  poprawki wg podfolderów:", [(k.replace(a, "") or "(bezpośrednio)", c) for k, c in sub.most_common(6)])
    repeat = collections.Counter(p for h in fixes for p in commit_files[h] if fa[p] == a)
    rep = [(p, c) for p, c in repeat.most_common() if c >= 3]
    if rep:
        print("  pliki poprawiane >= 3 razy:", [(p.split('/')[-1], c) for p, c in rep])

# ---------- GitHub ----------
if args.gh:
    def load(name):
        return json.load(open(os.path.join(args.gh, name), encoding="utf-8"))

    def pr_areas(pr):
        files = [maplib.resolve(f["path"], rename) for f in pr["files"]]
        return set(areas_of_files([p for p in files if not maplib.noise_kind(p)]))

    def pr_primary(pr):
        files = [maplib.resolve(f["path"], rename) for f in pr["files"]]
        return primary_area([p for p in files if not maplib.noise_kind(p)])

    def human(pr):
        au = pr.get("author") or {}
        return not au.get("is_bot") and au.get("login") not in BOT_LOGINS

    unmerged = [p for p in load("prs_closed_unmerged.json") if human(p)]
    merged = [p for p in load("prs_merged.json") if human(p)]
    print(f"\n# PR-y (bez botów): zamknięte bez merge'a {len(unmerged)}, zmergowane {len(merged)} "
          f"(odrzucane bazowo: {len(unmerged) / (len(unmerged) + len(merged)):.0%})")
    print("| Obszar | Zmergowane | Zamknięte bez merge'a | Odsetek odrzuconych | Odrzucone, gdzie to główny obszar PR-a | "
          "w tym z etykietą autopilot | w tym poprawki |")
    print("|---|---|---|---|---|---|---|")
    un_by_area = collections.defaultdict(list)
    for a in top:
        m = sum(1 for p in merged if a in pr_areas(p))
        u = [p for p in unmerged if a in pr_areas(p)]
        un_by_area[a] = u
        ap_ = sum(1 for p in u if any(lb["name"] == "autopilot" for lb in p["labels"]))
        fx = sum(1 for p in u if FIX_RX.search(p["title"]))
        share = f"{len(u) / (len(u) + m):.0%}" if (u or m) else "-"
        own = sum(1 for p in u if pr_primary(p) == a)
        print(f"| `{a}` | {m} | {len(u)} | {share} | {own} | {ap_} | {fx} |")
    for a in top:
        if un_by_area[a]:
            print(f"\n## PR-y zamknięte bez merge'a: {a}")
            for p in sorted(un_by_area[a], key=lambda p: p["closedAt"]):
                lbl = ",".join(lb["name"] for lb in p["labels"])
                main = "główny" if pr_primary(p) == a else f"główny: {pr_primary(p)}"
                print(f"- #{p['number']} {p['closedAt'][:10]} {p['author']['login'][:14]:14} | {p['title'][:80]}"
                      f"{' [' + lbl + ']' if lbl else ''} (pliki: {len(p['files'])}; {main})")

    issues = load("issues_open.json")

    def bugish(i):
        labels = {lb["name"] for lb in i["labels"]}
        body = i.get("body") or ""
        return bool(labels & BUG_LABELS) or ("needs-triage" in labels and "Current Behavior" in body)

    bugs = [i for i in issues if bugish(i)]
    print(f"\n# Otwarte zgłoszenia błędów: {len(bugs)} z {len(issues)} otwartych "
          f"(utworzone w oknie: {sum(1 for i in bugs if i['createdAt'] >= r['since'])})")
    assigned = set()
    for a in top:
        labels_hint, rx = ISSUE_HINTS.get(a, (set(), None))
        hit = [i for i in bugs if ({lb["name"] for lb in i["labels"]} & labels_hint) or (rx and rx.search(i["title"]))]
        assigned |= {i["number"] for i in hit}
        print(f"\n## {a}: {len(hit)}")
        for i in sorted(hit, key=lambda i: i["createdAt"]):
            print(f"- #{i['number']} {i['createdAt'][:10]} [{','.join(lb['name'] for lb in i['labels'])}] {i['title'][:90]}")
    rest = [i for i in bugs if i["number"] not in assigned]
    print(f"\n## Poza tymi obszarami: {len(rest)}")
    for i in sorted(rest, key=lambda i: i["createdAt"]):
        print(f"- #{i['number']} {i['createdAt'][:10]} [{','.join(lb['name'] for lb in i['labels'])}] {i['title'][:90]}")
