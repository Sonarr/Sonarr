'use strict';
/*
 * Minimalne odtworzenie ryzyka z FormInput.tsx w natywnym ESM (tak ładuje moduły serwer `vite` w trybie dev).
 *
 * Użycie: node context/map/Scripts/Structure/Frontend/cycles-tdz-repro.cjs
 *
 * Dwa moduły w pętli, jak FormInput ↔ PathInput przez Table/FileBrowser w Sonarr:
 *  - formInput.mjs na poziomie modułu buduje mapę z importu PathInput (jak `componentMap` w FormInput.tsx:64);
 *  - pathInput.mjs eksportuje `export default PathInput;`, w tej samej formie co PathInput.tsx:44.
 * Każde wejście jest uruchamiane w osobnym procesie Node, więc pamięć modułów zaczyna się od zera.
 * Pliki trafiają do katalogu tymczasowego systemu i są potem usuwane.
 */
const fs = require('fs');
const os = require('os');
const path = require('path');
const { execFileSync } = require('child_process');
const { pathToFileURL } = require('url');

const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'tdz-repro-'));
fs.writeFileSync(path.join(dir, 'formInput.mjs'),
  "import PathInput from './pathInput.mjs';\nconst componentMap = { path: PathInput };\nexport default function FormInput() { return componentMap; }\n");
fs.writeFileSync(path.join(dir, 'pathInput.mjs'),
  "import FormInput from './formInput.mjs';\nfunction PathInput() { return FormInput; }\nexport default PathInput;\n");

for (const entry of ['formInput.mjs', 'pathInput.mjs']) {
  const url = pathToFileURL(path.join(dir, entry)).href;
  const code = `import(${JSON.stringify(url)}).then(() => console.log('ok')).catch((e) => console.log(e.name + ': ' + e.message))`;
  const out = execFileSync(process.execPath, ['-e', code], { encoding: 'utf8' }).trim();
  console.log(`wejście ${entry.padEnd(14)} → ${out}`);
}
fs.rmSync(dir, { recursive: true, force: true });
