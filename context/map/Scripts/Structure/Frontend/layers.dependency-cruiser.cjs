/*
 * Granice warstw frontendu Sonarr jako reguły dependency-cruisera. Warstwy są opisane w layerslib.cjs.
 *
 * Użycie (z katalogu głównego repo):
 *   npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/layers.dependency-cruiser.cjs -T json -f <tmp>/layers.json
 *   npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/layers.dependency-cruiser.cjs -T err-long   # czytelnie
 *
 * Bierze `options` z .dependency-cruiser.cjs w repo (tsConfig, tsPreCompilationDeps: 'specify', exclude CSS,
 * doNotFollow node_modules), ale zamiast reguł bazowych sprawdza tylko granice warstw. `cache` jest wyłączony, żeby
 * wynik nie mieszał się z cache konfiguracji bazowej. Nie używamy `extends`, bo wciągnąłby reguły bazowe.
 *
 * Każda granica ma do 3 reguł:
 *  - główną: import runtime, cel nie jest rejestrem;
 *  - `~typy`: import samych typów (type-only, pre-compilation-only). Znika w buildzie, więc nie łamie granicy;
 *  - `~rejestr`: import runtime rejestru albo konfiguracji zapisanej jako kod w warstwie docelowej.
 * Osobno: `do-katalogow-builda` (importy rozwiązane do dist/build/_output).
 * Severity: `warn` = złamanie granicy, `info` = zależność dopuszczalna albo do wypisania osobno. Kod wyjścia liczy
 * tylko błędy, więc zawsze jest 0.
 */
const path = require('path');
const { S, FEAT, HOOK_TSX, LAYER, LAYER_NOT, REJESTR } = require('./layerslib.cjs');
const base = require(path.join(__dirname, '../../../../../.dependency-cruiser.cjs'));

const ALL_REJESTR = Object.values(REJESTR).flat();
const TYPY = ['type-only', 'pre-compilation-only'];

function boundary(name, comment, from, toLayers, { severity = 'warn', toPathNot = [] } = {}) {
  const toPath = toLayers.flatMap((l) => LAYER[l]);
  const notPath = [...toPathNot, ...toLayers.flatMap((l) => LAYER_NOT[l] || [])];
  const reg = toLayers.flatMap((l) => REJESTR[l] || []);
  const opt = notPath.length ? { pathNot: notPath } : {};
  const rules = [
    { name, comment, severity, from, to: { path: toPath, pathNot: [...notPath, ...ALL_REJESTR], dependencyTypesNot: TYPY } },
    { name: `${name}~typy`, comment: `${comment} (tylko typy)`, severity: 'info', from, to: { path: toPath, ...opt, dependencyTypes: TYPY } },
  ];
  if (reg.length) rules.push({ name: `${name}~rejestr`, comment: `${comment} (import rejestru)`, severity: 'info', from, to: { path: reg, ...opt, dependencyTypesNot: TYPY } });
  return rules;
}

const kit = { path: LAYER.KIT, pathNot: LAYER.SZKIELET };
const feat = { path: `${S}(${FEAT})/` }; // grupa $1 = funkcja źródłowa, użyta w to.pathNot
const uiFile = { path: `${S}(Components|${FEAT})/.*[.](tsx|jsx)$`, pathNot: HOOK_TSX };
const ajax = `${S}Utilities/(createAjaxRequest|requestAction)[.]js$`;

const forbidden = [
  ...boundary('baza-w-gore', 'Baza (Utilities, typings, Helpers/Props, Styles) nie zależy od wyższych warstw',
    { path: LAYER.BAZA }, ['INFRA', 'DOMENA', 'KIT', 'FUNKCJE', 'SZKIELET']),
  ...boundary('infra-do-domeny-i-funkcji', 'Infrastruktura (Helpers/Hooks, stan App) nie zależy od danych domeny ani funkcji',
    { path: LAYER.INFRA }, ['DOMENA', 'FUNKCJE']),
  ...boundary('infra-do-UI', 'Infrastruktura nie zależy od komponentów UI ani szkieletu', { path: LAYER.INFRA }, ['KIT', 'SZKIELET']),
  ...boundary('domena-do-UI', 'Moduły domeny nie zależą od UI (kit, szkielet, ekrany)', { path: LAYER.DOMENA }, ['KIT', 'SZKIELET', 'FUNKCJE_UI']),
  ...boundary('domena-do-danych-funkcji', 'Moduł domeny korzysta z danych funkcji (np. hooków Settings)',
    { path: LAYER.DOMENA }, ['FUNKCJE_DANE'], { severity: 'info' }),
  ...boundary('kit-do-UI-funkcji', 'Wspólne komponenty nie zależą od ekranów funkcji', kit, ['FUNKCJE_UI']),
  ...boundary('kit-do-danych-funkcji', 'Wspólny komponent pobiera dane funkcji (komponent „smart”)', kit, ['FUNKCJE_DANE'], { severity: 'info' }),
  ...boundary('kit-do-szkieletu', 'Wspólne komponenty nie zależą od szkieletu aplikacji', kit, ['SZKIELET']),
  ...boundary('funkcja-do-UI-innej-funkcji', 'Ekran nie importuje komponentów UI innej funkcji', feat, ['FUNKCJE_UI'], { toPathNot: [`${S}$1/`] }),
  ...boundary('funkcja-do-danych-innej-funkcji', 'Ekran korzysta z danych innej funkcji (hook, model, store)',
    feat, ['FUNKCJE_DANE'], { severity: 'info', toPathNot: [`${S}$1/`] }),
  ...boundary('funkcja-do-szkieletu', 'Funkcje nie zależą od wnętrza szkieletu (Header, Sidebar, App)', { path: LAYER.FUNKCJE }, ['SZKIELET']),
  { name: 'stara-sciezka-ajax', comment: 'Dostęp do API przez createAjaxRequest/requestAction (sprzed migracji na react-query)', severity: 'warn',
    from: { pathNot: ajax }, to: { path: ajax, dependencyTypesNot: TYPY } },
  { name: 'fetch-z-komponentu', comment: 'Komponent UI woła fetch bez hooka danych (Helpers/Hooks/useApi*)', severity: 'warn',
    from: uiFile, to: { path: `${S}Utilities/Fetch/`, dependencyTypesNot: TYPY } },
  { name: 'fetch-z-komponentu~typy', comment: 'Komponent UI importuje typy z Utilities/Fetch', severity: 'info',
    from: uiFile, to: { path: `${S}Utilities/Fetch/`, dependencyTypes: TYPY } },
  { name: 'do-katalogow-builda', comment: 'Import rozwiązany do zbudowanego kodu (dist/build) albo do _output', severity: 'info',
    from: { path: S }, to: { path: '(^|/)(dist|build|_output)/' } },
];

module.exports = { forbidden, options: { ...base.options, cache: false } };
