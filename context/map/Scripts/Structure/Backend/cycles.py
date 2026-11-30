"""Static cycles around the active areas on the NDepend type graph (output of export-graph.sh).

Sections (all by default, or pick one):
  overview   assembly cycles, area cycles in Sonarr.Core, mutual area pairs of each active area (edge counts)
  namespaces namespace cycles and mutual namespace pairs inside each active area
  pairs      for every mutual pair: the thin direction (fewer type->type edges) with evidence, and the smallest
             type-level loop through a thin edge (first inside the pair, then anywhere). "none" means the cycle
             exists only between folders/namespaces: different types make each direction.
  types      type-level cycles (SCC of the type graph) that contain a type of an active area

Usage: python -I cycles.py <graph.json> [overview|namespaces|pairs|types] [--areas "Core/A,Core/B"]
"""
import os
import sys
from collections import Counter

sys.dont_write_bytecode = True  # no __pycache__ in the scripts folder
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I drops the script directory
from cycleslib import (adjacency, area, level_weights, load, mutual_pairs, parse_areas, rel, scc,  # noqa: E402
                       short, shortest)

g, T = load(sys.argv[1])
WHAT = sys.argv[2] if len(sys.argv) > 2 and not sys.argv[2].startswith("--") else "all"
ACTIVE = parse_areas(sys.argv)
E = g["edges"]
EDGE = {(e["from"], e["to"]): e for e in E}
ADJ = adjacency(EDGE)


def via(a, b, n=2):
    e = EDGE[(a, b)]
    vs = e["via"][:n]
    if not vs:
        return "signature / generic argument only"
    s = "; ".join(f'{v["kind"]} {v["member"].split("(")[0]} @ {rel(v["file"]).split("/")[-1]}:{v["line"]}' for v in vs)
    return s + (f" (+{e['nVia'] - len(vs)})" if e["nVia"] > len(vs) else "")


def overview():
    w = level_weights(T, E, lambda t: t["asm"])
    nodes = sorted({t["asm"] for t in T.values()})
    print("## Assembly cycles:", [c for c in scc(nodes, adjacency(w)) if len(c) > 1] or "none")
    w = level_weights(T, E, area)
    nodes = sorted({area(t) for t in T.values()})
    big = [c for c in scc(nodes, adjacency(w)) if len(c) > 1]
    print(f"## Area cycles (Core/X, Common/X): {[len(c) for c in big]} areas; active inside: "
          f"{[a for a in ACTIVE if any(a in c for c in big)]}")
    for a in ACTIVE:
        pairs = [(b, w[(a, b)], w[(b, a)]) for b in nodes if b != a and w[(a, b)] and w[(b, a)]]
        print(f"\n### {a}: mutual with {len(pairs)} areas  (edges {a} -> B | B -> {a})")
        for b, ab, ba in sorted(pairs, key=lambda p: min(p[1], p[2])):
            print(f"   {b:30s} {ab:4d} | {ba:4d}")


def namespaces():
    for a in ACTIVE:
        sub = {t["ns"] for t in T.values() if area(t) == a}
        wn = Counter()
        for e in E:
            x, y = T[e["from"]], T[e["to"]]
            if area(x) == a and area(y) == a and x["ns"] != y["ns"]:
                wn[(x["ns"], y["ns"])] += 1
        comps = [sorted(c) for c in scc(sorted(sub), adjacency(wn)) if len(c) > 1]
        print(f"\n## {a}: {len(sub)} namespaces, cycles: {len(comps)}")
        for c in comps:
            print(f"   {len(c)}: {', '.join(n.replace('NzbDrone.Core.', '') for n in c)}")
        for x, y in sorted({tuple(sorted(p)) for p in wn if (p[1], p[0]) in wn}, key=lambda p: min(wn[p], wn[p[::-1]])):
            print(f"   mutual {x.replace('NzbDrone.Core.', '')} -> {y.replace('NzbDrone.Core.', '')}: "
                  f"{wn[(x, y)]} | back {wn[(y, x)]}")


def pair(unit, x, y):
    xs = {i for i, t in T.items() if unit(t) == x}
    ys = {i for i, t in T.items() if unit(t) == y}
    xy = [k for k in EDGE if k[0] in xs and k[1] in ys]
    yx = [k for k in EDGE if k[0] in ys and k[1] in xs]
    thin = yx if len(yx) <= len(xy) else xy
    src, dst = (y, x) if thin is yx else (x, y)
    print(f"\n## {x} -> {y}: {len(xy)} edges ({len({a for a, _ in xy})} types) | "
          f"back: {len(yx)} edges ({len({a for a, _ in yx})} types) | thin: {src} -> {dst}")
    for a, b in sorted(thin, key=lambda k: short(T, k[0]))[:10]:
        print(f"   thin  {short(T, a)} -> {short(T, b)}  [{via(a, b)}]")
    if len(thin) > 10:
        print(f"   ... +{len(thin) - 10} more")
    best = None
    for scope_name, scope in (("pair", xs | ys), ("anywhere", None)):
        for a, b in thin:
            p = shortest(ADJ, b, a, scope)
            if p and (best is None or len(p) < len(best[1])):
                best = (scope_name, p, a)
        if best:
            break
    if not best:
        print("   smallest type loop: none (folder/namespace-level cycle only)")
        return
    scope_name, p, a = best
    loop = [a] + p
    print(f"   smallest type loop: {len(loop) - 1} types (scope={scope_name})")
    for s, d in zip(loop, loop[1:]):
        print(f"      {short(T, s)} -> {short(T, d)}  [{via(s, d, 1)}]")


def pairs():
    area_pairs, ns_pairs = mutual_pairs(T, E, ACTIVE)
    for x, y in area_pairs:
        pair(area, x, y)
    for x, y in ns_pairs:
        pair(lambda t: t["ns"], x, y)


def types():
    comps = [c for c in scc(list(T), ADJ) if len(c) > 1]
    hit = [c for c in comps if any(area(T[i]) in ACTIVE for i in c)]
    print(f"## Type-level cycles: {len(comps)} in the graph, {len(hit)} touch the active areas")
    for c in sorted(hit, key=len, reverse=True):
        members = set(c)
        a = c[0]
        best = None
        for b in ADJ.get(a, ()):
            if b in members:
                p = shortest(ADJ, b, a, members)
                if p and (best is None or len(p) < len(best)):
                    best = p
        print(f"\n   {len(c)} types: {', '.join(sorted(short(T, i) for i in c))}")
        for s, d in zip([a] + best, best):
            print(f"      {short(T, s)} -> {short(T, d)}  [{via(s, d, 1)}]")


sections = {"overview": overview, "namespaces": namespaces, "pairs": pairs, "types": types}
for name, fn in sections.items():
    if WHAT in ("all", name):
        print(f"\n# {name}")
        fn()
