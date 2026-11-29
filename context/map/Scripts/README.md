# Skrypty mapy projektu

Skrypty użyte do analiz w [`WideScan/Terytorium/`](../WideScan/Terytorium/):
[`NajczęściejZmienianeObszary.md`](../WideScan/Terytorium/NajczęściejZmienianeObszary.md),
[`NaciskPracyKwartalnie.md`](../WideScan/Terytorium/NaciskPracyKwartalnie.md),
[`PoprawkiWNajaktywniejszychObszarach.md`](../WideScan/Terytorium/PoprawkiWNajaktywniejszychObszarach.md) i
[`SprzężeniaZmian.md`](../WideScan/Terytorium/SprzężeniaZmian.md) i
[`WspólneMianownikiIStanPlików.md`](../WideScan/Terytorium/WspólneMianownikiIStanPlików.md).
Uruchamiaj je z katalogu głównego repo. Wymagają `git`, Pythona 3 i Git Bash, a `github_fetch.sh` dodatkowo
zalogowanego `gh`.

| Skrypt | Co robi |
|---|---|
| `maplib.py` | Wspólne reguły: pliki-szum (`NOISE_RULES`), ścieżka → obszar (`area_key`, testy doliczane do modułu, foldery z `MERGE_GROUPS` łączone w jeden obszar), przepinanie starych ścieżek (`resolve`). Importują go `hotspots.py` i `fixes.py`, dzięki czemu commity i pliki z PR-ów trafiają do obszarów według tych samych reguł. |
| `explore.sh [SINCE]` | Rozpoznanie przed analizą: zakres historii, autorzy, boty, ślady agentów AI w trailerach, największe commity, kandydaci na masowe zmiany mechaniczne i zmiany nazw folderów. Na tej podstawie ustawia się `BOT_AUTHORS` i `MASS_COMMITS` w `hotspots.py`. |
| `hotspots.py [--repo .] [--since YYYY-MM-DD] [--out plik.json]` | Główna analiza. Odrzuca boty i masowe zmiany, filtruje szum, przypisuje stare ścieżki do obecnych nazw, liczy commity na plik i obszar, oznacza commity AI, reverty i odwołania do zgłoszeń. Zapisuje JSON. Domyślnie `--since` to dziś minus 365 dni. Wynik jest deterministyczny: remisy sortowane alfabetycznie. |
| `report.py <plik.json> [--top 10]` | Podsumowanie filtrów i tabele Markdown TOP N modułów i plików. |
| `query.py <plik.json> "Etykieta=prefiks1,prefiks2" ...` | Szczegóły wybranego obszaru: autorzy, rozkład miesięczny, najczęściej zmieniane pliki, ostatnie tematy commitów. Na tej podstawie powstały opisy funkcji produktu. |
| `quarters.py <plik.json> [--by commit\|author]` | Obszary rozbite na kwartały liczone od początku okna (albo miesiące, gdy okno jest krótsze niż 9 miesięcy). Etykieta trendu (stały, rosnący, wygasający, sezonowy) liczona z udziału w okresie; kampanie wg rodzin tematów (`CAMPAIGNS`). `--by author` liczy po dacie napisania commita. |
| `github_fetch.sh <katalog> [REPO] [SINCE]` | **Tylko odczyt z GitHuba** przez `gh`: PR-y zamknięte bez merge'a, PR-y zmergowane (z listą plików) i otwarte zgłoszenia. Domyślnie upstream `Sonarr/Sonarr`. Niczego nie tworzy ani nie zmienia. |
| `fixes.py <plik.json> [--top 5] [--gh <katalog>]` | Udział poprawek (`Fixed:` vs `Fix`) i revertów w TOP N obszarach, tagi do czytania tematów (świeża zmiana, wygląd UI, numer zgłoszenia, obszar poboczny), poprawki według podfolderów, pliki poprawiane co najmniej 3 razy. Revert i duży PR przypisuje do głównego obszaru (najwięcej plików). Z `--gh`: odrzucone i zmergowane PR-y oraz otwarte zgłoszenia błędów przypisane do obszarów. |

| `coupling.py <plik.json> [--max-areas 10] [--min-support 5] [--focus 3]` | Sprzężenia zmian: pary i trójki obszarów zmieniane w tych samych commitach. Pomija commity przekrojowe (więcej niż `--max-areas` obszarów). Dla pary podaje liczbę wspólnych commitów, % commitów mniej aktywnego obszaru i „× losowo” (ile razy częściej niż przy niezależnych obszarach). Wypisuje partnerów N pierwszych obszarów rankingu z przykładowymi commitami i sprawdza czułość na inne progi (`--sensitivity 6,15`). Z `--check-head` sprawdza, czy pliki za parami nadal są w HEAD, a dla usuniętych podaje commit usuwający i pliki o tej samej nazwie (możliwe przeniesienie). |
| `hubs.py <plik.json> [--inspect 8]` | Wspólne mianowniki: pojedyncze pliki (także szum: tłumaczenia, configi, lockfile'y, generowane) zmieniane razem z wieloma obszarami. Dla N pierwszych sprawdza w gicie, kto je zmienia (ludzie czy boty), medianę zmienionych linii i ślady generatora (nagłówek pliku, odwołania w skryptach budowania i CI). Korzysta z `noise_file_commits` z JSON-a. |

```bash
bash context/map/Scripts/explore.sh 2025-11-28
python -I context/map/Scripts/hotspots.py --since 2025-11-28 --out /tmp/hotspots.json
python -I context/map/Scripts/report.py /tmp/hotspots.json
python -I context/map/Scripts/query.py /tmp/hotspots.json "Download=src/NzbDrone.Core/Download,src/NzbDrone.Core.Test/Download"
python -I context/map/Scripts/quarters.py /tmp/hotspots.json
python -I context/map/Scripts/quarters.py /tmp/hotspots.json --by author
bash context/map/Scripts/github_fetch.sh /tmp/gh Sonarr/Sonarr 2025-11-28
python -I context/map/Scripts/fixes.py /tmp/hotspots.json --gh /tmp/gh
python -I context/map/Scripts/coupling.py /tmp/hotspots.json --check-head
python -I context/map/Scripts/hubs.py /tmp/hotspots.json --inspect 10
```

## Cykle zależności frontendu (Node)

Skrypty do [`WideScan/Structure/cykle-w-aktywnych-obszarach.md`](../WideScan/Structure/cykle-w-aktywnych-obszarach.md).
Wejście to JSON z dependency-cruisera liczony na pełnym `frontend/src`. Uruchamiaj z katalogu głównego repo (Node,
zainstalowane `node_modules`). Pliki mają rozszerzenia `.cjs`/`.mjs`, bo root `package.json` ma `"type": "module"`.

| Skrypt | Co robi |
|---|---|
| `cycleslib.cjs` | Wspólne funkcje: graf plików z podziałem na krawędzie runtime i typów (`type-only`, `pre-compilation-only`), obszar jak w mapie terytorium (`Components (luzem)` dla plików bezpośrednio w folderze), SCC (Tarjan), BFS, pętle elementarne, krawędzie naruszenia. |
| `cycles.cjs <cruise.json> [--areas "A,B"]` | Raport Markdown: SCC na pełnym grafie i tylko runtime, pętle elementarne splotów runtime, jak dependency-cruiser zgłosił każdą krawędź splotu, krawędzie typów zamykające pętle (najmniejsza pętla i liczba naruszeń przez krawędź), co zostaje bez najczęstszej krawędzi typu, aktywne obszary, katalogi builda. |
| `cycles-type-erasure.mjs <cruise.json>` | Przepuszcza pliki przez `transformWithOxc` z Vite w repo i sprawdza, czy krawędzie typów w SCC znikają z JS, a krawędzie runtime zostają (próba kontrolna). Kod wyjścia = liczba niezgodności. |
| `cycles-load-order.cjs <cruise.json> [--module F] [--needs A,B] [--entry index.ts,bootstrap.tsx]` | Symulacja kolejności ładowania ESM przez splot runtime: który plik splotu aplikacja ładuje pierwszy i które pierwsze wejścia sprawiają, że `--module` przy ładowaniu czyta niezainicjowany import z `--needs` (TDZ). Domyślnie `FormInput.tsx` i `componentMap`. |
| `cycles-tdz-repro.cjs` | Minimalne odtworzenie TDZ w natywnym ESM (dwa moduły w katalogu tymczasowym, każde wejście w osobnym procesie). |
| `cycles-git.cjs <hotspots.json> "Etykieta=plik1,plik2" ...` | Aktywność grup plików (ścieżki względem `frontend/src`) z `all_file_commits` w `hotspots.json`: commity na plik, dowolny plik grupy, co najmniej 2 pliki naraz. Filtry są te same co w rankingach. |

```powershell
npx depcruise frontend/src -T json -f $env:TEMP/cruise.json
node context/map/Scripts/cycles.cjs $env:TEMP/cruise.json
node context/map/Scripts/cycles-type-erasure.mjs $env:TEMP/cruise.json
node context/map/Scripts/cycles-load-order.cjs $env:TEMP/cruise.json
node context/map/Scripts/cycles-tdz-repro.cjs
node context/map/Scripts/cycles-git.cjs $env:TEMP/hotspots.json "T1=Components/Form/FormInput.tsx,Components/Form/FormInputGroupContext.tsx"
```

## Granice warstw frontendu (Node)

Skrypty do [`WideScan/Structure/granice-warstw.md`](../WideScan/Structure/granice-warstw.md). Uruchamiaj z katalogu
głównego repo.

| Skrypt | Co robi |
|---|---|
| `layerslib.cjs` | Definicje warstw (BAZA, INFRA, DOMENA, KIT, FUNKCJE_UI/FUNKCJE_DANE, SZKIELET) jako regexy, rejestry i konfiguracja jako kod (`REJESTR`) oraz `layerOf(ścieżka)`. Jedno źródło dla configu i raportu. |
| `layers-matrix.cjs <cruise.json>` | Macierz importów folderów najwyższego poziomu (z ilu folderów importowany, do ilu sięga, runtime/typy) i pliki o największym fan-in. Z niej wyznaczono warstwy. |
| `layers.dependency-cruiser.cjs` | Config dependency-cruisera z regułami granic. Bierze `options` z `.dependency-cruiser.cjs`, ale nie jego reguły. Każda granica ma wariant główny (runtime), `~typy` i `~rejestr`, a osobno jest `do-katalogow-builda`. |
| `layers-report.cjs <layers.json> <hotspots.json> [--areas "A,B"]` | Raport Markdown: trafienia reguł, każde złamanie z commitami źródła i celu, wspólnymi commitami i importowanymi nazwami, funkcja→funkcja (korzeń kontra wnętrze ekranu), importy typów, aktywne obszary według warstwy celu, szkielet→funkcje, katalogi builda, rejestry. |

```powershell
node context/map/Scripts/layers-matrix.cjs $env:TEMP/cruise.json
npx depcruise frontend/src --config context/map/Scripts/layers.dependency-cruiser.cjs -T json -f $env:TEMP/layers.json
node context/map/Scripts/layers-report.cjs $env:TEMP/layers.json $env:TEMP/hotspots.json
```

## Testowalność frontendu (Node)

Skrypt do [`WideScan/Structure/ryzyka-testowalnosci.md`](../WideScan/Structure/ryzyka-testowalnosci.md). Uruchamiaj
z katalogu głównego repo.

| Skrypt | Co robi |
|---|---|
| `testability.cjs <cruise.json> <hotspots.json> [--areas "A,B"] [--top 25] [--json plik]` | Dla plików z obszarów: domknięcie runtime (pliki własne i paczki npm), zależni, szwy w trzech poziomach (DANE: API, jQuery, komendy, SignalR; STAN: store'y zustand na poziomie modułu, `createPersist`, `appStore`; ŚRODOWISKO: `window.Sonarr` przy imporcie lub wywołaniu, router, API przeglądarki, konteksty), punkty mockowania (bezpośrednie importy z DANE/STAN w domknięciu), wejścia TDZ do `componentMap` (symulacja jak w `cycles-load-order.cjs`, ze stosem ładowania). Używa `cycleslib.cjs` i `layerslib.cjs`. |

```powershell
npx depcruise frontend/src -T json -f $env:TEMP/cruise.json
node context/map/Scripts/testability.cjs $env:TEMP/cruise.json $env:TEMP/hotspots.json --top 40 --json $env:TEMP/testability.json
```

### Graf T4 (TDZ w `componentMap`)

| Plik | Co robi |
|---|---|
| `tdz-graph.dependency-cruiser.cjs` | Config do grafu: `options` z `.dependency-cruiser.cjs` bez jego reguł (etykiety `no-circular-*`/`SDP` mylą przy tym pytaniu) i motyw `dot`: pliki z `--highlight` na czerwono, `FormInput.tsx` jasnoczerwony, importy samych typów przerywane i szare. Zakres ustawia `--include-only` w komendzie. |
| `tdz-graph.cjs <tdz.dot> [--hotspots hotspots.json] [--out plik.dot]` | Uzupełnia DOT: linia importu na każdej krawędzi (kolejność ładowania ESM), splot (SCC na krawędziach runtime), ścieżka z każdego wejścia do pierwszego pliku splotu (DFS w kolejności importów), krawędzie odczytu przez `componentMap`, commity, tytuł i legenda. Na stderr wypisuje znalezione ścieżki. |

Render wymaga Graphviza. Na Windows go nie ma, a `dot.exe` może zablokować Smart App Control. Zamiast niego można
użyć Graphviza skompilowanego do WASM (`@hpcc-js/wasm-graphviz-cli`, działa w Node). `cmd /c` sprawia, że
przekierowanie nie przekodowuje polskich znaków.

```powershell
$RX = '^frontend/src/(Series/Details/SeriesDetails|Components/Page/(Page|Header/PageHeader|Header/PageHeaderToolsMenu)|FirstRun/AuthenticationRequiredModal(Content)?|InteractiveImport/(InteractiveImportModal|Folder/InteractiveImportSelectFolderModalContent)|Components/Form/(PathInput|PathInputInternal|FormInput|Select/RootFolderSelectInput)|Components/FileBrowser/FileBrowserModal(Content)?|Components/Table/(Table|TableOptions/TableOptionsModalWrapper|TableOptions/TableOptionsModal))[.]tsx$'
npx depcruise frontend/src --config context/map/Scripts/tdz-graph.dependency-cruiser.cjs --include-only $RX --highlight '^frontend/src/Components/Form/(PathInput|Select/RootFolderSelectInput)[.]tsx$' -T dot -f $env:TEMP/tdz.dot
node context/map/Scripts/tdz-graph.cjs $env:TEMP/tdz.dot --hotspots $env:TEMP/hotspots.json --out $env:TEMP/tdz-opisany.dot
cmd /c "npx -y @hpcc-js/wasm-graphviz-cli@1.11.4 -T svg %TEMP%\tdz-opisany.dot > context\map\WideScan\Structure\graf-tdz-componentmap.svg"
```

Uwagi:

- `MASS_COMMITS` w `hotspots.py` to lista sprawdzona ręcznie dla okna 2025-11-28 → 2026-11-28. Przy innym oknie
  trzeba ją ustalić na nowo na podstawie sekcji „kandydaci na masowe zmiany” z `explore.sh`.
- `ISSUE_HINTS` w `fixes.py` (etykiety i słowa w tytule, po których zgłoszenia trafiają do obszarów) są ustawione
  dla 5 obszarów z tego okna. Przy innym TOP trzeba je dopisać.
