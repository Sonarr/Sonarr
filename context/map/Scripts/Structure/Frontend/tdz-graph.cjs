'use strict';
/*
 * Opis grafu T4 (TDZ w componentMap) z WideScan/Structure/Frontend/ryzyka-testowalnosci.md: bierze DOT z dependency-cruisera
 * i dopisuje to, czego reporter `dot` nie wie, a co decyduje o odpowiedzi.
 *
 * Użycie (z katalogu głównego repo):
 *   npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/tdz-graph.dependency-cruiser.cjs \
 *     --include-only "<regex plików>" --highlight "<pliki czytane przez componentMap>" -T dot -f <tmp>/tdz.dot
 *   node context/map/Scripts/Structure/Frontend/tdz-graph.cjs <tmp>/tdz.dot [--hotspots <tmp>/hotspots.json] > <tmp>/tdz-opisany.dot
 *   npx -y @hpcc-js/wasm-graphviz-cli@1.11.4 -T svg <tmp>/tdz-opisany.dot > <plik>.svg
 *
 * Co dopisuje:
 * - `l. N` na każdej krawędzi: linia importu w pliku źródłowym. ESM wykonuje importy pliku w kolejności deklaracji,
 *   więc te numery wyznaczają kolejność ładowania;
 * - splot = silnie spójna składowa na krawędziach runtime (bez przerywanych krawędzi typów z motywu);
 * - ścieżkę z każdego wejścia do PIERWSZEGO pliku splotu: DFS w kolejności importów (jak ESM). Liczona w podgrafie;
 *   dla tych wejść zgadza się z symulacją na pełnym grafie (`testability.cjs`, sekcja „Wejścia TDZ”);
 * - krawędzie READER → NEEDS: odczyt importów przy ładowaniu modułu (componentMap), znaleziony ręcznie;
 * - commity w oknie mapy terytorium (opcjonalnie, z hotspots.json), tytuł i legendę.
 */
const fs = require('fs');
const path = require('path');

const SRC = 'frontend/src/';
const arg = (n, d) => { const i = process.argv.indexOf(n); return i > 0 ? process.argv[i + 1] : d; };
const P = (x) => SRC + x;
const TEST = arg('--test', 'Series/Details/SeriesDetails.tsx,Components/Page/Header/PageHeader.tsx').split(',').map(P);
const APP = arg('--app', 'Components/Page/Page.tsx').split(',').map(P);
const READER = P('Components/Form/FormInput.tsx');
const READER_MARK = /const componentMap\b/;
const NEEDS = [P('Components/Form/PathInput.tsx'), P('Components/Form/Select/RootFolderSelectInput.tsx')];
const hs = arg('--hotspots') ? require(path.resolve(arg('--hotspots'))).all_file_commits : null;

const lines = fs.readFileSync(process.argv[2], 'utf8').split('\n');
const EDGE = /^(\s*)"([^"]+)" -> "([^"]+)"(?: \[(.*)\])?\s*$/;
const edges = [];
lines.forEach((l, i) => { const m = EDGE.exec(l); if (m) edges.push({ i, ind: m[1], from: m[2], to: m[3], attrs: m[4] || '', type: /style="dashed"/.test(m[4] || '') }); });

// --- linie importów ------------------------------------------------------------------------------------------
const srcCache = new Map();
const srcLines = (f) => { if (!srcCache.has(f)) srcCache.set(f, fs.readFileSync(f, 'utf8').split('\n')); return srcCache.get(f); };
const noExt = (p) => p.replace(/[.](tsx?|jsx?)$/, '');
function importLine(from, to) {
  const alias = noExt(to.slice(SRC.length));
  let rel = noExt(path.posix.relative(path.posix.dirname(from), to));
  if (!rel.startsWith('.')) rel = `./${rel}`;
  const specs = [alias, rel, alias.replace(/\/index$/, ''), rel.replace(/\/index$/, '')];
  const ls = srcLines(from);
  for (let n = 0; n < ls.length; n++) if (specs.some((s) => ls[n].includes(`'${s}'`) || ls[n].includes(`"${s}"`))) return n + 1;
  return null;
}
for (const e of edges) e.line = importLine(e.from, e.to);
const readerLine = srcLines(READER).findIndex((l) => READER_MARK.test(l)) + 1;

// --- splot (SCC na krawędziach runtime) i ścieżki wejść ------------------------------------------------------
const adj = new Map();
for (const e of edges.filter((x) => !x.type).sort((a, b) => (a.line ?? 1e9) - (b.line ?? 1e9))) {
  if (!adj.has(e.from)) adj.set(e.from, []);
  adj.get(e.from).push(e.to);
}
const knot = new Set();
(function tarjan() {
  let idx = 0; const I = new Map(), low = new Map(), st = [], on = new Set();
  const nodes = new Set(edges.flatMap((e) => [e.from, e.to]));
  const visit = (v) => {
    I.set(v, idx); low.set(v, idx++); st.push(v); on.add(v);
    for (const w of adj.get(v) || []) {
      if (!I.has(w)) { visit(w); low.set(v, Math.min(low.get(v), low.get(w))); } else if (on.has(w)) low.set(v, Math.min(low.get(v), I.get(w)));
    }
    if (low.get(v) === I.get(v)) { const c = []; let w; do { w = st.pop(); on.delete(w); c.push(w); } while (w !== v); if (c.length > 1) c.forEach((x) => knot.add(x)); }
  };
  for (const v of nodes) if (!I.has(v)) visit(v);
})();
function firstKnotPath(entry) {
  const seen = new Set(); const stack = [];
  const dfs = (v) => {
    if (seen.has(v)) return null;
    seen.add(v); stack.push(v);
    if (knot.has(v)) return [...stack];
    for (const w of adj.get(v) || []) { const r = dfs(w); if (r) return r; }
    stack.pop(); return null;
  };
  return dfs(entry) || [];
}
const pathEdges = (p) => new Set(p.slice(1).map((v, k) => `${p[k]}>${v}`));
const testPaths = TEST.map(firstKnotPath), appPaths = APP.map(firstKnotPath);
const testE = new Set(testPaths.flatMap((p) => [...pathEdges(p)])), appE = new Set(appPaths.flatMap((p) => [...pathEdges(p)]));
const testN = new Set(testPaths.flat().filter((v) => !knot.has(v))), appN = new Set(appPaths.flat().filter((v) => !knot.has(v)));
const testEnter = new Set(testPaths.map((p) => p[p.length - 1])), appEnter = new Set(appPaths.map((p) => p[p.length - 1]));

// --- węzły ---------------------------------------------------------------------------------------------------
const commits = (f) => (hs && hs[f] ? hs[f].length : hs ? 0 : null);
const NODE = /"(frontend\/src\/[^"]+)" \[label=<([^>]*)>([^\]]*)\]/;
function restyleNode(l) {
  return l.replace(NODE, (all, f, name, rest) => {
    const notes = [];
    if (TEST.includes(f)) notes.push('wejście testu: importowany pierwszy');
    if (APP.includes(f)) notes.push('wejście aplikacji: index → bootstrap → App → Page');
    if (f === READER) notes.push(`componentMap (l. ${readerLine}) przy ładowaniu`);
    if (NEEDS.includes(f)) notes.push('czytany przez componentMap');
    if (testEnter.has(f)) notes.push('test wchodzi do splotu tutaj');
    if (appEnter.has(f)) notes.push('aplikacja wchodzi do splotu tutaj');
    const c = commits(f);
    const word = (n) => (n === 1 ? 'commit' : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? 'commity' : 'commitów');
    if (c !== null) notes.push(`${c} ${word(c)} w oknie`);
    const label = `<B>${name}</B>${notes.map((n) => `<BR/><FONT POINT-SIZE="8">${n}</FONT>`).join('')}`;
    let fill = null;
    if (TEST.includes(f)) fill = '#ffc078';
    else if (APP.includes(f)) fill = '#8ce99a';
    else if (testN.has(f)) fill = '#ffe8cc';
    else if (appN.has(f)) fill = '#ebfbee';
    else if (knot.has(f) && f !== READER && !NEEDS.includes(f)) fill = '#fff0f0';
    const r = fill ? rest.replace(/fillcolor="[^"]*"/, `fillcolor="${fill}"`) : rest;
    return `"${f}" [label=<${label}>${r}]`;
  });
}

// --- krawędzie -----------------------------------------------------------------------------------------------
function edgeAttrs(e) {
  const k = `${e.from}>${e.to}`;
  const a = [];
  const ln = e.line ? `l. ${e.line}` : 'l. ?';
  if (e.type) a.push(`label="${ln}: tylko typ" fontcolor="#868e96"`);
  else if (e.from === READER && NEEDS.includes(e.to)) a.push(`label="${ln} → odczyt w componentMap (l. ${readerLine})" color="#c92a2a" fontcolor="#c92a2a" penwidth="3.2"`);
  else if (testE.has(k)) a.push(`label="${ln}" color="#e8590c" fontcolor="#e8590c" penwidth="2.6"`);
  else if (appE.has(k)) a.push(`label="${ln}" color="#2f9e44" fontcolor="#2f9e44" penwidth="2.6"`);
  else if (knot.has(e.from) && knot.has(e.to)) a.push(`label="${ln}" color="#e03131" fontcolor="#e03131" penwidth="2.0"`);
  else a.push(`label="${ln}" fontcolor="#495057"`);
  return [e.attrs, ...a].filter(Boolean).join(' ');
}

const TITLE = 'T4: dlaczego test SeriesDetails.tsx albo PageHeader.tsx trafia na niezainicjowany PathInput, a aplikacja nie?';
const SUB = 'Podgraf 17 plików (--include-only) z pełnego grafu frontend/src. Każda krawędź to import bezpośredni.';
const LEGEND = [
  ['#ffc078', 'wejście testu (plik importowany jako pierwszy) i jego ścieżka do splotu (pomarańczowa)'],
  ['#8ce99a', 'wejście aplikacji i jego ścieżka do splotu (zielona)'],
  ['#fff0f0', 'splot runtime: Form ↔ FileBrowser ↔ Table (czerwone krawędzie)'],
  ['#ffc9c9', 'FormInput.tsx: przy ładowaniu modułu buduje componentMap'],
  ['#ff8787', 'pliki, które componentMap czyta przy ładowaniu (--highlight)'],
];
const legend = `    "legenda" [shape="plaintext" style="" fillcolor="#ffffff" label=<<TABLE BORDER="0" CELLBORDER="1" CELLSPACING="0" CELLPADDING="4">` +
  `<TR><TD COLSPAN="2" ALIGN="LEFT"><B>Legenda</B></TD></TR>` +
  LEGEND.map(([c, t]) => `<TR><TD BGCOLOR="${c}" WIDTH="18"> </TD><TD ALIGN="LEFT">${t}</TD></TR>`).join('') +
  `<TR><TD COLSPAN="2" ALIGN="LEFT">l. N = linia importu; ESM wykonuje importy pliku w tej kolejności, a plik dopiero po swoich importach</TD></TR>` +
  `<TR><TD COLSPAN="2" ALIGN="LEFT">przerywana szara = import samych typów, znika z JS</TD></TR>` +
  `<TR><TD COLSPAN="2" ALIGN="LEFT">Test wchodzi w PathInput: FormInput wykona się, zanim PathInput skończy ładowanie, więc componentMap trafi na TDZ.<BR ALIGN="LEFT"/>` +
  `Aplikacja wchodzi w FormInput (Page.tsx l. 7, przed PageHeader l. 13): PathInput i RootFolderSelectInput są gotowe przed componentMap.</TD></TR>` +
  `</TABLE>>]`;

const out = [];
lines.forEach((l, i) => {
  const e = edges.find((x) => x.i === i);
  if (e) { out.push(`${e.ind}"${e.from}" -> "${e.to}" [${edgeAttrs(e)}]`); return; }
  out.push(NODE.test(l) ? restyleNode(l) : l);
  if (i === 1) out.push(`    label=<<B>${TITLE}</B><BR/><FONT POINT-SIZE="9">${SUB}</FONT>> labelloc="t" labeljust="l" fontsize="12"`);
});
const last = out.map((l) => l.trim()).lastIndexOf('}');
out.splice(last, 0, legend);
// --out zamiast `>`: przekierowanie w PowerShellu przekodowuje stdout i psuje polskie znaki.
if (arg('--out')) fs.writeFileSync(arg('--out'), out.join('\n'), 'utf8');
else process.stdout.write(out.join('\n'));

const missing = edges.filter((e) => !e.line);
if (missing.length) console.error(`Brak linii importu dla: ${missing.map((e) => `${e.from} -> ${e.to}`).join(', ')}`);
console.error(`splot: ${knot.size} plików; ścieżki testu: ${testPaths.map((p) => p.map((v) => path.basename(v)).join(' → ')).join(' | ')}; aplikacji: ${appPaths.map((p) => p.map((v) => path.basename(v)).join(' → ')).join(' | ')}`);
