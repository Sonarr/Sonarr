"""Runtime loops at METHOD level around the active areas, from the NDepend export (export-graph.sh, "methods").

Edges between application methods:
  call      m -> c            NDepend MethodsCalled (lambdas are merged into their method)
  impl      I.M -> C.M        C.M overrides / implements I.M (DI and virtual dispatch: any implementation can run)
  dispatch  m -> Handle(X)    m calls the constructor of XxxEvent / XxxCommand (`new X(...)` before PublishEvent / Push);
                              the target is every Handle(X) / HandleAsync(X) (events) or Execute(X) (commands)
  delegate  m -> C.target     m calls Debouncer.Execute and C's constructor passes C.target to the Debouncer

Left out on purpose: calls into NzbDrone.Core.Messaging.* / NzbDrone.Common.Messaging.* (EventAggregator, command
queue: their dynamic dispatch is the `dispatch` edge) and implementations of the generic IHandle<T> / IHandleAsync<T> /
IExecute<T> interfaces (otherwise every publisher would reach every handler). Generic events (ModelEvent<T>,
ProviderUpdatedEvent<T>) are not followed. Handlers are matched by the simple name of the message type.

Prints, for every mutual pair (same pairs as cycles.py), the shortest method loop that leaves one side and comes
back: first inside the pair, then anywhere.

Usage: python -I method-loops.py <graph.json> [--areas "Core/A,Core/B"] [--max 14]
"""
import os
import sys
from collections import defaultdict, deque

sys.dont_write_bytecode = True  # no __pycache__ in the scripts folder
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I drops the script directory
from cycleslib import area, load, method_edges, mutual_pairs, parse_areas, rel  # noqa: E402

g, T = load(sys.argv[1])
if "methods" not in g:
    sys.exit("graph.json has no 'methods' - re-run export-graph.sh")
ACTIVE = parse_areas(sys.argv)
MAX = int(sys.argv[sys.argv.index("--max") + 1]) if "--max" in sys.argv else 14
M, EDGE = method_edges(g, T)   # edge rules: see the docstring above and cycleslib.method_edges


def tof(mid):
    return T[M[mid]["t"]]


def simple(t):
    return t["name"].split(".")[-1]


def label(mid):
    m = M[mid]
    return f'{tof(mid)["name"].replace("NzbDrone.Core.", "")}.{m["name"].split("(")[0]}'


def where(mid):
    m = M[mid]
    return f'{rel(m["file"]).replace("src/NzbDrone.Core/", "")}:{m["line"]}' if m.get("file") else "?"


OUT = defaultdict(list)
for a, b in EDGE:
    OUT[a].append(b)


def bfs(src, scope):
    prev = {src: None}
    q = deque([src])
    while q:
        v = q.popleft()
        for w in OUT[v]:
            if w not in prev and (scope is None or w in scope):
                prev[w] = v
                q.append(w)
    return prev


def path(prev, dst):
    p = []
    while dst is not None:
        p.append(dst)
        dst = prev[dst]
    return p[::-1]


def smallest_loop(xs, ys, scope):
    cross = defaultdict(list)
    for (a, b) in EDGE:
        if a in xs and b in ys:
            cross[b].append(a)
    best = None
    for b, sources in cross.items():
        prev = bfs(b, scope)
        for a in sources:
            if a in prev:
                p = [a] + path(prev, a)
                if len(p) - 1 <= MAX and (best is None or len(p) < len(best)):
                    best = p
    return best


def show(title, loop):
    if not loop:
        print(f"   {title}: no loop (<= {MAX} steps)")
        return
    print(f"   {title}: {len(loop) - 1} steps, {len({M[i]['t'] for i in loop})} types")
    for s, d in zip(loop, loop[1:]):
        print(f"      {label(s)} @ {where(s)}  --{EDGE[(s, d)]}-->  {label(d)}")


def methods_of(unit, value):
    return {mid for mid in M if unit(tof(mid)) == value}


print("edges:", {k: sum(1 for v in EDGE.values() if v == k) for k in ("call", "impl", "dispatch", "delegate")})
area_pairs, ns_pairs = mutual_pairs(T, g["edges"], ACTIVE)
for unit, pairs in ((area, area_pairs), (lambda t: t["ns"], ns_pairs)):
    for x, y in pairs:
        xs, ys = methods_of(unit, x), methods_of(unit, y)
        print(f"\n## {x} <-> {y}")
        show("inside the pair", smallest_loop(xs, ys, xs | ys))
        show("anywhere", smallest_loop(xs, ys, None))
