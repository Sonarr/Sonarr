'use strict';
/*
 * Raport granic warstw: wynik reguł z layers.dependency-cruiser.cjs zestawiony z aktywnością gita z mapy terytorium.
 *
 * Użycie (z katalogu głównego repo):
 *   npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/layers.dependency-cruiser.cjs -T json -f <tmp>/layers.json
 *   python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out <tmp>/hotspots.json
 *   node context/map/Scripts/Structure/Frontend/layers-report.cjs <tmp>/layers.json <tmp>/hotspots.json [--areas "Components/Page,Series/Index,..."]
 *
 * Markdown na stdout:
 *  1. liczba trafień każdej reguły;
 *  2. każde złamanie granicy (poza funkcja→funkcja): plik źródłowy [commity] → cel [commity], liczba wspólnych commitów
 *     i importowane nazwy (z kodu źródłowego);
 *  3. funkcja → UI innej funkcji: pary funkcji, cele w korzeniu funkcji i głębiej (wnętrze ekranu). Dla krawędzi
 *     głębokich i wychodzących z aktywnych obszarów: importowane nazwy i wspólne commity. „Razem 0” znaczy, że
 *     zależność nie była widoczna w żadnej zmianie w oknie;
 *  4. funkcja → dane innej funkcji: najczęstsze cele;
 *  5. importy samych typów (osobno, nie łamią granic);
 *  6. aktywne obszary: importy runtime według warstwy celu i złamania granic z obszaru;
 *  7. szkielet → funkcje, czyli kompozycja zgodna z projektem;
 *  8. katalogi builda; 9. rejestry i konfiguracja jako kod (fan-in i fan-out).
 * Commity pochodzą z `all_file_commits` w hotspots.json (te same filtry co rankingi mapy terytorium).
 */
const fs = require('fs');
const path = require('path');
const L = require('./cycleslib.cjs');
const { layerOf, REJESTR_PLIKI } = require('./layerslib.cjs');

const [layersJson, hotspotsJson] = process.argv.slice(2);
if (!layersJson || !hotspotsJson) { console.error('użycie: node layers-report.cjs <layers.json> <hotspots.json> [--areas "A,B"]'); process.exit(2); }
const c = require(path.resolve(layersJson));
const fc = require(path.resolve(hotspotsJson)).all_file_commits;
const AREAS = L.arg('--areas', 'Components/Page,Series/Index,Components/Form,Series/Details,Components (luzem),Settings/Profiles').split(',');

const s = L.short;
const feat = (p) => s(p).split('/')[0];
const n = (f) => (fc[f] || []).length;
const together = (a, b) => { const A = new Set(fc[a] || []); return (fc[b] || []).filter((h) => A.has(h)).length; };
const esc = (x) => x.replace(/[.*+?^${}()|[\]\\/]/g, '\\$&');
const mods = new Map(c.modules.map((m) => [m.source, m]));
function importedNames(x) {
  const dep = mods.get(x.from).dependencies.find((d) => d.resolved === x.to);
  if (!dep) return '?';
  const src = fs.readFileSync(x.from, 'utf8');
  const m = new RegExp(`import\\s+([^;]*?)\\s+from\\s*['"]${esc(dep.module)}['"]`, 's').exec(src);
  return m ? m[1].replace(/\s+/g, ' ').replace(/,\s*}/, ' }') : '?';
}
const edgeLine = (x) => `- \`${s(x.from)}\` [${n(x.from)}] → \`${s(x.to)}\` [${n(x.to)}], razem ${together(x.from, x.to)}: \`${importedNames(x)}\``;
const v = c.summary.violations;
const byRule = (name) => v.filter((x) => x.rule.name === name);
const FF_UI = 'funkcja-do-UI-innej-funkcji', FF_DATA = 'funkcja-do-danych-innej-funkcji';
const depth = (p) => s(p).split('/').length - 2; // 0 = plik w korzeniu funkcji

// 1
console.log(`# Granice warstw: ${c.summary.totalCruised} modułów, ${c.summary.totalDependenciesCruised} zależności, ${v.length} trafień (warn ${c.summary.warn}, info ${c.summary.info})\n`);
console.log('## 1. Trafienia reguł\n\n| Reguła | Severity | Trafień |\n|---|---|---|');
for (const r of c.summary.ruleSetUsed.forbidden) console.log(`| ${r.name} | ${r.severity} | ${byRule(r.name).length} |`);

// 2
console.log('\n## 2. Złamania i zależności poza funkcja→funkcja\n\n[N] = commity pliku w oknie; razem = wspólne commity.');
for (const r of c.summary.ruleSetUsed.forbidden) {
  if (r.name.includes('~') || [FF_UI, FF_DATA, 'do-katalogow-builda'].includes(r.name)) continue;
  const xs = byRule(r.name);
  if (!xs.length) continue;
  console.log(`\n### ${r.name} (${xs.length})`);
  xs.forEach((x) => console.log(edgeLine(x)));
}

// 3
const ui = byRule(FF_UI);
const pairs = {};
ui.forEach((x) => { const k = `${feat(x.from)} → ${feat(x.to)}`; pairs[k] = (pairs[k] || 0) + 1; });
const tgt = {};
ui.forEach((x) => { const t = (tgt[x.to] = tgt[x.to] || { n: 0, f: new Set() }); t.n++; t.f.add(feat(x.from)); });
const root = ui.filter((x) => depth(x.to) === 0).length;
console.log(`\n## 3. ${FF_UI} (${ui.length}): do korzenia funkcji ${root}, do wnętrza ekranu ${ui.length - root}\n`);
console.log(`Pary funkcji: ${Object.entries(pairs).sort((a, b) => b[1] - a[1]).map(([k, m]) => `${k} ${m}`).join('; ')}.\n`);
console.log('| Cel | Importów | Funkcji-importerów | Commity celu | Gdzie |\n|---|---|---|---|---|');
Object.entries(tgt).sort((a, b) => b[1].n - a[1].n).slice(0, 20)
  .forEach(([k, t]) => console.log(`| ${s(k)} | ${t.n} | ${[...t.f].join(', ')} | ${n(k)} | ${depth(k) === 0 ? 'korzeń' : 'wnętrze'} |`));
const focus = ui.filter((x) => depth(x.to) > 0 || AREAS.includes(L.area(x.from)));
console.log(`\nKrawędzie do wnętrza ekranu albo z aktywnych obszarów (${focus.length}, w tym ${focus.filter((x) => together(x.from, x.to) === 0).length} bez wspólnego commita):`);
focus.forEach((x) => console.log(edgeLine(x)));

// 4
const data = byRule(FF_DATA);
const dt = {};
data.forEach((x) => { const t = (dt[x.to] = dt[x.to] || { n: 0, f: new Set() }); t.n++; t.f.add(feat(x.from)); });
console.log(`\n## 4. ${FF_DATA} (${data.length}): najczęstsze cele\n`);
Object.entries(dt).sort((a, b) => b[1].n - a[1].n).slice(0, 12)
  .forEach(([k, t]) => console.log(`- ${s(k)} [${n(k)}]: ${t.n} importów z ${t.f.size} funkcji (${[...t.f].join(', ')})`));

// 5
console.log('\n## 5. Importy samych typów (osobno)\n');
const typeRules = c.summary.ruleSetUsed.forbidden.filter((r) => r.name.endsWith('~typy'));
console.log(typeRules.map((r) => `${r.name} ${byRule(r.name).length}`).join(', ') + `; razem ${typeRules.reduce((m, r) => m + byRule(r.name).length, 0)}.`);
const bt = {};
byRule('baza-w-gore~typy').forEach((x) => { const k = `${feat(x.from)} → ${s(x.to).split('/').slice(0, 2).join('/')}`; bt[k] = (bt[k] || 0) + 1; });
console.log(`Cele baza-w-gore~typy: ${Object.entries(bt).sort((a, b) => b[1] - a[1]).map(([k, m]) => `${k} ${m}`).join('; ')}.`);

// 6
console.log('\n## 6. Aktywne obszary: importy runtime według warstwy celu\n');
console.log('| Obszar | Plików | Commito-plików | Importy runtime według celu | Złamania granic z obszaru |\n|---|---|---|---|---|');
const srcMods = c.modules.filter((m) => m.source.startsWith(L.SRC));
for (const a of AREAS) {
  const files = srcMods.filter((m) => L.area(m.source) === a);
  const cnt = {};
  for (const m of files) for (const d of m.dependencies) {
    if (L.isTypeDep(d)) continue;
    let lay = layerOf(d.resolved);
    if (L.area(d.resolved) === a) lay = 'ten sam obszar';
    else if (lay.startsWith('FUNKCJE') && feat(d.resolved) === feat(m.source)) lay = 'ta sama funkcja';
    cnt[lay] = (cnt[lay] || 0) + 1;
  }
  const vi = {};
  v.filter((x) => L.area(x.from) === a && !x.rule.name.includes('~') && x.rule.name !== 'do-katalogow-builda')
    .forEach((x) => { vi[x.rule.name] = (vi[x.rule.name] || 0) + 1; });
  console.log(`| ${a} | ${files.length} | ${files.reduce((m, f) => m + n(f.source), 0)} | ${Object.entries(cnt).sort((x, y) => y[1] - x[1]).map(([k, m]) => `${k} ${m}`).join(', ')} | ${Object.entries(vi).map(([k, m]) => `${k} ${m}`).join(', ') || '—'} |`);
}

// 7
console.log('\n## 7. Szkielet → funkcje (kompozycja, runtime)\n');
for (const m of srcMods) {
  if (layerOf(m.source) !== 'SZKIELET' || /AppRoutes[.]tsx$/.test(m.source)) continue;
  m.dependencies.filter((d) => !L.isTypeDep(d) && layerOf(d.resolved).startsWith('FUNKCJE'))
    .forEach((d) => console.log(`- ${s(m.source)} → ${s(d.resolved)}`));
}
console.log('(App/AppRoutes.tsx pominięty, to tabela routingu: patrz sekcja 9)');

// 8
console.log('\n## 8. Katalogi builda\n');
const pk = {};
byRule('do-katalogow-builda').forEach((x) => { const m = x.to.match(/^node_modules\/((@[^/]+\/)?[^/]+)/); const k = m ? m[1] : s(x.to); pk[k] = (pk[k] || 0) + 1; });
const explicit = c.modules.flatMap((m) => m.dependencies.filter((d) => /(^|\/)(dist|build|_output)\//.test(d.module)).map((d) => `${s(m.source)}: ${d.module}`));
console.log(`${byRule('do-katalogow-builda').length} krawędzi do ${Object.keys(pk).length} paczek: ${Object.entries(pk).sort((a, b) => b[1] - a[1]).map(([k, m]) => `${k} ${m}`).join(', ')}.`);
console.log(`Specyfikatory z dist/build/_output wpisane wprost w kodzie: ${explicit.length}${explicit.length ? ` (${explicit.join('; ')})` : ''}.`);

// 9
console.log('\n## 9. Rejestry i konfiguracja jako kod (runtime)\n');
console.log('| Plik | Importerów | Folderów-importerów | Sam importuje z folderów | Commity |\n|---|---|---|---|---|');
for (const r of REJESTR_PLIKI.map((x) => L.SRC + x)) {
  const inn = srcMods.filter((m) => m.dependencies.some((d) => d.resolved === r && !L.isTypeDep(d)));
  const me = mods.get(r);
  const outF = me ? new Set(me.dependencies.filter((d) => !L.isTypeDep(d) && d.resolved.startsWith(L.SRC)).map((d) => feat(d.resolved))) : new Set();
  console.log(`| ${s(r)} | ${inn.length} | ${new Set(inn.map((m) => feat(m.source))).size} | ${outF.size} | ${n(r)} |`);
}
