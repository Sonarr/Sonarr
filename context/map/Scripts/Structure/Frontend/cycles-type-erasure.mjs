/*
 * Czy importy typów zamykające pętle naprawdę znikają w buildzie? Sprawdzenie empiryczne transformerem Vite.
 *
 * Użycie (z katalogu głównego repo):
 *   node context/map/Scripts/Structure/Frontend/cycles-type-erasure.mjs <tmp>/cruise.json
 *
 * Każdy plik źródłowy przechodzi przez `transformWithOxc` z Vite zainstalowanego w repo (ten sam transformer co
 * w `vite` i `vite build`; Vite 8.3 według dokumentacji przez Context7). Sprawdzane krawędzie:
 *  - krawędzie typów wewnątrz SCC pełnego grafu: oczekiwane REMOVED (import znika z JS);
 *  - krawędzie runtime wewnątrz SCC runtime: oczekiwane KEPT (próba kontrolna detekcji).
 * Kod wyjścia = liczba niezgodności z oczekiwaniem.
 */
import { createRequire } from 'node:module';
import { readFileSync } from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const require = createRequire(import.meta.url);
const L = require('./cycleslib.cjs');
const root = process.cwd();
const { transformWithOxc } = await import(pathToFileURL(createRequire(path.join(root, 'package.json')).resolve('vite')).href);

const cruise = JSON.parse(readFileSync(process.argv[2], 'utf8'));
const { full, runtime, edges } = L.loadGraph(cruise);
const sccOf = (comps) => { const m = new Map(); comps.forEach((c, i) => c.forEach((f) => m.set(f, i))); return m; };
const fullScc = sccOf(L.scc(full));
const rtScc = sccOf(L.scc(runtime));
const same = (m, e) => m.has(e.from) && m.get(e.from) === m.get(e.to);

const checks = [...edges.values()]
  .filter((e) => (!e.runtime && same(fullScc, e)) || (e.runtime && same(rtScc, e)))
  .map((e) => ({ e, expect: e.runtime ? 'KEPT' : 'REMOVED' }));

const esc = (x) => x.replace(/[.*+?^${}()|[\]\\/]/g, '\\$&');
const cache = new Map();
let mismatches = 0;
console.log('| Wynik | Oczekiwane | Plik | Import |\n|---|---|---|---|');
for (const { e, expect } of checks) {
  if (!cache.has(e.from)) {
    const src = readFileSync(path.join(root, e.from), 'utf8');
    cache.set(e.from, (await transformWithOxc(src, path.join(root, e.from))).code);
  }
  const code = cache.get(e.from);
  const kept = [...e.specifiers].some((spec) => new RegExp(`(?:from|import)\\s*\\(?\\s*["']${esc(spec)}["']`).test(code));
  const got = kept ? 'KEPT' : 'REMOVED';
  if (got !== expect) mismatches++;
  console.log(`| ${got}${got !== expect ? ' ⚠' : ''} | ${expect} | ${L.short(e.from)} | \`${[...e.specifiers].join('`, `')}\` |`);
}
console.log(`\n${checks.length} krawędzi, niezgodności: ${mismatches}.`);
process.exit(mismatches);
