'use strict';
/*
 * Symulacja kolejności ładowania modułów ES przez splot runtime: czy kod wykonywany przy ładowaniu modułu
 * (np. mapa komponentów na poziomie pliku) może trafić na jeszcze niezainicjowany import (TDZ, ReferenceError)?
 *
 * Użycie (z katalogu głównego repo):
 *   node context/map/Scripts/Structure/Frontend/cycles-load-order.cjs <tmp>/cruise.json \
 *     --module Components/Form/FormInput.tsx \
 *     --needs Components/Form/PathInput.tsx,Components/Form/Select/RootFolderSelectInput.tsx \
 *     [--entry index.ts,bootstrap.tsx]
 *
 *  --module  plik, który przy ładowaniu (na poziomie modułu) czyta importy z --needs; znalezione ręcznie,
 *            np. `const componentMap = { path: PathInput, ... }` w FormInput.tsx;
 *  --needs   importy czytane przy ładowaniu --module;
 *  --entry   wejście aplikacji: index.ts dynamicznie importuje bootstrap.tsx, więc ładowane po kolei.
 *
 * Model: ESM wykonuje moduł po wykonaniu jego importów (DFS post-order) w kolejności deklaracji w pliku.
 * Importy typów są pomijane, bo Oxc je usuwa (cycles-type-erasure.mjs). Kolejność deklaracji jest brana regexem
 * ze źródła, a dynamiczne importy nie są śledzone (w frontend/src są 3). To przybliżenie, a nie wykonanie aplikacji.
 * Problem: --module wykonuje się, gdy któryś plik z --needs jest dopiero w trakcie ładowania (na stosie).
 */
const fs = require('fs');
const path = require('path');
const L = require('./cycleslib.cjs');

const cruise = require(path.resolve(process.argv[2]));
const P = (x) => L.SRC + x;
const MOD = P(L.arg('--module', 'Components/Form/FormInput.tsx'));
const NEEDS = L.arg('--needs', 'Components/Form/PathInput.tsx,Components/Form/Select/RootFolderSelectInput.tsx').split(',').map(P);
const ENTRY = L.arg('--entry', 'index.ts,bootstrap.tsx').split(',').map(P);

const esc = (x) => x.replace(/[.*+?^${}()|[\]\\/]/g, '\\$&');
const deps = new Map();
for (const m of cruise.modules) {
  if (!m.source.startsWith(L.SRC)) continue;
  let src = '';
  try { src = fs.readFileSync(m.source, 'utf8'); } catch { /* moduł bez pliku */ }
  const list = m.dependencies
    .filter((d) => !L.isTypeDep(d) && !d.dynamic && d.resolved.startsWith(L.SRC))
    .map((d) => { const r = new RegExp(`(?:from|import)\\s*["']${esc(d.module)}["']`).exec(src); return { to: d.resolved, pos: r ? r.index : Infinity }; })
    .sort((a, b) => a.pos - b.pos);
  deps.set(m.source, [...new Set(list.map((x) => x.to))]);
}

function simulate(entries, knot) {
  const state = new Map();
  let problem = null, firstKnot = null;
  const visit = (v, parent) => {
    if (state.has(v)) return;
    if (!firstKnot && knot.has(v)) firstKnot = { file: v, importer: parent };
    state.set(v, 'w trakcie');
    for (const w of deps.get(v) || []) visit(w, v);
    if (v === MOD && !problem) {
      const bad = NEEDS.filter((n) => state.get(n) !== 'gotowy');
      if (bad.length) problem = `${L.short(MOD)} przy ładowaniu czyta niezainicjowane: ${bad.map(L.short).join(', ')}`;
    }
    state.set(v, 'gotowy');
  };
  for (const e of entries) visit(e, null);
  return { problem, firstKnot };
}

const knotList = L.scc(L.loadGraph(cruise).runtime).find((c) => c.includes(MOD));
if (!knotList) { console.log(`${L.short(MOD)} nie należy do żadnego splotu runtime.`); process.exit(0); }
const knot = new Set(knotList);

console.log(`## Kolejność ładowania przez splot runtime (${knot.size} plików)\n`);
const app = simulate(ENTRY, knot);
console.log(`Aplikacja (${ENTRY.map(L.short).join(' → ')}): pierwszy plik splotu to ${L.short(app.firstKnot.file)}` +
  ` (importowany przez ${app.firstKnot.importer ? L.short(app.firstKnot.importer) : '—'}); ${app.problem || 'problemu brak'}.\n`);
console.log('| Hipotetyczne pierwsze wejście do splotu | Wynik | Bezpośredni importerzy spoza splotu |\n|---|---|---|');
for (const k of knotList) {
  const r = simulate([k], knot);
  const importers = [...deps].filter(([f, ds]) => !knot.has(f) && ds.includes(k)).map(([f]) => L.short(f));
  console.log(`| ${L.short(k)} | ${r.problem ? `**błąd**: ${r.problem}` : 'ok'} | ${importers.length > 3 ? `${importers.length} plików` : importers.join(', ') || '—'} |`);
}
