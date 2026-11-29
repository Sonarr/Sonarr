'use strict';
/*
 * Aktywność plików z pętli w oknie mapy terytorium, policzona z tego samego hotspots.json co rankingi.
 * Dzięki temu filtry są identyczne: boty, MASS_COMMITS, szum i przepięte stare ścieżki.
 *
 * Użycie (z katalogu głównego repo):
 *   python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out <tmp>/hotspots.json
 *   node context/map/Scripts/Structure/Frontend/cycles-git.cjs <tmp>/hotspots.json \
 *     "R1=Components/Form/PathInputInternal.tsx,Components/FileBrowser/FileBrowserModal.tsx,..." ...
 *
 * Ścieżki podaje się względem frontend/src. Dla każdej grupy skrypt wypisuje commity na plik, commity
 * dotykające któregokolwiek pliku grupy oraz commity zmieniające co najmniej dwa pliki grupy naraz.
 */
const path = require('path');
const hs = require(path.resolve(process.argv[2]));
const fc = hs.all_file_commits;

console.log(`Okno od ${hs.since}: ${hs.total_commits_window} commitów, po filtrach ${hs.kept_commits}.\n`);
console.log('| Grupa | Commity na plik | Dowolny plik grupy | ≥2 pliki naraz |\n|---|---|---|---|');
for (const spec of process.argv.slice(3)) {
  const [label, list] = spec.split('=');
  const files = list.split(',').map((f) => `frontend/src/${f}`);
  const per = files.map((f) => `${path.basename(f).replace(/\.tsx?$/, '')} ${(fc[f] || []).length}`);
  const count = new Map();
  for (const f of files) for (const h of fc[f] || []) count.set(h, (count.get(h) || 0) + 1);
  const together = [...count.values()].filter((n) => n >= 2).length;
  console.log(`| ${label} | ${per.join(', ')} | ${count.size} | ${together} |`);
}
