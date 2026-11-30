"""Shared helpers for the backend structure analyses on the NDepend type graph (see export-graph.sh)."""
import json
import os
import re
from collections import Counter, defaultdict, deque

# Active backend areas from artifact-1-territory.md (one level under the project, like the territory map).
ACTIVE = ["Core/Download", "Core/MediaFiles", "Core/Parser"]


def load(path):
    g = json.load(open(path, encoding="utf-8"))
    return g, {t["id"]: t for t in g["types"]}


def parse_areas(argv):
    """--areas "Core/A,Core/B" overrides ACTIVE."""
    if "--areas" in argv:
        return [a.strip() for a in argv[argv.index("--areas") + 1].split(",") if a.strip()]
    return list(ACTIVE)


PROJECT_AREAS = {"Sonarr.Core": "Core", "Sonarr.Common": "Common"}  # assembly -> area prefix (folder level)


def area(t):
    """NzbDrone.Core.X.Y -> Core/X, NzbDrone.Common.X.Y -> Common/X (the project namespace itself -> .../(root));
    other assemblies -> assembly name. Common cannot reference Core, so splitting it changes no Core pair."""
    prefix = PROJECT_AREAS.get(t["asm"])
    if prefix:
        p = t["ns"].split(".")
        return f"{prefix}/" + (p[2] if len(p) > 2 else "(root)")
    return t["asm"]


def rel(path):
    return re.sub(r"^.*?/src/", "src/", path) if path else "?"


def local_path(path):
    """NDepend stores the paths of the WSL build (/mnt/f/...); on Windows map them back to F:/..."""
    if not path or os.path.exists(path):
        return path
    return re.sub(r"^/mnt/([a-z])/", lambda m: m.group(1).upper() + ":/", path)


def short(T, i):
    return T[i]["name"].replace("NzbDrone.Core.", "")


def level_weights(T, edges, key):
    """Number of type -> type edges between units (key(type) -> unit), self edges dropped."""
    w = Counter()
    for e in edges:
        a, b = key(T[e["from"]]), key(T[e["to"]])
        if a != b:
            w[(a, b)] += 1
    return w


def adjacency(pairs):
    adj = defaultdict(list)
    for a, b in pairs:
        adj[a].append(b)
    return adj


def scc(nodes, adj):
    """Strongly connected components (iterative Tarjan)."""
    index, low, on, stack, comps = {}, {}, set(), [], []
    counter = 0
    for root in nodes:
        if root in index:
            continue
        index[root] = low[root] = counter; counter += 1
        stack.append(root); on.add(root)
        work = [(root, iter(adj.get(root, ())))]
        while work:
            v, it = work[-1]
            w = next(it, None)
            if w is not None:
                if w not in index:
                    index[w] = low[w] = counter; counter += 1
                    stack.append(w); on.add(w)
                    work.append((w, iter(adj.get(w, ()))))
                elif w in on:
                    low[v] = min(low[v], index[w])
                continue
            work.pop()
            if work:
                low[work[-1][0]] = min(low[work[-1][0]], low[v])
            if low[v] == index[v]:
                comp = []
                while True:
                    x = stack.pop(); on.discard(x); comp.append(x)
                    if x == v:
                        break
                comps.append(comp)
    return comps


def shortest(adj, src, dst, allowed=None):
    """Shortest path src ~> dst (BFS), optionally only through nodes in `allowed`."""
    prev = {src: None}
    q = deque([src])
    while q:
        v = q.popleft()
        if v == dst:
            path = []
            while v is not None:
                path.append(v); v = prev[v]
            return path[::-1]
        for w in adj.get(v, ()):
            if w not in prev and (allowed is None or w in allowed):
                prev[w] = v; q.append(w)
    return None


METHOD_SKIP_NS = ("NzbDrone.Core.Messaging", "NzbDrone.Common.Messaging")
GENERIC_HANDLERS = re.compile(r"\.I(Handle|HandleAsync|Execute)<")


def method_edges(g, T):
    """Method -> method edges of the NDepend export ("methods"), as described in method-loops.py:
    call (MethodsCalled), impl (interface/base method -> implementation), dispatch (`new XxxEvent`/`new XxxCommand` ->
    Handle(Xxx)/HandleAsync(Xxx)/Execute(Xxx)) and delegate (Debouncer.Execute -> the method the constructor hands to
    the Debouncer). Calls into the messaging namespaces and implementations of the generic IHandle<T>/IExecute<T> are
    left out. Returns (M, EDGE): methods by id and {(from, to): kind}."""
    M = {m["id"]: m for m in g["methods"]}

    def tof(mid):
        return T[M[mid]["t"]]

    def simple(t):
        return t["name"].split(".")[-1]

    handlers = defaultdict(list)          # (kind, message simple name) -> handler methods
    for mid, m in M.items():
        hm = re.match(r"^(Handle|HandleAsync|Execute)\((\w+)\)$", m["name"])
        if hm:
            kind = "command" if hm.group(1) == "Execute" else "event"
            handlers[(kind, hm.group(2))].append(mid)

    debouncer_targets = defaultdict(list)  # type id -> own methods its constructors hand to a delegate
    for mid, m in M.items():
        if m["name"].startswith(".ctor"):
            # NDepend lists a method group passed as a delegate (`new Debouncer(QueueRefresh, ...)`) either as called
            # or only as used, so take both, limited to the constructor's own class
            for r in m["calls"] + m.get("refs", []):
                if M[r]["t"] == m["t"] and not M[r]["name"].startswith(".ctor"):
                    debouncer_targets[m["t"]].append(r)

    EDGE = {}
    for mid, m in M.items():
        for c in m["calls"]:
            ct = tof(c)
            name = M[c]["name"]
            if name.startswith(".ctor") and re.search(r"(Event|Command)$", ct["name"]) and "<" not in ct["name"]:
                kind = "event" if ct["name"].endswith("Event") else "command"
                for h in handlers.get((kind, simple(ct)), []):
                    EDGE.setdefault((mid, h), "dispatch")
                continue
            if simple(ct) == "Debouncer" and name.startswith("Execute"):
                for d in debouncer_targets.get(m["t"], []):
                    EDGE.setdefault((mid, d), "delegate")
                continue
            if ct["ns"].startswith(METHOD_SKIP_NS):
                continue
            EDGE.setdefault((mid, c), "call")
        for b in m["base"]:
            if not GENERIC_HANDLERS.search("." + tof(b)["name"]):
                EDGE.setdefault((b, mid), "impl")
    return M, EDGE


def mutual_pairs(T, edges, active):
    """Mutually dependent (area, area) pairs touching an active area, and (namespace, namespace) pairs inside one."""
    wa = level_weights(T, edges, area)
    area_pairs = sorted({tuple(sorted((a, b))) for (a, b) in wa if (b, a) in wa and (a in active or b in active)})
    ns_pairs = []
    for act in active:
        wn = Counter()
        for e in edges:
            x, y = T[e["from"]], T[e["to"]]
            if area(x) == act and area(y) == act and x["ns"] != y["ns"]:
                wn[(x["ns"], y["ns"])] += 1
        ns_pairs += sorted({tuple(sorted((a, b))) for (a, b) in wn if (b, a) in wn})
    return area_pairs, ns_pairs
