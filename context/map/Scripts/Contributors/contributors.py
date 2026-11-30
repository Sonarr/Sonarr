"""Linia wsparcia: kto pracował przy 5 obszarach do kontaktu z kontrybutorami (okno mapy, 12 miesięcy).

Źródła:
- historia gita: autorzy i współautorzy (trailer Co-authored-by) commitów dotykających obszaru;
- PR-y upstreamu z GitHuba (tylko odczyt): autorzy, recenzje, PR-y zamknięte bez merge'a.

Filtry:
- boty i automatyzacje (Weblate, dependabot, „Automated API Docs update”, konta ServarrAdmin/SonarrBot);
- commity, których AUTOREM jest agent AI (Claude, Codex, Copilot, ...). Commit z człowiekiem jako autorem
  i agentem jako współautorem zostaje, bo to człowiek prowadził zmianę (liczony osobno: agent_coauthored);
- masowe zmiany mechaniczne (te same hashe co w Scripts/Terytorium/hotspots.py);
- commity tylko z forka (upstream/develop..develop), czyli lokalna praca nad mapą;
- pliki-szum: *.css.d.ts, tłumaczenia, lockfile'y.

Tożsamość: jedna osoba = wspólny e-mail albo ta sama nazwa (union-find). Login GitHuba przypisany do osoby
przez PR-y, których tytuł albo numer pasuje do commitów, a w ostateczności przez nazwę. Adresy e-mail
nie trafiają na wyjście.

Użycie (z katalogu głównego repo, gh tylko do odczytu):
  bash context/map/Scripts/Contributors/github_fetch.sh <gh> Sonarr/Sonarr 2025-11-28
  python -I context/map/Scripts/Contributors/contributors.py --since 2025-11-28 --gh <gh> [--json out.json]
"""
import argparse
import collections
import datetime
import json
import os
import re
import subprocess

BOT_RX = re.compile(r"weblate|\[bot\]|development@sonarr\.tv|github-actions|^servarradmin$|^sonarrbot$", re.I)
AGENT_RX = re.compile(r"\b(claude|copilot|codex|chatgpt|openai|anthropic|devin-ai|cursor[- ]?agent|gemini|aider|jules)\b", re.I)
COAUTHOR_RX = re.compile(r"^co-authored-by:\s*(.+?)\s*<([^>]*)>", re.I | re.M)
MASS_COMMITS = ("dc984cf175", "fe7d8e1218", "b2413c1e09")
NOISE_RX = re.compile(r"(\.css\.d\.ts$|/Localization/Core/[^/]+\.json$|(^|/)(yarn\.lock|package-lock\.json)$)", re.I)

FIX_RX = re.compile(r"^(fixed|fix|fixes)\b", re.I)
NEW_RX = re.compile(r"^new\b", re.I)
TEST_RX = re.compile(r"^src/[^/]+\.Test/|\.test\.(ts|tsx|js)$", re.I)
SEASON_PACK_RX = re.compile(r"season pack|multi-?season|multiple seasons|seasons? packs?", re.I)

MIGRATION_DIR = "src/NzbDrone.Core/Datastore/Migration"
DOMAIN_IN_MIGRATION_RX = re.compile(
    r"Parser\.Parser|LanguageParser|QualityParser|VideoFileInfoReader|FileExtensions|SeriesTitleNormalizer")


def domain_migrations():
    """Numery migracji, które dziś odwołują się do kodu domeny (grep po treści plików w HEAD)."""
    nums = set()
    for name in os.listdir(MIGRATION_DIR):
        p = os.path.join(MIGRATION_DIR, name)
        m = re.match(r"(\d{3})_", name)
        if m and name.endswith(".cs"):
            with open(p, encoding="utf-8", errors="replace") as fh:
                if DOMAIN_IN_MIGRATION_RX.search(fh.read()):
                    nums.add(m.group(1))
    return nums


def build_areas():
    core = r"^src/NzbDrone\.Core(\.Test)?/"
    dm = "|".join(sorted(domain_migrations()))
    return [
        {
            "key": "A1",
            "label": "Pętla monitora pobrań i śledzenie pobrań (TrackedDownloads + Pending)",
            "paths": [
                (core + r"Download/TrackedDownloads/", "śledzenie i monitor (TrackedDownloads)"),
                (core + r"Download/Pending/", "kolejka oczekujących (Pending)"),
                (core + r"Download/CompletedDownloadService", "zakończone pobranie → import"),
                (core + r"Download/(FailedDownloadService|RedownloadFailedDownloadService)", "nieudane pobranie i ponawianie"),
                (core + r"Download/DownloadProcessingService", "przetwarzanie (DownloadProcessingService)"),
                (core + r"Housekeeping/Housekeepers/\w*PendingRelease", "housekeeping PendingReleases"),
            ],
            "include_msg": [],
            "tags": [],
        },
        {
            "key": "A2",
            "label": "Kontrakt błędów IHttpClient, proxy klientów pobierania, OIDC",
            "paths": [
                (r"^src/NzbDrone\.Common(\.Test)?/Http/Dispatchers/", "dyspozytor (ManagedHttpDispatcher)"),
                (r"^src/NzbDrone\.Common(\.Test)?/Http/", "fasada IHttpClient (Common/Http)"),
                (r"^src/NzbDrone\.Core/Download/Clients/([^/]+)/", "klient {1}"),
                (r"^src/NzbDrone\.Core\.Test/Download/DownloadClientTests/([^/]+?)Tests/", "klient {1}"),
                (core + r"Download/(TorrentClientBase|UsenetClientBase|DownloadClientBase)", "klasy bazowe klientów"),
                (r"^src/Sonarr\.Http/Authentication/", "uwierzytelnianie i OIDC (Sonarr.Http)"),
            ],
            "include_msg": [],
            "tags": [],
        },
        {
            "key": "A3",
            "label": "Paczki wielosezonowe na styku Parser → Download → MediaFiles",
            "paths": [
                (core + r"MediaFiles/EpisodeImport/Manual/", "import ręczny (ManualImportService)"),
                (core + r"MediaFiles/EpisodeImport/Specifications/", "specyfikacje importu"),
                (core + r"MediaFiles/EpisodeImport/Aggregation/", "agregacja metadanych importu"),
                (core + r"MediaFiles/(EpisodeImport/|DownloadedEpisodesImportService)", "potok importu"),
                (r"^src/NzbDrone\.Core/Parser/Model/", "Parser.Model (model łańcucha)"),
                (r"^src/NzbDrone\.Core(/Parser/ParsingService|\.Test/ParserTests/ParsingServiceTests/)", "dopasowanie do bazy (ParsingService)"),
                (r"^src/NzbDrone\.Core(/Parser/|\.Test/ParserTests/)(LanguageParser|QualityParser|Language|Quality)", "język i jakość w nazwach"),
                (r"^src/NzbDrone\.Core(/Parser/|\.Test/ParserTests/)", "parsowanie nazw release'ów"),
            ],
            # commity o paczkach wielosezonowych wchodzą do obszaru także spoza tych ścieżek (DecisionEngine, Download)
            "include_msg": [(SEASON_PACK_RX, r"^src/", "paczki wielosezonowe")],
            "tags": [(SEASON_PACK_RX, "paczki wielosezonowe")],
        },
        {
            "key": "A4",
            "label": "Migracje bazy wołające kod domeny",
            "paths": [
                (core + r"Datastore/Migration/Framework/", "framework migracji"),
                (core + rf"Datastore/Migration/({dm})_", "migracje wołające kod domeny"),
                (core + r"Datastore/Migration/", "nowe migracje schematu"),
            ],
            "include_msg": [],
            "tags": [],
        },
        {
            "key": "A5",
            "label": "Frontend v5: FormInput/componentMap, szkielet, ścieżki do API",
            "paths": [
                (r"^frontend/src/Components/Form/", "kontrolki formularzy (Components/Form)"),
                (r"^frontend/src/Components/(FileBrowser|Table)/", "FileBrowser i Table (splot)"),
                (r"^frontend/src/Components/SignalRListener", "SignalR (SignalRListener)"),
                (r"^frontend/src/(App/appStore|Utilities/requestAction|Utilities/createAjaxRequest|Utilities/Fetch/)", "ścieżki do API (Fetch, requestAction, appStore)"),
                (r"^frontend/src/(App/State/|Store/)", "wygaszanie Redux (Store, App/State)"),
                (r"^frontend/src/(Components/Page/|App/|Helpers/Hooks/useAppPage)", "szkielet (Page, App, useAppPage)"),
            ],
            "include_msg": [],
            "tags": [
                (re.compile(r"accessib|a11y|\baria\b|screen ?reader|keyboard|focus", re.I), "#dostępność"),
                (re.compile(r"mobile|responsive|touch|small screen", re.I), "#mobile"),
                (re.compile(r"redesign|theme|colou?r|spacing|padding|margin|align|style|layout|dark|light", re.I), "#wygląd"),
                (re.compile(r"typescript|react-query|redux|zustand|convert|migrat", re.I), "#migracja-TS/react-query"),
            ],
        },
    ]


def git(*a):
    return subprocess.run(["git", *a], capture_output=True, text=True, encoding="utf-8", check=True).stdout


class Identities:
    """Union-find: e-mail i nazwa jako węzły; osoba = składowa."""

    def __init__(self):
        self.parent = {}
        self.names = collections.defaultdict(collections.Counter)

    def find(self, x):
        self.parent.setdefault(x, x)
        while self.parent[x] != x:
            self.parent[x] = self.parent[self.parent[x]]
            x = self.parent[x]
        return x

    def union(self, a, b):
        ra, rb = self.find(a), self.find(b)
        if ra != rb:
            self.parent[rb] = ra

    def add(self, name, email):
        n = "n:" + name.strip().lower()
        if email:
            self.union(n, "e:" + email.strip().lower())
        else:
            self.find(n)
        return n

    def person(self, name, email=None):
        node = self.add(name, email)
        root = self.find(node)
        self.names[root][name.strip()] += 1
        return root

    def display(self, root):
        root = self.find(root)
        names = self.names.get(root)
        if not names:
            return root.split(":", 1)[1]
        best = max(names.items(), key=lambda kv: (" " in kv[0], kv[1]))[0]
        others = sorted(n for n in names if n != best)
        return best + (f" ({', '.join(others)})" if others else "")


def match_themes(area, files, message):
    themes = set()
    hit_files = []
    for f in files:
        for rx, theme in area["paths"]:
            m = re.search(rx, f)
            if m:
                if "{1}" in theme:
                    g = [x for x in m.groups() if x and not x.startswith(".")]
                    theme = theme.replace("{1}", g[-1] if g else "?")
                themes.add(theme)
                hit_files.append(f)
                break
    for rx, scope, theme in area["include_msg"]:
        if rx.search(message) and any(re.search(scope, f) for f in files):
            themes.add(theme)
            hit_files.extend(f for f in files if re.search(scope, f))
    if not themes:
        return None, []
    for rx, tag in area["tags"]:
        if rx.search(message):
            themes.add(tag)
    return themes, hit_files


def canon_theme(t, seen):
    """Klienci pobierania: RTorrent/rTorrent i podobne -> jedna nazwa (pierwsza napotkana)."""
    if t.startswith("klient "):
        k = t.lower()
        return seen.setdefault(k, t)
    return t


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--since", default="2025-11-28")
    ap.add_argument("--gh", required=True)
    ap.add_argument("--json")
    ap.add_argument("--ref", default="develop")
    args = ap.parse_args()

    areas = build_areas()
    ids = Identities()
    fork_only = set(git("rev-list", "upstream/develop.." + args.ref).split())

    # %cd: data commita na develop, tak jak okno mapy terytorium (rebase zostawia starszą datę autora)
    fmt = "%x1e%H%x1f%an%x1f%ae%x1f%cn%x1f%cd%x1f%s%x1f%b%x1f"
    raw = git("log", args.ref, f"--since={args.since}", "--no-merges", "--date=short", f"--format={fmt}", "--name-only")
    excluded = collections.Counter()
    agent_authors = collections.Counter()
    commits = []
    for rec in raw.split("\x1e")[1:]:
        parts = rec.split("\x1f")
        h, an, ae, cn, ad, subj, body = parts[:7]
        files = [f.strip() for f in parts[7].splitlines() if f.strip() and not NOISE_RX.search(f.strip())]
        if h in fork_only:
            excluded["fork (lokalna praca nad mapą)"] += 1
            continue
        if BOT_RX.search(an) or BOT_RX.search(ae):
            excluded["bot: " + an] += 1
            continue
        if AGENT_RX.search(an) or AGENT_RX.search(ae):
            excluded["agent jako autor"] += 1
            agent_authors[an] += 1
            continue
        if h.startswith(MASS_COMMITS):
            excluded["masowa zmiana mechaniczna"] += 1
            continue
        coauthors, agent_co = [], False
        for cname, cmail in COAUTHOR_RX.findall(body):
            if AGENT_RX.search(cname) or AGENT_RX.search(cmail):
                agent_co = True
            elif not BOT_RX.search(cname + " " + cmail):
                coauthors.append(ids.person(cname, cmail))
        commits.append({
            "h": h, "author": ids.person(an, ae), "date": ad, "subj": subj, "msg": subj + "\n" + body,
            "files": files, "coauthors": coauthors, "agent_co": agent_co,
            "kind": "fix" if FIX_RX.search(subj) else "new" if NEW_RX.search(subj) else "other",
        })

    # --- GitHub: login -> osoba
    def load(name):
        p = os.path.join(args.gh, name)
        with open(p, encoding="utf-8") as fh:
            return json.load(fh)

    merged, unmerged = load("prs_merged.json"), load("prs_unmerged.json")
    by_subject = collections.defaultdict(list)
    for c in commits:
        by_subject[c["subj"].strip().lower()].append(c)
    bot_logins = {(p.get("author") or {}).get("login") for p in merged + unmerged if (p.get("author") or {}).get("is_bot")}
    person_by_norm = {}
    for root, names in ids.names.items():
        for n in names:
            person_by_norm[re.sub(r"[^a-z0-9]", "", n.lower())] = ids.find(root)
    # Kolejność: 1) tytuł PR-a = temat commita, 2) login = nazwa autora, 3) commity z dnia merge'a (±1) z tymi
    # samymi plikami, ale tylko autorów, którzy nie mają jeszcze loginu (osoba mergująca nie przejmuje cudzych PR-ów).
    login_map = {}
    votes = collections.defaultdict(collections.Counter)
    for pr in merged:
        login = (pr.get("author") or {}).get("login") or ""
        for c in by_subject.get(pr["title"].strip().lower(), []):
            votes[login][ids.find(c["author"])] += 1
    for login, v in votes.items():
        login_map[login] = v.most_common(1)[0][0]
    for pr in merged + unmerged:
        login = (pr.get("author") or {}).get("login") or ""
        norm = re.sub(r"[^a-z0-9]", "", login.lower())
        if login and login not in login_map and norm in person_by_norm:
            login_map[login] = person_by_norm[norm]
    taken = set(login_map.values())
    fallback = collections.defaultdict(collections.Counter)
    for pr in merged:
        login = (pr.get("author") or {}).get("login") or ""
        if login in login_map or not pr.get("mergedAt"):
            continue
        day = datetime.date.fromisoformat(pr["mergedAt"][:10])
        pr_files = {f["path"] for f in pr.get("files") or []}
        for c in commits:
            who = ids.find(c["author"])
            if who not in taken and c["files"] and abs((datetime.date.fromisoformat(c["date"]) - day).days) <= 1 \
                    and len(pr_files & set(c["files"])) >= 0.5 * len(c["files"]):
                fallback[login][who] += 1
    for login, v in fallback.items():
        login_map[login] = v.most_common(1)[0][0]

    def login_person(login):
        if not login or login in bot_logins or BOT_RX.search(login) or AGENT_RX.search(login):
            return None
        return ids.find(login_map[login]) if login in login_map else "gh:" + login

    def name_of(pid):
        return pid[3:] + " (tylko GitHub)" if pid.startswith("gh:") else ids.display(pid)

    # --- skład zespołu w całym oknie
    total = collections.Counter(ids.find(c["author"]) for c in commits)
    reviews_total = collections.Counter()
    for pr in merged:
        a = login_person((pr.get("author") or {}).get("login"))
        for r in {(rv.get("author") or {}).get("login") for rv in pr["reviews"]}:
            p = login_person(r)
            if p and p != a:
                reviews_total[p] += 1

    result = {"since": args.since, "excluded": dict(excluded), "agent_authors": dict(agent_authors),
              "agent_coauthored_kept": sum(c["agent_co"] for c in commits), "human_commits": len(commits),
              "team": [], "areas": []}
    core_team = [p for p, n in total.most_common() if n >= 10]
    for p in core_team:
        result["team"].append({"name": name_of(p), "commits": total[p], "reviews": reviews_total[p]})

    window_end = datetime.date.fromisoformat(max(c["date"] for c in commits))
    for area in areas:
        seen_clients = {}
        stats = collections.defaultdict(lambda: {
            "commits": 0, "fix": 0, "new": 0, "other": 0, "tests": 0, "coauthor": 0, "agent_co": 0,
            "themes": collections.Counter(), "dates": [], "reviews": 0, "reviews_changes": 0,
            "pr_authored": 0, "rejected": 0, "rejected_reviewed": 0})
        n_commits = 0
        area_commits = []
        for c in commits:
            themes, hit = match_themes(area, c["files"], c["msg"])
            if not themes:
                continue
            n_commits += 1
            themes = {canon_theme(t, seen_clients) for t in themes}
            area_commits.append({"h": c["h"][:10], "date": c["date"], "author": ids.display(c["author"]),
                                 "subject": c["subj"], "kind": c["kind"], "themes": sorted(themes)})
            s = stats[ids.find(c["author"])]
            s["commits"] += 1
            s[c["kind"]] += 1
            s["tests"] += any(TEST_RX.search(f) for f in hit)
            s["agent_co"] += c["agent_co"]
            s["themes"].update(themes)
            s["dates"].append(c["date"])
            for co in c["coauthors"]:
                if ids.find(co) != ids.find(c["author"]):
                    stats[ids.find(co)]["coauthor"] += 1
                    stats[ids.find(co)]["dates"].append(c["date"])
        n_prs = 0
        rejected_list = []
        for pr, rejected in [(p, False) for p in merged] + [(p, True) for p in unmerged]:
            files = [f["path"] for f in pr.get("files") or [] if not NOISE_RX.search(f["path"])]
            themes, hit = match_themes(area, files, pr["title"])
            # PR przekrojowy (np. 100 plików) liczy się do obszaru tylko przy realnym udziale plików obszaru
            if not themes or (len(set(hit)) < 3 and len(set(hit)) < 0.2 * len(files)):
                continue
            a = login_person((pr.get("author") or {}).get("login"))
            if a is None:
                continue
            n_prs += 1
            if rejected:
                stats[a]["rejected"] += 1
            else:
                stats[a]["pr_authored"] += 1
            states = collections.defaultdict(set)
            for rv in pr["reviews"]:
                r = login_person((rv.get("author") or {}).get("login"))
                if r and r != a:
                    states[r].add(rv.get("state"))
            if rejected:
                rejected_list.append({"number": pr["number"], "author": name_of(a), "title": pr["title"],
                                      "closed": (pr.get("closedAt") or "")[:10], "files_in_area": len(set(hit)),
                                      "files": len(files), "reviewers": sorted(name_of(r) for r in states)})
            for r, st in states.items():
                if rejected:
                    stats[r]["rejected_reviewed"] += 1
                else:
                    stats[r]["reviews"] += 1
                    stats[r]["reviews_changes"] += "CHANGES_REQUESTED" in st
        shares = [s["commits"] / n_commits for s in stats.values() if s["commits"]] if n_commits else []
        eff = 1 / sum(x * x for x in shares) if shares else 0
        people = []
        for p, s in sorted(stats.items(), key=lambda kv: (-kv[1]["commits"], -kv[1]["reviews"], -kv[1]["coauthor"])):
            d = sorted(s["dates"])
            last = datetime.date.fromisoformat(d[-1]) if d else None
            people.append({
                "name": name_of(p), "commits": s["commits"], "share": round(s["commits"] / n_commits, 2) if n_commits else 0,
                "fix": s["fix"], "new": s["new"], "other": s["other"], "tests": s["tests"], "coauthor": s["coauthor"],
                "agent_coauthored": s["agent_co"], "reviews": s["reviews"], "reviews_changes_requested": s["reviews_changes"],
                "pr_authored": s["pr_authored"], "rejected_prs": s["rejected"], "rejected_reviewed": s["rejected_reviewed"],
                "first": d[0] if d else None, "last": d[-1] if d else None,
                "days_since_last": (window_end - last).days if last else None,
                "months_active": len({x[:7] for x in d}),
                "themes": s["themes"].most_common(),
            })
        result["areas"].append({"key": area["key"], "label": area["label"], "commits": n_commits, "prs": n_prs,
                                "authors": sum(1 for s in stats.values() if s["commits"]), "effective_authors": round(eff, 1),
                                "people": people, "rejected_prs": rejected_list, "commit_list": area_commits})

    # --- wydruk
    print(f"Okno od {args.since} do {window_end}. Commity ludzi po filtrach: {len(commits)}.")
    print("Odfiltrowane:", ", ".join(f"{k} {v}" for k, v in excluded.most_common()))
    print("Agent jako autor:", dict(agent_authors) or "brak", "| agent jako współautor (zostawione):", result["agent_coauthored_kept"])
    print("Zespół (≥10 commitów w oknie):", "; ".join(f"{t['name']} {t['commits']} commitów / {t['reviews']} recenzji" for t in result["team"]))
    print("Recenzenci spoza zespołu (≥10 PR-ów):", "; ".join(
        f"{name_of(p)} {n}" for p, n in reviews_total.most_common() if p not in core_team and n >= 10))
    for a in result["areas"]:
        print(f"\n== {a['key']} {a['label']}: {a['commits']} commitów, {a['prs']} PR-ów, "
              f"{a['authors']} autorów, efektywnie {a['effective_authors']}")
        for r in a["rejected_prs"]:
            print(f"  odrzucony #{r['number']} {r['author']}: {r['title'][:70]!r} "
                  f"({r['files_in_area']}/{r['files']} plików, {r['closed']}, recenzje: {', '.join(r['reviewers']) or 'brak'})")
        for p in a["people"]:
            if p["commits"] < 2 and p["reviews"] < 3 and p["coauthor"] < 2:
                continue
            themes = ", ".join(f"{t} {n}" for t, n in p["themes"][:6])
            print(f"  {p['name']}: {p['commits']} c ({p['share']:.0%}; fix {p['fix']}, new {p['new']}, inne {p['other']}; "
                  f"z testami {p['tests']}) | współaut. {p['coauthor']} | recenzje {p['reviews']} "
                  f"(zmiany {p['reviews_changes_requested']}) | PR {p['pr_authored']}, odrzucone {p['rejected_prs']}, "
                  f"recenzje odrzuconych {p['rejected_reviewed']} | {p['first']} → {p['last']} "
                  f"({p['months_active']} mies., {p['days_since_last']} dni temu)\n      {themes}")
    if args.json:
        with open(args.json, "w", encoding="utf-8") as fh:
            json.dump(result, fh, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
