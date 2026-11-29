'use strict';
/*
 * Macierz importów folderów najwyższego poziomu pod frontend/src. Z niej wyznaczono warstwy w layerslib.cjs.
 *
 * Użycie (z katalogu głównego repo):
 *   npx depcruise frontend/src -T json -f <tmp>/cruise.json
 *   node context/map/Scripts/Structure/Frontend/layers-matrix.cjs <tmp>/cruise.json
 *
 * Dla każdego folderu wypisuje:
 *  - z ilu folderów jest importowany (in) i do ilu sam sięga (out);
 *  - liczbę importów runtime/typów w obie strony;
 *  - dla folderów bazy i infrastruktury: dokąd idą ich importy.
 * Folder importowany przez wiele folderów, który sam prawie nic nie importuje w runtime, leży nisko.
 * Na końcu: pliki o największym fan-in (liczba folderów-importerów), gdzie widać rejestry i huby.
 */
const path = require('path');
const L = require('./cycleslib.cjs');

const c = require(path.resolve(process.argv[2]));
const { edges } = L.loadGraph(c);
const top = (p) => { const s = L.short(p).split('/'); return s.length === 1 ? '(root)' : s[0]; };
const out = {}, inn = {};
const add = (o, a, b, rt) => { o[a] = o[a] || {}; o[a][b] = o[a][b] || [0, 0]; o[a][b][rt ? 0 : 1]++; };
for (const e of edges.values()) {
  const a = top(e.from), b = top(e.to);
  if (a !== b) { add(out, a, b, e.runtime); add(inn, b, a, e.runtime); }
}
const sum = (o) => Object.values(o || {}).reduce((s, [r, t]) => [s[0] + r, s[1] + t], [0, 0]);
const folders = [...new Set([...Object.keys(out), ...Object.keys(inn)])].map((f) => ({
  f, inFrom: Object.keys(inn[f] || {}).length, outTo: Object.keys(out[f] || {}).length, in: sum(inn[f]), out: sum(out[f]),
})).sort((a, b) => (b.inFrom - b.outTo) - (a.inFrom - a.outTo));

console.log('| Folder | Importowany z (folderów) | Importuje (folderów) | Importy do środka runtime/typy | Importy na zewnątrz runtime/typy |\n|---|---|---|---|---|');
for (const r of folders) console.log(`| ${r.f} | ${r.inFrom} | ${r.outTo} | ${r.in[0]}/${r.in[1]} | ${r.out[0]}/${r.out[1]} |`);

console.log('\nDokąd importują foldery bazy i infrastruktury (runtime/typy):');
for (const f of ['typings', 'Utilities', 'Helpers', 'App', 'Components']) {
  const o = Object.entries(out[f] || {}).sort((a, b) => b[1][0] + b[1][1] - a[1][0] - a[1][1]);
  console.log(`- ${f}: ${o.map(([k, [r, t]]) => `${k} ${r}/${t}`).join(', ') || '—'}`);
}

console.log('\nPliki o największym fan-in (folderów-importerów, importów, w tym runtime):');
const fin = {};
for (const e of edges.values()) {
  if (top(e.from) === top(e.to)) continue;
  const x = (fin[e.to] = fin[e.to] || { f: new Set(), n: 0, rt: 0 });
  x.f.add(top(e.from)); x.n++; if (e.runtime) x.rt++;
}
Object.entries(fin).sort((a, b) => b[1].f.size - a[1].f.size).slice(0, 20)
  .forEach(([k, v]) => console.log(`- ${L.short(k)}: ${v.f.size} folderów, ${v.n} importów (${v.rt} runtime)`));
