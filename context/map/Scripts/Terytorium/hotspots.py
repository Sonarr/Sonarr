"""Hotspoty z historii gita: ile commitów dotknęło każdego pliku i modułu, po odfiltrowaniu szumu
i po połączeniu starych ścieżek z nowymi (zmiany nazw / przenosiny).

Użycie (z katalogu głównego repo):
    python -I context/map/Scripts/Terytorium/hotspots.py [--repo .] [--since YYYY-MM-DD] [--out hotspots.json]

Wynik: JSON z rankingami (files, feat_*, modules_*) i surowymi danymi (all_file_commits, commit_meta),
które czytają report.py i query.py.

Zasady:
- okno czasu: --since liczone po dacie commita (wejście na gałąź), bez merge'y;
- pomijane commity: boty (BOT_AUTHORS) i ręcznie zweryfikowane masowe zmiany mechaniczne (MASS_COMMITS);
- pomijane pliki: NOISE_RULES (lockfile'y, wygenerowane, tłumaczenia, configi, CI, grafiki, dokumentacja...);
- zmiany nazw: mapa budowana ze WSZYSTKICH commitów okna (także pominiętych); para "ten sam folder +
  ten sam rdzeń nazwy" (Foo.js -> Foo.tsx, Foo.css -> Foo.module.css) wygrywa z parowaniem gita,
  które przy identycznych plikach w różnych folderach potrafi je pomylić;
- commity agentów AI: wykrywane po trailerach / stopkach (AI_MARKERS), liczone jako aktywność, raportowane osobno.
"""
import argparse
import collections
import datetime
import json
import os
import re
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True  # bez __pycache__ w folderze skryptów
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import maplib  # noqa: E402  (wspólne reguły szumu i obszarów)

parser = argparse.ArgumentParser()
parser.add_argument("--repo", default=".")
parser.add_argument("--since", default=(datetime.date.today() - datetime.timedelta(days=365)).isoformat())
parser.add_argument("--out", default=os.path.join(tempfile.gettempdir(), "hotspots.json"))
args = parser.parse_args()
REPO, SINCE, OUT = args.repo, args.since, args.out

BOT_AUTHORS = re.compile(r"weblate|\[bot\]|development@sonarr\.tv", re.I)
AI_MARKERS = re.compile(
    r"co-authored-by:[^\n]*(claude|copilot|cursor|codex|gemini|devin|openai|anthropic|aider|jules|chatgpt|gpt)"
    r"|generated (with|by) (claude|copilot|cursor|codex|ai)|🤖",
    re.I,
)
# Masowe zmiany mechaniczne, sprawdzone ręcznie (kandydaci z explore.sh, sekcja "mechanical candidates").
# Klucz: prefiks hasha.
MASS_COMMITS = {
    "dc984cf175": "Rename CSS modules to .module.css (mass rename)",
    "fe7d8e1218": "Enforce new lines around multi-line blocks (lint)",
    "b2413c1e09": "Replace PostCSS variables with custom properties (mechanical syntax swap)",
}

noise_kind = maplib.noise_kind
# "This reverts commit <sha>" (domyślna treść git revert) i odwołania do zgłoszeń ("Fixes #123", "Closes #45")
REVERT_RX = re.compile(r"This reverts commit ([0-9a-f]{7,40})", re.I)
ISSUE_RX = re.compile(r"(?:fix(?:es|ed)?|close[sd]?|resolve[sd]?)\s+#(\d+)", re.I)


def git(*a):
    return subprocess.run(["git", "-C", REPO, *a], capture_output=True, text=True,
                          encoding="utf-8", errors="replace", check=True).stdout


def mass_reason(full_hash):
    for prefix, reason in MASS_COMMITS.items():
        if full_hash.startswith(prefix):
            return reason
    return None


# ---------- wczytanie historii ----------
SEP = "\x1e"
raw = git("log", f"--since={SINCE}", "--no-merges", "-M", "--reverse", "--name-status",
          f"--format={SEP}%H%x09%an%x09%ae%x09%cI%x09%aI%x09%s%x1f%B%x1f")
commits = []
for chunk in raw.split(SEP)[1:]:
    head, body, files_part = chunk.split("\x1f", 2)
    full, an, ae, cd, ad, subj = head.split("\t", 5)
    changes = []
    for line in files_part.strip("\n").splitlines():
        if not line.strip():
            continue
        parts = line.split("\t")
        st = parts[0]
        if st.startswith(("R", "C")):
            changes.append((st[0], parts[1], parts[2]))
        else:
            changes.append((st[0], None, parts[1]))
    commits.append(dict(full=full, h=full[:10], an=an, ae=ae, date=cd, adate=ad, subj=subj, body=body, changes=changes))

# ---------- mapa zmian nazw (ze wszystkich commitów okna) ----------
rename = {}


stem = maplib.stem


pair_renames = 0
bogus_git_pairs = 0
for c in commits:
    sources = [old for st, old, new in c["changes"] if st == "R"] + [n for st, _, n in c["changes"] if st == "D"]
    targets = [new for st, old, new in c["changes"] if st == "R"] + [n for st, _, n in c["changes"] if st == "A"]
    by_stem = {}
    for t in targets:
        by_stem.setdefault(stem(t), t)
    used_src, used_tgt = set(), set()
    # 1) ten sam folder + ten sam rdzeń nazwy
    for s_ in sources:
        t = by_stem.get(stem(s_))
        if t and t != s_ and t not in used_tgt:
            rename[s_] = t
            used_src.add(s_)
            used_tgt.add(t)
            pair_renames += 1
    # 2) parowanie gita dla reszty, o ile nie koliduje z parą z kroku 1
    for st, old, new in c["changes"]:
        if st == "R" and old not in used_src:
            if new in used_tgt:
                bogus_git_pairs += 1
                continue
            rename[old] = new
            used_src.add(old)
            used_tgt.add(new)


def final(p):
    return maplib.resolve(p, rename)


head_files = set(git("ls-files").splitlines())

# ---------- klasyfikacja commitów ----------
excluded = collections.Counter()
kept = []
for c in commits:
    if BOT_AUTHORS.search(c["an"] + " " + c["ae"]):
        excluded["bot: " + c["an"]] += 1
        continue
    reason = mass_reason(c["full"])
    if reason:
        excluded["mass: " + reason] += 1
        continue
    c["ai"] = bool(AI_MARKERS.search(c["body"]))
    kept.append(c)

noise_counter = collections.Counter()
noise_examples = collections.defaultdict(collections.Counter)
file_commits = collections.defaultdict(set)
file_ai = collections.defaultdict(set)
file_authors = collections.defaultdict(set)
noise_only_commits = 0
noise_file_commits = collections.defaultdict(set)  # pliki-szum: nie liczą się do obszarów, ale hubs.py ich szuka
noise_kind_of = {}
for c in kept:
    fs = set()
    for st, old, new in c["changes"]:
        p = final(new)
        k = noise_kind(p) or noise_kind(new)
        if k:
            noise_counter[k] += 1
            noise_examples[k][p] += 1
            noise_file_commits[p].add(c["h"])
            noise_kind_of[p] = k
            continue
        fs.add(p)
    if not fs:
        noise_only_commits += 1
    for p in fs:
        file_commits[p].add(c["h"])
        file_authors[p].add(c["an"])
        if c["ai"]:
            file_ai[p].add(c["h"])

meta = {c["h"]: c for c in kept}


# ---------- agregacja do folderów / modułów ----------
def module_of(p, depth_override=None):
    parts = p.split("/")
    if parts[0] == "frontend" and len(parts) > 2 and parts[1] == "src":
        depth = 3
    elif parts[0] == "src" and len(parts) > 2:
        depth = 3
    else:
        depth = 2
    if depth_override:
        depth = depth_override
    # plik leżący bezpośrednio w folderze -> ten folder
    return "/".join(parts[:min(depth, len(parts) - 1)]) or "(root)"


HEAD_DIRS = maplib.head_dirs_of(head_files)
MERGE_GROUPS = maplib.MERGE_GROUPS


def prod_of_test(p):
    return maplib.prod_of_test(p, HEAD_DIRS)


def feature_key(p, fe_depth=4, be_depth=3):
    return maplib.feature_key(p, HEAD_DIRS, fe_depth, be_depth)


def area_key(p):
    return maplib.area_key(p, HEAD_DIRS)


def agg(keyfn, with_tests=False):
    m_commits = collections.defaultdict(set)
    m_test_commits = collections.defaultdict(set)
    m_files = collections.defaultdict(set)
    m_authors = collections.defaultdict(set)
    for p, cs in file_commits.items():
        k = keyfn(p)
        m_commits[k] |= cs
        m_files[k].add(p)
        m_authors[k] |= file_authors[p]
        if with_tests and prod_of_test(p)[1]:
            m_test_commits[k] |= cs
    rows = []
    for k, cs in m_commits.items():
        row = dict(key=k, commits=len(cs), ai=sum(1 for h in cs if meta[h]["ai"]), files=len(m_files[k]),
                   authors=len(m_authors[k]), top_authors=collections.Counter(meta[h]["an"] for h in sorted(cs)).most_common(3),
                   subjects=[meta[h]["subj"] for h in sorted(cs, key=lambda h: (meta[h]["date"], h), reverse=True)])
        if with_tests:
            row["test_commits"] = len(m_test_commits[k])
        rows.append(row)
    rows.sort(key=lambda r: (-r["commits"], r["key"]))
    return rows


result = dict(
    since=SINCE,
    total_commits_window=len(commits),
    kept_commits=len(kept),
    ai_commits=sum(1 for c in kept if c["ai"]),
    noise_only_commits=noise_only_commits,
    excluded=excluded.most_common(),
    noise_files=noise_counter.most_common(),
    noise_top={k: v.most_common(5) for k, v in noise_examples.items()},
    renames_tracked=len(rename),
    pair_renames=pair_renames,
    bogus_git_pairs=bogus_git_pairs,
    first_kept=kept[0]["date"] if kept else None,
    last_kept=kept[-1]["date"] if kept else None,
    files=[dict(path=p, commits=len(cs), ai=len(file_ai[p]), authors=len(file_authors[p]), at_head=p in head_files,
                top_authors=collections.Counter(meta[h]["an"] for h in sorted(cs)).most_common(3),
                subjects=[meta[h]["subj"] for h in sorted(cs, key=lambda h: (meta[h]["date"], h), reverse=True)])
           for p, cs in sorted(file_commits.items(), key=lambda kv: (-len(kv[1]), kv[0]))[:60]],
    modules_d2=agg(lambda p: module_of(p, 2))[:20],
    modules_d3=agg(module_of)[:40],
    modules_d4=agg(lambda p: module_of(p, 4))[:50],
    feat_fe4_be3=agg(feature_key, with_tests=True)[:40],
    feat_fe3_be3=agg(lambda p: feature_key(p, 3, 3), with_tests=True)[:40],
    feat_fe4_be4=agg(lambda p: feature_key(p, 4, 4), with_tests=True)[:40],
    areas=agg(area_key, with_tests=True)[:60],
    merge_groups=MERGE_GROUPS,
    file_area={p: area_key(p) for p in sorted(file_commits)},
    file_is_test={p: prod_of_test(p)[1] for p in sorted(file_commits)},
    all_file_commits={p: sorted(cs) for p, cs in sorted(file_commits.items())},
    commit_meta={h: dict(an=c["an"], subj=c["subj"], date=c["date"][:10], adate=c["adate"][:10], ai=c["ai"],
                         full=c["full"], reverts=REVERT_RX.findall(c["body"]),
                         issues=sorted(set(ISSUE_RX.findall(c["body"] + " " + c["subj"]))))
                 for h, c in meta.items()},
    rename_map=rename,
    noise_file_commits={p: sorted(cs) for p, cs in sorted(noise_file_commits.items())},
    noise_kind_of=dict(sorted(noise_kind_of.items())),
    head_files=sorted(head_files),
)
with open(OUT, "w", encoding="utf-8") as f:
    json.dump(result, f, ensure_ascii=False, indent=1)
print(f"ok: {len(commits)} commitów w oknie, {len(kept)} po odfiltrowaniu botów i masowych zmian -> {OUT}")
