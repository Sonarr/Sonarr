# Artefakt 2: Struktura frontendu (graf zależności)

Podsumowanie sesji szerokiego skanu struktury `frontend/src` za pomocą dependency-cruisera. Część artefaktu 2
(wejście: [`artifact-2-structure.md`](artifact-2-structure.md)). Szczegóły, tabele i metodyka są w dokumentach z
[`WideScan/Structure/Frontend/`](WideScan/Structure/Frontend/), a skrypty w
[`Scripts/Structure/Frontend/`](Scripts/Structure/Frontend/README.md). Aktywność plików i obszarów pochodzi z
[`artifact-1-territory.md`](artifact-1-territory.md).

- **Data:** 2026-11-28 → 2026-11-29
- **Zakres:** tylko `frontend/src` (TS/JS). Backendu w C# dependency-cruiser nie widzi, więc to osobny krok
  (patrz [Następny krok](#następny-krok-backend-c)).
- **Źródła:**
  - dependency-cruiser 18.9.0, config w `.dependency-cruiser.cjs`; jeden przebieg do JSON-a, a wszystkie analizy na nim;
  - aktywność: `Scripts/Terytorium/hotspots.py --since 2025-11-28`, czyli te same filtry co w mapie terytorium;
  - kontrola: transformer Vite 8.3.4 (`transformWithOxc`), symulacja kolejności ładowania ESM, odtworzenie TDZ w Node;
  - ręczny odczyt miejsc wskazanych przez skrypty (numery linii w dokumentach).

## Zakres danych

| Miara | Wartość |
|---|---|
| Moduły | 994 (943 własne = wszystkie pliki `.ts/.tsx/.js` w `frontend/src`, plus 51 paczek npm) |
| Zależności | 6641: 4751 przez aliasy (`Components/...`), 869 względnych, 1021 do npm |
| Nierozwiązane importy | 0 |
| Krawędzie typów | 873 zwykłe `import` samych typów (`pre-compilation-only`) i 9 `import type`; Oxc usuwa je z JS |
| Naruszenia w configu bazowym | 348: 6 błędów, 7 ostrzeżeń, 335 info (w tym 282 `SDP`) |
| Badane obszary | 5 aktywnych z artefaktu 1, razem 170 plików: `Components/Form`, `Components/Page`, `Components (luzem)`, `Series/Index`, `Series/Details` |

- **Wykluczone:** ~390 importów CSS modules (liście bez struktury) i generowane `*.css.d.ts`.
- **Jednostka obszaru:** dwa poziomy pod `frontend/src` (np. `Series/Index`), tak jak w mapie terytorium.
- **Zasada:** cykle i metryki liczone na pełnym grafie, filtrowany jest dopiero wynik. `--include-only` zaniża Ca i Ce
  (np. `SeriesIndex.tsx`: Ce 43 na pełnym grafie, 15 po filtrze).

## Najważniejsze wnioski

1. **Sprzężenia zmian z artefaktu 1 mają pokrycie w importach.**
   - `App` + `Components/Page` (69% wspólnych commitów) to jeden moduł szkieletu, także w grafie.
   - „Zmiana `Components/Form` rozchodzi się po ekranach” ma konkretny mechanizm: `FormInput.tsx` jako rejestr
     `componentMap` (63 importerów, 245 zależnych pośrednio) i splot runtime z `Table`.
2. **Wszystkie cykle runtime to jeden splot 9 plików** na styku `Components/Form`, `Components/FileBrowser` i
   `Components/Table`:
   - **R1 (3 pliki):** `PathInputInternal → FileBrowserModal → FileBrowserModalContent → PathInputInternal`;
   - **R2 (7 plików):** `FormInput → RootFolderSelectInput → FileBrowserModal → FileBrowserModalContent → Table →
     TableOptionsModalWrapper → TableOptionsModal → FormInput` (wariant przez `PathInput` ma 8).

   dependency-cruiser zgłasza jako runtime **1 z 11** krawędzi splotu. 6 oznacza jako „tylko typy” (info), 4 pomija.
3. **Start aplikacji zależy od kolejności importów w szkielecie (TDZ).** `FormInput.tsx:64` buduje `componentMap`
   przy ładowaniu modułu i czyta w nim `PathInput` oraz `RootFolderSelectInput`. Aplikacja wchodzi do splotu przez
   `FormInput` (łańcuch z `Page.tsx`), więc działa. Wejście przez `PathInput` albo `RootFolderSelectInput` daje
   `ReferenceError: Cannot access 'PathInput' before initialization` w natywnym ESM. Tak samo zachowa się test, który
   zaimportuje `SeriesDetails.tsx` jako pierwszy.
4. **Cykle „tylko z typów” są szumem:** 40 z 53 wynika z jednej krawędzi
   `FormInputGroupContext.tsx:3 import type { ValidationMessage } from './FormInput'`. Oxc usuwa wszystkie 14 krawędzi
   typów w SCC, a wszystkie 11 krawędzi runtime zostaje (próba kontrolna: 0 niezgodności).
5. **Dolne warstwy trzymają granice prawie idealnie.** UI kit (`Components` bez szkieletu) importuje 0 ekranów i 0
   plików szkieletu, domena 0 plików UI, baza ma 1 import runtime w górę. Słabą granicą jest **funkcja ↔ funkcja**:
   134 importy komponentów innej funkcji, z czego 40 sięga do wnętrza cudzego ekranu.
6. **Ukryte węzły leżą we wnętrzach ekranów i w złych folderach.**
   - `Activity/Queue/Details/QueueDetailsProvider.tsx`: 15 importerów z 4 funkcji, z żadnym nie zmienił się razem.
   - `Helpers/Hooks/useAppPage.ts` (13 commitów): bramka startu aplikacji z 11 hookami danych, w folderze „ogólnych hooków”.
   - `Components/SignalRListener.tsx` (13 commitów): kod szkieletu w UI kicie.
7. **Po migracji Redux → react-query zostały dwie ścieżki do API.** `App/appStore.ts:5`
   (`import fetchJson from 'Utilities/requestAction'`), `useCaptcha.ts`, `useOAuth.ts` i `Diag/ConsoleApi.js`
   idą przez jQuery-ajax (`createAjaxRequest.js`). Nazwa importu w `appStore` sugeruje nowy `fetchJson`.
8. **Frontend nie ma testów ani runnera.** Analiza testowalności mówi więc, ile będzie kosztował pierwszy test:
   - 3 przeszkody globalne, każdą rozwiązuje się raz w setupie: `window.Sonarr` przy imporcie (53% plików),
     27 store'ów zustand na poziomie modułu (23 z localStorage), TDZ w `componentMap` (9 wejść);
   - **tanie w izolacji:** `Components/Form`, `Components (luzem)`, większość `Components/Page`;
   - **drogie:** `Series/Index` (78% plików z API w domknięciu) i `Series/Details` (`SeriesDetails.tsx`: domknięcie
     415 plików, 17 punktów mockowania). Tu naturalny jest test integracyjny albo e2e.
9. **Dług da się policzyć.** Reguła `SDP` (stabilne zależności) daje 282 krawędzie (252 po odjęciu wpływu npm), z
   czego 42 wychodzą z `Components/Form`, a 26 z samego `FormInput.tsx`. Wyspa JS w TS to praktycznie jeden plik:
   `Helpers/Props/index.js` (Ca 341). 6 plików jest martwych (`no-orphans`).

## Terytorium × struktura

Zestawienie aktywności z artefaktu 1 z tym, co pokazał graf.

| Obszar (commity) | Co mówi graf | Wniosek |
|---|---|---|
| `Components/Page` (50) | Nie łamie żadnej granicy. `Page.tsx` decyduje o bezpiecznej kolejności ładowania splotu. Szkielet ma wszystkie rodzaje szwów naraz (dane, stan, SignalR, router). | Najaktywniejszy, ale nie splątany. Zmiana kolejności importów w `Page.tsx` może zepsuć start aplikacji. Testy: e2e. |
| `Series/Index` (48) | Brak cykli. Klient splotu (7× `FormInput`), zależy od wnętrza `Activity/Queue`. Mediana domknięcia 63 pliki, `SeriesIndex.tsx` ma 16 punktów mockowania. | Zmiany lokalne pod kątem cykli, ale drogie do przetestowania w izolacji. Testy: integracja z mockiem HTTP. |
| `Components/Form` (47) | Splot runtime, TDZ, rejestr `componentMap`, 7 domenowych selectów pobierających dane `Settings`. Granica kitu jest jednak dotrzymana, a pojedyncze kontrolki są tanie w teście. | Główne ognisko strukturalne frontendu. Etykieta „rosnący” z artefaktu 1 oznacza, że każda nowa kontrolka trafia do `componentMap`. |
| `Series/Details` (41) | Brak cykli. Najbardziej zależny od innych funkcji (18 ze 146 importów runtime), `EpisodeRow.tsx` importuje 9 komponentów innych funkcji, `SeriesDetails.tsx` jest wejściem TDZ. | Najczęściej zmieniany plik frontendu (`SeriesDetails.tsx`, 22 commity) to też najdroższy plik do przetestowania. |
| `Components (luzem)` (40) | Brak cykli, mediana domknięcia 1 plik. Ryzyko w fan-in (`Icon.tsx` Ca 113). Wyjątek: `SignalRListener.tsx` to kod szkieletu. | Aktywność wynika ze zmian, a nie ze splątania. |
| `Settings/Profiles` (39) | `QualityProfileName.tsx` z wnętrza ekranu profili importuje `Series/Details/SeriesDetails.tsx` i `Episode/Summary`, bez wspólnych commitów. | Refaktor ekranu profili może zepsuć szczegóły serialu. |
| Redux ✝ (43) | Pozostałości: stara ścieżka ajax w `appStore`, `useCaptcha`, `useOAuth`. Pliki `requestAction.js` i `createAjaxRequest.js` mają 0 commitów w oknie. | Migracja jest prawie skończona, ale nie do końca. |

## Dokumenty

### [dependency-cruiser.md](WideScan/Structure/Frontend/dependency-cruiser.md): konfiguracja i wynik bazowy

- **Instalacja:** `dependency-cruiser@18.9.0` jako devDependency w root, skrypt `corepack yarn depcruise`.
  Kod wyjścia = liczba błędów (dziś 6).
- **Kluczowe opcje:**
  - `tsConfig: frontend/tsconfig.json` (aliasy);
  - `extensions` dopisane ręcznie, bo `--init` wygenerował pustą listę (wtedy 6641 z 6641 importów nierozwiązane);
  - `tsPreCompilationDeps: 'specify'`, bo Sonarr importuje typy zwykłym `import`;
  - dwie reguły cykli zamiast `no-circular`: runtime (warn) i typy (info);
  - reguła `SDP` (info), cache `content`, `collapsePattern` na dwa poziomy.
- **Naruszenia bazowe:** cykl runtime przez `FileBrowserModal`, 53 cykle typów, 6 sierot, 4 importy zależności
  przechodnich (`@dnd-kit/*`, `@floating-ui/react-dom`), `core-js` z devDependencies w bundlu, 282 `SDP`.
- **Pułapki potwierdzone na repo:** flagi CLI zastępują wartości configu zamiast je uzupełniać, `--collapse 4` (nie 2)
  daje jednostkę obszaru, `--affected develop` (gałęzi `main` nie ma), `depcruise-fmt -T metrics` z filtrem miesza liczby.

### [dependency-cruiser-pomysly-eksploracji.md](WideScan/Structure/Frontend/dependency-cruiser-pomysly-eksploracji.md): wrażliwość na zmiany i dług

- **Największy fan-in:** `translate.ts` 387, `Helpers/Props/index.js` 341, `typings/inputs.ts` 115, `Icon.tsx` 113,
  `Button.tsx` 103, komponenty `Modal` 83–86, `FormInput.tsx` 64.
- **Foldery z ryzykiem z obu stron** (dużo przyjmują i dużo wysyłają): `Components/Form` (Ca 373, Ce 213) i
  `Components/Page` (Ca 177, Ce 153).
- **SDP:** 282 krawędzie, 186 wewnątrz obszarów, między obszarami rozproszone (żadna para obszarów nie ma więcej niż 2).
  Szum: barrel files zaniżają Ca swoich członków, a importy npm podbijają Ce.
- **Stare biblioteki** (liczba modułów importujących): `moment-timezone` 38, `lodash` 25, `react-router` i
  `react-router-dom` po 7 naraz.
- **Katalog reporterów** z informacją, które wymagają Graphviza.

### [cykle-w-aktywnych-obszarach.md](WideScan/Structure/Frontend/cykle-w-aktywnych-obszarach.md): cykle w 5 aktywnych obszarach

- **Runtime:** splot 9 plików (R1, R2, wariant R2), 20 commitów w oknie, `FormInput` i `TableOptionsModal` po 7.
- **TDZ:** symulacja kolejności ładowania + odtworzenie w Node. Bezpieczne wejście dziś: `Page.tsx →
  FirstRun/AuthenticationRequiredModal → …Content → FormInput`.
- **Typy:** rdzeń `FormInputGroupContext → FormInput` (40 z 53 naruszeń) i pary „dziecko importuje typ rodzica”.
- **Bez cykli:** `Series/Index`, `Series/Details`, pliki luzem w `Components`, katalogi builda.
- **Tanie rozcięcia:** `ValidationMessage` do osobnego pliku (−~40 cykli typów), `TableOptionsModal` z konkretnymi
  kontrolkami zamiast `FormInput` (rozcina R2 i wariant), leniwy `componentMap` (usuwa TDZ).

### [granice-warstw.md](WideScan/Structure/Frontend/granice-warstw.md): granice warstw

- **Model warstw wywnioskowany z importów** (od dołu): baza → infrastruktura (`Helpers/Hooks`, stan `App`) → domena →
  UI kit → funkcje (ekrany) → szkielet. Projekt go nie dokumentuje.
- **Wynik reguł:** 509 trafień (156 warn, 353 info) w osobnym configu `Scripts/Structure/Frontend/layers.dependency-cruiser.cjs`.
  - Czysto: kit → ekrany i szkielet (0), domena → UI (0).
  - Prawie czysto: baza w górę (1, `selectSettings.ts → useApiMutation.ts`).
  - Złamane: infrastruktura → domena (12, w tym 11 z `useAppPage.ts`).
  - Funkcja → funkcja: 94 do korzenia (spójna, ale nienazwana warstwa komponentów domenowych), 40 do wnętrza.
    W 33 z 55 sprawdzonych krawędzi źródło i cel nigdy nie zmieniły się razem.
- **Osobno, nie jako złamania:** 127 importów typów przez granice, 98 krawędzi do katalogów builda paczek npm,
  rejestry i konfiguracja jako kod (`translate.ts`, `Helpers/Props`, `componentMap`, `AppRoutes.tsx`, `PageSidebar.tsx`).
- **Kandydatki na stałe reguły:** `kit-do-UI-funkcji` i `kit-do-szkieletu` jako `error` (dziś 0 trafień).
  Do configu bazowego nie trafiły.

### [ryzyka-testowalnosci.md](WideScan/Structure/Frontend/ryzyka-testowalnosci.md): ile kosztuje pierwszy test

- **Pojęcia:** domknięcie runtime (kod wykonany przy imporcie), szwy w trzech poziomach (DANE, STAN, ŚRODOWISKO),
  punkty mockowania.
- **14 ryzyk (T1–T14):** od `window.Sonarr` przy imporcie, store'ów utrwalanych w localStorage i `matchMedia` w
  `appStore`, przez TDZ i `FormInput` jako rejestr, po wirtualizację list, SignalR w komponencie, Web Worker poza
  grafem i starą ścieżkę jQuery.
- **Najbardziej podejrzane moduły:** `SeriesDetails.tsx`, `SeriesIndexRow.tsx`, `SeriesIndexPoster.tsx`,
  `SignalRListener.tsx`, `SeriesIndex.tsx`, `PageSidebar.tsx`, z proponowanym poziomem testu.
- **Tanie i o dużym zasięgu:** `TextInput.tsx` (287 zależnych), `CheckInput.tsx`, `TagInput.tsx`,
  `EnhancedSelectInput.tsx`. Czyste funkcje: `clientSideFilterAndSort.ts`, `fuse.worker.ts`, `overviewLayout.ts`,
  `hasGrowableColumns.ts`.
- **[Graf T4](WideScan/Structure/Frontend/graf-tdz-componentmap.svg):** 17 plików, ścieżka testu (pomarańczowa) kontra
  ścieżka aplikacji (zielona) do splotu. Render przez Graphviz w WASM, bo `dot.exe` na Windows nie ma.
- **[Graf T5](WideScan/Structure/Frontend/graf-forminput-klienci-http.svg):** 30 plików od `FormInput` do klientów
  HTTP i 245 zależnych zwiniętych do obszarów. Starą ścieżkę jQuery wnoszą 2 z 32 importów (`CaptchaInput`,
  `OAuthInput`), a 225 z 266 plików ma ją w domknięciu tylko przez `FormInput`.

## Strefy ryzyka

| Strefa | Dlaczego | Źródła dowodów |
|---|---|---|
| Splot `Components/Form` ↔ `FileBrowser` ↔ `Table` + `componentMap` (`FormInput.tsx:64`) | Jedyne cykle runtime w repo. Bezpieczny start zależy od kolejności importów w `Page.tsx`. Test pliku z innej ścieżki pada na TDZ. dependency-cruiser pokazuje tylko 1 z 11 krawędzi jako runtime. | graf, symulacja, odtworzenie w Node, Oxc |
| `FormInput.tsx` jako rejestr wszystkich kontrolek | 245 zależnych pośrednio, 12 punktów mockowania, 26 krawędzi `SDP`. Każdy formularz w runtime zależy od API `Settings` i starej ścieżki jQuery. 225 z 266 plików ma jQuery w domknięciu tylko przez `FormInput`. | metryki, `SDP`, warstwy, testowalność, [graf T5](WideScan/Structure/Frontend/graf-forminput-klienci-http.svg) |
| Wnętrza ekranów importowane przez inne funkcje (`QueueDetailsProvider.tsx`, `QualityProfileName.tsx`, listy opcji w `UISettings.tsx` i `SecuritySettings.tsx`) | Refaktor jednego ekranu psuje inne. Pary przeważnie nigdy nie zmieniły się razem, więc zależność może zaskoczyć. | warstwy, historia gita |
| Szkielet: `Page.tsx`, `useAppPage.ts`, `SignalRListener.tsx` | Wszystkie rodzaje szwów naraz, kod szkieletu w folderach niższych warstw, kontrakt SignalR z backendem tylko w typach TS. | warstwy, testowalność |
| Dwie ścieżki do API (`requestAction` / jQuery obok `Utilities/Fetch`) | Dwa sposoby obsługi błędów i autoryzacji. Zmiana w `Utilities/Fetch` nie obejmuje `appStore`, `useCaptcha` i `useOAuth`. | warstwy |
| Brak testów frontendu | Żaden z powyższych problemów nie zostanie wychwycony automatycznie. Pierwszy test wymaga setupu dla `window.Sonarr`, resetu store'ów i obejścia TDZ. | `package.json`, testowalność |

## Tanie poprawki wskazane przez analizę

Nie wprowadzone. Każda jest mała, a jej efekt da się zmierzyć ponownym przebiegiem `depcruise`.

| Poprawka | Efekt |
|---|---|
| `ValidationMessage` do osobnego pliku z typami | `no-circular-type-only` spada o ok. 40 |
| `TableOptionsModal` importuje konkretne kontrolki zamiast `FormInput` | rozcina R2 i jego wariant |
| `componentMap` budowany leniwie (w funkcji) | usuwa TDZ w aplikacji i w testach |
| `useAppPage.ts` do szkieletu (`Components/Page/` albo `App/`) | `infra-do-domeny-i-funkcji` spada z 12 do 1 |
| `getValidationFailures` do `Utilities/Fetch` | baza bez importów runtime w górę |
| `ApiError` do osobnego pliku, `urlBase` czytany leniwie | mniej plików wymaga `window.Sonarr` przy imporcie (np. `ErrorPage.tsx` potrzebuje go tylko przez klasę `ApiError`) |
| Eksport predykatów z `useSeries.ts` (`:87`, `:192`) | filtry i sortowanie listy seriali testowalne jednostkowo |
| Reguły `kit-do-UI-funkcji` i `kit-do-szkieletu` jako `error` w `.dependency-cruiser.cjs` | dotrzymana dziś granica zostaje pilnowana |

## Lektura na pierwszy dzień (frontend)

1. `frontend/src/Components/Form/FormInput.tsx` (`componentMap`, `:64`) i `FormInputGroupContext.tsx`: rejestr kontrolek,
   rdzeń cykli typów i źródło TDZ.
2. `Components/Form/PathInput.tsx`, `PathInputInternal.tsx`, `Components/FileBrowser/FileBrowserModalContent.tsx`,
   `Components/Table/TableOptions/TableOptionsModal.tsx`: splot runtime.
3. `Components/Page/Page.tsx` + `Helpers/Hooks/useAppPage.ts`: szkielet i kolejność ładowania.
4. `Activity/Queue/Details/QueueDetailsProvider.tsx`: najsilniejszy ukryty węzeł między funkcjami.
5. `Series/useSeries.ts` (`SORT_PREDICATES`, `FILTER_PREDICATES`, `useSeriesIndex`): wzorzec danych po migracji i
   hub dla 10 funkcji.
6. `Components/SignalRListener.tsx`: 21 rodzajów wiadomości z backendu, zapis do cache react-query.
7. `App/appStore.ts` + `Utilities/requestAction.js` + `Utilities/Fetch/fetchJson.ts`: stara i nowa ścieżka do API.

## Niewiadome

- **Produkcyjny bundle:** nie sprawdzono, czy Rolldown przy scope hoistingu usuwa TDZ. W trybie dev (natywny ESM)
  błąd jest pewny przy innym pierwszym wejściu.
- **Symulacja kolejności ładowania to model, a nie wykonanie aplikacji.** 3 dynamiczne importy nie są śledzone poza
  `index.ts → bootstrap.tsx`. Inne miejsca czytane przy ładowaniu, podobne do `componentMap`, mogą istnieć.
- **Algorytm raportowania cykli w dependency-cruiser:** opisano tylko obserwację (1 z 11 krawędzi splotu jako
  runtime), bez wyjaśnienia z dokumentacji.
- **Ile z 282 krawędzi `SDP` to realny dług**, a ile efekt barrel files i rejestrów. Potrzebny przegląd ręczny.
- **Model warstw to wniosek z importów i nazw folderów.** Providery danych zapisane jako `.tsx` liczą się jako UI.
- **„Nigdy razem w oknie” nie znaczy, że zależność jest błędna.** Ryzyko zaskoczenia to wniosek, nie pomiar.
- **Zachowanie runnera testów:** nie wiadomo, czy TDZ da `ReferenceError`, `undefined` w mapie, czy nic. Luki jsdom
  (`matchMedia`, `ResizeObserver`, `Worker`, zerowe wymiary dla `react-window`) nie były sprawdzane.
- **Krawędzie poza grafem:** `new Worker(new URL(...))` w `SeriesSearchInput.tsx:344`.
- **Nie sprawdzono:** `react-router` i `react-router-dom` naraz, reguła `numberOfDependentsLessThan` dla `Components/`.

## Narzędzia i skrypty

Config bazowy: `.dependency-cruiser.cjs` w root. Skrypty w
[`Scripts/Structure/Frontend/`](Scripts/Structure/Frontend/README.md), uruchamiane z katalogu głównego repo (Node;
`.cjs`/`.mjs`, bo root `package.json` ma `"type": "module"`).

| Skrypt | Do czego |
|---|---|
| `cycleslib.cjs` | Wspólne: graf runtime/typy, obszary, SCC, pętle elementarne |
| `cycles.cjs` | Raport cykli: SCC, pętle, jak dependency-cruiser zgłosił każdą krawędź splotu |
| `cycles-type-erasure.mjs` | Kontrola przez Oxc: krawędzie typów znikają, runtime zostają (kod wyjścia = niezgodności) |
| `cycles-load-order.cjs`, `cycles-tdz-repro.cjs` | Symulacja kolejności ładowania ESM i odtworzenie TDZ |
| `cycles-git.cjs` | Aktywność grup plików z `hotspots.json` |
| `layerslib.cjs`, `layers.dependency-cruiser.cjs` | Definicje warstw i config z regułami granic |
| `layers-matrix.cjs`, `layers-report.cjs` | Macierz importów folderów i raport złamań z historią gita |
| `testability.cjs` | Domknięcie, szwy, punkty mockowania, wejścia TDZ |
| `tdz-graph.dependency-cruiser.cjs`, `tdz-graph.cjs` | Graf T4 (DOT → SVG przez Graphviz w WASM) |
| `forminput-graph.dependency-cruiser.cjs`, `forminput-graph.cjs` | Graf T5: zakres `--include-only` z pełnego grafu, fan-in zwinięty do obszarów |

```powershell
npx depcruise frontend/src --metrics -T json -f $env:TEMP/cruise.json
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out $env:TEMP/hotspots.json
node context/map/Scripts/Structure/Frontend/cycles.cjs $env:TEMP/cruise.json
node context/map/Scripts/Structure/Frontend/cycles-type-erasure.mjs $env:TEMP/cruise.json
node context/map/Scripts/Structure/Frontend/cycles-load-order.cjs $env:TEMP/cruise.json
npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/layers.dependency-cruiser.cjs -T json -f $env:TEMP/layers.json
node context/map/Scripts/Structure/Frontend/layers-report.cjs $env:TEMP/layers.json $env:TEMP/hotspots.json
node context/map/Scripts/Structure/Frontend/testability.cjs $env:TEMP/cruise.json $env:TEMP/hotspots.json --top 40
```

## Następny krok: backend C#

Ta sama analiza dla `src/`: konfiguracja narzędzia → cykle w aktywnych obszarach → granice warstw → ryzyka
testowalności. Plan (aktywne obszary, rozpoznane narzędzia, różnice w metodyce względem frontendu i 6 pytań do
sprawdzenia, m.in. kontrakt SignalR z `SignalRListener.tsx`) jest w
[`WideScan/Structure/Backend/README.md`](WideScan/Structure/Backend/README.md).
