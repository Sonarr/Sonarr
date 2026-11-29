'use strict';
/*
 * Wspólne funkcje skryptów cykli zależności frontendu (cycles*.cjs / cycles*.mjs).
 *
 * Wejście: JSON z dependency-cruisera (`npx depcruise frontend/src -T json -f cruise.json`) liczony na PEŁNYM
 * `frontend/src`. Cykle wychodzące poza obszar giną przy `--include-only`, więc filtrujemy dopiero wynik.
 *
 * - krawędź typu: każdy import między parą plików ma typ `type-only` (`import type`) albo `pre-compilation-only`
 *   (zwykły `import` samych typów, który TS i Oxc usuwają). Wymaga `tsPreCompilationDeps: 'specify'` w configu;
 * - krawędź runtime: co najmniej jeden import między parą plików zostaje w JS;
 * - obszar: dwa poziomy pod `frontend/src` (np. `Series/Index`), tak jak w artifact-1-territory.md.
 *   Plik leżący bezpośrednio w folderze najwyższego poziomu to `<folder> (luzem)`, np. `Components (luzem)`.
 */
const SRC = 'frontend/src/';

const isTypeDep = (d) => d.dependencyTypes.some((t) => t === 'type-only' || t === 'pre-compilation-only');
const short = (p) => (p.startsWith(SRC) ? p.slice(SRC.length) : p);

function area(p) {
  const parts = short(p).split('/');
  if (parts.length === 1) return parts[0];
  if (parts.length === 2) return `${parts[0]} (luzem)`;
  return parts.slice(0, 2).join('/');
}

/** Graf plików z frontend/src. full: wszystkie krawędzie, runtime: bez krawędzi typów. */
function loadGraph(cruise) {
  const edges = new Map(); // "from>to" -> {from, to, runtime, specifiers:Set}
  const full = new Map();
  const runtime = new Map();
  for (const m of cruise.modules) {
    if (!m.source.startsWith(SRC)) continue;
    full.set(m.source, full.get(m.source) || new Set());
    runtime.set(m.source, runtime.get(m.source) || new Set());
    for (const d of m.dependencies) {
      if (!d.resolved.startsWith(SRC)) continue;
      const k = `${m.source}>${d.resolved}`;
      const e = edges.get(k) || { from: m.source, to: d.resolved, runtime: false, specifiers: new Set() };
      e.runtime = e.runtime || !isTypeDep(d);
      e.specifiers.add(d.module);
      edges.set(k, e);
    }
  }
  for (const e of edges.values()) {
    full.get(e.from).add(e.to);
    if (e.runtime) runtime.get(e.from).add(e.to);
  }
  return { full, runtime, edges };
}

/** Silnie spójne składowe (Tarjan), tylko te z co najmniej dwoma plikami. */
function scc(adj) {
  let i = 0;
  const idx = new Map(), low = new Map(), stack = [], on = new Set(), out = [];
  function visit(v) {
    idx.set(v, i); low.set(v, i); i++;
    stack.push(v); on.add(v);
    for (const w of adj.get(v) || []) {
      if (!idx.has(w)) { visit(w); low.set(v, Math.min(low.get(v), low.get(w))); }
      else if (on.has(w)) low.set(v, Math.min(low.get(v), idx.get(w)));
    }
    if (low.get(v) === idx.get(v)) {
      const comp = [];
      let w;
      do { w = stack.pop(); on.delete(w); comp.push(w); } while (w !== v);
      if (comp.length > 1) out.push(comp.sort());
    }
  }
  for (const v of adj.keys()) if (!idx.has(v)) visit(v);
  return out.sort((a, b) => b.length - a.length);
}

/** Najkrótsza ścieżka a -> b (BFS) albo null. */
function shortestPath(adj, a, b) {
  const prev = new Map([[a, null]]);
  const q = [a];
  while (q.length) {
    const v = q.shift();
    if (v === b) break;
    for (const w of adj.get(v) || []) if (!prev.has(w)) { prev.set(w, v); q.push(w); }
  }
  if (!prev.has(b)) return null;
  const path = [];
  for (let v = b; v !== null; v = prev.get(v)) path.unshift(v);
  return path;
}

/**
 * Wszystkie pętle elementarne w składowej (każda pętla raz, zaczynając od najmniejszego węzła).
 * Przeszukiwanie pełne, więc tylko dla małych składowych; `limit` ogranicza liczbę pętli.
 */
function elementaryCycles(adj, nodes, limit = 200) {
  const inside = new Set(nodes);
  const cycles = [];
  for (const s of [...nodes].sort()) {
    const path = [s], onPath = new Set([s]);
    (function dfs(v) {
      for (const w of adj.get(v) || []) {
        if (cycles.length >= limit || !inside.has(w)) continue;
        if (w === s) { cycles.push([...path]); continue; }
        if (w < s || onPath.has(w)) continue;
        path.push(w); onPath.add(w); dfs(w); path.pop(); onPath.delete(w);
      }
    })(s);
  }
  return cycles.sort((a, b) => a.length - b.length);
}

/** Krawędzie (from>to) jednego naruszenia cyklu z dependency-cruisera. */
function violationEdges(v) {
  const out = [];
  let prev = v.from;
  for (const step of v.cycle) {
    out.push({ key: `${prev}>${step.name}`, type: isTypeDep(step) });
    prev = step.name;
  }
  return out;
}

function arg(name, def) {
  const i = process.argv.indexOf(name);
  return i > 0 ? process.argv[i + 1] : def;
}

module.exports = { SRC, isTypeDep, short, area, loadGraph, scc, shortestPath, elementaryCycles, violationEdges, arg };
