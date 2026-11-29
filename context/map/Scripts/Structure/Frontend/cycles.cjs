'use strict';
/*
 * Cykle zależności frontendu rozdzielone na runtime i same typy, zawężone do aktywnych obszarów mapy terytorium.
 *
 * Użycie (z katalogu głównego repo):
 *   npx depcruise frontend/src -T json -f <tmp>/cruise.json
 *   node context/map/Scripts/Structure/Frontend/cycles.cjs <tmp>/cruise.json [--areas "Components/Form,Series/Index,..."]
 *
 * Co liczy (Markdown na stdout):
 *  1. silnie spójne składowe (SCC) na pełnym grafie i na grafie tylko z krawędzi runtime;
 *  2. pętle elementarne w każdej składowej runtime, czyli najmniejsze realne pętle;
 *  3. jak dependency-cruiser zgłosił każdą krawędź splotu runtime. Reguły w .dependency-cruiser.cjs pokazują jedną
 *     ścieżkę na krawędź, więc część krawędzi runtime trafia do `no-circular-type-only` albo nie trafia nigdzie;
 *  4. krawędzie typów, które zamykają pętle: najmniejsza pętla przez nie i liczba naruszeń, które przez nie przechodzą
 *     (pętla dwóch plików rozdmuchana importami typów do 10 węzłów to nadal pętla dwóch plików);
 *  5. co zostaje po usunięciu krawędzi typu z największą liczbą naruszeń;
 *  6. aktywne obszary: udział w SCC i importy runtime do splotów;
 *  7. katalogi builda (dist/build/_output) i to, czy w ogóle są w grafie.
 */
const L = require('./cycleslib.cjs');

const file = process.argv[2];
if (!file) { console.error('użycie: node cycles.cjs <cruise.json> [--areas "A,B"]'); process.exit(2); }
const cruise = require(require('path').resolve(file));
const ACTIVE = L.arg('--areas', 'Components/Form,Components/Page,Components (luzem),Series/Index,Series/Details').split(',');

const { full, runtime, edges } = L.loadGraph(cruise);
const s = L.short;
const pl = (n) => `${n} ${n === 1 ? 'plik' : [2, 3, 4].includes(n % 10) && ![12, 13, 14].includes(n % 100) ? 'pliki' : 'plików'}`;
const areasOf = (files) => [...new Set(files.map(L.area))].sort();
const mark = (as) => as.map((a) => (ACTIVE.includes(a) ? `**${a}**` : a)).join(', ');
const circ = cruise.summary.violations.filter((v) => v.rule.name.startsWith('no-circular'));
const reported = new Map(circ.map((v) => [`${v.from}>${v.to}`, v.rule.name]));

console.log(`# Cykle zależności: ${cruise.summary.totalCruised} modułów, ${cruise.summary.totalDependenciesCruised} zależności`);
console.log(`\nAktywne obszary: ${ACTIVE.join(', ')}. Naruszenia cykli w raporcie dependency-cruisera: ${circ.length}` +
  ` (${['no-circular-at-runtime', 'no-circular-type-only'].map((r) => `${r} ${circ.filter((v) => v.rule.name === r).length}`).join(', ')}).`);

// 1. SCC
const fullScc = L.scc(full);
const rtScc = L.scc(runtime);
for (const [title, comps] of [['pełny graf', fullScc], ['tylko krawędzie runtime', rtScc]]) {
  console.log(`\n## 1. SCC: ${title} (${comps.length})\n\n| Plików | Obszary (aktywne pogrubione) |\n|---|---|`);
  for (const c of comps) console.log(`| ${c.length} | ${mark(areasOf(c))} |`);
}

// 2-3. Sploty runtime
rtScc.forEach((comp, n) => {
  const inside = new Set(comp);
  console.log(`\n## 2. Splot runtime #${n + 1}: ${pl(comp.length)}\n`);
  const cycles = L.elementaryCycles(runtime, comp);
  console.log(`Pętle elementarne (${cycles.length}):`);
  for (const c of cycles) console.log(`- ${pl(c.length)}: ${c.map(s).join(' → ')} → (powrót)`);

  console.log('\n### 3. Jak dependency-cruiser zgłosił krawędzie tego splotu\n\n| Krawędź runtime | Reguła |\n|---|---|');
  const rows = [...edges.values()].filter((e) => e.runtime && inside.has(e.from) && inside.has(e.to));
  for (const e of rows) console.log(`| ${s(e.from)} → ${s(e.to)} | ${reported.get(`${e.from}>${e.to}`) || '(nie zgłoszona)'} |`);
  const byRule = {};
  for (const e of rows) { const r = reported.get(`${e.from}>${e.to}`) || '(nie zgłoszona)'; byRule[r] = (byRule[r] || 0) + 1; }
  console.log(`\nRazem ${rows.length} krawędzi: ${Object.entries(byRule).map(([r, c]) => `${r} ${c}`).join(', ')}.`);

  const fanIn = {};
  for (const e of edges.values()) if (e.runtime && inside.has(e.to) && !inside.has(e.from)) fanIn[s(e.to)] = (fanIn[s(e.to)] || 0) + 1;
  console.log(`\nImporty runtime spoza splotu (fan-in): ${Object.entries(fanIn).sort((a, b) => b[1] - a[1]).map(([f, c]) => `${f} ${c}`).join(', ') || 'brak'}.`);
});

// 4. Krawędzie typów zamykające pętle
const sccOf = new Map();
fullScc.forEach((c, i) => c.forEach((f) => sccOf.set(f, i)));
const viaEdge = new Map();
for (const v of circ) for (const e of L.violationEdges(v)) if (e.type) viaEdge.set(e.key, (viaEdge.get(e.key) || 0) + 1);
const typeEdges = [...edges.values()]
  .filter((e) => !e.runtime && sccOf.has(e.from) && sccOf.get(e.from) === sccOf.get(e.to))
  .map((e) => ({ e, loop: L.shortestPath(full, e.to, e.from), rtBack: L.shortestPath(runtime, e.to, e.from), via: viaEdge.get(`${e.from}>${e.to}`) || 0 }))
  .sort((a, b) => b.via - a.via || a.loop.length - b.loop.length);
console.log('\n## 4. Krawędzie typów zamykające pętle\n');
console.log('| Import typu | Najmniejsza pętla | Powrót samymi krawędziami runtime | Naruszeń przez tę krawędź |\n|---|---|---|---|');
for (const t of typeEdges) {
  console.log(`| ${s(t.e.from)} → ${s(t.e.to)} (\`${[...t.e.specifiers].join('`, `')}\`) | ${pl(t.loop.length)}: ${t.loop.map(s).join(' → ')} | ${t.rtBack ? 'tak' : 'nie (pętla istnieje tylko przez inne typy)'} | ${t.via} |`);
}

// 5. Co zostaje bez najczęstszej krawędzi typu
if (typeEdges.length && typeEdges[0].via > 0) {
  const top = typeEdges[0].e;
  const pruned = new Map([...full].map(([k, v]) => [k, new Set(v)]));
  pruned.get(top.from).delete(top.to);
  const after = L.scc(pruned);
  console.log(`\n## 5. Bez krawędzi ${s(top.from)} → ${s(top.to)} (${typeEdges[0].via} z ${circ.length} naruszeń)\n`);
  for (const c of after) console.log(`- ${pl(c.length)}: ${c.length <= 4 ? c.map(s).join(', ') : mark(areasOf(c))}`);
}

// 6. Aktywne obszary
const rtFiles = new Set(rtScc.flat());
const fullFiles = new Set(fullScc.flat());
console.log('\n## 6. Aktywne obszary\n\n| Obszar | Plików | W SCC (pełny graf) | W splocie runtime | Naruszeń cykli | Importy runtime do splotów |\n|---|---|---|---|---|---|');
for (const a of ACTIVE) {
  const files = [...full.keys()].filter((f) => L.area(f) === a);
  const viol = circ.filter((v) => [v.from, ...v.cycle.map((c) => c.name)].some((f) => L.area(f) === a)).length;
  const hits = {};
  for (const e of edges.values()) if (e.runtime && L.area(e.from) === a && rtFiles.has(e.to) && L.area(e.to) !== a) hits[s(e.to)] = (hits[s(e.to)] || 0) + 1;
  console.log(`| ${a} | ${files.length} | ${files.filter((f) => fullFiles.has(f)).length} | ${files.filter((f) => rtFiles.has(f)).length} | ${viol} | ${Object.entries(hits).map(([f, c]) => `${f} ${c}`).join(', ') || '—'} |`);
}

// 7. Katalogi builda
const buildRx = /(^|\/)(dist|build|_output|out)\//;
const buildMods = cruise.modules.filter((m) => buildRx.test(m.source));
const outsideSrc = buildMods.filter((m) => !m.source.startsWith('node_modules/'));
console.log(`\n## 7. Katalogi builda\n\nModuły w dist/build/_output/out: ${buildMods.length}, w tym poza node_modules: ${outsideSrc.length}.` +
  ` Graf cykli obejmuje tylko pliki z ${L.SRC}, a node_modules jest w doNotFollow, więc te moduły nie mogą zamknąć pętli.`);
