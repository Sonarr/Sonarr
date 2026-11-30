# Skrypty: struktura frontendu (Node)

Skrypty do analiz w [`WideScan/Structure/Frontend/`](../../../WideScan/Structure/Frontend/). Podsumowanie:
[`artifact-2-structure-frontend.md`](../../../artifact-2-structure-frontend.md).

- **Uruchamianie:** z katalogu głównego repo (Node, zainstalowane `node_modules`). Pliki mają rozszerzenia
  `.cjs`/`.mjs`, bo root `package.json` ma `"type": "module"`.
- **Wejścia:**
  - `cruise.json`: JSON z dependency-cruisera liczony na pełnym `frontend/src` z configiem bazowym
    `.dependency-cruiser.cjs` (root repo);
  - `hotspots.json`: aktywność plików z [`Scripts/Terytorium/hotspots.py`](../../Terytorium/README.md), te same
    filtry co w mapie terytorium.
- **Wspólne biblioteki:** `cycleslib.cjs` (graf, obszary, SCC) i `layerslib.cjs` (warstwy). Używają ich skrypty
  ze wszystkich sekcji niżej.

```powershell
npx depcruise frontend/src --metrics -T json -f $env:TEMP/cruise.json
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out $env:TEMP/hotspots.json
```

## Cykle zależności

Skrypty do [`cykle-w-aktywnych-obszarach.md`](../../../WideScan/Structure/Frontend/cykle-w-aktywnych-obszarach.md).

| Skrypt | Co robi |
|---|---|
| `cycleslib.cjs` | Wspólne funkcje: graf plików z podziałem na krawędzie runtime i typów (`type-only`, `pre-compilation-only`), obszar jak w mapie terytorium (`Components (luzem)` dla plików bezpośrednio w folderze), SCC (Tarjan), BFS, pętle elementarne, krawędzie naruszenia. |
| `cycles.cjs <cruise.json> [--areas "A,B"]` | Raport Markdown: SCC na pełnym grafie i tylko runtime, pętle elementarne splotów runtime, jak dependency-cruiser zgłosił każdą krawędź splotu, krawędzie typów zamykające pętle (najmniejsza pętla i liczba naruszeń przez krawędź), co zostaje bez najczęstszej krawędzi typu, aktywne obszary, katalogi builda. |
| `cycles-type-erasure.mjs <cruise.json>` | Przepuszcza pliki przez `transformWithOxc` z Vite w repo i sprawdza, czy krawędzie typów w SCC znikają z JS, a krawędzie runtime zostają (próba kontrolna). Kod wyjścia = liczba niezgodności. |
| `cycles-load-order.cjs <cruise.json> [--module F] [--needs A,B] [--entry index.ts,bootstrap.tsx]` | Symulacja kolejności ładowania ESM przez splot runtime: który plik splotu aplikacja ładuje pierwszy i które pierwsze wejścia sprawiają, że `--module` przy ładowaniu czyta niezainicjowany import z `--needs` (TDZ). Domyślnie `FormInput.tsx` i `componentMap`. |
| `cycles-tdz-repro.cjs` | Minimalne odtworzenie TDZ w natywnym ESM (dwa moduły w katalogu tymczasowym, każde wejście w osobnym procesie). |
| `cycles-git.cjs <hotspots.json> "Etykieta=plik1,plik2" ...` | Aktywność grup plików (ścieżki względem `frontend/src`) z `all_file_commits` w `hotspots.json`: commity na plik, dowolny plik grupy, co najmniej 2 pliki naraz. Filtry są te same co w rankingach. |

```powershell
node context/map/Scripts/Structure/Frontend/cycles.cjs $env:TEMP/cruise.json
node context/map/Scripts/Structure/Frontend/cycles-type-erasure.mjs $env:TEMP/cruise.json
node context/map/Scripts/Structure/Frontend/cycles-load-order.cjs $env:TEMP/cruise.json
node context/map/Scripts/Structure/Frontend/cycles-tdz-repro.cjs
node context/map/Scripts/Structure/Frontend/cycles-git.cjs $env:TEMP/hotspots.json "T1=Components/Form/FormInput.tsx,Components/Form/FormInputGroupContext.tsx"
```

## Granice warstw

Skrypty do [`granice-warstw.md`](../../../WideScan/Structure/Frontend/granice-warstw.md).

| Skrypt | Co robi |
|---|---|
| `layerslib.cjs` | Definicje warstw (BAZA, INFRA, DOMENA, KIT, FUNKCJE_UI/FUNKCJE_DANE, SZKIELET) jako regexy, rejestry i konfiguracja jako kod (`REJESTR`) oraz `layerOf(ścieżka)`. Jedno źródło dla configu i raportu. |
| `layers-matrix.cjs <cruise.json>` | Macierz importów folderów najwyższego poziomu (z ilu folderów importowany, do ilu sięga, runtime/typy) i pliki o największym fan-in. Z niej wyznaczono warstwy. |
| `layers.dependency-cruiser.cjs` | Config dependency-cruisera z regułami granic. Bierze `options` z `.dependency-cruiser.cjs`, ale nie jego reguły. Każda granica ma wariant główny (runtime), `~typy` i `~rejestr`, a osobno jest `do-katalogow-builda`. |
| `layers-report.cjs <layers.json> <hotspots.json> [--areas "A,B"]` | Raport Markdown: trafienia reguł, każde złamanie z commitami źródła i celu, wspólnymi commitami i importowanymi nazwami, funkcja→funkcja (korzeń kontra wnętrze ekranu), importy typów, aktywne obszary według warstwy celu, szkielet→funkcje, katalogi builda, rejestry. |

```powershell
node context/map/Scripts/Structure/Frontend/layers-matrix.cjs $env:TEMP/cruise.json
npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/layers.dependency-cruiser.cjs -T json -f $env:TEMP/layers.json
node context/map/Scripts/Structure/Frontend/layers-report.cjs $env:TEMP/layers.json $env:TEMP/hotspots.json
```

## Testowalność

Skrypt do [`ryzyka-testowalnosci.md`](../../../WideScan/Structure/Frontend/ryzyka-testowalnosci.md).

| Skrypt | Co robi |
|---|---|
| `testability.cjs <cruise.json> <hotspots.json> [--areas "A,B"] [--top 25] [--json plik]` | Dla plików z obszarów: domknięcie runtime (pliki własne i paczki npm), zależni, szwy w trzech poziomach (DANE: API, jQuery, komendy, SignalR; STAN: store'y zustand na poziomie modułu, `createPersist`, `appStore`; ŚRODOWISKO: `window.Sonarr` przy imporcie lub wywołaniu, router, API przeglądarki, konteksty), punkty mockowania (bezpośrednie importy z DANE/STAN w domknięciu), wejścia TDZ do `componentMap` (symulacja jak w `cycles-load-order.cjs`, ze stosem ładowania). Używa `cycleslib.cjs` i `layerslib.cjs`. |

```powershell
node context/map/Scripts/Structure/Frontend/testability.cjs $env:TEMP/cruise.json $env:TEMP/hotspots.json --top 40 --json $env:TEMP/testability.json
```

### Graf T4 (TDZ w `componentMap`)

Wynik: [`graf-tdz-componentmap.svg`](../../../WideScan/Structure/Frontend/graf-tdz-componentmap.svg).

| Plik | Co robi |
|---|---|
| `tdz-graph.dependency-cruiser.cjs` | Config do grafu: `options` z `.dependency-cruiser.cjs` bez jego reguł (etykiety `no-circular-*`/`SDP` mylą przy tym pytaniu) i motyw `dot`: pliki z `--highlight` na czerwono, `FormInput.tsx` jasnoczerwony, importy samych typów przerywane i szare. Zakres ustawia `--include-only` w komendzie. |
| `tdz-graph.cjs <tdz.dot> [--hotspots hotspots.json] [--out plik.dot]` | Uzupełnia DOT: linia importu na każdej krawędzi (kolejność ładowania ESM), splot (SCC na krawędziach runtime), ścieżka z każdego wejścia do pierwszego pliku splotu (DFS w kolejności importów), krawędzie odczytu przez `componentMap`, commity, tytuł i legenda. Na stderr wypisuje znalezione ścieżki. |

Render wymaga Graphviza. Na Windows go nie ma, a `dot.exe` może zablokować Smart App Control. Zamiast niego można
użyć Graphviza skompilowanego do WASM (`@hpcc-js/wasm-graphviz-cli`, działa w Node). `cmd /c` sprawia, że
przekierowanie nie przekodowuje polskich znaków.

```powershell
$RX = '^frontend/src/(Series/Details/SeriesDetails|Components/Page/(Page|Header/PageHeader|Header/PageHeaderToolsMenu)|FirstRun/AuthenticationRequiredModal(Content)?|InteractiveImport/(InteractiveImportModal|Folder/InteractiveImportSelectFolderModalContent)|Components/Form/(PathInput|PathInputInternal|FormInput|Select/RootFolderSelectInput)|Components/FileBrowser/FileBrowserModal(Content)?|Components/Table/(Table|TableOptions/TableOptionsModalWrapper|TableOptions/TableOptionsModal))[.]tsx$'
npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/tdz-graph.dependency-cruiser.cjs --include-only $RX --highlight '^frontend/src/Components/Form/(PathInput|Select/RootFolderSelectInput)[.]tsx$' -T dot -f $env:TEMP/tdz.dot
node context/map/Scripts/Structure/Frontend/tdz-graph.cjs $env:TEMP/tdz.dot --hotspots $env:TEMP/hotspots.json --out $env:TEMP/tdz-opisany.dot
cmd /c "npx -y @hpcc-js/wasm-graphviz-cli@1.11.4 -T svg %TEMP%\tdz-opisany.dot > context\map\WideScan\Structure\Frontend\graf-tdz-componentmap.svg"
```

### Graf T5 (`FormInput` i klienty HTTP)

Wynik: [`graf-forminput-klienci-http.svg`](../../../WideScan/Structure/Frontend/graf-forminput-klienci-http.svg).

| Plik | Co robi |
|---|---|
| `forminput-graph.dependency-cruiser.cjs` | Config do grafu: `options` z `.dependency-cruiser.cjs` bez jego reguł i motyw `dot`: `requestAction.js`/`createAjaxRequest.js` pomarańczowe (jQuery), `useApiQuery`/`useApiMutation`/`fetchJson` niebieskie (fetch), `FormInput.tsx` jasnoczerwony, importy samych typów przerywane i szare. Zakres ustawia `--include-only` w komendzie. |
| `forminput-graph.cjs scope <cruise.json>` | Na stdout regex do `--include-only`, liczony na pełnym grafie: `FormInput`, jego punkty mockowania (bezpośrednie importy z szwem DANE w domknięciu, jak w `testability.cjs`) i najkrótsza ścieżka każdego do szwu, a dalej do `fetchJson.ts`/`createAjaxRequest.js`. BFS nie wchodzi z powrotem w `FormInput` (splot z grafu T4). Ścieżki wypisuje na stderr. |
| `forminput-graph.cjs annotate <forminput.dot> <cruise.json> [--hotspots hotspots.json] [--min 5] [--active "A,B"] [--note "plik=tekst"]... --out plik.dot` | Uzupełnia DOT: kolor krawędzi według szwu, do którego prowadzi cel, linia importu na krawędziach z `FormInput`, endpoint hooka (`PATH`, `path:`, `action:`), commity i poprawki. Dodaje fan-in z pełnego grafu zwinięty do obszarów (obszary z co najmniej `--min` zależnymi i `--active`, reszta w jednym węźle): ilu importuje wprost, ilu w ogóle, ilu ma jQuery/fetch tylko przez `FormInput`. Dodaje też węzeł importów bez szwów, tytuł i legendę. `--note` to adnotacja z ręcznego odczytu kodu. Liczby wypisuje na stderr. |

```powershell
$S = "context/map/Scripts/Structure/Frontend"
$RX = node $S/forminput-graph.cjs scope $env:TEMP/cruise.json
npx depcruise frontend/src --config $S/forminput-graph.dependency-cruiser.cjs --include-only $RX -T dot -f $env:TEMP/forminput.dot
node $S/forminput-graph.cjs annotate $env:TEMP/forminput.dot $env:TEMP/cruise.json --hotspots $env:TEMP/hotspots.json `
  --note "Components/Link/SpinnerErrorButton.tsx=z useApiMutation bierze tylko funkcję getValidationFailures (l. 8, :41)" `
  --out $env:TEMP/forminput-opisany.dot
cmd /c "npx -y @hpcc-js/wasm-graphviz-cli@1.11.4 -T svg %TEMP%\forminput-opisany.dot > context\map\WideScan\Structure\Frontend\graf-forminput-klienci-http.svg"
```
