'use strict';
/*
 * Ryzyka testowalności frontendu: co plik ciągnie za sobą, gdy test go zaimportuje.
 *
 * Użycie (z katalogu głównego repo):
 *   node context/map/Scripts/Structure/Frontend/testability.cjs <tmp>/cruise.json <tmp>/hotspots.json \
 *     [--areas "Components/Form,Components/Page,Components (luzem),Series/Index,Series/Details"] [--top 25]
 *
 * Wejście: JSON z dependency-cruisera liczony na PEŁNYM frontend/src (`npx depcruise frontend/src -T json`) oraz
 * hotspots.json z `hotspots.py --since 2025-11-28` (commity na plik, te same filtry co mapa terytorium).
 *
 * Model:
 * - domknięcie runtime = wszystkie pliki frontend/src osiągalne przez importy zostające w JS (bez type-only i
 *   pre-compilation-only, które Oxc usuwa). Tyle kodu wykona się przy imporcie pliku w teście, zanim cokolwiek
 *   zamockujemy;
 * - szew = miejsce, które w teście trzeba podmienić albo przygotować (API, store, window.Sonarr, router, SignalR,
 *   API przeglądarki, których nie ma w jsdom). Szwy rozpoznaje regex ścieżki, import paczki npm albo tekst pliku;
 * - punkt mockowania = bezpośredni import runtime, który sam jest szwem albo ma szew w swoim domknięciu. Przy teście
 *   jednostkowym z mockami modułów to dolna granica liczby `vi.mock`/`jest.mock` dla pliku;
 * - wejście TDZ = plik, który zaimportowany jako PIERWSZY (jak w teście) wchodzi do splotu runtime
 *   Components/Form ↔ FileBrowser ↔ Table tak, że FormInput.tsx buduje componentMap przed inicjalizacją PathInput
 *   albo RootFolderSelectInput (ta sama symulacja co cycles-load-order.cjs).
 */
const fs = require('fs');
const path = require('path');
const L = require('./cycleslib.cjs');
const { layerOf } = require('./layerslib.cjs');

const cruise = require(path.resolve(process.argv[2]));
const hs = require(path.resolve(process.argv[3]));
const AREAS = L.arg('--areas', 'Components/Form,Components/Page,Components (luzem),Series/Index,Series/Details').split(',');
const TOP = Number(L.arg('--top', '25'));
const fc = hs.all_file_commits;
const commits = (f) => (fc[f] ? fc[f].length : 0);

const S = L.SRC;
const pkg = (m) => m.replace(/^(@[^/]+\/[^/]+|[^/]+).*$/, '$1');

// --- graf: pliki własne (runtime / typy) i paczki npm używane w runtime -------------------------------------
const { runtime } = L.loadGraph(cruise);
const own = [...runtime.keys()];
const npmOf = new Map(); // plik -> Set(paczek npm importowanych w runtime)
const typeDeps = new Map(); // plik -> Set(plików własnych importowanych tylko jako typ)
for (const m of cruise.modules) {
  if (!m.source.startsWith(S)) continue;
  const n = new Set(), t = new Set();
  for (const d of m.dependencies) {
    if (d.resolved.startsWith(S)) { if (L.isTypeDep(d)) t.add(d.resolved); }
    else if (d.dependencyTypes.some((x) => x.startsWith('npm')) && !L.isTypeDep(d)) n.add(pkg(d.module));
  }
  for (const x of runtime.get(m.source) || []) t.delete(x); // ten sam plik importowany też w runtime
  npmOf.set(m.source, n);
  typeDeps.set(m.source, t);
}
const rev = new Map(own.map((f) => [f, new Set()]));
for (const [f, tos] of runtime) for (const t of tos) rev.get(t).add(f);

const src = new Map(own.map((f) => { try { return [f, fs.readFileSync(f, 'utf8')]; } catch { return [f, '']; } }));

// --- szwy ----------------------------------------------------------------------------------------------------
const re = (x) => new RegExp(`^${S.replace(/\//g, '\\/')}${x}`);
const API = [re('Helpers/Hooks/(useApiQuery|useApiMutation|usePagedApiQuery)[.]ts$'), re('Utilities/Fetch/fetchJson[.]ts$')];
const AJAX = [re('Utilities/(requestAction|createAjaxRequest)[.]js$')];
const CMD = [re('Commands/useCommands[.]ts$')];
const PERSIST = [re('Helpers/createPersist[.]ts$')];
const APPSTORE = [re('App/appStore[.]ts$')];
const DOM_NPM = new Set(['react-window', '@dnd-kit/react', '@dnd-kit/helpers', '@dnd-kit/abstract', '@dnd-kit/collision',
  'chart.js', 'react-chartjs-2', '@floating-ui/react', '@floating-ui/react-dom', 'react-focus-lock', 'react-lazyload',
  'react-custom-scrollbars-2', 'react-use-measure', '@juggle/resize-observer', 'mousetrap', 'react-slider',
  'react-autosuggest', '@fluentui/priority-overflow', 'react-google-recaptcha']);
const ROUTER_NPM = new Set(['react-router', 'react-router-dom']);
// window.Sonarr czytany przy ŁADOWANIU modułu: linia bez wcięcia (poziom modułu) albo store tworzony na poziomie
// modułu. createPersist i appStore sprawdzone ręcznie: oba wywoływane w `create(...)` przy imporcie pliku store'a.
const WIN_LOAD_MANUAL = new Set([`${S}Helpers/createPersist.ts`, `${S}App/appStore.ts`]);
const winLoad = (f) => WIN_LOAD_MANUAL.has(f) || /^\S.*window\.Sonarr/m.test(src.get(f));
const BROWSER_API = /matchMedia|IntersectionObserver|ResizeObserver|devicePixelRatio|navigator\.userAgent/;

// Poziomy szwów:
//  DANE   sieć i serwer: w każdym teście trzeba ułożyć odpowiedź (MSW albo mock modułu);
//  STAN   stan globalny na poziomie modułu: przeżywa między testami, trzeba go resetować;
//  ŚRODOWISKO  jednorazowy setup: window.Sonarr, router jako wrapper, polyfille DOM.
const DANE = ['API', 'AJAX', 'CMD', 'SIGNALR'];
const STAN = ['STORE', 'PERSIST', 'APPSTORE'];
const SIDE = [...DANE, ...STAN];
// Store globalny = store zustand tworzony na POZIOMIE MODUŁU (żyje między testami). Store tworzony w hooku
// (np. App/Select/useSelectStore.ts: `useRef(create(...))`) jest per instancja i do tego poziomu nie należy.
// Store'y z helpera (createOptionsStore → createPersist) nie importują paczki zustand same, więc liczy się tekst:
// `const x = create<...>(` bez wcięcia albo `createOptionsStore<...>(` z wcięciem ≤ 2 po `export const {...} =`.
const STORE_CALL = '(?:create|createPersist|createOptionsStore)\\s*[<(]';
function moduleLevelStore(text) {
  for (const line of text.split('\n')) {
    const indent = line.length - line.trimStart().length, body = line.trim();
    if (indent === 0 && new RegExp(`^(?:export\\s+)?(?:const|let)\\s[^=]*=\\s*${STORE_CALL}`).test(body)) return true;
    if (indent <= 2 && new RegExp(`^${STORE_CALL}`).test(body)) return true;
  }
  return false;
}
/** Szwy samego pliku (bez domknięcia). */
function seamsOf(f) {
  const s = new Set();
  const n = npmOf.get(f) || new Set();
  if (API.some((r) => r.test(f))) s.add('API');
  if (AJAX.some((r) => r.test(f)) || n.has('jquery')) s.add('AJAX');
  if (CMD.some((r) => r.test(f))) s.add('CMD');
  if (moduleLevelStore(src.get(f))) s.add('STORE');
  if (PERSIST.some((r) => r.test(f))) s.add('PERSIST');
  if (APPSTORE.some((r) => r.test(f))) s.add('APPSTORE');
  if ([...n].some((p) => ROUTER_NPM.has(p))) s.add('ROUTER');
  if (n.has('@microsoft/signalr')) s.add('SIGNALR');
  if (winLoad(f)) s.add('WIN_LOAD');
  else if (/window\.Sonarr/.test(src.get(f))) s.add('WIN');
  if ([...n].some((p) => DOM_NPM.has(p)) || BROWSER_API.test(src.get(f))) s.add('DOM');
  if (/(Context|Provider)[.]tsx?$/.test(f)) s.add('CTX');
  return s;
}
const SEAM = new Map(own.map((f) => [f, seamsOf(f)]));

// --- domknięcia ----------------------------------------------------------------------------------------------
const closureCache = new Map();
function closure(f) {
  if (closureCache.has(f)) return closureCache.get(f);
  const seen = new Set([f]); const q = [f];
  while (q.length) { const v = q.shift(); for (const w of runtime.get(v) || []) if (!seen.has(w)) { seen.add(w); q.push(w); } }
  seen.delete(f);
  closureCache.set(f, seen);
  return seen;
}
function dependentsAll(f) {
  const seen = new Set([f]); const q = [f];
  while (q.length) { const v = q.shift(); for (const w of rev.get(v) || []) if (!seen.has(w)) { seen.add(w); q.push(w); } }
  seen.delete(f);
  return seen;
}
const seamsIn = (files) => { const s = new Set(); for (const x of files) for (const t of SEAM.get(x) || []) s.add(t); return s; };
const sideIn = (f) => SIDE.some((t) => SEAM.get(f).has(t)) || [...closure(f)].some((x) => SIDE.some((t) => SEAM.get(x).has(t)));
const npmIn = (f) => { const s = new Set(npmOf.get(f)); for (const x of closure(f)) for (const p of npmOf.get(x)) s.add(p); return s; };
const storesIn = (f) => [...closure(f), f].filter((x) => SEAM.get(x).has('STORE'));

// --- symulacja kolejności ładowania (jak cycles-load-order.cjs) --------------------------------------------
const esc = (x) => x.replace(/[.*+?^${}()|[\]\\/]/g, '\\$&');
const ordered = new Map();
for (const m of cruise.modules) {
  if (!m.source.startsWith(S)) continue;
  const text = src.get(m.source) || '';
  const list = m.dependencies
    .filter((d) => !L.isTypeDep(d) && !d.dynamic && d.resolved.startsWith(S))
    .map((d) => { const r = new RegExp(`(?:from|import)\\s*["']${esc(d.module)}["']`).exec(text); return { to: d.resolved, pos: r ? r.index : Infinity }; })
    .sort((a, b) => a.pos - b.pos);
  ordered.set(m.source, [...new Set(list.map((x) => x.to))]);
}
const MOD = `${S}Components/Form/FormInput.tsx`;
const NEEDS = [`${S}Components/Form/PathInput.tsx`, `${S}Components/Form/Select/RootFolderSelectInput.tsx`];
/** null albo { needs: niezainicjowane importy, chain: stos ładowania w chwili wykonania FormInput }. */
function tdzAsFirstImport(entry) {
  const state = new Map(); const stack = []; let bad = null;
  (function visit(v) {
    if (state.has(v)) return;
    state.set(v, 1); stack.push(v);
    for (const w of ordered.get(v) || []) visit(w);
    if (v === MOD && !bad) {
      const b = NEEDS.filter((n) => state.get(n) !== 2);
      if (b.length) bad = { needs: b.map(L.short), chain: stack.map(L.short) };
    }
    state.set(v, 2); stack.pop();
  })(entry);
  return bad;
}

// --- raport --------------------------------------------------------------------------------------------------
const inArea = (f) => AREAS.includes(L.area(f));
const files = own.filter(inArea);
const med = (a) => { const s = [...a].sort((x, y) => x - y); return s.length ? s[Math.floor((s.length - 1) / 2)] : 0; };
const pct = (a, b) => (b ? `${Math.round((100 * a) / b)}%` : '—');

const rows = files.map((f) => {
  const cl = closure(f);
  const direct = [...(runtime.get(f) || [])];
  const mockPoints = direct.filter((d) => sideIn(d));
  const tseams = seamsIn(cl);
  return {
    f, a: L.area(f), layer: layerOf(f), commits: commits(f),
    ce: direct.length, cl: cl.size, npm: npmIn(f).size,
    ca: (rev.get(f) || new Set()).size, caAll: dependentsAll(f).size,
    own: SEAM.get(f), trans: tseams, mock: mockPoints,
    stores: storesIn(f).length, types: typeDeps.get(f).size,
    tdz: tdzAsFirstImport(f),
    hasSide: sideIn(f),
  };
});

const all = own.length;
const winAll = own.filter((f) => SEAM.get(f).has('WIN_LOAD') || [...closure(f)].some((x) => SEAM.get(x).has('WIN_LOAD'))).length;
const apiAll = own.filter((f) => SEAM.get(f).has('API') || [...closure(f)].some((x) => SEAM.get(x).has('API'))).length;
const tdzAll = own.filter((f) => tdzAsFirstImport(f)).length;
console.log(`# Testowalność: ${files.length} plików w ${AREAS.length} obszarach, graf ${all} plików własnych\n`);
console.log(`- pliki, których nie da się zaimportować bez \`window.Sonarr\` (WIN_LOAD w domknięciu): ${winAll}/${all} (${pct(winAll, all)})`);
console.log(`- pliki z klientem API w domknięciu: ${apiAll}/${all} (${pct(apiAll, all)})`);
console.log(`- pliki, które zaimportowane jako pierwsze wywołują TDZ w componentMap: ${tdzAll}/${all}`);
const storeFiles = own.filter((f) => SEAM.get(f).has('STORE'));
console.log(`- store'y zustand na poziomie modułu: ${storeFiles.length} plików, z tego ${storeFiles.filter((f) => closure(f).has(`${S}Helpers/createPersist.ts`)).length} zapisuje do localStorage przez createPersist`);
console.log(`- poziomy szwów: DANE = ${DANE.join(', ')}; STAN = ${STAN.join(', ')}; ŚRODOWISKO = WIN_LOAD, WIN, ROUTER, DOM, CTX\n`);

console.log('## Obszary\n');
console.log('| Obszar | Pliki | Commity | Domknięcie: mediana / max | DANE w domknięciu | STAN w domknięciu | WIN_LOAD | ROUTER | SIGNALR | Store\'y (mediana) | Punkty mockowania: mediana / max | Wejścia TDZ |');
console.log('|---|---|---|---|---|---|---|---|---|---|---|---|');
for (const a of AREAS) {
  const r = rows.filter((x) => x.a === a);
  const has = (t) => r.filter((x) => x.own.has(t) || x.trans.has(t)).length;
  const hasAny = (ts) => r.filter((x) => ts.some((t) => x.own.has(t) || x.trans.has(t))).length;
  console.log(`| ${a} | ${r.length} | ${r.reduce((s, x) => s + x.commits, 0)} | ${med(r.map((x) => x.cl))} / ${Math.max(0, ...r.map((x) => x.cl))} | ${pct(hasAny(DANE), r.length)} | ${pct(hasAny(STAN), r.length)} | ${pct(has('WIN_LOAD'), r.length)} | ${pct(has('ROUTER'), r.length)} | ${pct(has('SIGNALR'), r.length)} | ${med(r.map((x) => x.stores))} | ${med(r.map((x) => x.mock.length))} / ${Math.max(0, ...r.map((x) => x.mock.length))} | ${r.filter((x) => x.tdz).length} |`);
}

const fmtSet = (s) => [...s].sort().join(' ');
console.log(`\n## Pliki (TOP ${TOP} wg commitów, potem domknięcia)\n`);
console.log('| Plik | Commity | Warstwa | Ce | Domknięcie (npm) | Ca / wszyscy zależni | Szwy własne | Szwy w domknięciu | Punkty mockowania | Store\'y | Typy | TDZ |');
console.log('|---|---|---|---|---|---|---|---|---|---|---|---|');
for (const r of [...rows].sort((x, y) => y.commits - x.commits || y.cl - x.cl).slice(0, TOP)) {
  console.log(`| \`${L.short(r.f)}\` | ${r.commits} | ${r.layer} | ${r.ce} | ${r.cl} (${r.npm}) | ${r.ca} / ${r.caAll} | ${fmtSet(r.own) || '—'} | ${fmtSet(r.trans) || '—'} | ${r.mock.length} | ${r.stores} | ${r.types} | ${r.tdz ? 'tak' : ''} |`);
}

console.log('\n## Najczęstsze punkty mockowania w obszarach (bezpośrednie importy z szwem w domknięciu)\n');
for (const a of AREAS) {
  const cnt = new Map();
  for (const r of rows.filter((x) => x.a === a)) for (const m of r.mock) cnt.set(m, (cnt.get(m) || 0) + 1);
  const top = [...cnt].sort((x, y) => y[1] - x[1] || x[0].localeCompare(y[0])).slice(0, 8);
  console.log(`- **${a}:** ${top.map(([m, c]) => `\`${L.short(m)}\` ${c} [${fmtSet(new Set([...SEAM.get(m)].filter((t) => SIDE.includes(t)))) || 'przez domknięcie'}]`).join(', ') || '—'}`);
}

console.log('\n## Pliki bez szwów DANE i STAN (test jednostkowy z samym setupem środowiska)\n');
const envOnly = (x) => [...new Set([...x.own, ...x.trans])];
for (const a of AREAS) {
  const ra = rows.filter((x) => x.a === a);
  const r = ra.filter((x) => !x.hasSide);
  const clean = r.filter((x) => !envOnly(x).some((t) => ['WIN', 'WIN_LOAD', 'ROUTER'].includes(t)));
  console.log(`- **${a}:** ${r.length}/${ra.length} bez DANE/STAN, z tego ${clean.length} bez window.Sonarr i routera. Najaktywniejsze: ${r.sort((x, y) => y.commits - x.commits).slice(0, 8).map((x) => `\`${L.short(x.f).split('/').pop()}\` [${x.commits}; ${envOnly(x).filter((t) => t !== 'CTX').sort().join(' ') || 'nic'}]`).join(', ') || '—'}`);
}

console.log('\n## Wejścia TDZ w obszarach (plik zaimportowany jako pierwszy)\n');
for (const r of rows.filter((x) => x.tdz)) console.log(`- \`${L.short(r.f)}\` [${r.commits}] → niezainicjowane: ${r.tdz.needs.join(', ')}; stos: ${r.tdz.chain.join(' → ')}`);

console.log('\n## Ciężkie zależności DOM w domknięciu (paczki z listy DOM_NPM)\n');
for (const a of AREAS) {
  const cnt = new Map();
  for (const r of rows.filter((x) => x.a === a)) for (const p of npmIn(r.f)) if (DOM_NPM.has(p)) cnt.set(p, (cnt.get(p) || 0) + 1);
  console.log(`- **${a}:** ${[...cnt].sort((x, y) => y[1] - x[1]).map(([p, c]) => `${p} ${c}`).join(', ') || '—'}`);
}

if (process.argv.includes('--json')) fs.writeFileSync(L.arg('--json'), JSON.stringify(rows.map((r) => ({ ...r, f: L.short(r.f), own: [...r.own], trans: [...r.trans], mock: r.mock.map(L.short) })), null, 1));
