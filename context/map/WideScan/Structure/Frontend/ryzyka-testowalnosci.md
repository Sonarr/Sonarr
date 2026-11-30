# Ryzyka testowalności w aktywnych obszarach frontendu

Data: 2026-11-29. Zakres: 170 plików z 5 obszarów z [`artifact-1-territory.md`](../../../artifact-1-territory.md):
`Components/Form`, `Components/Page`, `Components (luzem)`, `Series/Index` i `Series/Details`. Graf jest liczony na pełnym
`frontend/src`.

Źródła:
- jeden przebieg `npx depcruise frontend/src -T json` (dependency-cruiser 18.9.0, 994 moduły, 6641 zależności), config
  z [`dependency-cruiser.md`](dependency-cruiser.md). Format JSON sprawdzony w dokumentacji 18.9.0 przez Context7;
- skrypt [`Scripts/Structure/Frontend/testability.cjs`](../../../Scripts/Structure/Frontend/testability.cjs). Dla każdego pliku liczy domknięcie runtime oraz
  szwy, czyli miejsca, które test musi podmienić albo przygotować;
- aktywność plików z `Scripts/Terytorium/hotspots.py --since 2025-11-28` (te same filtry co mapa terytorium);
- ręczny odczyt kilku miejsc wskazanych przez skrypt (numery linii w tabelach).

Pojęcia:
- **domknięcie** = pliki `frontend/src` osiągalne przez importy, które zostają w JS. Tyle kodu wykona się przy imporcie
  pliku w teście, zanim zadziała jakikolwiek mock;
- **szwy**, w trzech poziomach:

  | Poziom | Szwy | Co trzeba zrobić w teście |
  |---|---|---|
  | **DANE** | `useApiQuery`/`useApiMutation`/`fetchJson`, stara ścieżka jQuery, `useCommands`, SignalR | ułożyć odpowiedź w każdym teście |
  | **STAN** | store zustand na poziomie modułu, `createPersist` (localStorage), `appStore` | zerować między testami |
  | **ŚRODOWISKO** | `window.Sonarr`, router, API przeglądarki, konteksty | przygotować raz, w setupie |

- **punkt mockowania** = bezpośredni import runtime, który ma DANE albo STAN w swoim domknięciu. Przy teście z mockami
  modułów to dolna granica liczby `vi.mock`/`jest.mock` dla pliku.

## Jak powtórzyć

```powershell
npx depcruise frontend/src -T json -f <tmp>/cruise.json
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out <tmp>/hotspots.json
node context/map/Scripts/Structure/Frontend/testability.cjs <tmp>/cruise.json <tmp>/hotspots.json --top 40 --json <tmp>/testability.json
```

## Podsumowanie

- **Frontend nie ma dziś testów ani runnera.** W `package.json` nie ma skryptu `test` ani paczek
  jest/vitest/testing-library/msw/playwright. Analiza mówi więc, ile będzie kosztował pierwszy test w danym miejscu.
- **Trzy przeszkody dotyczą prawie całej aplikacji.** Każdą rozwiązuje się raz, w setupie, a nie w każdym teście:
  1. **`window.Sonarr` czytany przy imporcie:** 496 z 943 plików (53%) nie da się zaimportować bez tego obiektu.
     Czytają go `Utilities/Fetch/fetchJson.ts:36`, `Helpers/createPersist.ts:10` i `App/appStore.ts:56`. Dodatkowo
     `translate.ts:15` czyta go przy każdym wywołaniu, a ten plik importuje 387 innych.
  2. **27 store'ów zustand na poziomie modułu.** 23 z nich zapisuje stan w localStorage przez `createPersist`. Jeśli
     się ich nie wyzeruje, stan przechodzi z testu do testu.
  3. **Kolejność importów (TDZ):** 9 plików, które zaimportowane jako pierwsze (tak robi test), trafiają na
     niezainicjowany `PathInput` w `componentMap` (`FormInput.tsx:64`). 6 z nich leży w badanych obszarach, w tym
     `SeriesDetails.tsx`, najczęściej zmieniany plik frontendu (22 commity). Aplikacja startuje bezpiecznie, ale test
     tego pliku już nie. Ścieżki pokazuje [Graf T4](#graf-t4-kolejność-ładowania-splotu) na końcu dokumentu.
- **Obszary dzielą się na dwie grupy:**
  - **tanie w izolacji:** `Components/Form`, `Components (luzem)` i większość `Components/Page`.
    - Mediana domknięcia: 1–22 pliki.
    - Bez szwów DANE i STAN: 37 z 53 plików Form, 20 z 22 luzem, 21 z 32 Page.
  - **drogie w izolacji:**
    - `Series/Index`: 78% plików ma klienta API w domknięciu, mediana domknięcia 63 pliki;
    - `Series/Details`: 67%, a `SeriesDetailsPage.tsx` sięga 417 plików (44% aplikacji).

    Tu naturalny jest test integracyjny z prawdziwym QueryClient i mockiem HTTP, a całe ekrany nadają się do e2e.
- **Szkielet ma wszystkie szwy naraz:** dane, stan, SignalR i router. Chodzi o `Page.tsx`, `SignalRListener.tsx`
  i `useAppPage.ts`. Zmiana tutaj w praktyce kończy się testem e2e.

| Obszar | Pliki | Commity | Domknięcie: mediana / max | DANE | STAN | `window.Sonarr` przy imporcie | Punkty mockowania: mediana / max | Wejścia TDZ |
|---|---|---|---|---|---|---|---|---|
| `Components/Form` | 53 | 90 | 22 / 152 | 30% | 0% | 30% | 0 / 12 | 2 |
| `Components/Page` | 32 | 75 | 17 / 309 | 28% | 25% | 28% | 0 / 10 | 2 |
| `Components (luzem)` | 22 | 37 | 1 / 26 | 9% | 5% | 9% | 0 / 3 | 0 |
| `Series/Index` | 51 | 130 | 63 / 340 | 78% | 61% | 78% | 1 / 16 | 0 |
| `Series/Details` | 12 | 56 | 23 / 417 | 67% | 50% | 67% | 1 / 17 | 2 |

## Lista ryzyk testowych

| # | Ryzyko | Gdzie | Dowód | Co to znaczy dla testu | Poziom testu |
|---|---|---|---|---|---|
| T1 | `window.Sonarr` czytany przy imporcie | `Utilities/Fetch/fetchJson.ts:36`, `Helpers/createPersist.ts:10`, `App/appStore.ts:56`, `Utilities/createAjaxRequest.js:4`, `OAuth/useOAuth.ts:6` | Jest w domknięciu 496 z 943 plików. Nawet `Components/Page/ErrorPage.tsx` (domknięcie: 4 pliki) go wymaga, bo importuje klasę: `import { ApiError } from 'Utilities/Fetch/fetchJson'` (`ErrorPage.tsx:2`). | Import pada z `TypeError`, zanim zadziała jakikolwiek mock. Pola obiektu opisuje `frontend/typings/Globals.d.ts` (7 pól). | **Setup raz**, dla każdego poziomu. Długofalowo: `ApiError` do osobnego pliku, `urlBase` czytany leniwie. |
| T2 | Store'y na poziomie modułu, utrwalane w localStorage | `Series/seriesOptionsStore.ts` (importuje go 13 plików `Series/Index`), `App/appStore.ts`, `App/messagesStore.ts`, `Episode/episodeOptionsStore.ts`, `InteractiveImport/*OptionsStore.ts` | Udział plików ze STAN w domknięciu: Index 61%, Details 50%, Page 25%. Store'y w domknięciu: `SeriesDetails.tsx` i `SeriesDetailsSeason.tsx` po 12, `Page.tsx` 10. Klucz w localStorage zawiera `window.Sonarr.instanceName`. | Sortowanie, filtr i widok z jednego testu przechodzą do następnego. Trzeba zerować store i `localStorage` po każdym teście. | Unit i integracja: **wspólny helper resetu**. |
| T3 | `appStore` wywołuje `matchMedia` przy imporcie | `App/appStore.ts:51-52` → `getDimensions` (`:8`) | `appStore` jest w domknięciu 4 plików Page, 3 Details, `SeriesIndex.tsx` i `SignalRListener.tsx`. | jsdom nie ma `window.matchMedia` (do potwierdzenia), więc import padnie bez polyfilla. Wymiary ekranu (`isSmallScreen`, sidebar) liczą się raz, przy imporcie. Test widoku mobilnego musi więc ustawić store, a nie okno. | Setup (polyfill) i ustawienie store'a. Layout responsywny: **e2e**. |
| T4 | TDZ w `componentMap`, gdy test importuje plik ze splotu jako pierwszy | `Components/Form/FormInput.tsx:64`. Wejścia w obszarach: `PathInput.tsx`, `Select/RootFolderSelectInput.tsx`, `SeriesDetails.tsx`, `SeriesDetailsPage.tsx`, `PageHeader.tsx`, `PageHeaderToolsMenu.tsx` | Symulacja kolejności ładowania na grafie runtime. Dla `SeriesDetails.tsx` stos to `InteractiveImportModal → …SelectFolderModalContent → PathInput → PathInputInternal → FileBrowserModal → FileBrowserModalContent → Table → TableOptionsModalWrapper → TableOptionsModal → FormInput`. W aplikacji `FormInput` ładuje się pierwszy (przez `Page.tsx`). | Test pada z powodu, który nie ma związku z testowanym kodem. W natywnym ESM to `ReferenceError`, potwierdzony przez `cycles-tdz-repro.cjs`. Runner transformujący moduły może dać inny objaw, np. `undefined` w mapie (**niesprawdzone**). | Unit/integracja. Obejście: import `FormInput` w setupie. Poprawka: budować `componentMap` leniwie. Graf: [Graf T4](#graf-t4-kolejność-ładowania-splotu). |
| T5 | `FormInput` jako rejestr wszystkich kontrolek | `Components/Form/FormInput.tsx` | Domknięcie: 151 plików i 25 paczek npm. 12 punktów mockowania:<br>- 7 domenowych selectów: `QualityProfile…`, `DownloadClient…`, `Indexer…`, `IndexerFlags…`, `ProviderOption…`, `Language…`, `RootFolder…`;<br>- `DeviceInput`, `SeriesTagInput`, `PathInput`, `OAuthInput`, `CaptchaInput`.<br>Zasięg: importuje go 63 pliki, pośrednio zależy od niego 245. | Import ciągnie API ustawień i starą ścieżkę jQuery. Render `type="text"` nie wywoła ich hooków, ale sam import i tak wymaga T1 i T4. | Kontrolki: **unit, bezpośrednio**. Typy domenowe: **integracja** przez `FormInput` z mockiem HTTP. Graf: [Graf T5](#graf-t5-którędy-forminput-wnosi-klienty-http-do-zależnych). |
| T6 | Lista seriali: dużo punktów mockowania na plik | `SeriesIndex.tsx` (16), `Table/SeriesIndexRow.tsx` (11), `Posters/SeriesIndexPoster.tsx` (9), `Select/SeriesIndexSelectFooter.tsx` (9) | Najczęstsze punkty w obszarze: `seriesOptionsStore` ×13, `useSeries` ×10, `useCommands` ×8, `FormInput` ×7. `SeriesIndex.tsx` importuje jeszcze `QueueDetailsProvider` z wnętrza `Activity/Queue` (`:3`) i `useCustomFilters`. | Test jednostkowy `SeriesIndexRow` to ok. 11 mocków modułów, które powielają strukturę importów, więc każdy refaktor je zepsuje. Przy 130 commitach w obszarze ich utrzymanie będzie drogie. | **Integracja**: `QueryClientProvider`, mock HTTP (`/series`, `/command`, `/queue/details`, `/customfilter`), `SelectProvider` i reset `seriesOptionsStore`. |
| T7 | Logika filtrów i sortowania ukryta w hooku | `Series/useSeries.ts:87` (`SORT_PREDICATES`), `:192` (`FILTER_PREDICATES`), `:637` (`useSeriesIndex`) | `useSeries.ts` ma 1094 linie i 16 commitów, importuje go 44 pliki, a w domknięciu ma API i persist. Predykaty nie są eksportowane. Funkcja, która je stosuje (`Utilities/Filter/clientSideFilterAndSort.ts`), jest czysta: domknięcie 17 plików, 0 szwów. | Dziś filtr listy seriali da się sprawdzić tylko przez hook. Ten potrzebuje API, store'a i filtrów użytkownika. Po eksporcie predykatów wystarczą tanie testy na tablicy obiektów `Series`. | **Unit** po małym refaktorze (eksport predykatów). |
| T8 | Szczegóły serialu: największe domknięcie w badanych obszarach | `SeriesDetails.tsx` (22 commity), `SeriesDetailsSeason.tsx` (11), `EpisodeRow.tsx` (6) | `SeriesDetails.tsx`:<br>- 50 bezpośrednich importów, domknięcie 415 plików;<br>- 17 punktów mockowania, w tym hooki i modale `Episode`, `EpisodeFile`, `InteractiveImport`, `Organize`, `Settings/Profiles`, `Commands`;<br>- 12 store'ów w domknięciu i TDZ (T4).<br>`QueueDetailsProvider` importują 3 pliki obszaru. `new ResizeObserver` bez polyfilla: `SeriesDetails.tsx:409` i `SeriesDetailsPath.tsx:43`. `useMeasure.ts:8` ma polyfill. | Test całego ekranu w jsdom wymaga mocków API kolejki, plików i profili jakości. Zmiana w szczegółach serialu zwykle tych rzeczy nie dotyczy. | Cały ekran: **e2e**. Sezon (`SeriesDetailsSeason`): **integracja**. 4 czyste pliki: **unit** (patrz niżej). |
| T9 | Wirtualizacja list i pomiar rozmiaru | `Posters/SeriesIndexPosters.tsx`, `Overview/SeriesIndexOverviews.tsx`, `Overview/SeriesIndexOverview.tsx`, `Table/SeriesIndexTable.tsx` (`react-window`, `useMeasure`), `SeriesIndexTags.tsx:101` (`ResizeObserver`) | API przeglądarki lub paczki DOM są w domknięciu 32 z 51 plików Index. | jsdom nie liczy layoutu. Wymiary z `useMeasure` będą zerowe, więc wirtualna lista prawdopodobnie nic nie wyrenderuje (**niesprawdzone**), a obcinanie tagów niczego nie zmierzy. | Wiersz lub kafelek: **integracja**. Przewijanie, kolumny, obcinanie: **e2e**. |
| T10 | SignalR: logika zamknięta w komponencie | `Components/SignalRListener.tsx` (13 commitów, 450 linii) | `new HubConnectionBuilder()` w `useEffect` (`:334`), 21 gałęzi `if (name === …)` w `handleReceiveMessage` (`:89`). Zapisuje do cache react-query, do `appStore` i do komend. 11 importów samych typów: `Series`, `Episode`, `EpisodeFile`, `Command` i 5 modeli ustawień. | Test jednostkowy wymaga mocka `@microsoft/signalr` i sztucznego połączenia. Kontrakt wiadomości z backendem (`src/NzbDrone.SignalR`) istnieje tylko w typach TS, więc rozjazd wyjdzie dopiero w e2e. | Mapowanie wiadomość → cache: **unit**, po wydzieleniu handlera. Kontrakt: **e2e**. |
| T11 | Szkielet strony | `Components/Page/Page.tsx`, `Helpers/Hooks/useAppPage.ts` (13 commitów), `Sidebar/PageSidebar.tsx` (12) | `Page.tsx`: domknięcie 309 plików, 10 store'ów, wszystkie rodzaje szwów. 10 punktów mockowania, m.in. `useAppPage` (11 hooków danych), `SignalRListener`, `appStore`, `useUiSettings`, `useSystemStatus`, modale pierwszego uruchomienia i aktualizacji. `PageSidebar`: 4 punkty (`Messages`, `QueueStatus`, `HealthStatus`, `appStore`) oraz `useLocation`. | Test `Page.tsx` to w praktyce start aplikacji bez backendu. | `Page`/`useAppPage`: **e2e** (start aplikacji, utrata połączenia). `PageSidebar`: **integracja** z `MemoryRouter` i mockiem HTTP. |
| T12 | Wyszukiwarka w nagłówku: worker poza grafem | `Components/Page/Header/SeriesSearchInput.tsx:344` (`new Worker(new URL('./fuse.worker.ts', …))`) | dependency-cruiser nie widzi tej krawędzi, więc `fuse.worker.ts` wygląda na plik bez importerów i bez szwów. `SeriesSearchInput` ma 2 punkty mockowania (`useSeries`, `useTags`) i `useNavigate`. | jsdom nie ma Web Workerów (do potwierdzenia), więc w teście komponentu wyszukiwanie nie zadziała. Sama logika w `fuse.worker.ts` jest czysta. | `fuse.worker.ts`: **unit**. Fraza → wynik → przejście do serialu: **e2e**. |
| T13 | Stara ścieżka HTTP (jQuery) i usługi zewnętrzne w formularzach | `CaptchaInput.tsx` → `useCaptcha.ts`; `OAuthInput.tsx` → `OAuth/useOAuth.ts:6`. Obie ścieżki → `Utilities/requestAction` → `createAjaxRequest.js:4` | Stara ścieżka jest w domknięciu 8 plików Form i 24 plików Index. Do Index prowadzi przez `FormInput`, bo oba pliki importuje tylko on. W całej aplikacji ma ją 266 plików, z czego 225 tylko przez `FormInput` ([Graf T5](#graf-t5-którędy-forminput-wnosi-klienty-http-do-zależnych)). W tle `react-google-recaptcha` i popup OAuth przez `oauth.html`. | Do podmiany są dwa klienty HTTP: `fetch` i `jQuery.ajax`. reCAPTCHA i OAuth zależą od zewnętrznych serwisów i okien przeglądarki. | **Unit** z mockiem hooka. Pełny przepływ: **e2e** albo test ręczny. |
| T14 | Router i typy (niskie ryzyko) | `Components/Link/Link.tsx:69` (`RouterLink` tylko przy `to`). Modele: `Series/Series.ts` (133 linie), `Episode`, `Command` | Router jest w domknięciu 64% plików Form i 78% Index, ale głównie przez `Link`. Importy samych typów nie wymagają mocków. | Wystarczy jeden wrapper z `MemoryRouter`. Typy wymagają fabryk danych testowych, bo inaczej każdy test sam składa duży obiekt `Series`. | Setup i **fabryki danych testowych**. |

## Najbardziej podejrzane moduły

| Moduł | Commity | Domknięcie (npm) | Punkty mockowania | Store'y w domknięciu | Importerzy / wszyscy zależni | Ryzyka | Proponowany poziom |
|---|---|---|---|---|---|---|---|
| `Series/Details/SeriesDetails.tsx` | 22 | 415 (34) | 17 | 12 | 1 / 5 | T2, T4, T8 | e2e dla ekranu. Najpierw wydzielić mniejsze części. |
| `Series/Index/Table/SeriesIndexRow.tsx` | 16 | 236 (30) | 11 | 2 | 1 / 6 | T6 | integracja |
| `Series/Index/Posters/SeriesIndexPoster.tsx` | 13 | 222 (30) | 9 | 2 | 1 / 6 | T6, T9 | integracja |
| `Components/SignalRListener.tsx` | 13 | 23 (6) | 3 | 2 | 1 / 4 | T3, T10 | unit po wydzieleniu handlera + e2e |
| `Series/Index/SeriesIndex.tsx` | 12 | 340 (32) | 16 | 3 | 1 / 4 | T3, T6, T9 | integracja; przewijanie listy w e2e |
| `Components/Page/Sidebar/PageSidebar.tsx` | 12 | 50 (12) | 4 | 4 | 1 / 4 | T3, T11 | integracja |
| `Series/Details/SeriesDetailsSeason.tsx` | 11 | 371 (32) | 14 | 12 | 1 / 6 | T2, T8 | integracja |
| `Components/Page/Header/PageHeader.tsx` | 8 | 263 (30) | 5 | 8 | 1 / 4 | T4, T12 | integracja po obejściu T4 |
| `Components/Form/FormInput.tsx` | 7 | 151 (25) | 12 | 0 | 63 / 245 | T4, T5, T13 | integracja dla typów domenowych |
| `Components/Page/Page.tsx` (+ `useAppPage.ts`, 13 commitów) | 6 | 309 (34) | 10 | 10 | 1 / 3 | T11 | e2e |
| `Series/useSeries.ts` (poza obszarami, wspólny hub) | 16 | 32 | — | persist | 44 importerów | T7 | unit po eksporcie predykatów; mutacje w integracji |

Dla równowagi: miejsca **tanie w izolacji i o dużym zasięgu**. Mają 0 punktów mockowania, a wystarcza im setup
`window.Sonarr` (przez `translate`) i ewentualnie router:

| Plik | Domknięcie | Wszyscy zależni | Uwagi |
|---|---|---|---|
| `Components/Form/TextInput.tsx` | 2 | 287 | |
| `Components/Form/CheckInput.tsx` | 20 | 282 | |
| `Components/Form/Tag/TagInput.tsx` | 26 | 268 | |
| `Components/Form/Select/EnhancedSelectInput.tsx` | 44 | 260 | 7 commitów |

Czyste funkcje: `Utilities/Filter/clientSideFilterAndSort.ts`, `Components/Page/Header/fuse.worker.ts`,
`Series/Index/Overview/overviewLayout.ts`, `Series/Index/Table/hasGrowableColumns.ts`. W `Series/Details` testowalne
osobno są `SeriesAlternateTitles.tsx`, `SeriesDetailsLinks.tsx`, `SeasonInfo.tsx` i `SeriesDetailsPath.tsx`
(ten ostatni z polyfillem `ResizeObserver`).

## Co sprawdzić dalej

1. **Runner a T4.** Wybrać runner i napisać jeden test, który importuje `Series/Details/SeriesDetails`. Wynik
   (`ReferenceError`, `undefined` albo brak problemu) pokaże, czy obejście w setupie jest konieczne.
2. **Reset store'ów.** Jak wyzerować store'y z `createOptionsStore`/`createPersist` (`Helpers/Hooks/useOptionsStore.ts:41`)?
   Czy da się odtworzyć ich stan początkowy? Bez tego T2 nie ma prostego rozwiązania.
3. **Koszt renderu.** Domknięcie mierzy koszt importu, nie renderu, bo modale zwykle są zamknięte. Realną listę
   endpointów na ekran da dopiero pierwszy test integracyjny, w którym mock HTTP rzuca błąd przy każdym nieobsłużonym
   żądaniu.
4. **Luki jsdom.** Potwierdzić w dokumentacji wybranego środowiska DOM:
   - `matchMedia` (T3),
   - `ResizeObserver` bez polyfilla (T8, T9),
   - `Worker` (T12),
   - zerowe wymiary dla `react-window` (T9).

   Te punkty nie były sprawdzane w tej sesji.
5. **Infrastruktura e2e.** W repo nie ma Playwrighta ani Cypressa. Backend ma `src/NzbDrone.Integration.Test`.
   Sprawdzić, czy uruchamia prawdziwą instancję Sonarra, której mógłby użyć e2e frontendu.
6. **Kontrakt SignalR.** Porównać 21 nazw wiadomości z `SignalRListener.tsx` z tym, co wysyła backend
   (`src/NzbDrone.SignalR` i miejsca publikujące zdarzenia).
7. **Zasięg hubów pod helpery testowe.** Uruchomić:
   - `npx depcruise frontend/src -T text --reaches "^frontend/src/Series/seriesOptionsStore[.]ts$"`;
   - to samo dla `Series/useSeries[.]ts$`.
8. **Ograniczenia detekcji:**
   - store tworzony przez fabrykę w funkcji (`InteractiveImport/interactiveImportOptionsStore.ts:89`) nie liczy się
     jako STAN;
   - `window.Sonarr` przy imporcie wykrywa regex (linia bez wcięcia) plus 2 pliki sprawdzone ręcznie (`createPersist`,
     `appStore`);
   - krawędzie `new Worker(new URL(...))` są poza grafem.

## Grafy

Dwa podgrafy dla dwóch najważniejszych stref ryzyka z
[artefaktu](../../../artifact-2-structure-frontend.md#strefy-ryzyka), które mają kształt grafu: splot z `componentMap`
(T4) i `FormInput` jako rejestr kontrolek (T5). T1–T3 rozwiązuje jeden setup, a T6 i T8 to gwiazdy jednego pliku, które
lepiej opisuje tabela w „Najbardziej podejrzane moduły”. Żaden graf nie obejmuje całego `frontend/src`: zakres ustawia
`--include-only`, a liczby zależnych pochodzą z pełnego grafu.

- **Graphviz:** Graphviz 16.1.0 skompilowany do WASM (`@hpcc-js/wasm-graphviz-cli@1.11.4`), bo na Windows nie ma
  `dot.exe`. Opcje `--include-only`, `--focus` i `--collapse` sprawdzone w dokumentacji dependency-cruisera 18.9.0, a
  etykiety HTML i klastry DOT w dokumentacji Graphviza (oba przez Context7).
- **Kontrola wizualna:** zrzut ekranu SVG z Chrome headless.

### Graf T4: kolejność ładowania splotu

![Graf T4: ścieżki testu i aplikacji do splotu Form ↔ FileBrowser ↔ Table](graf-tdz-componentmap.svg)

[`graf-tdz-componentmap.svg`](graf-tdz-componentmap.svg) odpowiada na jedno pytanie: **dlaczego test, który zaimportuje
`SeriesDetails.tsx` albo `PageHeader.tsx` jako pierwszy, trafia na niezainicjowany `PathInput` w `componentMap`, a
aplikacja nie?**

- **Zakres:** 17 plików wybranych przez `--include-only`. Wszystkie 22 krawędzie między nimi to importy bezpośrednie,
  więc zawężenie nie ukrywa żadnej ścieżki.
- **`--highlight`:** `PathInput` i `RootFolderSelectInput`, czyli pliki, które `FormInput.tsx:64` czyta przy ładowaniu.
- **Jak czytać:**
  - `l. N` to linia importu, a ESM ładuje importy pliku w tej kolejności;
  - **test** (pomarańczowa ścieżka): `SeriesDetails l. 34 → InteractiveImportModal l. 6 →
    InteractiveImportSelectFolderModalContent l. 4 → PathInput`. `PageHeader` dochodzi tam przez
    `PageHeaderToolsMenu l. 8`. `PathInput` zaczyna ładować swoje importy, a po czerwonym splocie dochodzi do
    `FormInput`. Ten wykonuje się, zanim `PathInput` skończy ładowanie: to jest TDZ;
  - **aplikacja** (zielona ścieżka): `Page.tsx l. 7 → AuthenticationRequiredModal → …Content → FormInput`. Ten import
    stoi przed `PageHeader` (l. 13). Splot zaczyna się więc od `FormInput`, a `PathInput` i `RootFolderSelectInput`
    są gotowe, zanim powstanie `componentMap`;
  - przerywana szara krawędź (`PathInputInternal → PathInput`, l. 22) to import samego typu, który znika z JS.
- **Wniosek dla testów:** test pliku z pomarańczowej ścieżki odtwarza inną kolejność niż aplikacja. Obejście w setupie
  to import `Components/Form/FormInput` przed testowanym plikiem. Trwała poprawka to leniwy `componentMap`.
- **Render:**
  - Graphviz 16.1.0 skompilowany do WASM (`@hpcc-js/wasm-graphviz-cli@1.11.4`), bo na Windows nie ma `dot.exe`;
  - motyw w `Scripts/Structure/Frontend/tdz-graph.dependency-cruiser.cjs`, opis krawędzi w `Scripts/Structure/Frontend/tdz-graph.cjs`;
  - komendy w [`Scripts/Structure/Frontend/README.md`](../../../Scripts/Structure/Frontend/README.md).
- **Ograniczenie:** ścieżki liczone są w podgrafie (DFS w kolejności importów). Dla tych 3 wejść zgadzają się
  z symulacją na pełnym grafie (`testability.cjs`).

### Graf T5: którędy FormInput wnosi klienty HTTP do zależnych?

![Graf T5: zależni FormInput zwinięci do obszarów → FormInput → punkty mockowania → fetch i jQuery](graf-forminput-klienci-http.svg)

[`graf-forminput-klienci-http.svg`](graf-forminput-klienci-http.svg) odpowiada na jedno pytanie: **którędy `FormInput`
wnosi klienty HTTP (fetch i starą ścieżkę jQuery) do plików, które od niego zależą, i ilu z nich ma je tylko przez
niego?**

- **Zakres:**
  - prawa strona: 30 plików z `--include-only`. Regex wypisuje `forminput-graph.cjs scope`, liczony na pełnym grafie:
    `FormInput`, jego 12 punktów mockowania (te same co w `testability.cjs`) i dla każdego najkrótsza ścieżka do szwu
    DANE. Ścieżka biegnie dalej do pliku, który czyta `window.Sonarr` przy imporcie (`fetchJson.ts`,
    `createAjaxRequest.js`). BFS nie wchodzi z powrotem w `FormInput`, bo to splot z grafu T4. Między tymi plikami jest
    46 krawędzi, wszystkie to importy bezpośrednie (2 to importy samych typów);
  - lewa strona: fan-in z pełnego grafu zwinięty do obszarów, czyli 245 zależnych z 61 obszarów. Osobno pokazane są
    obszary z co najmniej 5 zależnymi i aktywne obszary z mapy terytorium (`--min 5`), a pozostałe 47 obszarów to jeden
    węzeł. `--collapse` nie wystarczy, bo zwinąłby też `FormInput` do `Components/Form`, a `--include-only` zaniża Ca.
    Dlatego te liczby liczy skrypt, a nie dependency-cruiser;
  - 20 importów bez szwów DANE to jeden zielony węzeł.
- **Jak czytać:**
  - pomarańczowa krawędź prowadzi do starej ścieżki jQuery, niebieska tylko do fetch;
  - `l. N` przy krawędzi z `FormInput` to linia importu. Pod nazwą hooka jest jego endpoint (stała `PATH`, `path:`
    albo `action:` dla jQuery);
  - „tylko przez FormInput” w węźle obszaru: plik ma dany klient w domknięciu, a po usunięciu importów `FormInput` już
    nie;
  - commity i poprawki są z okna mapy terytorium.
- **Wniosek:**
  - Starą ścieżkę jQuery wnoszą 2 z 32 importów: `CaptchaInput` (`FormInput.tsx:7` → `useCaptcha` → `requestAction`) i
    `OAuthInput` (`:16` → `useOAuth` → `createAjaxRequest`). W domknięciu ma ją 266 plików, z czego 225 tylko przez
    `FormInput`. Typy `captcha` i `oauth` wybiera tylko `ProviderFieldFormGroup.tsx` (`:56`, `:87`), czyli pola
    dostawców w ustawieniach. Mimo to wszystkie 245 plików zależnych od `FormInput` ładuje przy imporcie jQuery i
    `createAjaxRequest.js:4`.
  - Fetch wnosi 11 importów przez 9 hooków. Ich endpointy (`/filesystem`, `/tag`, `/rootFolder`, `/language`,
    `/indexer`, `/indexerFlag`, `/downloadclient`, `/qualityprofile`, `/{provider}/action/{action}`) to lista do mocka
    HTTP dla testu integracyjnego typów domenowych. `OAuthInput` dochodzi do fetch przez `SpinnerErrorButton`, który z
    `useApiMutation` bierze tylko funkcję `getValidationFailures` (`SpinnerErrorButton.tsx:8`, `:41`).
  - 38 zależnych ma fetch w domknięciu tylko przez `FormInput`, a 30 potrzebuje `window.Sonarr` przy imporcie tylko
    przez niego.
  - Najwięcej płaci `Series/Index`: 24 zależnych (7 importuje wprost), 23 z jQuery i 10 z fetch tylko przez `FormInput`,
    36 commitów w tych plikach. Ekrany `Settings` (9 obszarów, 101 zależnych) faktycznie renderują formularze, więc
    tam koszt wynika z funkcji. `Series/Details` i `Components/Page` dochodzą do `FormInput` tylko pośrednio (4 i 3
    pliki).
  - 20 kontrolek (`TextInput`, `CheckInput`, `NumberInput`, `EnhancedSelectInput`…) nie ma szwów DANE. To potwierdza
    poziom z T5: kontrolki testować bezpośrednio, a nie przez `FormInput`.

  Leniwy `componentMap` z T4 tego nie zmieni, bo importy statyczne zostają. Aby usunąć jQuery z domknięcia 225 plików,
  trzeba by ładować `CaptchaInput` i `OAuthInput` dynamicznie (np. `React.lazy`) albo rejestrować je tylko w
  `ProviderFieldFormGroup`. To kierunek, nie sprawdzona poprawka. Do pomiaru efektu `cycleslib.loadGraph` musiałby
  najpierw odróżniać importy dynamiczne, bo dziś liczy je jak runtime.
- **Ograniczenia:**
  - domknięcie mierzy koszt importu, nie renderu. Hook wywoła HTTP dopiero wtedy, gdy plik wyrenderuje kontrolkę danego
    typu. Import i tak wykona `createAjaxRequest.js:4` i `fetchJson.ts:36` (T1);
  - każdy punkt mockowania ma jedną najkrótszą ścieżkę na rodzaj szwu, więc ścieżki równoległe (np. `useLanguages` →
    `useMetadataSourceSettings`) nie są narysowane;
  - endpointy to stałe z pliku hooka, a nie pełna lista żądań przy renderze (patrz „Co sprawdzić dalej”, punkt 3);
  - „tylko przez FormInput” liczy usunięcie wszystkich importów `FormInput` naraz, a nie pojedynczej kontrolki.

### Inne kandydatki na graf

- **sąsiedztwo `SeriesIndexRow.tsx`** z zaznaczonymi punktami mockowania:
  `npx depcruise frontend/src -T mermaid --focus "^frontend/src/Series/Index/Table/SeriesIndexRow[.]tsx$" --focus-depth 1 -f <tmp>/row.mmd`;
- **obszar → poziomy szwów** (DANE, STAN, ŚRODOWISKO) jako mały flowchart z danych skryptu.
