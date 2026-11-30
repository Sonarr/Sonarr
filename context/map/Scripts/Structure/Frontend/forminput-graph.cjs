'use strict';
/*
 * Graf T5 (FormInput jako rejestr kontrolek) z WideScan/Structure/Frontend/ryzyka-testowalnosci.md. Odpowiada na jedno
 * pytanie: którędy FormInput wnosi klienty HTTP (fetch i starą ścieżkę jQuery) do plików, które od niego zależą?
 *
 * Użycie (z katalogu głównego repo, PowerShell):
 *   $RX = node context/map/Scripts/Structure/Frontend/forminput-graph.cjs scope <tmp>/cruise.json
 *   npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/forminput-graph.dependency-cruiser.cjs `
 *     --include-only $RX -T dot -f <tmp>/forminput.dot
 *   node context/map/Scripts/Structure/Frontend/forminput-graph.cjs annotate <tmp>/forminput.dot <tmp>/cruise.json `
 *     --hotspots <tmp>/hotspots.json [--note "plik=tekst"]... --out <tmp>/forminput-opisany.dot
 *
 * scope: regex do `--include-only`, liczony na PEŁNYM grafie (cruise.json z `npx depcruise frontend/src -T json`):
 * - FormInput.tsx;
 * - punkty mockowania = bezpośrednie importy runtime z szwem DANE w domknięciu (jak w testability.cjs; FormInput nie
 *   ma STAN w domknięciu, więc zbiór jest ten sam: 12 plików);
 * - dla każdego punktu i rodzaju szwu najkrótsza ścieżka do pierwszego pliku-szwu (BFS bez wchodzenia z powrotem
 *   w FormInput, bo to splot z grafu T4), a od niego do pliku, który czyta `window.Sonarr` przy imporcie
 *   (`fetchJson.ts` dla fetch, `createAjaxRequest.js` dla jQuery).
 *
 * annotate: bierze DOT z dependency-cruisera i dopisuje to, czego reporter `dot` nie wie:
 * - kolor krawędzi według szwu, do którego prowadzi jej cel (jQuery wygrywa z fetch);
 * - linię importu na krawędziach z FormInput (`l. N`);
 * - endpoint hooka (stała `PATH`/`path:` albo `action:` dla jQuery), commity i poprawki w oknie mapy;
 * - fan-in: zależni FormInput z pełnego grafu zwinięci do obszarów. Dla obszaru: ilu importuje wprost, ilu w ogóle,
 *   ilu ma jQuery / fetch w domknięciu TYLKO przez FormInput (bez niego ścieżki nie ma). `--include-only` zaniża Ca,
 *   dlatego te liczby nie pochodzą z DOT;
 * - jeden węzeł z importami bez szwów DANE (fan-out bez kosztu), tytuł i legendę.
 */
const fs = require('fs');
const path = require('path');
const L = require('./cycleslib.cjs');

const S = L.SRC;
const P = (x) => S + x;
const FI = P('Components/Form/FormInput.tsx');
const ACTIVE = L.arg('--active', 'Components/Form,Components/Page,Components (luzem),Series/Index,Series/Details').split(',');
const MIN = Number(L.arg('--min', '5'));
const FIX_RE = /^(Fix|Fixed)\b/i; // jak w Backend/testability-graph.py

// --- szwy DANE: te same regexy co w testability.cjs --------------------------------------------------------------
const re = (x) => new RegExp(`^${S}${x}`);
const SEAM = {
  jquery: [re('Utilities/(requestAction|createAjaxRequest)[.]js$')],
  fetch: [re('Helpers/Hooks/(useApiQuery|useApiMutation|usePagedApiQuery)[.]ts$'), re('Utilities/Fetch/fetchJson[.]ts$')],
  cmd: [re('Commands/useCommands[.]ts$')],
};
const TERMINAL = { fetch: P('Utilities/Fetch/fetchJson.ts'), jquery: P('Utilities/createAjaxRequest.js') };
const KINDS = ['jquery', 'fetch', 'cmd', 'signalr'];

function load(cruisePath) {
  const cruise = require(path.resolve(cruisePath));
  const { runtime } = L.loadGraph(cruise);
  const npm = new Map();
  for (const m of cruise.modules) {
    if (!m.source.startsWith(S)) continue;
    const n = new Set();
    for (const d of m.dependencies) {
      if (!d.resolved.startsWith(S) && d.dependencyTypes.some((t) => t.startsWith('npm')) && !L.isTypeDep(d)) n.add(d.module.replace(/^(@[^/]+\/[^/]+|[^/]+).*$/, '$1'));
    }
    npm.set(m.source, n);
  }
  const kindOf = (f) => {
    const n = npm.get(f) || new Set();
    if (SEAM.jquery.some((r) => r.test(f)) || n.has('jquery')) return 'jquery';
    if (SEAM.fetch.some((r) => r.test(f))) return 'fetch';
    if (SEAM.cmd.some((r) => r.test(f))) return 'cmd';
    if (n.has('@microsoft/signalr')) return 'signalr';
    return null;
  };
  const rev = new Map([...runtime.keys()].map((f) => [f, new Set()]));
  for (const [f, tos] of runtime) for (const t of tos) rev.get(t).add(f);
  return { runtime, rev, kindOf };
}

/** Pliki osiągalne z f; węzłów z `avoid` nie odwiedza (nie przechodzi przez nie). */
function closure(adj, f, avoid = new Set()) {
  const seen = new Set([f]); const q = [f];
  while (q.length) { const v = q.shift(); for (const w of adj.get(v) || []) if (!seen.has(w) && !avoid.has(w)) { seen.add(w); q.push(w); } }
  seen.delete(f);
  return seen;
}
/** Najkrótsza ścieżka z a do pierwszego pliku spełniającego goal (BFS), bez wchodzenia w `avoid`. */
function pathTo(adj, a, goal, avoid = new Set()) {
  const prev = new Map([[a, null]]); const q = [a];
  while (q.length) {
    const v = q.shift();
    if (v !== a && goal(v)) { const p = []; for (let x = v; x; x = prev.get(x)) p.unshift(x); return p; }
    for (const w of adj.get(v) || []) if (!prev.has(w) && !avoid.has(w)) { prev.set(w, v); q.push(w); }
  }
  return null;
}
const kindsIn = (G, files) => new Set([...files].map(G.kindOf).filter(Boolean));

/** Punkty mockowania FormInput i ścieżki każdego z nich do szwów. */
function scope(G) {
  const direct = [...G.runtime.get(FI)].sort();
  const noFI = new Set([FI]);
  const mocks = [];
  const files = new Set([FI, TERMINAL.fetch, TERMINAL.jquery]);
  for (const d of direct) {
    const kinds = kindsIn(G, [d, ...closure(G.runtime, d)]);
    if (!kinds.size) continue;
    const m = { f: d, kinds: {}, viaFIOnly: [] };
    for (const k of KINDS.filter((x) => kinds.has(x))) {
      const p = G.kindOf(d) === k ? [d] : pathTo(G.runtime, d, (x) => G.kindOf(x) === k, noFI);
      if (!p) { m.viaFIOnly.push(k); continue; }
      const last = p[p.length - 1];
      const tail = TERMINAL[k] && last !== TERMINAL[k] ? pathTo(G.runtime, last, (x) => x === TERMINAL[k], noFI) || [] : [];
      m.kinds[k] = [...p, ...tail.slice(1)];
      m.kinds[k].forEach((x) => files.add(x));
    }
    files.add(d);
    mocks.push(m);
  }
  return { direct, mocks, files };
}

const toRegex = (files) => `^${S}(${[...files].map((f) => f.slice(S.length).replace(/[\\^$+?()|{}[\]*]/g, '\\$&').replace(/[.]/g, '[.]')).sort().join('|')})$`;

if (process.argv[2] === 'scope') {
  const G = load(process.argv[3]);
  const sc = scope(G);
  console.error(`FormInput: ${sc.direct.length} importów runtime, ${sc.mocks.length} punktów mockowania, ${sc.files.size} plików w zakresie`);
  for (const m of sc.mocks) console.error(`  ${L.short(m.f)}: ${Object.entries(m.kinds).map(([k, p]) => `${k} ${p.map((x) => path.basename(x)).join(' → ')}`).join('; ')}${m.viaFIOnly.length ? `; tylko przez FormInput: ${m.viaFIOnly.join(', ')}` : ''}`);
  process.stdout.write(toRegex(sc.files));
  process.exit(0);
}
if (process.argv[2] !== 'annotate') {
  console.error('Użycie: forminput-graph.cjs scope <cruise.json> | annotate <forminput.dot> <cruise.json> [--hotspots h.json] [--note "plik=tekst"]... [--out plik.dot]');
  process.exit(2);
}

// === annotate ====================================================================================================
const G = load(process.argv[4]);
const sc = scope(G);
const lines = fs.readFileSync(process.argv[3], 'utf8').split('\n');
const hs = L.arg('--hotspots') ? require(path.resolve(L.arg('--hotspots'))) : null;
const fc = hs ? hs.all_file_commits : null;
const fixes = hs ? new Set(Object.entries(hs.commit_meta).filter(([, m]) => FIX_RE.test(m.subj)).map(([c]) => c)) : new Set();
const notes = new Map();
process.argv.forEach((a, i) => { if (a === '--note') { const [f, ...t] = process.argv[i + 1].split('='); notes.set(P(f), t.join('=')); } });

const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
const pl = (n, one, few, many) => (n === 1 ? one : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? few : many);
const commitsOf = (files) => { const s = new Set(); for (const f of files) for (const c of (fc && fc[f]) || []) s.add(c); return s; };
const activity = (files) => {
  if (!fc) return null;
  const c = commitsOf(files); const fx = [...c].filter((x) => fixes.has(x)).length;
  return `${c.size} ${pl(c.size, 'commit', 'commity', 'commitów')}${fx ? `, ${fx} ${pl(fx, 'poprawka', 'poprawki', 'poprawek')}` : ''}`;
};
const srcCache = new Map();
const srcOf = (f) => { if (!srcCache.has(f)) { try { srcCache.set(f, fs.readFileSync(f, 'utf8')); } catch { srcCache.set(f, ''); } } return srcCache.get(f); };
const lineOf = (f, rx) => { const i = srcOf(f).split('\n').findIndex((l) => rx.test(l)); return i >= 0 ? i + 1 : null; };

// --- DOT z dependency-cruisera ----------------------------------------------------------------------------------
const EDGE = /^(\s*)"([^"]+)" -> "([^"]+)"(?: \[(.*)\])?\s*$/;
const NODE = /"(frontend\/src\/[^"]+)" \[label=<([^>]*)>([^\]]*)\]/; // węzeł stoi w linii swojego `subgraph`
const edges = [];
lines.forEach((l, i) => { const m = EDGE.exec(l); if (m) edges.push({ i, ind: m[1], from: m[2], to: m[3], attrs: m[4] || '', type: /style="dashed"/.test(m[4] || '') }); });
const sub = new Map();
for (const e of edges.filter((x) => !x.type)) { if (!sub.has(e.from)) sub.set(e.from, new Set()); sub.get(e.from).add(e.to); }
const noFI = new Set([FI]);
const reach = (f) => kindsIn(G, [f, ...closure(sub, f, noFI)]); // rodzaje szwów osiągalne w podgrafie, bez powrotu do FormInput

// linia importu w FormInput (kolejność i miejsce, które trzeba by zmienić)
const noExt = (p) => p.replace(/[.](tsx?|jsx?)$/, '');
function importLine(from, to) {
  const alias = noExt(to.slice(S.length));
  let rel = noExt(path.posix.relative(path.posix.dirname(from), to));
  if (!rel.startsWith('.')) rel = `./${rel}`;
  const specs = [alias, rel, alias.replace(/\/index$/, ''), rel.replace(/\/index$/, '')];
  const ls = srcOf(from).split('\n');
  for (let n = 0; n < ls.length; n++) if (specs.some((s) => ls[n].includes(`'${s}'`) || ls[n].includes(`"${s}"`))) return n + 1;
  return null;
}

// --- węzły ------------------------------------------------------------------------------------------------------
const mockOf = new Map(sc.mocks.map((m) => [m.f, m]));
const KIND_TXT = { jquery: 'jQuery', fetch: 'fetch', cmd: 'komendy', signalr: 'SignalR' };
function endpoints(f) {
  const t = srcOf(f); const out = [];
  const PATH = /const PATH\s*=\s*(['"`])(.*?)\1/.exec(t);
  for (const m of t.matchAll(/(?:const PATH\s*=|path:)\s*(['"`])(.*?)\1/g)) {
    const v = m[2].replace(/\$\{PATH\}/g, PATH ? PATH[2] : '').replace(/^\$\{urlBase\}\/api\/v3/, '').replace(/\$\{(\w+)\}/g, '{$1}');
    if (!out.includes(v)) out.push(v);
  }
  for (const m of t.matchAll(/action:\s*'(\w+)'/g)) { const v = `/{provider}/action/${m[1]}`; if (!out.includes(v)) out.push(v); }
  return out;
}
const isSeam = (f) => !!G.kindOf(f);
const winLine = (f) => lineOf(f, /^\S.*window\.Sonarr/);
// window.Sonarr przy imporcie: jak WIN_LOAD w testability.cjs (linia bez wcięcia + 2 pliki sprawdzone ręcznie)
const WIN_LOAD_MANUAL = new Set([P('Helpers/createPersist.ts'), P('App/appStore.ts')]);
const winLoad = (f) => WIN_LOAD_MANUAL.has(f) || /^\S.*window\.Sonarr/m.test(srcOf(f));

function nodeNotes(f) {
  const n = [];
  if (f === FI) {
    const cm = lineOf(FI, /const componentMap\b/);
    n.push(`componentMap (l. ${cm}) importuje każdą kontrolkę`);
    n.push(`${sc.direct.length} importów runtime, ${sc.mocks.length} punktów mockowania`);
  }
  const m = mockOf.get(f);
  if (m) {
    n.push(`punkt mockowania: ${Object.keys(m.kinds).map((k) => KIND_TXT[k]).join(' + ')}`);
    if (m.viaFIOnly.length) n.push(`${m.viaFIOnly.map((k) => KIND_TXT[k]).join(', ')} tylko przez splot z powrotem do FormInput (graf T4)`);
  }
  if (!isSeam(f) && f !== FI && [...(sub.get(f) || [])].some(isSeam)) {
    const ep = endpoints(f);
    if (ep.length) n.push(ep.slice(0, 3).join(', ') + (ep.length > 3 ? ` (+${ep.length - 3})` : ''));
  }
  if (isSeam(f)) {
    const w = winLine(f);
    if (w) n.push(`window.Sonarr przy imporcie (l. ${w})`);
    if (G.kindOf(f) === 'jquery' && !w) n.push('import jquery');
  }
  if (notes.has(f)) n.push(notes.get(f));
  const a = activity([f]);
  if (a) n.push(`${a} w oknie`);
  return n;
}
function nodeFill(f) {
  if (isSeam(f) || f === FI) return null; // kolor z motywu
  const r = reach(f);
  if (mockOf.has(f)) return r.has('jquery') ? ['#ffe8cc', '#e8590c'] : ['#e7f5ff', '#1971c2'];
  return null;
}
function restyleNode(l) {
  return l.replace(NODE, (all, f, name, rest) => {
    const label = `<B>${esc(name)}</B>${nodeNotes(f).map((x) => `<BR/><FONT POINT-SIZE="8">${esc(x)}</FONT>`).join('')}`;
    let r = rest;
    const fill = nodeFill(f);
    if (fill) r = r.replace(/fillcolor="[^"]*"/, `fillcolor="${fill[0]}"`) + ` color="${fill[1]}" penwidth="1.8"`;
    return `"${f}" [label=<${label}>${r}]`;
  });
}

// --- krawędzie --------------------------------------------------------------------------------------------------
const COLOR = { jquery: '#e8590c', fetch: '#1971c2' };
function edgeAttrs(e) {
  if (e.type) return `${e.attrs} label="tylko typ" fontcolor="#868e96" fontsize="8"`;
  const r = reach(e.to);
  const k = r.has('jquery') ? 'jquery' : r.has('fetch') ? 'fetch' : null;
  const a = [e.attrs];
  if (k) a.push(`color="${COLOR[k]}" penwidth="${e.from === FI ? 2.6 : 1.8}"`);
  if (e.from === FI) a.push(`label="l. ${importLine(e.from, e.to) ?? '?'}" fontcolor="${k ? COLOR[k] : '#495057'}" fontsize="8"`);
  return a.filter(Boolean).join(' ');
}

// --- fan-in: zależni FormInput na pełnym grafie, zwinięci do obszarów ----------------------------------------------
const dependents = [...closure(G.rev, FI)];
const directIn = G.rev.get(FI);
const onlyVia = (d, k) => kindsIn(G, [d, ...closure(G.runtime, d)]).has(k) && !kindsIn(G, [d, ...closure(G.runtime, d, noFI)]).has(k);
const winOnlyVia = (d) => [d, ...closure(G.runtime, d)].some(winLoad) && ![d, ...closure(G.runtime, d, noFI)].some(winLoad);
const areas = new Map();
let winOnly = 0;
for (const d of dependents) {
  const a = L.area(d);
  const r = areas.get(a) || { files: [], direct: 0, jq: 0, fetch: 0 };
  r.files.push(d);
  if (directIn.has(d)) r.direct++;
  if (onlyVia(d, 'jquery')) r.jq++;
  if (onlyVia(d, 'fetch')) r.fetch++;
  if (winOnlyVia(d)) winOnly++;
  areas.set(a, r);
}
const shown = [...areas].filter(([a, r]) => r.files.length >= MIN || ACTIVE.includes(a)).sort((x, y) => y[1].files.length - x[1].files.length);
const rest = [...areas].filter(([a]) => !shown.some(([b]) => b === a));
const sum = (rows, k) => rows.reduce((s, [, r]) => s + (k === 'files' ? r.files.length : r[k]), 0);
const tot = { files: dependents.length, direct: directIn.size, jq: sum([...areas], 'jq'), fetch: sum([...areas], 'fetch') };

function areaNode(id, title, r, active) {
  const n = [
    `${r.files.length} ${pl(r.files.length, 'zależny', 'zależne', 'zależnych')}, ${r.direct} wprost`,
    `jQuery tylko przez FormInput: ${r.jq}`,
    `fetch tylko przez FormInput: ${r.fetch}`,
  ];
  const a = activity(r.files);
  if (a) n.push(`${a} w tych plikach`);
  if (active) n.push('aktywny obszar (mapa terytorium)');
  const fill = active ? '#fff3bf' : '#f1f3f5'; const col = active ? '#f08c00' : '#adb5bd';
  return `        "${id}" [shape="box" style="rounded,filled" fillcolor="${fill}" color="${col}" penwidth="${active ? 2 : 1}" label=<<B>${esc(title)}</B>${n.map((x) => `<BR/><FONT POINT-SIZE="8">${esc(x)}</FONT>`).join('')}>]`;
}
const fanIn = [
  '    subgraph "cluster_zalezni" {',
  `        label=<<B>Zależni FormInput: ${tot.files} plików, ${tot.direct} importuje wprost</B><BR/><FONT POINT-SIZE="8">fan-in z pełnego grafu, zwinięty do obszarów (obszar = 2 poziomy pod frontend/src)</FONT>` +
    `<BR/><FONT POINT-SIZE="8">tylko przez FormInput: jQuery ${tot.jq}, fetch ${tot.fetch}, window.Sonarr przy imporcie ${winOnly}</FONT>> labeljust="l" style="rounded,dashed" color="#868e96" fontsize="10"`,
];
const fanInEdges = [];
for (const [a, r] of shown) {
  const id = `obszar:${a}`;
  fanIn.push(areaNode(id, a, r, ACTIVE.includes(a)));
  fanInEdges.push(`    "${id}" -> "${FI}" [${r.direct ? `label="${r.direct} wprost" penwidth="${(1 + r.direct * 0.35).toFixed(2)}"` : 'label="tylko pośrednio" style="dashed"'} color="#868e96" fontcolor="#495057" fontsize="8"]`);
}
if (rest.length) {
  const r = { files: rest.flatMap(([, x]) => x.files), direct: sum(rest, 'direct'), jq: sum(rest, 'jq'), fetch: sum(rest, 'fetch') };
  fanIn.push(areaNode('obszar:pozostałe', `pozostałe ${rest.length} obszarów (po < ${MIN} zależnych)`, r, false));
  fanInEdges.push(`    "obszar:pozostałe" -> "${FI}" [label="${r.direct} wprost" penwidth="${(1 + Math.min(r.direct, 12) * 0.35).toFixed(2)}" color="#868e96" fontcolor="#495057" fontsize="8"]`);
}
fanIn.push('    }');

// --- fan-out bez kosztu: importy FormInput bez szwów DANE -----------------------------------------------------------
const clean = sc.direct.filter((d) => !mockOf.has(d));
const names = clean.map((d) => path.basename(d).replace(/[.](tsx?|jsx?)$/, '').replace(/^index$/, 'Helpers/Props'));
const rows = []; for (let i = 0; i < names.length; i += 4) rows.push(names.slice(i, i + 4).join(', '));
const cleanNode = `    "czyste" [shape="box" style="rounded,filled" fillcolor="#ebfbee" color="#2f9e44" penwidth="1.8" label=<<B>${clean.length} pozostałych importów bez szwów DANE</B>${rows.map((x) => `<BR/><FONT POINT-SIZE="8">${esc(x)}</FONT>`).join('')}<BR/><FONT POINT-SIZE="8">test jednostkowy kontrolki bez mocka HTTP</FONT>>]`;
const cleanEdge = `    "${FI}" -> "czyste" [color="#2f9e44" penwidth="2.0" label="${clean.length} importów" fontcolor="#2f9e44" fontsize="8"]`;

// --- tytuł i legenda --------------------------------------------------------------------------------------------
const nFiles = new Set(edges.flatMap((e) => [e.from, e.to])).size;
const TITLE = `T5: którędy FormInput wnosi klienty HTTP (fetch i jQuery) do ${tot.files} zależnych plików?`;
const SUB = `Podgraf ${nFiles} plików (--include-only z forminput-graph.cjs scope): FormInput, ${sc.mocks.length} punktów mockowania i najkrótsza ścieżka każdego do szwu DANE. ` +
  `Bez wchodzenia z powrotem w FormInput (splot z grafu T4).`;
const LEGEND = [
  ['#ffc078', 'stara ścieżka HTTP (jQuery): requestAction.js → createAjaxRequest.js; pomarańczowa krawędź prowadzi do niej'],
  ['#a5d8ff', 'klient fetch: useApiQuery / useApiMutation → fetchJson.ts; niebieska krawędź prowadzi tylko do niego'],
  ['#ffe8cc', 'punkt mockowania z jQuery w domknięciu (jasnoniebieski: tylko fetch)'],
  ['#ebfbee', 'importy FormInput bez szwów DANE'],
  ['#fff3bf', 'aktywny obszar z mapy terytorium (szary: pozostałe obszary)'],
];
const legend = `    "legenda" [shape="plaintext" style="" fillcolor="#ffffff" label=<<TABLE BORDER="0" CELLBORDER="1" CELLSPACING="0" CELLPADDING="4">` +
  `<TR><TD COLSPAN="2" ALIGN="LEFT"><B>Legenda</B></TD></TR>` +
  LEGEND.map(([c, t]) => `<TR><TD BGCOLOR="${c}" WIDTH="18"> </TD><TD ALIGN="LEFT">${esc(t)}</TD></TR>`).join('') +
  `<TR><TD COLSPAN="2" ALIGN="LEFT">l. N na krawędzi z FormInput = linia importu; pod nazwą hooka: endpoint (stała PATH, path: albo action: dla jQuery)</TD></TR>` +
  `<TR><TD COLSPAN="2" ALIGN="LEFT">„tylko przez FormInput” = plik ma ten klient w domknięciu, a po usunięciu importów FormInput już nie</TD></TR>` +
  `<TR><TD COLSPAN="2" ALIGN="LEFT">przerywana szara = import samych typów, znika z JS. Commity i poprawki: okno mapy terytorium (od ${hs ? hs.since : '?'})</TD></TR>` +
  `</TABLE>>]`;

// --- składanie --------------------------------------------------------------------------------------------------
const out = [];
lines.forEach((l, i) => {
  const e = edges.find((x) => x.i === i);
  if (e) { out.push(`${e.ind}"${e.from}" -> "${e.to}" [${edgeAttrs(e)}]`); return; }
  out.push(NODE.test(l) ? restyleNode(l) : l);
  if (i === 1) out.push(`    label=<<B>${esc(TITLE)}</B><BR/><FONT POINT-SIZE="9">${esc(SUB)}</FONT>> labelloc="t" labeljust="l" fontsize="12"`);
});
const last = out.map((l) => l.trim()).lastIndexOf('}');
out.splice(last, 0, ...fanIn, ...fanInEdges, cleanNode, cleanEdge, legend);
// --out zamiast `>`: przekierowanie w PowerShellu przekodowuje stdout i psuje polskie znaki.
if (L.arg('--out')) fs.writeFileSync(L.arg('--out'), out.join('\n'), 'utf8');
else process.stdout.write(out.join('\n'));

const missing = edges.filter((e) => e.from === FI && !importLine(e.from, e.to));
if (missing.length) console.error(`Brak linii importu dla: ${missing.map((e) => `${e.from} -> ${e.to}`).join(', ')}`);
console.error(`podgraf: ${nFiles} plików, ${edges.length} krawędzi (${edges.filter((e) => e.type).length} typów); zależni: ${tot.files} (wprost ${tot.direct}), ` +
  `jQuery tylko przez FormInput: ${tot.jq}, fetch tylko przez FormInput: ${tot.fetch}, window.Sonarr przy imporcie tylko przez FormInput: ${winOnly}; ` +
  `obszary: ${shown.length} pokazane + ${rest.length} zwinięte`);
const jqAll = [...G.runtime.keys()].filter((f) => f !== FI && kindsIn(G, [f, ...closure(G.runtime, f)]).has('jquery')).length;
console.error(`jQuery w domknięciu w całej aplikacji: ${jqAll} plików (bez FormInput), z tego tylko przez FormInput: ${tot.jq}`);
for (const [a, r] of shown) console.error(`  ${a}: ${r.files.length} zależnych, ${r.direct} wprost, jQuery tylko przez FI ${r.jq}, fetch tylko przez FI ${r.fetch}, ${activity(r.files) || ''}`);
