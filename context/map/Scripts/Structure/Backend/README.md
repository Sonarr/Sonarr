# Skrypty: struktura backendu (NDepend + Python)

Skrypty do analiz w [`WideScan/Structure/Backend/`](../../../WideScan/Structure/Backend/README.md).

- **Uruchamianie:** z katalogu głównego repo. Eksport grafu idzie w WSL, tak jak NDepend
  ([`ndepend/README.md`](../../../../../ndepend/README.md)): NDepend MultiOS, .NET SDK w `~/.dotnet`, licencja.
  Skrypty Pythona (bez zależności, `python -I`) działają na Windows i w WSL.
- **Wejścia:**
  - wynik analizy NDepend `ndepend/NDependOut/NDependAnalysisResult_*.ndar`
    (`./ndepend/run-ndepend.ps1 -Build` po zmianie `src/`);
  - `ndepend/NDependOut/IssueCheck.json` z `./ndepend/run-ndepend.ps1 issues` (reguły ND1400/ND1401);
  - `nd-graph.json`, czyli graf typ → typ i metoda → metoda z `export-graph.sh` (zapisywany poza repo, np. w `%TEMP%`);
  - dla testowalności także pliki `.cs` z `src/*Test*/` (czytane wprost przez `testability.py`).
- **Obszary aktywne:** `Core/Download`, `Core/MediaFiles` i `Core/Parser` z
  [`artifact-1-territory.md`](../../../artifact-1-territory.md) (`ACTIVE` w `cycleslib.py`, nadpisywane przez
  `--areas`, np. `--areas Core/Tv` albo `--areas Common/Http`). Obszar to jeden poziom pod projektem, jak w mapie
  terytorium: `NzbDrone.Core.Download.Pending` → `Core/Download`, `NzbDrone.Common.Http.Proxy` → `Common/Http`.
  Pozostałe assembly są jednym obszarem o nazwie assembly.

```powershell
$g = (wsl -d Ubuntu -- wslpath -a (($env:TEMP -replace '\\','/') + '/nd-graph.json')).Trim()
wsl -d Ubuntu -- bash context/map/Scripts/Structure/Backend/export-graph.sh $g
```

## Cykle zależności

Skrypty do [`cykle-w-aktywnych-obszarach.md`](../../../WideScan/Structure/Backend/cykle-w-aktywnych-obszarach.md).

| Skrypt | Co robi |
|---|---|
| `ndexport/Program.cs`, `ndexport/ndexport.csproj` | Eksporter na NDepend.API. Wczytuje `Sonarr.ndproj` i wynik analizy `.ndar` i zapisuje do JSON: typy aplikacji (bez wygenerowanych przez kompilator), krawędzie typ → typ oraz metody z konstruktorami (`MethodsAndConstructors`, bo `IType.Methods` pomija konstruktory). Krawędź typów ma dowód: `inherits`, `implements`, pole albo metodę, która używa typu, z plikiem i linią (do 6 na krawędź) oraz `nVia`; puste `via` oznacza typ widziany tylko w sygnaturze lub argumencie generycznym. Metoda ma `calls` (`MethodsCalled`), `base` (`OverriddensBase`: metody interfejsów i klas bazowych, które implementuje) i dla konstruktorów `refs` (własne metody użyte bez wywołania, np. przekazane jako delegat). Dla granic warstw dochodzą: `ext` (typ aplikacji → typ zewnętrzny, `IsThirdParty`, z przestrzenią nazw, assembly i do 4 dowodów; kod lambd i `async` przypisany do typu, który go deklaruje, `gen: true` gdy tylko stamtąd), `genEdges` (krawędzie aplikacji widoczne tylko w kodzie wygenerowanym; dziś 0, bo NDepend dolicza go do metody-rodzica) i `rules` (treść reguł ND1403, ND1404, ND1407 z projektu). Dla testowalności: `xMethods` (nazwy wywoływanych metod platformy), `staticFields` (pola statyczne bez `const`: typ, `IsInitOnly`, `IsImmutable`, liczba metod przypisujących je poza konstruktorem statycznym) i `testability` na typ: `cc`, `static` (klasa bez konstruktora instancji, bo `IType` nie ma `IsStatic`), konstruktory z sygnaturą i `NbParameters`, wywołania platformy (`x`) i użyte pola statyczne (`sf`), oba z kodem lambd i `async` przypisanym do typu, który je deklaruje. Metody dostały `st` (`IsStatic`) i `cc`. |
| `export-graph.sh <out.json> [analysis.ndar]` | Buduje eksporter w katalogu tymczasowym (w repo nie zostaje `bin/` ani `obj/`) i uruchamia go na najnowszym `ndepend/NDependOut/NDependAnalysisResult_*.ndar`. Położenie NDepend: `NDEPEND_DIR`, jak w `ndepend/ndepend.sh`. |
| `cycleslib.py` | Wspólne funkcje: wczytanie grafu, obszar jak w mapie terytorium, SCC (iteracyjny Tarjan), BFS, pary wzajemnie zależnych obszarów i przestrzeni nazw, mapowanie ścieżek WSL (`/mnt/f/...`) na Windows. `method_edges`: krawędzie metoda → metoda (`call`, `impl`, `dispatch`, `delegate`) dla `method-loops.py` i `testability-graph.py`. |
| `cycles.py <graph.json> [overview\|namespaces\|pairs\|types] [--areas "A,B"]` | Cykle statyczne. `overview`: cykle assembly, SCC obszarów `Core/X`, pary wzajemne każdego aktywnego obszaru z liczbą krawędzi w obie strony. `namespaces`: cykle i pary przestrzeni nazw wewnątrz obszaru. `pairs`: dla każdej pary cienka strona (mniej krawędzi) z dowodami i najmniejsza pętla typów przez cienką krawędź (najpierw w parze, potem gdziekolwiek; „none” = cykl tylko między folderami). `types`: SCC grafu typów z typem z aktywnego obszaru i najkrótsza pętla w każdej. |
| `method-loops.py <graph.json> [--areas "A,B"] [--max 14]` | Pętle wywołań na poziomie metod. Krawędzie: `call` (wywołanie), `impl` (metoda interfejsu lub bazowa → jej implementacje, czyli DI i wywołania wirtualne), `dispatch` (metoda tworzy `new XxxEvent`/`new XxxCommand` → `Handle(Xxx)`/`HandleAsync(Xxx)`/`Execute(Xxx)`), `delegate` (wywołanie `Debouncer.Execute` → własna metoda przekazana do `Debouncer` w konstruktorze). Pomija wywołania do `NzbDrone.Core.Messaging.*` i `NzbDrone.Common.Messaging.*` (ich dynamiczne rozsyłanie zastępuje `dispatch`), implementacje generycznych `IHandle<T>`/`IHandleAsync<T>`/`IExecute<T>` i zdarzenia generyczne. Dla tych samych par co `cycles.py` podaje najkrótszą pętlę do `--max` kroków: w parze i gdziekolwiek, z plikiem i linią każdej metody. Zastąpił wcześniejszy graf klas, który dawał fałszywych kandydatów (każdy, kto ma `ISeriesService`, „mógł” wywołać `AddSeries`). |
| `nd-rules.py <IssueCheck.json> [--areas "A,B"]` | Własne reguły NDepend dla aktywnych obszarów: naruszenia ND1400 według par (niższa → wyższa przestrzeń nazw, agregowane do obszarów, a wewnątrz jednego obszaru przestrzenie nazw zostają) i wszystkie cykle ND1401 z rozmiarem. |
| `churn.sh <plik> ...` | Commity i autorzy na plik w oknie mapy terytorium (`SINCE`/`UNTIL`, domyślnie 2025-11-28 → 2026-11-29), bez merge'y i botów. |

```powershell
python -I context/map/Scripts/Structure/Backend/nd-rules.py ndepend/NDependOut/IssueCheck.json
python -I context/map/Scripts/Structure/Backend/cycles.py $env:TEMP/nd-graph.json
python -I context/map/Scripts/Structure/Backend/method-loops.py $env:TEMP/nd-graph.json --max 24
python -I context/map/Scripts/Structure/Backend/cycles.py $env:TEMP/nd-graph.json --areas Core/Tv
python -I context/map/Scripts/Structure/Backend/method-loops.py $env:TEMP/nd-graph.json --areas Core/Tv --max 24
python -I context/map/Scripts/Structure/Backend/cycles.py $env:TEMP/nd-graph.json --areas Common/Http
python -I context/map/Scripts/Structure/Backend/method-loops.py $env:TEMP/nd-graph.json --areas Common/Http --max 24
```

```bash
bash context/map/Scripts/Structure/Backend/churn.sh src/NzbDrone.Core/Parser/Parser.cs src/NzbDrone.Core/Download/CompletedDownloadService.cs
```

## Granice warstw

Skrypt do [`granice-warstw.md`](../../../WideScan/Structure/Backend/granice-warstw.md). Wejścia: `nd-graph.json`
z `export-graph.sh` (z sekcją `ext`) i `hotspots.json` z
[`Scripts/Terytorium/hotspots.py`](../../Terytorium/README.md) (aktywność plików: te same filtry co mapa terytorium).

| Skrypt | Co robi |
|---|---|
| `layers.py <graph.json> <hotspots.json> [reguła ...] [--areas "A,B"] [--max N]` | 13 reguł granic na grafie NDepend, każda z dowodem (typ, metoda, plik, linia) i aktywnością: [N] commitów pliku w oknie mapy i „together”, czyli wspólne commity źródła i celu. `asm`: kolejność warstw assembly. `db`: ADO.NET/Dapper/SQLite/Npgsql tylko w `Datastore` i `*Repository`. `repo`: repozytorium tylko we własnym obszarze. `http`: stos HTTP .NET tylko w `Common/Http`. `httpint`: `Common/Http` przez fasadę, porty i wnętrze. `httpexc`: wyjątki transportowe (`WebException`, `HttpRequestException`) poza `Sonarr.Common`. `fs`: `System.IO.File`/`Directory`/`FileStream` poza `Common/Disk`. `plugins`: rdzeń `Download` ↔ `Download.Clients` i klienci poza przestrzeniami nazw swoich klas bazowych. `parser`: typy `Parser` (bez `Model`) zależne od czegoś więcej niż modele i pomocniki. `infra`: infrastruktura Core → domena, z migracjami wołającymi kod domeny. `tv`: wejścia do `Tv` według rodzaju celu i metody `ISeriesService`/`IEpisodeService` wołane z zewnątrz (graf metod). `api`: API → repozytoria, klasy serwisów, wnętrze `Datastore`. `surface`: podprzestrzenie obszarów używane z zewnątrz. Domyślne obszary: `Core/Download`, `Core/MediaFiles`, `Core/Parser`, `Core/Tv`, `Common/Http`. |

```powershell
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out $env:TEMP/hotspots.json
python -I context/map/Scripts/Structure/Backend/layers.py $env:TEMP/nd-graph.json $env:TEMP/hotspots.json
python -I context/map/Scripts/Structure/Backend/layers.py $env:TEMP/nd-graph.json $env:TEMP/hotspots.json httpexc plugins --max 20
```

## Ryzyka testowalności

Skrypt do [`ryzyka-testowalnosci.md`](../../../WideScan/Structure/Backend/ryzyka-testowalnosci.md). Wejścia:
`nd-graph.json` z `export-graph.sh` (z sekcją `testability`), `hotspots.json` i pliki `.cs` projektów testowych.

| Skrypt | Co robi |
|---|---|
| `testability.py <graph.json> <hotspots.json> [raport ...] [--areas "A,B"] [--top N] [--names "A,B"] [--json out.json]` | Dla każdej klasy z obszarów liczy szwy, czyli to, co test musi podmienić albo przygotować. Zależności DI pochodzą z sygnatury najszerszego konstruktora, rozwiązanej na typy, których klasa używa. Kategorie: HTTP, DISK, DB, EXT (klienci, indeksery, SkyHook za portem), BUS (zdarzenia, komendy, Debouncer), STATE (cache, konfiguracja, zmienne pola statyczne), ENV, PLATFORM (zegar, wątki, `System.IO` bez `IDiskProvider`, procesy, losowość, gniazda) i UTILS (statyczne klasy innych obszarów). Testy: fixture'y, których klasy bazowe prowadzą do `TestBase`/`CoreTest`/`DbTest`/`MigrationTest`. Subject to pierwszy argument generyczny, dopasowany po nazwie i folderze. Na fixture liczy różne `GetMock<T>()`, `Setup`, `Verify`, `[Test]`/`[TestCase]`, `UseRealHttp()`, `DbTest`, `[IntegrationTest]`, prawdziwy dysk, zegar i `Mocker.Resolve<Real>()`. Raporty: `areas`, `types`, `deps`, `platform`, `state`, `utils`, `tests`, `names`. `--json` zapisuje wiersze typów i fixture'ów (wejście dla ewentualnego grafu). Domyślne obszary: `Core/Download`, `Core/MediaFiles`, `Core/Parser`, `Core/Tv`, `Common/Http`. |

```powershell
python -I context/map/Scripts/Structure/Backend/testability.py $env:TEMP/nd-graph.json $env:TEMP/hotspots.json --json $env:TEMP/testability.json
python -I context/map/Scripts/Structure/Backend/testability.py $env:TEMP/nd-graph.json $env:TEMP/hotspots.json tests --top 6
python -I context/map/Scripts/Structure/Backend/testability.py $env:TEMP/nd-graph.json $env:TEMP/hotspots.json names --names "DownloadMonitoringService,ManualImportService"
```

## Grafy testowalności

Skrypt do sekcji [„Grafy”](../../../WideScan/Structure/Backend/ryzyka-testowalnosci.md#grafy) w
`ryzyka-testowalnosci.md`. Każdy graf odpowiada na jedno pytanie i obejmuje tylko zakres z parametrów, nigdy całe `src/`.
Wejścia jak w `testability.py`, którego funkcji używa (szwy, fixture'y, aktywność).

| Skrypt | Co robi |
|---|---|
| `testability-graph.py loop <graph.json> <hotspots.json> --start Typ.Metoda --via "A,B" [--max 24] [--stop "Typ.Metoda=tekst"]... [--note "Typ=tekst"]... [--rankdir TB] --out plik.dot` | T1. Dla każdej klasy z `--via` najkrótsza pętla metod `--start` → klasa → `--start` (reguły krawędzi z `cycleslib.method_edges`, jak w `method-loops.py`), metody interfejsów złożone w implementacje. Klaster = klasa w kolorze jej testów, krawędzie: wywołanie, zdarzenie, komenda, Debouncer. Wywołanie jest zielone, gdy obie klasy są prawdziwe w jednym fixture. `--stop` i `--note` to adnotacje z ręcznego odczytu kodu (z `plik:linia` w tekście); skrypt ich nie wylicza. |
| `testability-graph.py adapters <graph.json> <hotspots.json> [--skip "Klient,Klient"] --out plik.dot` | T3. Klient pobierania (nieabstrakcyjny potomek `DownloadClientBase`) → zależności konstruktorów w `NzbDrone.Core.Download.Clients` (interfejsy, implementacje, selektory) → `IHttpClient`; zostają tylko węzły na ścieżce do `IHttpClient`. Jeden klaster na grupę klientów ze wspólnym proxy. Fixture'y: subject, `GetMock<I…>` interfejsu proxy, prawdziwa instancja klasy proxy. Klienci bez proxy (Blackhole, Pneumatic) są pomijani i wypisani w podtytule. |

Render: na Windows i w WSL nie ma `dot`, więc Graphviz w WASM, jak dla grafu T4 frontendu. `cmd /c`, bo
przekierowanie PowerShella zapisałoby SVG w UTF-16.

```powershell
$S = "context/map/Scripts/Structure/Backend"; $W = "context\map\WideScan\Structure\Backend"
python -I $S/testability-graph.py loop $env:TEMP/nd-graph.json $env:TEMP/hotspots.json `
  --start DownloadMonitoringService.Refresh `
  --via "CompletedDownloadService,RedownloadFailedDownloadService,ImportApprovedEpisodes" --max 24 `
  --stop "CompletedDownloadService.SetStateToImportBlocked=zdarzenie tylko raz: HasNotifiedManualInteractionRequired (CompletedDownloadService.cs:352)" `
  --stop "DownloadMonitoringService.QueueRefresh=Debouncer 5 s (DownloadMonitoringService.cs:56); Pause/Resume w Refresh (:66, :86)" `
  --stop "RedownloadFailedDownloadService.Handle=AutoRedownloadFailed (RedownloadFailedDownloadService.cs:41, :47)" `
  --stop "DownloadProcessingService.Execute=import tylko w stanie ImportPending (DownloadProcessingService.cs:62)" `
  --note "DownloadMonitoringService=akceptacyjny: QueueFixture (sprawdza tylko 1 element kolejki)" `
  --out $env:TEMP/loop.dot
python -I $S/testability-graph.py adapters $env:TEMP/nd-graph.json $env:TEMP/hotspots.json --out $env:TEMP/adapters.dot
cmd /c "npx -y @hpcc-js/wasm-graphviz-cli@1.11.4 -T svg %TEMP%\loop.dot > $W\graf-petla-pobieranie-import.svg"
cmd /c "npx -y @hpcc-js/wasm-graphviz-cli@1.11.4 -T svg %TEMP%\adapters.dot > $W\graf-adaptery-klientow-pobierania.svg"
```
