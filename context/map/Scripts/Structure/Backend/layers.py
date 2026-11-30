"""Layer boundaries of the backend on the NDepend graph (export-graph.sh), with activity from the territory map.

Usage:
  python -I layers.py <nd-graph.json> <hotspots.json> [rule ...] [--areas "Core/A,Common/B"] [--max N]

Rules (all by default), each a boundary the code is expected to respect:
  asm        assembly layers: Common < Core < SignalR < Http < Api.V3 | Api.V5 < Host < Sonarr/Console; Mono, Windows -> Common
  db         database API (ADO.NET, Dapper, SQLite, Npgsql) only in Core/Datastore and in *Repository types
  repo       a repository is used only inside its own area (others go through the area's services)
  http       the .NET HTTP stack (HttpClient, handlers, WebRequest, sockets) only inside Common/Http
  httpint    Common/Http is used through its facade (IHttpClient, HttpRequestBuilder...), not its internals
  httpexc    transport exceptions (WebException, HttpRequestException) do not leak through IHttpClient
  fs         file system I/O only through Common/Disk (IDiskProvider), not System.IO.File/Directory/FileStream
  plugins    Download core does not know concrete clients; clients use only what their base classes use
  parser     the text parsers in Core/Parser depend only on models and helpers, not on services or the database
  infra      Core infrastructure (Datastore, Configuration, Validation, Jobs...) does not depend on domain areas
  tv         Core/Tv is entered through ISeriesService/IEpisodeService, not through its repositories
  api        Sonarr.Api.V3/V5 use Core services and models, not repositories, service classes or Datastore internals
  surface    which sub-namespaces of the areas are used from outside (the de facto public surface)

Areas default to the five from the layer analysis: Core/Download, Core/MediaFiles, Core/Parser, Core/Tv,
Common/Http (cycleslib.area: one level under the project, like the territory map).
Activity: [N] = commits of the file in the territory window (hotspots.json all_file_commits, the same filters as
the map rankings); "together" = commits that changed both the source and the target file.
"""
import json
import os
import re
import sys
from collections import Counter, defaultdict

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I drops the script directory
import cycleslib as L  # noqa: E402

AREAS = ["Core/Download", "Core/MediaFiles", "Core/Parser", "Core/Tv", "Common/Http"]

ASM_LEVEL = {"Sonarr.Common": 0, "Sonarr.Mono": 1, "Sonarr.Windows": 1, "Sonarr.Core": 1, "Sonarr.SignalR": 2,
             "Sonarr.Http": 3, "Sonarr.Api.V3": 4, "Sonarr.Api.V5": 4, "Sonarr.Host": 5,
             "Sonarr.RuntimePatches": 5, "Sonarr": 6, "Sonarr.Console": 6}
PLATFORM = {"Sonarr.Mono", "Sonarr.Windows"}

DB_ASMS = {"System.Data", "System.Data.Common", "Dapper", "System.Data.SQLite", "Npgsql"}
HTTP_STACK = re.compile(r"^System\.Net\.(Http\.(HttpClient|HttpMessageHandler|DelegatingHandler|SocketsHttpHandler|"
                        r"HttpClientHandler|HttpRequestMessage|HttpResponseMessage|HttpContent|ByteArrayContent|"
                        r"StringContent)|WebRequest|HttpWebRequest|WebClient|WebResponse|HttpWebResponse|"
                        r"Sockets\.(Socket|NetworkStream))$")
TRANSPORT_EXC = {"System.Net.WebException", "System.Net.Http.HttpRequestException"}
FS_IO = re.compile(r"^System\.IO\.(File|Directory|FileStream|DriveInfo|FileSystemWatcher)$")
FS_PATHOBJ = re.compile(r"^System\.IO\.(FileInfo|DirectoryInfo)$")
HTTP_INTERNAL = re.compile(r"^NzbDrone\.Common\.Http\.(HttpClient|Dispatchers\..*|Proxy\..*|HappyEyeballs\..*)$")
INFRA = ["Core/Datastore", "Core/Configuration", "Core/Validation", "Core/Jobs", "Core/Messaging", "Core/ThingiProvider",
         "Core/Http", "Core/Lifecycle", "Core/Instrumentation", "Core/Annotations", "Core/Exceptions", "Core/(root)"]
# shared by every provider (settings fields, validators, provider framework, helpers of Download itself)
PROVIDER_INFRA = {"Core/Annotations", "Core/Validation", "Core/ThingiProvider", "Core/(root)", "Core/Download"}
PARSER_OK = re.compile(r"^(Core/Parser|Core/Languages|Core/Qualities|Common/.*)$")
API_ASMS = ("Sonarr.Api.V3", "Sonarr.Api.V5")


class Graph:
    def __init__(self, gpath, hpath):
        self.g, self.T = L.load(gpath)
        self.E = self.g["edges"]
        self.X = self.g["ext"]
        self.A = {i: L.area(t) for i, t in self.T.items()}
        self.fc = {p: set(c) for p, c in json.load(open(hpath, encoding="utf-8"))["all_file_commits"].items()}
        byname = {(t["ns"], t["name"].split(".")[-1]): i for i, t in self.T.items()}
        # a "service class": class X with an interface IX in the same namespace (DI registers X as IX)
        self.service_impl = {i for i, t in self.T.items() if t["kind"] == "class" and
                             self.T.get(byname.get((t["ns"], "I" + t["name"].split(".")[-1])), {}).get("kind") == "interface"}
        # repositories and their nested types (StatisticsRepository+SeriesFilter)
        self.repo = {i for i, t in self.T.items() if re.search(r"Repository(<[^+]*>)?(\+.*)?$", t["name"])}

    def name(self, i):
        return self.T[i]["name"].replace("NzbDrone.Core.", "").replace("NzbDrone.Common.", "Common.")

    def file(self, i):
        return L.rel(self.T[i]["file"])

    def n(self, path):
        return len(self.fc.get(path, ()))

    def together(self, a, b):
        return len(self.fc.get(a, set()) & self.fc.get(b, set()))

    def act(self, i, j):
        """[src commits] -> [target commits] together N, for two application types."""
        a, b = self.file(i), self.file(j)
        return f"[{self.n(a)}] -> [{self.n(b)}] together {self.together(a, b)}"

    def act1(self, i):
        return f"[{self.n(self.file(i))}]"


def via(e, n=1):
    v = [x for x in e["via"] if x["kind"] not in ("inherits", "implements")] or e["via"]
    return "; ".join(f"{x['kind']} {x['member']} {L.rel(x['file'])}:{x['line']}" for x in v[:n]) or "(signature)"


def head(title, count):
    print(f"\n## {title}: {count}")


def rule_asm(G, areas, mx):
    w = Counter((G.T[e["from"]]["asm"], G.T[e["to"]]["asm"]) for e in G.E if G.T[e["from"]]["asm"] != G.T[e["to"]]["asm"])
    bad = {k: n for k, n in w.items() if not (ASM_LEVEL.get(k[0], 9) > ASM_LEVEL.get(k[1], 9))
           or (k[0] in PLATFORM and k[1] != "Sonarr.Common")}
    head("asm: assembly edges against the layer order", len(bad))
    for (a, b), n in sorted(w.items()):
        print(f"  {'VIOLATION ' if (a, b) in bad else ''}{a} -> {b}: {n} type edges")


def rule_db(G, areas, mx):
    by = defaultdict(set)
    for e in G.X:
        if e["asm"] in DB_ASMS:
            i = e["from"]
            if G.A[i] != "Core/Datastore" and i not in G.repo:
                by[i].add(e["to"].split(".")[-1])
    ok = {G.A[e["from"]] for e in G.X if e["asm"] in DB_ASMS and (G.A[e["from"]] == "Core/Datastore" or e["from"] in G.repo)}
    head("db: database API outside Core/Datastore and *Repository types (types)", len(by))
    print(f"  allowed users: Core/Datastore + repositories in {len(ok) - 1} areas: {', '.join(sorted(ok - {'Core/Datastore'}))}")
    for a, items in sorted(Counter(G.A[i] for i in by).items(), key=lambda kv: -kv[1]):
        print(f"  {a}: {items} types")
        for i in sorted((i for i in by if G.A[i] == a), key=G.name)[:mx]:
            ev = next((x for e in G.X if e["from"] == i and e["asm"] in DB_ASMS for x in e["via"]), None)
            loc = f"{L.rel(ev['file'])}:{ev['line']}" if ev else G.file(i)
            print(f"      {G.name(i)} {G.act1(i)} -> {', '.join(sorted(by[i])[:5])} | {loc}")


def rule_repo(G, areas, mx):
    hits = defaultdict(list)
    for e in G.E:
        j, i = e["to"], e["from"]
        if j not in G.repo or G.A[i] == G.A[j] or G.A[j] in ("Core/Datastore", "Core/ThingiProvider"):
            continue
        hits[(G.A[i], G.A[j])].append(e)
    head("repo: repositories used outside their own area (type edges)", sum(len(v) for v in hits.values()))
    for (a, b), es in sorted(hits.items(), key=lambda kv: (kv[0][1] not in areas and kv[0][0] not in areas, -len(kv[1]))):
        print(f"  {a} -> {b}: {len(es)}")
        for e in es[:mx]:
            print(f"      {G.name(e['from'])} -> {G.name(e['to'])} | {via(e)} | {G.act(e['from'], e['to'])}")


def rule_http(G, areas, mx):
    by = defaultdict(set)
    for e in G.X:
        if HTTP_STACK.match(e["to"]) and G.A[e["from"]] != "Common/Http":
            by[e["from"]].add(e["to"].replace("System.Net.", ""))
    inside = {e["from"] for e in G.X if HTTP_STACK.match(e["to"]) and G.A[e["from"]] == "Common/Http"}
    head("http: .NET HTTP stack used outside Common/Http (types)", len(by))
    print(f"  inside Common/Http: {', '.join(sorted(G.name(i) for i in inside))}")
    for i in sorted(by, key=lambda i: (G.A[i], G.name(i))):
        ev = next((x for e in G.X if e["from"] == i and HTTP_STACK.match(e["to"]) for x in e["via"]), None)
        loc = f"{L.rel(ev['file'])}:{ev['line']} {ev['member']}" if ev else G.file(i)
        print(f"  {G.A[i]} | {G.name(i)} {G.act1(i)} -> {', '.join(sorted(by[i]))} | {loc}")


def rule_httpint(G, areas, mx):
    hits = [e for e in G.E if HTTP_INTERNAL.match(G.T[e["to"]]["name"]) and G.A[e["from"]] != "Common/Http"]
    facade = Counter()
    users = defaultdict(set)
    for e in G.E:
        if G.A[e["to"]] == "Common/Http" and G.A[e["from"]] != "Common/Http":
            facade[G.name(e["to"])] += 1
            users[G.A[e["from"]]].add(e["to"])
    head("httpint: Common/Http internals used from outside (type edges)", len(hits))
    print(f"  facade users: {len(users)} areas; most used types: {', '.join(f'{k} {n}' for k, n in facade.most_common(8))}")
    print(f"  concrete Common.Http.HttpClient used from outside: "
          f"{sum(1 for e in G.E if G.T[e['to']]['name'] == 'NzbDrone.Common.Http.HttpClient' and G.A[e['from']] != 'Common/Http')}")
    for e in sorted(hits, key=lambda e: (G.A[e["from"]], G.name(e["from"]))):
        kinds = {x["kind"] for x in e["via"]}
        tag = "implements (port)" if "implements" in kinds else "enum" if G.T[e["to"]]["kind"] == "enum" else "uses"
        print(f"  {G.A[e['from']]} | {G.name(e['from'])} -> {G.name(e['to'])} [{tag}] | {via(e)}")


def rule_httpexc(G, areas, mx):
    by = defaultdict(set)
    for e in G.X:
        if e["to"] in TRANSPORT_EXC and G.T[e["from"]]["asm"] != "Sonarr.Common":
            by[e["from"]].add(e["to"].split(".")[-1])
    src = [(G.name(e["from"]), e["to"].split(".")[-1], via(e, 3)) for e in G.X
           if e["to"] in TRANSPORT_EXC and G.A[e["from"]] == "Common/Http"]
    head("httpexc: types outside Sonarr.Common that handle transport exceptions", len(by))
    for s in src:
        print(f"  source in Common/Http: {s[0]} -> {s[1]} | {s[2]}")
    for a, n in sorted(Counter(G.A[i] for i in by).items(), key=lambda kv: -kv[1]):
        both = sum(1 for i in by if G.A[i] == a and len(by[i]) == 2)
        only_req = sum(1 for i in by if G.A[i] == a and by[i] == {"HttpRequestException"})
        print(f"  {a}: {n} types (WebException only {n - both - only_req}, both {both}, HttpRequestException only {only_req})")
        if a in areas:
            for i in sorted((i for i in by if G.A[i] == a), key=G.name):
                print(f"      {G.name(i)} {G.act1(i)}: {', '.join(sorted(by[i]))}")


def rule_fs(G, areas, mx):
    io, obj = defaultdict(set), defaultdict(set)
    for e in G.X:
        i = e["from"]
        if G.A[i] == "Common/Disk" or G.T[i]["asm"] in PLATFORM:
            continue
        if FS_IO.match(e["to"]):
            io[i].add(e["to"].split(".")[-1])
        elif FS_PATHOBJ.match(e["to"]):
            obj[i].add(e["to"].split(".")[-1])
    disk = Counter(G.A[e["from"]] for e in G.E if G.T[e["to"]]["name"] == "NzbDrone.Common.Disk.IDiskProvider")
    head("fs: System.IO.File/Directory/FileStream/DriveInfo outside Common/Disk (types)", len(io))
    print(f"  IDiskProvider users in the areas: {', '.join(f'{a} {disk[a]}' for a in areas)}")
    for i in sorted(io, key=lambda i: (G.A[i] not in areas, G.A[i], G.name(i))):
        ev = [x for e in G.X if e["from"] == i and FS_IO.match(e["to"]) for x in e["via"]]
        loc = "; ".join(f"{x['member']} {L.rel(x['file'])}:{x['line']}" for x in ev[:2]) or G.file(i)
        print(f"  {G.A[i]} | {G.name(i)} {G.act1(i)} -> {', '.join(sorted(io[i]))} | {loc}")
    print(f"  FileInfo/DirectoryInfo only (path objects, I/O only if a member like Exists is used): "
          + ", ".join(f"{a} {n}" for a, n in Counter(G.A[i] for i in obj if i not in io and G.A[i] in areas).most_common()))


def rule_plugins(G, areas, mx):
    T = G.T
    core = lambda t: t["ns"].startswith("NzbDrone.Core.Download") and not t["ns"].startswith("NzbDrone.Core.Download.Clients")
    clients = lambda t: t["ns"].startswith("NzbDrone.Core.Download.Clients")
    a = [e for e in G.E if core(T[e["from"]]) and clients(T[e["to"]])]
    b = [e for e in G.E if not T[e["from"]]["ns"].startswith("NzbDrone.Core.Download") and clients(T[e["to"]])]
    bases = [i for i, t in T.items() if t["name"].split("<")[0] in (
        "NzbDrone.Core.Download.DownloadClientBase", "NzbDrone.Core.Download.TorrentClientBase", "NzbDrone.Core.Download.UsenetClientBase")]
    base_ns = {T[e["to"]]["ns"] for e in G.E if e["from"] in bases} | {T[i]["ns"] for i in bases}
    c = defaultdict(list)
    for e in G.E:
        f, t = T[e["from"]], T[e["to"]]
        if (clients(f) and not clients(t) and not t["ns"].startswith("NzbDrone.Common") and t["ns"] not in base_ns
                and G.A[e["to"]] not in PROVIDER_INFRA):
            c[e["from"]].append(e)
    head("plugins: Download core -> Download.Clients.* (type edges)", len(a))
    for e in a:
        print(f"  {G.name(e['from'])} -> {G.name(e['to'])} | {via(e)}")
    print(f"  targets are shared types, not clients: {', '.join(sorted({G.name(e['to']) for e in a}))}")
    print(f"  outside Download -> Download.Clients.*: {len(b)} edges to {', '.join(sorted({G.name(e['to']) for e in b}))}"
          f" from {', '.join(sorted({G.A[e['from']] for e in b}))}")
    head("plugins: client types using namespaces beyond their base classes (types)", len(c))
    print(f"  base classes {len(bases)} use {len(base_ns)} namespaces; outside them, ignored: {', '.join(sorted(PROVIDER_INFRA))}, Common")
    print(f"  base namespaces: {', '.join(sorted(n.replace('NzbDrone.Core.', '') for n in base_ns if not n.startswith('NzbDrone.Common')))}")
    for i in sorted(c, key=G.name):
        print(f"  {G.name(i)} {G.act1(i)} -> {', '.join(sorted({G.name(e['to']) for e in c[i]}))} | {via(c[i][0])}")


def rule_parser(G, areas, mx):
    T = G.T
    out = defaultdict(lambda: defaultdict(set))
    for e in G.E:
        f = T[e["from"]]
        if f["ns"].startswith("NzbDrone.Core.Parser") and not f["ns"].startswith("NzbDrone.Core.Parser.Model"):
            out[e["from"]][G.A[e["to"]]].add(e["to"])
    parsers = [i for i, t in T.items() if t["ns"].startswith("NzbDrone.Core.Parser") and not t["ns"].startswith("NzbDrone.Core.Parser.Model")]
    bad = {i: {a: s for a, s in out[i].items() if not PARSER_OK.match(a)} for i in parsers}
    bad = {i: d for i, d in bad.items() if d}
    head("parser: Core/Parser types (without Parser.Model) depending beyond models and helpers (types)", len(bad))
    print(f"  {len(parsers) - len(bad)} of {len(parsers)} types depend only on Parser, Languages, Qualities and Common")
    for i in sorted(bad, key=G.name):
        print(f"  {G.name(i)} {G.act1(i)} -> " + "; ".join(f"{a}[{', '.join(sorted(G.name(j) for j in s)[:4])}]"
                                                         for a, s in sorted(bad[i].items())))


def rule_infra(G, areas, mx):
    dom = [a for a in areas if a.startswith("Core/")]
    hits = defaultdict(list)
    for e in G.E:
        if G.A[e["from"]] in INFRA and G.A[e["to"]] in dom:
            hits[(G.A[e["from"]], G.A[e["to"]])].append(e)
    head("infra: Core infrastructure -> domain areas (type edges)", sum(len(v) for v in hits.values()))
    for (a, b), es in sorted(hits.items(), key=lambda kv: -len(kv[1])):
        comp = [e for e in es if ".Migration." in G.T[e["from"]]["name"] or G.T[e["from"]]["name"].endswith("TableMapping")]
        print(f"  {a} -> {b}: {len(es)} (migrations/TableMapping {len(comp)})")
        for e in [e for e in es if e not in comp][:mx]:
            print(f"      {G.name(e['from'])} -> {G.name(e['to'])} | {via(e)} | {G.act(e['from'], e['to'])}")
        for e in [e for e in comp if G.T[e["to"]]["kind"] == "class" and any(x["kind"] == "method" for x in e["via"])
                  and ".Migration." in G.T[e["from"]]["name"]][:mx]:
            print(f"      migration uses domain code: {G.name(e['from'])} -> {G.name(e['to'])} | {via(e)}")


def rule_tv(G, areas, mx):
    T = G.T
    kinds = defaultdict(Counter)
    for e in G.E:
        if G.A[e["to"]] == "Core/Tv" and G.A[e["from"]] != "Core/Tv":
            t = T[e["to"]]
            k = ("repository" if e["to"] in G.repo else "service interface" if t["kind"] == "interface" else
                 "service class" if e["to"] in G.service_impl else "event/command" if re.search(r"(Event|Command)$", t["name"]) else
                 "enum" if t["kind"] == "enum" else "model/other")
            kinds[k][G.A[e["from"]]] += 1
    head("tv: entries into Core/Tv by target kind (type edges)", sum(sum(c.values()) for c in kinds.values()))
    for k, c in sorted(kinds.items(), key=lambda kv: -sum(kv[1].values())):
        print(f"  {k}: {sum(c.values())} edges from {len(c)} areas" + (f": {dict(c)}" if k in ("repository", "service class") else ""))
    for iface in ("NzbDrone.Core.Tv.ISeriesService", "NzbDrone.Core.Tv.IEpisodeService"):
        iid = next(i for i, t in T.items() if t["name"] == iface)
        im = {m["id"]: m["name"] for m in G.g["methods"] if m["t"] == iid}
        callers = defaultdict(set)
        for m in G.g["methods"]:
            for c in m["calls"]:
                if c in im and G.A[m["t"]] != "Core/Tv":
                    callers[im[c]].add(G.A[m["t"]])
        allc = set().union(*callers.values())
        print(f"  {iface.split('.')[-1]}: {len(im)} methods, {len(callers)} called from outside Tv, by {len(allc)} areas; top:")
        for name, s in sorted(callers.items(), key=lambda kv: -len(kv[1]))[:mx]:
            print(f"      {len(s):2d} areas  {name}")


def rule_api(G, areas, mx):
    T = G.T
    rows = defaultdict(list)
    for e in G.E:
        f, t = T[e["from"]], T[e["to"]]
        if f["asm"] not in API_ASMS or not t["asm"].startswith("Sonarr.Core"):
            continue
        if e["to"] in G.repo:
            rows["repository"].append(e)
        elif e["to"] in G.service_impl:
            rows["service class"].append(e)
        elif G.A[e["to"]] == "Core/Datastore" and t["kind"] == "class" and not re.search(
                r"\.(ModelBase|PagingSpec(<.*>)?|ModelNotFoundException|LazyLoaded(<.*>)?)$", t["name"]):
            rows["Datastore internals"].append(e)
    used = defaultdict(set)
    for e in G.E:
        if T[e["from"]]["asm"] in API_ASMS and G.A[e["to"]] in areas:
            used[e["to"]].add(T[e["from"]]["asm"])
    head("api: API -> repositories, service classes and Datastore internals of Core (type edges)", sum(len(v) for v in rows.values()))
    for k, es in rows.items():
        print(f"  {k}: {len(es)}")
        for e in es[:mx]:
            print(f"      {G.name(e['from'])} -> {G.name(e['to'])} | {via(e)} | {G.act(e['from'], e['to'])}")
    both = sum(1 for s in used.values() if len(s) == 2)
    print(f"  types of the areas used by the API: {len(used)}, by both v3 and v5: {both}")


def rule_surface(G, areas, mx):
    T = G.T
    head("surface: sub-namespaces of the areas used from other areas", len(areas))
    for a in areas:
        sub = defaultdict(lambda: [set(), 0, Counter()])
        for e in G.E:
            if G.A[e["to"]] == a and G.A[e["from"]] != a:
                p = T[e["to"]]["ns"].split(".")
                s = ".".join(p[3:]) or "(root)"
                sub[s][0].add(G.A[e["from"]]); sub[s][1] += 1; sub[s][2][G.name(e["to"]).split(".")[-1]] += 1
        print(f"  {a}:")
        for s, (srcs, n, top) in sorted(sub.items(), key=lambda kv: -len(kv[1][0])):
            print(f"      {s}: {len(srcs)} areas, {n} edges; {', '.join(k for k, _ in top.most_common(4))}")


RULES = {"asm": rule_asm, "db": rule_db, "repo": rule_repo, "http": rule_http, "httpint": rule_httpint,
         "httpexc": rule_httpexc, "fs": rule_fs, "plugins": rule_plugins, "parser": rule_parser, "infra": rule_infra,
         "tv": rule_tv, "api": rule_api, "surface": rule_surface}


def main(argv):
    args = [a for a in argv if not a.startswith("--")]
    if len(args) < 2:
        print(__doc__)
        return 2
    areas = [x.strip() for x in argv[argv.index("--areas") + 1].split(",")] if "--areas" in argv else AREAS
    mx = int(argv[argv.index("--max") + 1]) if "--max" in argv else 8
    if "--areas" in argv:
        args.remove(argv[argv.index("--areas") + 1])
    if "--max" in argv:
        args.remove(argv[argv.index("--max") + 1])
    G = Graph(args[0], args[1])
    print(f"# Layer boundaries: {G.g['analysis'].split('/')[-1]}; areas: {', '.join(areas)}")
    for r in args[2:] or RULES:
        RULES[r](G, areas, mx)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
