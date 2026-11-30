"""Testability risks of the backend types in the active areas: seams from the NDepend graph (export-graph.sh), the
existing NUnit fixtures of the test projects and activity from the territory map.

Usage:
  python -I testability.py <nd-graph.json> <hotspots.json> [report ...] [--areas "A,B"] [--top N] [--names "A,B"]
                           [--json out.json]

Reports (all by default):
  areas      one row per area: types with behaviour, constructor (DI) dependencies, share of types with each seam,
             fixtures and mocks of the existing tests
  types      the most active types (commits in the territory window) with their seams and tests
  deps       the most frequent constructor dependencies of the area types (what a unit test has to mock)
  platform   platform calls that a mock of an interface does not replace (clock, threads, file system, processes,
             environment, random, sockets), with member, file and line
  state      static application fields used by the area types: mutable state, caches, configuration
  utils      static helpers of other areas called by the area types (they run for real in every unit test)
  tests      fixtures per area: mocks per fixture, DbTest/MigrationTest, UseRealHttp, real disk, untested active types
  names      full rows for the types named by --names "A,B" (simple names), e.g. the services of the call loops

Seams (what a test of the type has to replace or prepare):
  HTTP     IHttpClient and other Common/Http types, *Proxy interfaces of download clients
  DISK     Common/Disk (IDiskProvider, IDiskTransferService...), Common/Processes
  DB       *Repository, Datastore interfaces (IMainDatabase, IDatabase, IBasicRepository<T>)
  EXT      external systems behind an application port: download clients, indexers, metadata (IProvideSeriesInfo)
  BUS      IEventAggregator, IManageCommandQueue, IDebounceManager: side effects through the message bus
  STATE    ICacheManager/ICached<T>, IConfigService, IConfigFileProvider, mutable static fields
  ENV      Common/EnvironmentInfo (IRuntimeInfo, IOsInfo, IAppFolderInfo...), static OsInfo
  PLATFORM direct calls of the .NET platform (TIME, THREAD, FS, PROC, RANDOM, NET); no interface to mock
  UTILS    static classes of other areas (not mockable; they run inside every unit test of the type)

Constructor dependencies come from the constructor signature (NDepend's IMethod.Name), resolved against the types
the type uses. Fixtures: classes in src/*Test*/ whose base chain reaches TestBase/CoreTest/DbTest/MigrationTest;
the subject is the first generic argument, matched to an application type by name and namespace. Mocks per fixture
= distinct Mocker.GetMock<T>() in the fixture file.
"""
import json
import os
import re
import statistics
import sys
from collections import Counter, defaultdict

sys.dont_write_bytecode = True  # no __pycache__ in the scripts folder
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I drops the script directory
import cycleslib as L  # noqa: E402

AREAS = ["Core/Download", "Core/MediaFiles", "Core/Parser", "Core/Tv", "Common/Http"]
REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..", ".."))
TEST_ROOTS = ("TestBase", "CoreTest", "DbTest", "MigrationTest")

# ---- names ------------------------------------------------------------------------------------------------------


def simple(name):
    """NzbDrone.Core.X.Foo<T> -> Foo, Outer+Inner -> Inner."""
    base = name.split("<", 1)[0]
    return re.split(r"[.+]", base)[-1]


def split_top(s):
    """Split on commas that are not inside <...>."""
    out, depth, cur = [], 0, ""
    for ch in s:
        if ch == "<":
            depth += 1
        elif ch == ">":
            depth -= 1
        if ch == "," and depth == 0:
            out.append(cur.strip()); cur = ""
        else:
            cur += ch
    if cur.strip():
        out.append(cur.strip())
    return out


def common_len(a, b):
    n = 0
    while n < min(len(a), len(b)) and a[n] == b[n]:
        n += 1
    return n


def generic_args(s):
    m = re.match(r"^[^<]+<(.*)>$", s.strip())
    return split_top(m.group(1)) if m else []


# ---- seams ------------------------------------------------------------------------------------------------------

BUS = {"IEventAggregator", "IManageCommandQueue", "IDebounceManager", "ICommandResultReporter"}
STATE = {"ICacheManager", "IConfigService", "IConfigFileProvider", "ICached", "ICacheManger"}
# external systems behind an application port: download clients, indexers, metadata source (SkyHook)
EXT = {"IProvideDownloadClient", "IDownloadClientFactory", "IDownloadClient", "IIndexerFactory", "IIndexer",
       "IProvideImportItemService", "IProvideSeriesInfo", "ISearchForNewSeries", "ISceneMappingProxy",
       "ISonarrCloudRequestBuilder"}
MODEL_SUFFIX = ("Settings", "Event", "Command", "Model", "Item", "Info", "Resource", "Exception", "Definition",
                "Options", "Response", "Request", "Result", "Status", "Config", "Preferences", "Torrent", "Task",
                "Error", "Statistics", "Translation", "Release", "Decision", "Rejection", "Episode", "Series",
                "Season", "EpisodeFile", "Language", "Attribute")
WRAPPERS = {"IEnumerable", "IList", "IReadOnlyList", "IReadOnlyCollection", "ICollection", "List", "Lazy", "Func"}


def seam_of(full):
    """Seam of a resolved application dependency (full name), or None."""
    s = simple(full)
    if full.startswith("NzbDrone.Common.Http.") or (".Download.Clients." in full and s.endswith("Proxy")):
        return "HTTP"
    if full.startswith(("NzbDrone.Common.Disk.", "NzbDrone.Common.Processes.")) or s in {"IArchiveService"}:
        return "DISK"
    if s.endswith("Repository") or (full.startswith("NzbDrone.Core.Datastore.") and s.startswith("I")):
        return "DB"
    if s in EXT:
        return "EXT"
    if s in BUS:
        return "BUS"
    if s in STATE or full.startswith("NzbDrone.Common.Cache."):
        return "STATE"
    if full.startswith("NzbDrone.Common.EnvironmentInfo."):
        return "ENV"
    return None


FS_INFO_IO = {"get_Exists", "get_Length", "get_LastWriteTime", "get_LastWriteTimeUtc", "get_CreationTime",
              "get_CreationTimeUtc", "get_Attributes", "GetFiles", "GetDirectories", "EnumerateFiles",
              "EnumerateDirectories", "EnumerateFileSystemInfos", "GetFileSystemInfos", "Delete", "MoveTo", "CopyTo",
              "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText", "Refresh", "set_Attributes",
              "set_LastWriteTimeUtc", "set_LastWriteTime"}
PURE_DIRECTORY = {"GetParent"}  # text operation on the path, no I/O (see granice-warstw.md)


def platform_kind(x):
    """Category of a third-party method (full name from xMethods), or None when it is deterministic and local."""
    t, _, member = x.partition("(")[0].rpartition(".")
    if t in ("System.DateTime", "System.DateTimeOffset") and member in ("get_Now", "get_UtcNow", "get_Today"):
        return "TIME"
    if t.startswith("System.Diagnostics.Stopwatch") or (t == "System.TimeZoneInfo" and member == "get_Local"):
        return "TIME"
    if t == "System.Threading.Thread" and member == "Sleep":
        return "THREAD"
    if t == "System.Threading.Tasks.Task" and member in ("Delay", "Run", "WaitAll", "WaitAny"):
        return "THREAD"
    if t.startswith(("System.Threading.Timer", "System.Threading.Tasks.Parallel", "System.Timers.Timer")):
        return "THREAD"
    if t in ("System.IO.File", "System.IO.DriveInfo") or t.startswith("System.IO.FileStream"):
        return "FS"
    if t == "System.IO.Directory" and member not in PURE_DIRECTORY:
        return "FS"
    if t in ("System.IO.FileInfo", "System.IO.DirectoryInfo", "System.IO.FileSystemInfo") and member in FS_INFO_IO:
        return "FS"
    if t == "System.IO.Path" and member in ("GetTempPath", "GetTempFileName", "GetFullPath"):
        return "FS"
    if t.startswith("System.Diagnostics.Process"):
        return "PROC"
    # get_CurrentManagedThreadId: emitted by the compiler in every `yield return` iterator, not a platform call
    if t == "System.Environment" and member not in ("get_NewLine", "get_CurrentManagedThreadId"):
        return "PROC"
    if t.startswith(("System.Runtime.InteropServices.RuntimeInformation", "System.OperatingSystem")):
        return "PROC"
    if (t == "System.Guid" and member == "NewGuid") or t.startswith(("System.Random", "System.Security.Cryptography.RandomNumberGenerator")):
        return "RANDOM"
    if t.startswith(("System.Net.Http.HttpClient", "System.Net.Http.HttpMessageHandler", "System.Net.Http.SocketsHttpHandler",
                     "System.Net.Dns", "System.Net.Sockets.", "System.Net.WebRequest", "System.Net.HttpWebRequest",
                     "System.Net.NetworkInformation.")):
        return "NET"
    return None


MUTABLE_CONTAINERS = ("Dictionary", "ConcurrentDictionary", "List", "HashSet", "Queue", "Stack", "ConcurrentQueue",
                      "ConcurrentBag", "ICached", "Cached", "MemoryCache", "ConditionalWeakTable", "SortedList")
CONST_LIKE = ("NLog.Logger", "System.Text.RegularExpressions.Regex", "NzbDrone.Core.Parser.RegexReplace")


def static_kind(f):
    """'mutable', 'container' (readonly field holding a mutable collection or cache), 'logger' or 'const'."""
    ft = f.get("ftype") or ""
    if ft.startswith("NLog.Logger"):
        return "logger"
    if f["nAssign"] > 0:
        return "mutable"  # assigned outside the static constructor
    if not f["ro"]:
        return "const"  # not readonly, but nobody assigns it (public static string X = "...")
    if any(simple(ft) == c or simple(ft).startswith(c) for c in MUTABLE_CONTAINERS):
        return "container"
    return "const"


# ---- graph ------------------------------------------------------------------------------------------------------


class Graph:
    def __init__(self, gpath, hpath, areas):
        self.g, self.T = L.load(gpath)
        self.areas = areas
        self.tp = {r["t"]: r for r in self.g["testability"]}
        self.X = self.g["xMethods"]
        self.SF = {f["id"]: f for f in self.g["staticFields"]}
        self.M = {m["id"]: m for m in self.g["methods"]}
        self.out = defaultdict(list)
        self.inc = defaultdict(list)
        for e in self.g["edges"]:
            self.out[e["from"]].append(e)
            self.inc[e["to"]].append(e)
        self.by_simple = defaultdict(list)
        for t in self.g["types"]:
            self.by_simple[simple(t["name"])].append(t["id"])
        self.fc = {p: set(c) for p, c in json.load(open(hpath, encoding="utf-8"))["all_file_commits"].items()}
        self.methods_of = defaultdict(list)
        for m in self.g["methods"]:
            self.methods_of[m["t"]].append(m)

    def area(self, i):
        return L.area(self.T[i])

    def file(self, i):
        return L.rel(self.T[i]["file"])

    def commits(self, path):
        return len(self.fc.get(path, ()))

    def is_static(self, i):
        return self.tp[i]["static"]

    def resolve(self, i, pname):
        """Constructor parameter (short type name as in the signature) -> application type id or None."""
        base = simple(pname)
        used = {e["to"] for e in self.out[i]}
        cands = [j for j in self.by_simple.get(base, []) if j in used] or self.by_simple.get(base, [])
        if len(cands) == 1:
            return cands[0]
        if cands:  # same simple name in several namespaces: prefer the one the type uses, then the closest namespace
            ns = self.T[i]["ns"]
            return max(cands, key=lambda j: common_len(ns, self.T[j]["ns"]))
        return None

    def ctor_deps(self, i):
        """Parameters of the widest constructor: list of (raw, resolved id or None, seam or None)."""
        ctors = self.tp[i]["ctors"]
        if not ctors:
            return []
        c = max(ctors, key=lambda c: c["n"])
        m = re.match(r"^\.ctor\((.*)\)$", c["name"])
        out = []
        for p in split_top(m.group(1)) if m and m.group(1) else []:
            p = p.rstrip("&")
            j = self.resolve(i, p)
            inner = None
            if j is None and simple(p) in WRAPPERS and generic_args(p):
                inner = self.resolve(i, generic_args(p)[-1])
            k = j if j is not None else inner
            out.append((p, k, seam_of(self.T[k]["name"]) if k is not None else None))
        return out

    def platform(self, i):
        """{kind: [(x name, via list)]} for direct platform calls of the type (own code and lambdas/async)."""
        res = defaultdict(list)
        for x in self.tp[i]["x"]:
            k = platform_kind(self.X[x["m"]])
            if k:
                res[k].append((self.X[x["m"]], x["via"], x["n"]))
        return res

    def statics(self, i):
        """Static application fields used by the type: [(field row, kind, use row)] without consts."""
        res = []
        for u in self.tp[i]["sf"]:
            f = self.SF[u["f"]]
            k = static_kind(f)
            if k in ("mutable", "container"):
                res.append((f, k, u))
        return res

    def utils(self, i):
        """Static classes of other areas used by the type: {target id: edge}."""
        a = self.area(i)
        return {e["to"]: e for e in self.out[i]
                if self.is_static(e["to"]) and self.area(e["to"]) != a and self.T[e["to"]]["kind"] == "class"
                and not self.T[e["to"]]["name"].startswith(("NzbDrone.Common.Extensions.", "NzbDrone.Common.Instrumentation."))}

    def handlers(self, i):
        return [m["name"] for m in self.methods_of[i]
                if re.match(r"^(Handle|HandleAsync|Execute)\(\w+(Event|Command)\)$", m["name"])]

    def env_static(self, i):
        """Static members of Common/EnvironmentInfo used without an interface (OsInfo.IsWindows...)."""
        out = []
        for m in self.methods_of[i]:
            for c in m["calls"]:
                cm = self.M[c]
                if cm["st"] and self.T[cm["t"]]["name"].startswith("NzbDrone.Common.EnvironmentInfo."):
                    out.append((simple(self.T[cm["t"]]["name"]) + "." + cm["name"].split("(")[0], m))
        return out


# ---- tests ------------------------------------------------------------------------------------------------------

CLASS_RE = re.compile(r"\bclass\s+(\w+)\s*(<[^>{]*>)?\s*:\s*([\w.]+)\s*(<(?:[^<>{]|<(?:[^<>{]|<[^<>{]*>)*>)*>)?")
GETMOCK_RE = re.compile(r"GetMock<\s*([\w.]+(?:<[^()]*?>)?)\s*>\s*\(")
RESOLVE_RE = re.compile(r"Mocker\.Resolve<\s*([\w.]+(?:<[^()]*?>)?)\s*>\s*\(")
TEST_RE = re.compile(r"\[(Test|TestCase|TestCaseSource)\b")
DISK_RE = re.compile(r"\b(TempFolder|GetTempFilePath|GetTestPath|File\.(?:Write|Create|Copy|Move|Exists)|Directory\.(?:Create|Exists|Delete))")
CLOCK_RE = re.compile(r"\bDateTime(?:Offset)?\.(?:Now|UtcNow|Today)\b")


def scan_tests(G):
    """Fixtures in src/*Test*/: [{file, cls, subject, base_root, mocks, tests, ...}]."""
    files = []
    src = os.path.join(REPO, "src")
    for proj in sorted(os.listdir(src)):
        if "Test" not in proj or not os.path.isdir(os.path.join(src, proj)):
            continue
        for root, dirs, fs in os.walk(os.path.join(src, proj)):
            dirs[:] = [d for d in dirs if d not in ("bin", "obj")]
            files += [os.path.join(root, f) for f in fs if f.endswith(".cs")]
    decls = {}
    texts = {}
    for f in files:
        txt = open(f, encoding="utf-8-sig", errors="replace").read()
        texts[f] = txt
        for m in CLASS_RE.finditer(txt):
            decls.setdefault(m.group(1), []).append((f, m.group(3).split(".")[-1], generic_args("X" + (m.group(4) or ""))))

    def root_of(cls, seen=()):
        if cls in TEST_ROOTS:
            return cls
        if cls in seen or cls not in decls:
            return None
        return root_of(decls[cls][0][1], seen + (cls,))

    fixtures = []
    for cls, ds in decls.items():
        for f, base, args in ds:
            root = root_of(base)
            if not root:
                continue
            txt = texts[f]
            rel = L.rel(f.replace("\\", "/"))
            subj = args[0] if args else None
            fixtures.append({
                "file": rel, "cls": cls, "base": base, "root": root,
                "subject": subj, "subjectId": G_subject(G, subj, rel) if subj else None,
                "mocks": sorted({simple(x) + ("<" + ",".join(simple(a) for a in generic_args(x)) + ">" if generic_args(x) else "")
                                 for x in GETMOCK_RE.findall(txt)}),
                "setups": len(re.findall(r"\.Setup(?:Get|Sequence)?\(", txt)),
                "verifies": len(re.findall(r"\.Verify(?:Get|Set)?\(|VerifyEventPublished|VerifyEventNotPublished", txt)),
                "resolves": sorted({simple(x) for x in RESOLVE_RE.findall(txt)} - {simple(subj or "")}),
                "tests": len(TEST_RE.findall(txt)),
                "realHttp": "UseRealHttp()" in txt,
                "realDb": root in ("DbTest", "MigrationTest") or "WithRealDb" in txt,
                "disk": bool(DISK_RE.search(txt)),
                "integration": "[IntegrationTest]" in txt,  # category run by a separate CI job (real network...)
                "manual": "[ManualTest]" in txt,
                "clock": len(CLOCK_RE.findall(txt)),
                "commits": G.commits(rel),
            })
    return fixtures, texts


def G_subject(G, subj, test_path):
    """Subject of a fixture (name from the test code) -> application type id, by name and by test folder."""
    cands = [j for j in G.by_simple.get(simple(subj), []) if G.T[j]["kind"] in ("class", "struct")]
    if not cands:
        return None
    parts = test_path.split("/")
    proj = parts[1].replace(".Test", "") if len(parts) > 1 else ""
    folder = ".".join(parts[2:-1])

    def score(j):
        ns = G.T[j]["ns"]
        tail = ns[len(proj) + 1:] if ns.startswith(proj + ".") else ns
        return (ns.startswith(proj), common_len(folder, tail))
    return max(cands, key=score)


# ---- per type ---------------------------------------------------------------------------------------------------


def analyse(G, fixtures):
    by_subject = defaultdict(list)
    resolved_in = defaultdict(set)
    for fx in fixtures:
        if fx["subjectId"] is not None:
            by_subject[fx["subjectId"]].append(fx)
        for r in fx["resolves"]:
            resolved_in[r].add(fx["cls"])
    rows = []
    for t in G.g["types"]:
        i = t["id"]
        a = G.area(i)
        if a not in G.areas or t["kind"] != "class":
            continue
        tp = G.tp[i]
        deps = G.ctor_deps(i)
        app_ifaces = [d for d in deps if d[1] is not None and G.T[d[1]]["kind"] == "interface"]
        n = simple(t["name"])
        model_like = ".Model" in t["ns"] or ".Responses" in t["ns"] or n.endswith(MODEL_SUFFIX)
        role = ("static" if tp["static"] else "service" if app_ifaces else
                "logic" if (tp["cc"] or 0) >= 10 and not model_like else "model")
        seams = defaultdict(list)
        for raw, j, s in deps:
            if s:
                seams[s].append(simple(raw) if j is None else simple(G.T[j]["name"]))
        plat = G.platform(i)
        for k, v in plat.items():
            seams["PLATFORM"].append(k)
        st = G.statics(i)
        if st:
            seams["STATE"] += [simple(G.T[f["t"]]["name"]) + "." + f["name"] for f, _, _ in st]
        env = G.env_static(i)
        if env:
            seams["ENV"] += sorted({e for e, _ in env})
        ut = G.utils(i)
        if ut:
            seams["UTILS"] += sorted(simple(G.T[j]["name"]) for j in ut)
        fx = by_subject.get(i, [])
        rows.append({
            "id": i, "name": t["name"].replace("NzbDrone.", ""), "area": a, "file": G.file(i), "loc": t["loc"],
            "cc": tp["cc"], "role": role, "abstract": tp["abstract"],
            "deps": [simple(r) if j is None else simple(G.T[j]["name"]) for r, j, _ in deps],
            "nDeps": len(deps), "nIfaceDeps": len(app_ifaces),
            "ce": len({e["to"] for e in G.out[i]}), "ceAreas": len({G.area(e["to"]) for e in G.out[i]} - {a}),
            "ca": len({e["from"] for e in G.inc[i]}), "caAreas": len({G.area(e["from"]) for e in G.inc[i]} - {a}),
            # services are used through their interfaces: fan-in of the application interfaces the class implements
            "caIface": len({u["from"] for e in G.out[i] if any(v["kind"] == "implements" for v in e["via"])
                            and not G.T[e["to"]]["name"].startswith(("NzbDrone.Core.Messaging.", "NzbDrone.Common.Messaging."))
                            for u in G.inc[e["to"]] if u["from"] != i}),
            "seams": {k: sorted(set(v)) for k, v in seams.items()},
            "platform": {k: [(n, [f"{x['member']} {L.rel(x['file'])}:{x['line']}" for x in via], c) for n, via, c in v]
                         for k, v in plat.items()},
            "handlers": G.handlers(i),
            "commits": G.commits(G.file(i)),
            "fixtures": [f["file"] for f in fx],
            "tests": sum(f["tests"] for f in fx),
            "mocks": sorted({m for f in fx for m in f["mocks"]}),
            "maxMocks": max((len(f["mocks"]) for f in fx), default=0),
            "setups": sum(f["setups"] for f in fx),
            "testRoots": sorted({f["root"] for f in fx}),
            "realHttp": any(f["realHttp"] for f in fx), "realDb": any(f["realDb"] for f in fx),
            "realDisk": any(f["disk"] for f in fx), "realResolves": sorted({r for f in fx for r in f["resolves"]}),
            "integration": any(f["integration"] for f in fx),
            "resolvedIn": sorted(resolved_in.get(simple(t["name"]), set())),
            "testCommits": len(set().union(*[G.fc.get(f["file"], set()) for f in fx])) if fx else 0,
        })
    return rows


def static_mentions(rows, texts):
    """For static classes: test files that call ClassName.Member (no fixture subject for them)."""
    res = {}
    for r in rows:
        if r["role"] not in ("static", "logic") or r["fixtures"]:
            continue
        n = simple(r["name"])
        pat = re.compile(r"(?<![\w.])" + re.escape(n) + r"\.\w+")
        res[r["id"]] = [f for f, txt in texts.items() if pat.search(txt)]
    return res


# ---- reports ----------------------------------------------------------------------------------------------------


def pct(n, d):
    return f"{100 * n // d}%" if d else "-"


def med(v):
    return statistics.median(v) if v else 0


def report_areas(G, rows, fixtures, smen):
    print("== areas (classes with behaviour: service, logic, static; models left out)")
    print("area | classes svc/logic/static (models) | commits (distinct, source files) | DI deps median/max | HTTP DISK DB EXT BUS STATE ENV "
          "PLATFORM UTILS | services with fixture | mocks/fixture median/max | DbTest | realHttp")
    for a in G.areas:
        rs = [r for r in rows if r["area"] == a]
        beh = [r for r in rs if r["role"] != "model"]
        svc = [r for r in beh if r["role"] == "service"]
        fx = [f for f in fixtures if f["subjectId"] is not None and G.area(f["subjectId"]) == a]
        seams = " ".join(pct(sum(1 for r in beh if s in r["seams"]), len(beh)) for s in
                         ("HTTP", "DISK", "DB", "EXT", "BUS", "STATE", "ENV", "PLATFORM", "UTILS"))
        nd = [r["nDeps"] for r in svc]
        print(f"{a} | {len(svc)}/{sum(r['role'] == 'logic' for r in beh)}/{sum(r['role'] == 'static' for r in beh)} "
              f"({len(rs) - len(beh)}) | {len(set().union(*[G.fc.get(r['file'], set()) for r in rs]))} | {med(nd)}/{max(nd, default=0)} | {seams} | "
              f"{pct(sum(1 for r in svc if r['fixtures']), len(svc))} | "
              f"{med([len(f['mocks']) for f in fx])}/{max((len(f['mocks']) for f in fx), default=0)} | "
              f"{sum(f['realDb'] for f in fx)} | {sum(f['realHttp'] for f in fx)}")
    print()


def fmt_row(r, smen=None):
    seams = ", ".join(f"{k}[{len(v)}]" for k, v in sorted(r["seams"].items()))
    tests = (f"fx {len(r['fixtures'])} tests {r['tests']} mocks {len(r['mocks'])} (max/fx {r['maxMocks']}) setups {r['setups']}"
             + (" DB" if r["realDb"] else "") + (" HTTP" if r["realHttp"] else "") + (" disk" if r["realDisk"] else "")
             + (" [IntegrationTest]" if r["integration"] else "")
             if r["fixtures"] else (f"static use: {len(smen.get(r['id'], []))} test files call it" if smen and r["role"] in ("static", "logic")
                                    else "NO FIXTURE")
             + (f"; real collaborator in: {', '.join(r['resolvedIn'][:6])}" if r["resolvedIn"] else ""))
    return (f"[{r['commits']}] {r['name']} ({r['role']}, cc {r['cc']}, loc {r['loc']}) {r['file']}\n"
            f"     deps {r['nDeps']} (app interfaces {r['nIfaceDeps']}): {', '.join(r['deps'])}\n"
            f"     ce {r['ce']} types / {r['ceAreas']} other areas, ca {r['ca']} / {r['caAreas']} areas, via interfaces {r['caIface']}; seams: {seams or '-'}"
            + (f"; handlers {len(r['handlers'])}" if r["handlers"] else "") + "\n"
            f"     tests: {tests}" + (f"; real collaborators: {', '.join(r['realResolves'])}" if r["realResolves"] else ""))


def report_names(G, rows, smen, names):
    print(f"== names: {', '.join(names)}")
    for n in names:
        for r in rows:
            if simple(r["name"]) == n:
                print(fmt_row(r, smen))
                for k, v in sorted(r["seams"].items()):
                    print(f"     {k}: {', '.join(v)}")
    print()


def report_types(G, rows, smen, top):
    print(f"== types: top {top} by commits (behaviour only)")
    for r in sorted((r for r in rows if r["role"] != "model"), key=lambda r: (-r["commits"], -(r["cc"] or 0)))[:top]:
        print(fmt_row(r, smen))
        for k, v in sorted(r["seams"].items()):
            if k in ("PLATFORM", "STATE", "UTILS", "ENV"):
                print(f"     {k}: {', '.join(v)}")
    print()


def report_deps(G, rows, fixtures):
    print("== deps: constructor dependencies of area services (types with that dependency) and mocks in fixtures")
    for a in G.areas:
        svc = [r for r in rows if r["area"] == a and r["role"] == "service"]
        c = Counter(d for r in svc for d in set(r["deps"]))
        fx = [f for f in fixtures if f["subjectId"] is not None and G.area(f["subjectId"]) == a]
        cm = Counter(m for f in fx for m in f["mocks"])
        print(f"{a}: {len(svc)} services; deps: " + ", ".join(f"{k} {v}" for k, v in c.most_common(14)))
        print(f"     {len(fx)} fixtures; GetMock: " + ", ".join(f"{k} {v}" for k, v in cm.most_common(14)))
    print()


def report_platform(G, rows, top):
    print("== platform: direct platform calls (no interface), by kind; [commits] type: member file:line")
    for kind in ("TIME", "THREAD", "FS", "PROC", "RANDOM", "NET"):
        hits = [(r, n, via, c) for r in rows for n, via, c in r["platform"].get(kind, [])]
        types = {r["id"] for r, *_ in hits}
        print(f"-- {kind}: {len(types)} types, {sum(c for *_, c in hits)} call sites")
        for r, n, via, c in sorted(hits, key=lambda h: -h[0]["commits"])[:top]:
            print(f"   [{r['commits']}] {simple(r['name'])} ({r['area']}): {n.split('(')[0]} x{c}: {'; '.join(via[:2])}")
    print()


def report_state(G, rows):
    print("== state: mutable static fields and static caches used by area types")
    seen = defaultdict(list)
    for r in rows:
        for f, k, u in G.statics(r["id"]):
            seen[f["id"]].append((r, k, u))
    for fid, users in sorted(seen.items(), key=lambda kv: -len(kv[1])):
        f = G.SF[fid]
        owner = G.T[f["t"]]
        print(f"   {simple(owner['name'])}.{f['name']} ({users[0][1]}, {f['ftype']}, ro={f['ro']}, assigned outside cctor by "
              f"{f['nAssign']}) {L.rel(f['file'])}:{f['line']} <- "
              + ", ".join(f"[{r['commits']}] {simple(r['name'])}" + (" (assigns)" if u["assigns"] else "") for r, _, u in users[:8]))
    print()
    print("== state: services with STATE dependencies (cache, configuration)")
    for a in G.areas:
        svc = [r for r in rows if r["area"] == a and r["role"] == "service"]
        c = Counter(d for r in svc for d in r["seams"].get("STATE", []) if "." not in d)
        print(f"   {a}: " + ", ".join(f"{k} {v}" for k, v in c.most_common()))
    print()


def report_utils(G, rows):
    print("== utils: static classes of other areas used by area types (area types using it)")
    c = defaultdict(set)
    for r in rows:
        for u in r["seams"].get("UTILS", []):
            c[u].add((r["area"], simple(r["name"]), r["commits"]))
    for u, users in sorted(c.items(), key=lambda kv: -len(kv[1]))[:30]:
        by_area = Counter(a for a, _, _ in users)
        top = sorted(users, key=lambda x: -x[2])[:4]
        j = G.by_simple[u][0] if G.by_simple.get(u) else None
        loc = f"{G.T[j]['name'].replace('NzbDrone.', '')} {G.file(j)}" if j is not None else u
        print(f"   {u} ({loc}): {len(users)} types, " + ", ".join(f"{a} {n}" for a, n in by_area.most_common())
              + " | e.g. " + ", ".join(f"[{cm}] {n}" for _, n, cm in top))
    print()


def report_tests(G, rows, fixtures, smen, top):
    print("== tests: fixtures by root base (all test projects)")
    print("   " + ", ".join(f"{k} {v}" for k, v in Counter(f["root"] for f in fixtures).most_common())
          + f"; with subject resolved: {sum(1 for f in fixtures if f['subjectId'] is not None)} of "
          + f"{sum(1 for f in fixtures if f['subject'])}")
    unresolved = sorted({f["subject"] for f in fixtures if f["subject"] and f["subjectId"] is None})
    print(f"   unresolved subjects ({len(unresolved)}): {', '.join(unresolved[:25])}")
    for a in G.areas:
        fx = sorted((f for f in fixtures if f["subjectId"] is not None and G.area(f["subjectId"]) == a),
                    key=lambda f: -len(f["mocks"]))
        print(f"-- {a}: {len(fx)} fixtures, {sum(f['tests'] for f in fx)} test attributes, DbTest/Migration "
              f"{sum(f['realDb'] for f in fx)}, UseRealHttp {sum(f['realHttp'] for f in fx)}, real disk "
              f"{sum(f['disk'] for f in fx)}, clock in test {sum(1 for f in fx if f['clock'])}")
        for f in fx[:top]:
            print(f"   [{f['commits']}] {f['cls']} -> {simple(f['subject'])}: {len(f['mocks'])} mocks, {f['setups']} setups, "
                  f"{f['tests']} tests ({f['file']}): {', '.join(f['mocks'])}")
        beh = [r for r in rows if r["area"] == a and r["role"] in ("service", "logic") and not r["abstract"]]
        untested = sorted((r for r in beh if not r["fixtures"] and r["commits"] >= 1), key=lambda r: -r["commits"])
        active = [r for r in beh if r["commits"] >= 1]
        print(f"   active (commits>=1) service/logic types without fixture: {len(untested)} of {len(active)} (all such "
              f"types: {len(beh)}): " + ", ".join(f"[{r['commits']}] {simple(r['name'])}"
                                                + (f" (static use in {len(smen[r['id']])} test files)" if smen.get(r["id"]) else "")
                                                for r in untested[:15]))
        st = [r for r in rows if r["area"] == a and r["role"] == "static"]
        print("   static classes, test files calling them: " + ", ".join(
            f"{simple(r['name'])} [{r['commits']}] {len(smen.get(r['id'], []))}" for r in
            sorted(st, key=lambda r: -r["commits"])[:10]))
    print()


def main(argv):
    args = [a for a in argv[1:] if not a.startswith("--")]
    opts = argv[1:]
    if len(args) < 2:
        print(__doc__); return 1
    areas = L.parse_areas(opts) if "--areas" in opts else list(AREAS)
    top = int(opts[opts.index("--top") + 1]) if "--top" in opts else 25
    jout = opts[opts.index("--json") + 1] if "--json" in opts else None
    names = [x.strip() for x in opts[opts.index("--names") + 1].split(",")] if "--names" in opts else []
    vals = {opts[k + 1] for k, o in enumerate(opts) if o in ("--areas", "--top", "--json", "--names")}
    reports = [a for a in args[2:] if a not in vals] or ["areas", "types", "deps", "platform", "state", "utils", "tests"]
    G = Graph(args[0], args[1], areas)
    fixtures, texts = scan_tests(G)
    rows = analyse(G, fixtures)
    smen = static_mentions(rows, texts)
    print(f"graph: {len(G.g['types'])} types, testability rows {len(G.g['testability'])}, xMethods {len(G.X)}, "
          f"static fields {len(G.SF)}; test files {len(texts)}, fixtures {len(fixtures)}; area classes {len(rows)}")
    print(f"sanity: ctor params resolved {sum(1 for r in rows for d in r['deps'])} "
          f"(unresolved names: {Counter(d for r in rows for d in r['deps'] if not G.by_simple.get(d)).most_common(8)})\n")
    for rep in reports:
        {"areas": lambda: report_areas(G, rows, fixtures, smen), "types": lambda: report_types(G, rows, smen, top),
         "deps": lambda: report_deps(G, rows, fixtures), "platform": lambda: report_platform(G, rows, top),
         "state": lambda: report_state(G, rows), "utils": lambda: report_utils(G, rows),
         "tests": lambda: report_tests(G, rows, fixtures, smen, top),
         "names": lambda: report_names(G, rows, smen, names)}[rep]()
    if jout:
        json.dump({"rows": rows, "fixtures": fixtures, "staticMentions": smen}, open(jout, "w", encoding="utf-8"))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
