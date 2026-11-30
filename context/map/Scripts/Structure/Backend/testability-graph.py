"""DOT subgraphs for the testability analysis (ryzyka-testowalnosci.md): one question per graph, never all of src/.

Usage:
  python -I testability-graph.py loop <nd-graph.json> <hotspots.json> --start Type.Method --via "TypeA,TypeB"
                                 [--max 24] [--stop "Type.Method=text"]... [--note "Type=text"]... [--rankdir TB]
                                 --out file.dot
  python -I testability-graph.py adapters <nd-graph.json> <hotspots.json> [--skip "Client,Client"] --out file.dot

loop      T1: which links of the call loops through --start are exercised together by any test, and where the stop
          conditions act. For every --via type: the shortest method path --start -> any method of the type -> back
          to --start on the method graph of method-loops.py (cycleslib.method_edges: call, impl, dispatch, delegate),
          at most --max steps per loop. Interface methods are folded into their implementation (DI hop). Methods are
          grouped in one cluster per class, coloured by its tests (testability.py). A call edge is green when both
          classes are real objects in one fixture (subject + Mocker.Resolve<Real>), i.e. some test can run the step
          for real. Event and command edges never are: no test builds a real EventAggregator or CommandQueueManager.
          --stop and --note are verified by reading the code (file:line in the text); the script does not infer them.
adapters  T3: where the tests of the download clients stop. One cluster per client folder: fixture -> client ->
          proxy interface(s) -> proxy class(es) -> IHttpClient, following constructor dependencies inside
          NzbDrone.Core.Download.Clients. Fixture edges: subject, GetMock<I...> of a proxy interface, real instance of a
          proxy class (Mocker.Resolve<Proxy>). Clients without a proxy (file based: Blackhole, Pneumatic) are left out.
"""
import html
import json
import os
import re
import sys
from collections import defaultdict, deque

sys.dont_write_bytecode = True  # no __pycache__ in the scripts folder
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I drops the script directory
import cycleslib as L  # noqa: E402
import testability as TB  # noqa: E402

FONT = "Helvetica"  # one name Graphviz has metrics for; a list ("Helvetica,Arial") falls back to Times widths
RED = ("#ffe3e3", "#c92a2a")      # no test at all
ORANGE = ("#fff4e6", "#e8590c")   # only indirect: real object in another class's fixture, or acceptance test
GREEN = ("#ebfbee", "#2f9e44")    # own fixture
GRAY = ("#f1f3f5", "#868e96")     # interfaces, external
EVENT, COMMAND, DELEGATE, CALL, TOGETHER = "#1971c2", "#7048e8", "#495057", "#343a40", "#2f9e44"
FIX_RE = re.compile(r"^(Fix|Fixed)\b", re.I)


def esc(s):
    return html.escape(str(s), quote=False)  # labels are HTML-like (<...>); attribute strings hold no quotes


def pl(n, one, few, many):
    """Polish plural: 1 commit, 2 commity, 5 commitów."""
    if n == 1:
        return f"{n} {one}"
    return f"{n} {few if n % 10 in (2, 3, 4) and n % 100 not in (12, 13, 14) else many}"


def counts(nc, nf):
    return f"{pl(nc, 'commit', 'commity', 'commitów')}, {pl(nf, 'poprawka', 'poprawki', 'poprawek')}"


def opt(argv, name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


def opts(argv, name):
    return [argv[i + 1] for i, a in enumerate(argv) if a == name]


def kv(items):
    out = defaultdict(list)
    for it in items:
        k, _, v = it.partition("=")
        out[k.strip()].append(v.strip())
    return out


class Data:
    """Graph, tests and activity shared by both modes."""

    def __init__(self, gpath, hpath):
        self.G = TB.Graph(gpath, hpath, TB.AREAS)
        self.fixtures, _ = TB.scan_tests(self.G)
        self.G.areas = sorted({L.area(t) for t in self.G.g["types"]})  # rows for every area (filtered per graph)
        self.rows = {r["id"]: r for r in TB.analyse(self.G, self.fixtures)}
        meta = json.load(open(hpath, encoding="utf-8"))["commit_meta"]
        self.fixes = {c for c, m in meta.items() if FIX_RE.match(m["subj"])}
        self.real_in = defaultdict(set)  # class simple name -> fixtures where it is a real object
        for f in self.fixtures:
            for n in ([TB.simple(f["subject"])] if f["subject"] else []) + f["resolves"]:
                self.real_in[n].add(f["cls"])

    def activity(self, i):
        c = self.G.fc.get(self.G.file(i), set())
        return len(c), len(c & self.fixes)

    def status(self, i):
        """(colours, text) of the tests of an application class."""
        r = self.rows.get(i)
        if r and r["fixtures"]:
            return GREEN, f"unit: {pl(r['tests'], 'test', 'testy', 'testów')}, {pl(len(r['mocks']), 'mock', 'mocki', 'mocków')}" + (
                f" (max {r['maxMocks']} na fixture)" if r["maxMocks"] != len(r["mocks"]) else "")
        if r and r["resolvedIn"]:
            return ORANGE, "brak fixture'u; prawdziwa w: " + ", ".join(r["resolvedIn"][:2])
        return RED, "brak testu"


def header(title, sub, rankdir="LR"):
    return [
        "digraph G {",
        f'  graph [rankdir="{rankdir}" fontname="{FONT}" fontsize="11" nodesep="0.25" ranksep="0.45" newrank="true"'
        f' labelloc="t" labeljust="l" label=<<B>{esc(title)}</B><BR ALIGN="LEFT"/>'
        + "".join(f'<FONT POINT-SIZE="9">{esc(s)}</FONT><BR ALIGN="LEFT"/>' for s in sub) + ">]",
        f'  node [fontname="{FONT}" fontsize="9" shape="box" style="rounded,filled" fillcolor="#ffffff" color="#495057"]',
        f'  edge [fontname="{FONT}" fontsize="8" color="{CALL}" arrowsize="0.6"]',
    ]


def legend(rows):
    cells = "".join(f'<TR><TD BGCOLOR="{bg}" WIDTH="18"> </TD><TD ALIGN="LEFT">{esc(t)}</TD></TR>' for bg, t in rows)
    return [f'  legend [shape="plaintext" style="" label=<<TABLE BORDER="0" CELLBORDER="1" CELLSPACING="0" '
            f'CELLPADDING="3"><TR><TD COLSPAN="2" ALIGN="LEFT"><B>Legenda</B></TD></TR>{cells}</TABLE>>]']


# ---- loop -------------------------------------------------------------------------------------------------------


def loop_graph(D, argv):
    G, T = D.G, D.G.T
    M, EDGE = L.method_edges(G.g, T)
    OUT = defaultdict(list)
    for a, b in EDGE:
        OUT[a].append(b)
    tsimple = lambda mid: TB.simple(T[M[mid]["t"]]["name"])  # noqa: E731
    mname = lambda mid: M[mid]["name"].split("(")[0]  # noqa: E731
    st_type, _, st_method = opt(argv, "--start").partition(".")
    starts = [m for m in M if tsimple(m) == st_type and mname(m) == st_method]
    if len(starts) != 1:
        sys.exit(f"--start {st_type}.{st_method}: {len(starts)} methods")
    start = starts[0]
    vias = [v.strip() for v in opt(argv, "--via", "").split(",") if v.strip()]
    mx = int(opt(argv, "--max", "24"))
    stops, notes = kv(opts(argv, "--stop")), kv(opts(argv, "--note"))

    def bfs(src, goal):
        prev, q = {src: None}, deque([src])
        while q:
            v = q.popleft()
            if v != src and goal(v):
                p = []
                while v is not None:
                    p.append(v); v = prev[v]
                return p[::-1]
            for w in OUT[v]:
                if w not in prev:
                    prev[w] = v; q.append(w)
        return None

    loops = []
    for v in vias:
        p1 = bfs(start, lambda m, v=v: tsimple(m) == v)
        p2 = bfs(p1[-1], lambda m: m == start) if p1 else None
        if not p1 or not p2 or len(p1) + len(p2) - 2 > mx:
            sys.exit(f"no loop {st_type}.{st_method} -> {v} -> back within {mx} steps")
        loops.append((v, p1 + p2[1:]))

    # fold interface methods into the implementation (the edge keeps the kind of the step into the interface)
    edges, steps = {}, {}
    for v, path in loops:
        keep = [m for m in path if T[M[m]["t"]]["kind"] != "interface"]
        seq, pending = [], None  # kind of each kept step; a folded step keeps the kind of the edge into the interface
        for a, b in zip(path, path[1:]):
            k = EDGE[(a, b)]
            if T[M[b]["t"]]["kind"] == "interface":
                pending = k
            else:
                seq.append(pending or ("call" if k == "impl" else k))
                pending = None
        for (a, b), k in zip(zip(keep, keep[1:]), seq):
            edges.setdefault((a, b), k)
        steps[v] = len(keep) - 1

    nodes = {m for a, b in edges for m in (a, b)}
    by_type = defaultdict(list)
    for m in nodes:
        by_type[M[m]["t"]].append(m)

    def msg(a, b):
        """Message type of a dispatch edge: the Event/Command constructor that a calls and b handles."""
        h = re.match(r"^\w+\((\w+)\)$", M[b]["name"])
        return h.group(1) if h else ""

    real = {t: D.real_in.get(TB.simple(T[t]["name"]), set()) for t in by_type}

    title = (f"T1: które ogniwa pętli przez {st_type}.{st_method}() test uruchamia naprawdę i gdzie działają "
             "warunki stopu?")
    sub = [f"Graf metod NDepend (method-loops.py), {len(loops)} najkrótsze pętle {st_type}.{st_method} → "
           + ", ".join(f"{v} ({steps[v]} kroków)" for v, _ in loops) + " → z powrotem.",
           "Klaster = klasa, kolor = jej testy (testability.py). Metody interfejsów złożone w implementacje (DI).",
           "Zielona krawędź: obie klasy są prawdziwymi obiektami w jednym fixture. Zdarzeń i komend nie przenosi "
           "żaden test (brak prawdziwego EventAggregator / CommandQueueManager w testach)."]
    out = header(title, sub, opt(argv, "--rankdir", "TB"))
    areas = defaultdict(list)
    for t in by_type:
        areas[L.area(T[t])].append(t)
    for ai, (a, ts) in enumerate(sorted(areas.items())):
        out.append(f'  subgraph cluster_area_{ai} {{ label=<<B>{esc(a)}</B>> style="dashed" color="#adb5bd" '
                   f'fontsize="10"')
        for t in sorted(ts, key=lambda t: T[t]["name"]):
            (bg, fg), status = D.status(t)
            name = TB.simple(T[t]["name"])
            nc, nf = D.activity(t)
            lines = [f"<B>{esc(name)}</B> [{counts(nc, nf)}]",
                     f'<FONT POINT-SIZE="8">{esc(L.rel(T[t]["file"]).replace("src/NzbDrone.Core/", ""))}</FONT>',
                     f'<FONT POINT-SIZE="8" COLOR="{fg}"><B>{esc(status)}</B></FONT>']
            lines += [f'<FONT POINT-SIZE="8" COLOR="{ORANGE[1]}"><B>{esc(n)}</B></FONT>' for n in notes.get(name, [])]
            out.append(f'    subgraph cluster_t{t} {{ label=<{"<BR/>".join(lines)}> style="rounded,filled" '
                       f'fillcolor="{bg}" color="{fg}" penwidth="1.6"')
            for m in sorted(by_type[t], key=lambda m: M[m]["line"] or 0):
                key = f"{name}.{mname(m)}"
                lab = f"{esc(mname(m))}() <FONT POINT-SIZE=\"7\">:{M[m]['line']}</FONT>"
                stop = stops.get(key, [])
                lab += "".join(f'<BR/><FONT POINT-SIZE="8" COLOR="#c92a2a"><B>STOP: {esc(s)}</B></FONT>' for s in stop)
                extra = ' color="#c92a2a" penwidth="2.2"' if stop else ""
                shape = ' shape="doubleoctagon"' if m == start else ""
                out.append(f'      m{m} [label=<{lab}>{shape}{extra}]')
            out.append("    }")
        out.append("  }")
    together = 0
    for (a, b), k in sorted(edges.items()):
        ta, tb = M[a]["t"], M[b]["t"]
        if k == "dispatch":
            n = msg(a, b)
            col = EVENT if n.endswith("Event") else COMMAND
            out.append(f'  m{a} -> m{b} [label="{esc(n)}" color="{col}" fontcolor="{col}" style="dashed" penwidth="1.6"]')
        elif k == "delegate":
            out.append(f'  m{a} -> m{b} [label="Debouncer" color="{DELEGATE}" fontcolor="{DELEGATE}" style="dotted" '
                       'penwidth="1.6"]')
        elif ta != tb and real[ta] & real[tb]:
            together += 1
            fx = ", ".join(sorted(real[ta] & real[tb])[:2])
            out.append(f'  m{a} -> m{b} [label="razem w: {esc(fx)}" color="{TOGETHER}" fontcolor="{TOGETHER}" '
                       'penwidth="2.6"]')
        else:
            out.append(f"  m{a} -> m{b}")
    out += legend([(GREEN[0], "klasa ma własny fixture (unit)"), (ORANGE[0], "bez fixture'u, testowana tylko pośrednio"),
                   (RED[0], "klasa bez żadnego testu"), ("#ffffff", "STOP: warunek, który przerywa pętlę (odczyt kodu)"),
                   (EVENT, "zdarzenie (PublishEvent → Handle)"), (COMMAND, "komenda (Push → Execute)"),
                   (DELEGATE, "Debouncer (5 s) → metoda z konstruktora"),
                   (TOGETHER, "wywołanie między klasami prawdziwymi w jednym teście")])
    out.append("}")
    print(f"loop: {len(loops)} loops, {len(nodes)} methods in {len(by_type)} classes, {len(edges)} edges "
          f"({together} run together in a test)", file=sys.stderr)
    for v, path in loops:
        print(f"  via {v}: {steps[v]} steps", file=sys.stderr)
    return out


# ---- adapters ---------------------------------------------------------------------------------------------------

CLIENTS_NS = "NzbDrone.Core.Download.Clients"
HTTP_CLIENT = "NzbDrone.Common.Http.IHttpClient"


def adapters_graph(D, argv):
    G, T = D.G, D.G.T
    skip = {s.strip() for s in opt(argv, "--skip", "").split(",") if s.strip()}
    parent = {}
    impls = defaultdict(list)
    for e in G.g["edges"]:
        for v in e["via"]:
            if v["kind"] == "inherits":
                parent[e["from"]] = e["to"]
            if v["kind"] == "implements":
                impls[e["to"]].append(e["from"])
    base = next(t["id"] for t in G.g["types"] if t["name"].startswith("NzbDrone.Core.Download.DownloadClientBase"))
    http = next(t["id"] for t in G.g["types"] if t["name"] == HTTP_CLIENT)

    def is_client(i):
        seen = set()
        while i in parent and i not in seen:
            seen.add(i); i = parent[i]
            if i == base:
                return True
        return False

    def layer_deps(i):
        """Constructor dependencies inside the clients namespace (interfaces and classes: the proxy selectors take
        concrete QBittorrentProxyV1/V2, DownloadStationTaskProxyV1/V2) plus IHttpClient."""
        return [j for _, j, _ in G.ctor_deps(i)
                if j is not None and (j == http or (T[j]["ns"].startswith(CLIENTS_NS) and T[j]["kind"] in ("interface", "class")))]

    def walk(c):
        """Edges client -> ... -> IHttpClient, only those on a path that ends in IHttpClient."""
        edges, q, seen = set(), deque([c]), {c}
        while q:
            a = q.popleft()
            nxt = list(layer_deps(a)) if T[a]["kind"] == "class" else []
            if T[a]["kind"] == "interface":
                nxt = [k for k in impls.get(a, []) if T[k]["kind"] == "class"]
            for j in nxt:
                edges.add((a, j))
                if j != http and j not in seen:
                    seen.add(j); q.append(j)
        reach = {http}
        changed = True
        while changed:  # keep the nodes from which IHttpClient is reachable
            changed = False
            for a, b in edges:
                if b in reach and a not in reach:
                    reach.add(a); changed = True
        return {(a, b) for a, b in edges if a in reach and b in reach}

    def folder(i):
        p = T[i]["ns"].split(".")
        return p[4] if len(p) > 4 else T[i]["ns"]

    clients = [t["id"] for t in G.g["types"] if t["ns"].startswith(CLIENTS_NS) and t["kind"] == "class"
               and not G.tp[t["id"]]["abstract"] and is_client(t["id"])]
    left_out, walks = [], {}
    for c in clients:
        es = walk(c)
        # a client whose only way to IHttpClient is its own constructor (base class: fetching .torrent/.nzb files)
        # has no API adapter: Blackhole, Pneumatic
        if not any(a == c and b != http for a, b in es) or TB.simple(T[c]["name"]) in skip:
            left_out.append(TB.simple(T[c]["name"]))
            continue
        walks[c] = {(a, b) for a, b in es if not (a == c and b == http)}
    # one cluster per group of clients that share proxy classes (Vuze uses the Transmission proxy)
    group = {c: c for c in walks}

    def find(c):
        while group[c] != c:
            c = group[c]
        return c
    owner = {}
    for c, es in walks.items():
        for n in {x for e in es for x in e} - {c, http}:
            if n in owner and find(owner[n]) != find(c):
                group[find(c)] = find(owner[n])
            owner.setdefault(n, c)
    families = defaultdict(lambda: {"clients": [], "ifaces": set(), "impls": set(), "edges": set(), "fixtures": []})
    for c, es in walks.items():
        members = sorted({folder(x) for x in walks if find(x) == find(c)})
        fam = families[" + ".join(members)]
        fam["clients"].append(c)
        fam["edges"] |= es
        for n in {x for e in es for x in e} - {c, http}:
            (fam["ifaces"] if T[n]["kind"] == "interface" else fam["impls"]).add(n)
    for f in D.fixtures:
        if f["subjectId"] is not None:
            for fam in families.values():
                if f["subjectId"] in fam["clients"]:
                    fam["fixtures"].append(f)

    n_impl = sum(len(f["impls"]) for f in families.values())
    tested = sum(1 for f in families.values() for k in f["impls"] if D.status(k)[0] != RED)
    callers = {a for f in families.values() for a, b in f["edges"] if b == http}  # classes that call the API
    callers_tested = sum(1 for k in callers if D.status(k)[0] != RED)
    n_clients = sum(len(f["clients"]) for f in families.values())
    clients_tested = sum(1 for f in families.values() for c in f["clients"] if D.status(c)[0] != RED)
    title = "T3: gdzie kończą się testy klientów pobierania? Czy warstwa proxy (HTTP/JSON) ma jakikolwiek test?"
    sub = [f"Graf NDepend: zależności konstruktorów w {CLIENTS_NS} od klienta do IHttpClient; "
           f"{n_clients} klientów HTTP (z fixture'em {clients_tested}); {len(callers)} klas woła IHttpClient, "
           f"test ma {callers_tested}; razem {n_impl} klas warstwy proxy (z selektorami), test ma {tested}.",
           "Fixture'y z testability.py: GetMock<I…> w pliku fixture'u i Mocker.Resolve<Prawdziwa>(). "
           "Mocki z DownloadClientFixtureBase (IHttpClient, IConfigService…) pominięte.",
           "Pominięci klienci bez proxy (pliki zamiast HTTP): " + ", ".join(sorted(left_out)) + "."]
    out = header(title, sub)
    out.append(f'  http [label=<<B>IHttpClient</B><BR/><FONT POINT-SIZE="8">Common/Http (fasada)</FONT>> '
               f'shape="box" fillcolor="{GRAY[0]}" color="{GRAY[1]}"]')
    for fi, (name, fam) in enumerate(sorted(families.items())):
        files = {G.file(i) for i in set(fam["clients"]) | fam["impls"] | fam["ifaces"]}
        commits = set().union(*[G.fc.get(p, set()) for p in files])
        out.append(f'  subgraph cluster_f{fi} {{ label=<<B>{esc(name)}</B> <FONT POINT-SIZE="8">'
                   f'[{counts(len(commits), len(commits & D.fixes))}]</FONT>> style="rounded" color="#ced4da"')
        for f in fam["fixtures"]:
            out.append(f'    "fx_{f["cls"]}" [label=<<B>{esc(f["cls"])}</B><BR/><FONT POINT-SIZE="8">'
                       f'{pl(f["tests"], "test", "testy", "testów")}</FONT>> shape="note" fillcolor="#e7f5ff" color="#1971c2"]')
        for i in fam["clients"] + sorted(fam["impls"]):
            (bg, fg), status = D.status(i)
            nc, nf = D.activity(i)
            out.append(f'    t{i} [label=<<B>{esc(TB.simple(T[i]["name"]))}</B> <FONT POINT-SIZE="8">[{nc}/{nf}]</FONT>'
                       f'<BR/><FONT POINT-SIZE="8" COLOR="{fg}">{esc(status)}</FONT>> fillcolor="{bg}" color="{fg}"]')
        for i in sorted(fam["ifaces"]):
            mocked = sum(1 for f in D.fixtures if TB.simple(T[i]["name"]) in f["mocks"])
            out.append(f'    t{i} [label=<{esc(TB.simple(T[i]["name"]))}<BR/><FONT POINT-SIZE="8">'
                       + esc("GetMock w fixture'ach: ") + f'{mocked}</FONT>> shape="ellipse" style="filled" '
                       f'fillcolor="{GRAY[0]}" color="{GRAY[1]}"]')
        out.append("  }")
        for a, b in sorted(fam["edges"]):
            dst = "http" if b == http else f"t{b}"
            style = ' style="dashed" arrowhead="empty"' if T[a]["kind"] == "interface" else ""  # interface -> impl
            out.append(f"  t{a} -> {dst} [color=\"#868e96\"{style}]")
        for f in fam["fixtures"]:
            out.append(f'  "fx_{f["cls"]}" -> t{f["subjectId"]} [label="subject" color="#1971c2" fontcolor="#1971c2"]')
            for i in sorted(fam["ifaces"]):
                if TB.simple(T[i]["name"]) in f["mocks"]:
                    out.append(f'  "fx_{f["cls"]}" -> t{i} [label="mock" color="#e8590c" fontcolor="#e8590c" '
                               'style="dashed" constraint="false"]')
            for i in sorted(fam["impls"]):
                if TB.simple(T[i]["name"]) in f["resolves"]:
                    out.append(f'  "fx_{f["cls"]}" -> t{i} [label="prawdziwa instancja" color="{TOGETHER}" '
                               f'fontcolor="{TOGETHER}" penwidth="2.4" constraint="false"]')
                    if "IHttpClient" in f["mocks"]:
                        out.append(f'  "fx_{f["cls"]}" -> http [label="mock" color="#e8590c" fontcolor="#e8590c" '
                                   'style="dashed" constraint="false"]')
    out += legend([(GREEN[0], "klasa z własnym fixture'em"), (ORANGE[0], "prawdziwa instancja tylko w cudzym fixture"),
                   (RED[0], "klasa bez żadnego testu"), (GRAY[0], "interfejs (szew, który testy mockują)"),
                   ("#e7f5ff", "fixture (NUnit); [N/M] = commity / poprawki w oknie mapy")])
    out.append("}")
    print(f"adapters: {len(families)} clusters, {n_clients} clients ({clients_tested} with a fixture), {len(callers)} "
          f"IHttpClient callers ({callers_tested} tested), {n_impl} proxy-layer classes ({tested} tested), left out: "
          f"{', '.join(sorted(left_out))}", file=sys.stderr)
    return out


def main(argv):
    if len(argv) < 4 or argv[1] not in ("loop", "adapters") or "--out" not in argv:
        print(__doc__); return 1
    D = Data(argv[2], argv[3])
    lines = loop_graph(D, argv) if argv[1] == "loop" else adapters_graph(D, argv)
    with open(opt(argv, "--out"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
