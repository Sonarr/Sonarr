# Ryzyka testowalności w aktywnych obszarach backendu

Data: 2026-11-30. Lekcja m4l2-2, krok „ryzyka testowalności”. Zakres: 482 klasy z 5 obszarów z
[`artifact-1-territory.md`](../../../artifact-1-territory.md) i z analizy cykli: `Core/Download`, `Core/MediaFiles`,
`Core/Parser`, `Core/Tv` i `Common/Http`. Graf liczony jest na pełnym `src/` (assembly aplikacji z `_output/net10.0`, bez
testów). Testy z `src/*Test*/` są czytane osobno, skryptem. Frontendowy odpowiednik:
[`../Frontend/ryzyka-testowalnosci.md`](../Frontend/ryzyka-testowalnosci.md).

Źródła:
- **analiza NDepend 2027.1** `ndepend/NDependOut/NDependAnalysisResult_Sonarr_2026Nov28_22h38m26.ndar`, ta sama co dla
  [cykli](cykle-w-aktywnych-obszarach.md) i [granic warstw](granice-warstw.md). `git diff 6043407 HEAD -- src` jest
  pusty, więc wynik odpowiada HEAD;
- **graf NDepend.API** z [`export-graph.sh`](../../../Scripts/Structure/Backend/README.md). Do tego kroku eksporter
  dostał sekcję `testability`:
  - sygnatury konstruktorów, czyli zależności wstrzykiwane przez DI;
  - wywołania metod platformy .NET (2813 różnych, np. `DateTime.get_UtcNow`, `File.Move`, `Thread.Sleep`);
  - 497 pól statycznych z `IsInitOnly`, `IsImmutable` i liczbą metod, które je przypisują;
  - złożoność cyklomatyczną typów i metod.

  Liczba typów (3232) i krawędzi (16 858) jest taka sama jak w poprzednich krokach;
- **testy:** [`testability.py`](../../../Scripts/Structure/Backend/README.md#ryzyka-testowalności) czyta 635 plików `.cs`
  z 13 projektów testowych. Znajduje 521 fixture'ów, których łańcuch klas bazowych dochodzi do `TestBase`, `CoreTest`,
  `DbTest` albo `MigrationTest`. Subject (pierwszy argument generyczny) dopasowuje po nazwie i folderze: 414 z 426;
- **aktywność:** `all_file_commits` z `Scripts/Terytorium/hotspots.py --since 2025-11-28`, czyli te same filtry co mapa.
  [N] przy pliku to commity w oknie;
- **ręczny odczyt** miejsc wskazanych przez skrypt (numery linii w tabelach), `git log` dla `ManualImportService.cs`
  i `PendingReleaseService.cs`, konfiguracja CI (`.github/workflows/build_v5.yml`, `scripts/test.sh`).

Context7 nie ma dokumentacji NDepend.API. Użyte API (`IMethod.NbParameters`, `IField.IsImmutable`,
`IMethod.CyclomaticComplexity`, `IType.Constructors`) sprawdziłem w `Lib/NDepend.API.xml` z instalacji.

## Pojęcia

Backend ma testy: NUnit + Moq + FluentAssertions, a `TestBase.Mocker` to AutoMoqer (`src/NzbDrone.Test.Common/TestBase.cs:48-57`).
`Mocker.Resolve<T>()` sam tworzy mock dla każdego interfejsu w konstruktorze. Prawdziwe są tylko `CacheManager`,
`StartupContext` i logger. Mocki są luźne (`AutoMoqer.cs:17`, `MockBehavior.Default`), więc nieustawiona metoda zwraca
`false`/`0`/`null`. Koszt testu nie leży więc w tworzeniu mocków, tylko w ich **ustawianiu**: ile mocków trzeba
skonfigurować, żeby test szedł właściwą gałęzią.

**Szwy**, czyli miejsca, które test musi podmienić albo przygotować (kategorie skryptu w nawiasach):

| Poziom | Szwy | Co trzeba zrobić w teście |
|---|---|---|
| **ZEWNĘTRZNE** | `IHttpClient` i proxy klientów (HTTP), `IDiskProvider` i `IProcessProvider` (DISK), repozytoria i `IMainDatabase` (DB), klienci pobierania, indeksery i SkyHook za portem (EXT) | ułożyć odpowiedź w każdym teście albo użyć prawdziwej bazy (`DbTest`) |
| **AKCJE** | `IEventAggregator`, `IManageCommandQueue`, `IDebounceManager` (BUS) oraz metody `Handle(XEvent)` i `Execute(XCommand)` | w teście jednostkowym zostaje tylko `Verify`; to, co dzieje się po zdarzeniu, widać dopiero w teście kilku serwisów |
| **STAN** | `ICacheManager`/`ICached<T>`, `IConfigService`, zmienne pola statyczne (STATE) | ustawić konfigurację, zerować stan statyczny między testami |
| **PLATFORMA** | zegar, `Thread.Sleep`/`Task.Delay`, `System.IO` z pominięciem `IDiskProvider`, `SocketsHttpHandler`, `Guid.NewGuid` (PLATFORM); statyczny `OsInfo.IsWindows` (ENV) | mock tego nie podmieni: wynik zależy od czasu, maszyny albo sieci |
| **UTILSY** | statyczne klasy innych obszarów, np. `Parser.Parser`, `LanguageParser`, `Json` (UTILS) | wykonują się naprawdę w każdym teście jednostkowym, więc dane wejściowe muszą być realistyczne |

**Poziomy testu** w tabelach:

- **unit:** jedna klasa, `CoreTest<T>` z AutoMoq;
- **integracja:** kilka prawdziwych serwisów albo prawdziwa baza (`DbTest`: SQLite w pamięci, opcjonalnie Postgres,
  `src/NzbDrone.Core.Test/Framework/DbTest.cs:112`);
- **adapter:** prawdziwe proxy klienta zewnętrznego API i mock `IHttpClient` z nagranymi odpowiedziami. Test sprawdza
  wysłany `HttpRequest`, mapowanie odpowiedzi i tłumaczenie błędów. Słowo „adoptacyjny” z polecenia czytam jako ten
  poziom;
- **akceptacyjny (e2e):** `NzbDrone.Integration.Test`. `NzbDroneRunner` uruchamia prawdziwy proces Sonarra z
  `_output/net10.0` (`src/NzbDrone.Test.Common/NzbDroneRunner.cs:60`), a test idzie przez REST API.

## Jak powtórzyć

Z katalogu głównego repo, PowerShell (NDepend i eksport w WSL, patrz [`ndepend/README.md`](../../../../../ndepend/README.md)):

```powershell
$g = (wsl -d Ubuntu -- wslpath -a (($env:TEMP -replace '\\','/') + '/nd-graph.json')).Trim()
wsl -d Ubuntu -- bash context/map/Scripts/Structure/Backend/export-graph.sh $g
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out $env:TEMP/hotspots.json
python -I context/map/Scripts/Structure/Backend/testability.py $env:TEMP/nd-graph.json $env:TEMP/hotspots.json --json $env:TEMP/testability.json
# pojedyncze typy: ... testability.py <graf> <hotspots> names --names "DownloadMonitoringService,ManualImportService"
```

## Podsumowanie

- **Pytanie nie brzmi „ile kosztuje pierwszy test”, tylko „gdzie testów brakuje względem ryzyka”.** Badane obszary mają
  117 fixture'ów z rozpoznanym subjectem i 1437 atrybutów `[Test]`/`[TestCase]`. Sam `ParserTests/` to 33 pliki i 1788
  atrybutów.
- **Obszary dzielą się na trzy grupy:**
  - **tanie w izolacji: `Core/Parser`.** 10 z 12 klas z logiką to klasy statyczne. Są czyste, z jednym wyjątkiem: zegar
    w `Parser.cs:1230`. Metody `Parser.*` woła 35 plików testów. Właściwy poziom to unit z `[TestCase]`, już używany.
  - **średnie: `Core/MediaFiles` i `Core/Tv`.** Fixture ma 86% i 66% serwisów. Mediana to 1–1,5 mocka na fixture.
    W `Tv` repozytoria testuje się na prawdziwej bazie (8 `DbTest`).
  - **drogie: rdzeń `Core/Download` i `Common/Http`.**
    - `Download`: 24 z 69 serwisów ma co najmniej 8 zależności. `CompletedDownloadService` potrzebuje do 12 mocków na
      fixture. 12 z 24 serwisów rdzenia nie ma żadnego testu, w tym oba węzły pętli wywołań.
    - W `Common/Http` dyspozytor jest testowany tylko przez internet.
- **Pięć luk, które ważą najwięcej:**
  1. **Węzeł pętli wywołań** (`DownloadMonitoringService`, `DownloadProcessingService`) nie ma testu. Żaden test nie
     spina serwisów prawdziwą magistralą zdarzeń (T1).
  2. **`ManualImportService`:** 13 commitów w oknie (10 to poprawki), 15 zależności i 3 testy (T2).
  3. **Warstwa proxy klientów pobierania:** 19 z 20 klas nie ma testu adaptera, a połowa poprawek `Download` to właśnie
     integracje z klientami (T3).
  4. **Dyspozytor HTTP:** nie ma szwu na `HttpMessageHandler`, więc kontrakt błędów `IHttpClient` da się sprawdzić tylko
     z siecią (T4).
  5. **Statyczny cache `PendingReleaseService._pendingReleases`:** jedyny zmienny stan statyczny w badanych obszarach,
     do tego w strefie ryzyka #1 (T5).
- **Globalny stan statyczny i bezpośrednie wywołania platformy są rzadkie.**
  - Pola statyczne poza tym jednym to tablice wyszukiwania przypisywane tylko w konstruktorze statycznym.
  - System plików z pominięciem `IDiskProvider`: 2 typy.
  - Zegar jest wszędzie (27 typów, 50 wywołań), a abstrakcji czasu w `Core`/`Common` nie ma wcale (T8).

| Obszar | Klasy: serwisy / logika / statyczne (modele) | Commity (mapa) | Zależności DI: mediana / max | HTTP | DISK | DB | EXT | BUS | STATE | PLATFORM | UTILS | Serwisy z fixture | Serwisy bez żadnego testu | Mocki na fixture: mediana / max |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `Core/Download` | 74 / 9 / 2 (196) | 44 | 4 / 13 | 54% | 29% | 10% | 10% | 17% | 61% | 14% | 42% | 43% | 36 z 69 (rdzeń: 12 z 24) | 3 / 12 |
| `Core/MediaFiles` | 36 / 4 / 5 (56) | 43 | 3 / 15 | 0% | 42% | 6% | 0% | 20% | 37% | 13% | 22% | 86% | 2 z 36 | 1 / 7 |
| `Core/Parser` | 1 / 1 / 10 (15) | 45 | 4 / 4 | 0% | 0% | 0% | 0% | 0% | 16% | 8% | 25% | 1 z 1 | 0 | 3 / 3 |
| `Core/Tv` | 18 / 0 / 1 (26) | 23 | 3 / 10 | 0% | 5% | 36% | 10% | 63% | 21% | 36% | 31% | 66% | 6 z 18 | 1,5 / 5 |
| `Common/Http` | 4 / 6 / 3 (15) | 15 | 3 / 6 | (warstwa HTTP) | 0% | 0% | 0% | 0% | 23% | 30% | 15% | 2 z 4 | 1 z 4 | 3 / 5 |

Odsetki szwów liczone są od klas z logiką (serwisy, logika, statyczne). **Serwis** to klasa z interfejsem aplikacji
w konstruktorze. **Model** to klasa z przestrzeni `*.Model`/`*.Responses` albo z nazwą typu `*Settings`, `*Event`,
`*Item`… Klasa bez testu to klasa bez fixture'u, której też żaden test nie tworzy przez `Mocker.Resolve<T>()`.

## Lista ryzyk testowych

Ścieżki plików są względem `src/NzbDrone.Core/`, chyba że podano inaczej.

| # | Ryzyko | Gdzie | Dowód | Co to znaczy dla testu | Poziom testu |
|---|---|---|---|---|---|
| T1 | **Akcje:** pętle wywołań przez magistralę bez testu węzła | `Download/TrackedDownloads/DownloadMonitoringService.cs` [2], `Download/DownloadProcessingService.cs` [1], `Download/DownloadEventHub.cs` [1], `Download/History/DownloadHistoryService.cs` [1] | Wszystkie pętle wywołań `Download` zamykają się w monitorze ([cykle](cykle-w-aktywnych-obszarach.md)). Monitor ma 7 wejść z magistrali (`Execute(RefreshMonitoredDownloadsCommand)`, `Handle(ManualInteractionRequiredEvent)`, `Handle(EpisodeImportedEvent)`…), 9 zależności i Debouncer. Żadna z 4 klas nie ma fixture'u. 0 plików testów tworzy prawdziwy `EventAggregator` albo `CommandQueueManager`. `MockDebouncer` używa tylko `HealthCheck/HealthCheckServiceFixture.cs:26-29`. Jedyny test przez monitor to akceptacyjny `src/NzbDrone.Integration.Test/ApiTests/QueueFixture.cs:57`: Blackhole, plik w folderze, `RefreshMonitoredDownloads`, a potem sprawdza tylko, że kolejka ma 1 element. | Testy `CompletedDownloadService` i `FailedDownloadService` mockują `IEventAggregator` i kończą się na `Verify`. Pętli „import zablokowany → `ManualInteractionRequiredEvent` → `Refresh`” i warunków jej stopu (flaga `HasNotifiedManualInteractionRequired`, Debouncer 5 s) nie widzi żaden test. | Monitor: **unit** z `MockDebouncer` (wzorzec z HealthCheck). Pętla: **integracja**, czyli prawdziwy monitor z `CompletedDownloadService`, `FailedDownloadService` i synchroniczną magistralą w teście. Ponawianie pobrań: **akceptacyjny** (patrz „Co sprawdzić dalej”, punkt 2). |
| T2 | **Dużo importów i ukryte I/O:** najczęściej poprawiany serwis importu | `MediaFiles/EpisodeImport/Manual/ManualImportService.cs` [13] | 15 parametrów konstruktora, najwięcej w badanych obszarach. Używa 64 typów z 13 obszarów, cc 87. Bezpośrednie I/O: `directoryInfo.Exists` (`:90`). 4 statyczne utilsy z `Parser`: `Parser`, `LanguageParser`, `ReleaseGroupParser`, `AmbiguousSeriesExtensions`. Z 13 commitów w oknie 10 to poprawki (`8c50e4469e`, `162dcb5834`, `615764804e`, `69fd6f1344`…). Testy: 2 fixture'y, 3 testy, do 7 mocków, a pliki testów zmieniły się w 2 commitach. | Każdy nowy test ustawia do 7 z 14 mocków. Gałąź `:90` zależy od prawdziwego dysku, a nie od mocka `IDiskProvider`, więc test może iść inną drogą niż produkcja. Poprawki trafiają tu częściej niż testy. | Najpierw szew: `_diskProvider.FolderExists(series.Path)` zamiast `:90`. Potem **unit** dla mapowania i odrzuceń (`MapItem`, multi-season). Pełny import ręczny: **integracja** z prawdziwym `ImportDecisionMaker` i specyfikacjami, według wzorca `MultiSeasonImportFixture`. |
| T3 | **Klient API:** proxy klientów pobierania bez testów adaptera | 16 klas `Download/Clients/*/*Proxy.cs` (Sabnzbd, Nzbget, Transmission, Deluge, uTorrent, rTorrent, Flood, Aria2, Freebox, NzbVortex, Hadouken, RQbit, Tribler, DownloadStation ×3), a do tego `QBittorrentProxyV1` i `DownloadStationTaskProxyV1`/`V2` | Żadna z nich nie ma fixture'u i żaden test nie tworzy jej prawdziwej instancji (`grep` `new X`/`Resolve<X>`). Fixture ma 14 z 17 klientów HTTP i każdy z nich mockuje interfejs proxy, np. `GetMock<ISabnzbdProxy>` ([graf T3](#graf-t3-gdzie-kończą-się-testy-klientów-pobierania)). Wspólny `DownloadClientFixtureBase.cs:23-44` ustawia `IConfigService`, `IParsingService`, `IHttpClient` i `IRemotePathMappingService`. Wyjątek: `src/NzbDrone.Core.Test/Download/DownloadClientTests/QBittorrentTests/QBittorrentFixture.cs:1144` (`GivenQBittorrentProxyV2`: prawdziwe proxy, mock `IHttpClient` zbiera wysłane `HttpRequest`). Bez fixture'u są też klienci `Aria2`, `Flood` i `TriblerDownloadClient`. | Mapowanie JSON/XML-RPC i obsługa błędów konkretnego API nie mają żadnego testu. To samo dotyczy łapania wyjątków transportowych (15 typów łapie tylko `WebException`, [granice](granice-warstw.md)). Zmiana API klienta albo tłumaczenia wyjątków w dyspozytorze nie zapali czerwonego testu, a połowa poprawek `Download` to integracje z klientami. | **Adapter:** prawdziwe proxy, mock `IHttpClient` z nagraną odpowiedzią. Asercje: wysłany `HttpRequest`, zmapowany model, `WebException`/`HttpRequestException` → `DownloadClientUnavailableException`. Wzorzec już jest w `QBittorrentFixture`. |
| T4 | **Typy z platformy:** dyspozytor HTTP bez szwu | `src/NzbDrone.Common/Http/Dispatchers/ManagedHttpDispatcher.cs` [5], `src/NzbDrone.Common/Http/HappyEyeballs/HttpHappyEyeballs.cs` [3] | `CreateHttpClient` (`:148`) sam tworzy `SocketsHttpHandler`, `GetResponseAsync` woła `SendAsync` (`:47`), a klienty .NET trzyma w `ICached`. Nie ma fabryki handlera do podmiany. Dyspozytor nie ma fixture'u. Testuje go tylko `src/NzbDrone.Common.Test/Http/HttpClientFixture.cs:29-30` (`[IntegrationTest]`, `[TestFixture(typeof(ManagedHttpDispatcher))]`, 53 testy na `httpbin.servarr.com`). CI uruchamia go w osobnym jobie (`.github/workflows/build_v5.yml:185-195`), a tryb unit go wyklucza (`scripts/test.sh:52`). `HttpHappyEyeballs`: `Task.Delay` i gniazda, bez testu. | Tłumaczenia błędów na `WebException` (`:124`, `:135`) i przepuszczania `HttpRequestException` nie da się sprawdzić bez sieci. Wynik zależy od dostępności zewnętrznego serwisu, a timeoutu i odmowy połączenia nie da się wywołać na żądanie. | **Integracja** z lokalnym serwerem HTTP w teście (Kestrel albo `HttpListener` na porcie efemerycznym) zamiast internetu. Po wydzieleniu fabryki handlera: **unit** z fałszywym `HttpMessageHandler`. |
| T5 | **Globalny stan:** statyczny cache oczekujących release'ów | `Download/Pending/PendingReleaseService.cs` [5] | `private static List<PendingRelease> _pendingReleases` (`:66`) przypisywany w `UpdatePendingReleases` (`:641`), który wołają 8 handlerów zdarzeń. Wprowadził go `8718f28fbd` (2025-10-25, „Loading queue or processing releases slow with many Pending Releases”). W skrypcie to jedyne pole statyczne w 5 obszarach przypisywane poza konstruktorem statycznym. 5 z 6 fixture'ów woła „reset” `Subject.Handle(new ApplicationStartedEvent())` (`AddFixture.cs:123`, `RemoveGrabbedFixture.cs:119`, `RemovePendingFixture.cs:69`…). | Pole przeżywa test, bo AutoMoqer tworzy nowy serwis, a statyk zostaje. Test, który nie zrobi „resetu”, widzi release'y poprzedniego testu i zależy od kolejności. `Core.Test` nie jest zrównoleglony (`Parallelizable` w 0 plikach `Core.Test`, w 3 plikach całego `src/`), więc ryzyko to kolejność, a nie wyścig. | **Unit** z obowiązkowym resetem w `[SetUp]` (dziś to konwencja w każdym pliku). Trwała poprawka: pole instancji albo `ICached<T>`, który `TestBase` dostarcza świeży w każdym teście. |
| T6 | **Dużo importów:** szerokie konstruktory serwisów przepływu | `Download/CompletedDownloadService.cs` [7] (13 zależności), `Download/Pending/PendingReleaseService.cs` [5] (13), `Download/TrackedDownloads/TrackedDownloadService.cs` [5] (9), `MediaFiles/DownloadedEpisodesImportService.cs` [5] (11), `MediaFiles/DiskScanService.cs` [1] (11) | `CompletedDownloadService`: 3 fixture'y, 33 testy, 18 różnych mocków, w `CompletedDownloadServiceTests/ImportFixture.cs` 12 mocków i 39 `Setup`. `TrackedDownloadService`: 30 `Setup` na 12 testów. `DownloadedEpisodesImportServiceFixture`: 46 `Setup` na 21 testów. `MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs` przez `Mocker.Resolve` składa 14 prawdziwych klas (`ImportDecisionMaker`, 5 specyfikacji, 3 agregatory, `DownloadedEpisodesImportService`, `ImportApprovedEpisodes`, `ParsingService`…), czyli jest ukrytym testem integracyjnym. | Testy jednostkowe odtwarzają strukturę przepływu w mockach. Zmiana sygnatury współpracownika psuje dziesiątki `Setup`, choć zachowanie się nie zmienia. Styk `Download` → `MediaFiles` (pętla przez 5 serwisów) jest testowany tylko pośrednio. | Decyzje (blokada importu, stany `TrackedDownload`): **unit**. Styk „pobranie → import”: **integracja** według wzorca `MultiSeasonImportFixture`, ale nazwana i w osobnej kategorii. |
| T7 | **Wspólne utilsy:** statyczny parser w testach innych obszarów | `Parser/Parser.cs` [23] i `LanguageParser.cs` [3], używane przez 11 i 7 klas obszarów, m.in. `ManualImportService`, `Tv/SeriesService.cs`, `Tv/EpisodeService.cs`, `TrackedDownloadService`, `DownloadedEpisodesImportService`, `ImportDecisionMaker`, `Tv/AddSeriesService.cs` | Krawędzie do klas statycznych z innych obszarów (`testability.py utils`). Parser zależy od `MediaFiles.FileExtensions`, `MediaFileExtensions` i `Organizer.FileNameBuilder` ([cykle](cykle-w-aktywnych-obszarach.md)). Mocka statycznej klasy nie da się zrobić. Inne utilsy: `Json` (14 klas `Download`, głównie proxy) i `RuleBuilderExtensions` (walidatory ustawień). | Test `SeriesService` czy `TrackedDownloadService` uruchamia prawdziwe regexy parsera, więc potrzebuje realistycznych tytułów release'ów. Zmiana w parserze (42% poprawek) może zmienić wynik testów `Tv`, `Download` i `MediaFiles`, choć ich kod się nie zmienił. To samo dotyczy 7 migracji, które wołają parser ([granice](granice-warstw.md)). | Zostawić jako **unit** (parser jest czysty i tani), ale traktować te testy jak integrację z parserem: przy zmianie `Parser/*` uruchamiać cały `NzbDrone.Core.Test`. |
| T8 | **Typy z platformy:** zegar bez abstrakcji | 27 typów, 50 wywołań `DateTime.Now`/`UtcNow`/`Stopwatch`. Najaktywniejsze: `Parser/Parser.cs:1230`, `Download/Pending/PendingReleaseService.cs:416`/`:469`, `Tv/RefreshSeriesService.cs:56`, `Download/Clients/QBittorrent/QBittorrent.cs:737`/`:801` (limity seedowania), `Tv/EpisodeRepository.cs:112`/`:194` (data w SQL) | W `Core` i `Common` nie ma `TimeProvider`, `IClock` ani podobnego (`grep`: 0 plików). Parser odrzuca datę późniejszą niż `DateTime.Now.AddDays(14).Date`, a test liczy ją względem dzisiaj (`src/NzbDrone.Core.Test/ParserTests/DailyEpisodeParserFixture.cs:104`, `DateTime.Now.AddDays(2)`). Zegara używa 84 fixture'ów ze wszystkich projektów testowych. | Granice czasowe (14 dni, opóźnienie oczekujących release'ów, limity seedowania, „brakujące” odcinki) da się sprawdzić tylko w przybliżeniu, względem chwili uruchomienia. Test w pobliżu północy albo zmiany czasu może dać inny wynik. | **Unit**, ale z marginesem. Długofalowo: wstrzykiwany `TimeProvider` (.NET 8+) najpierw w `PendingReleaseService` i `QBittorrent`. |
| T9 | **Akcje:** hamulce pętli w `Tv` bez testu | `Tv/SeriesEditedService.cs` [2], `Tv/EpisodeRefreshedService.cs` [1], `Tv/SeriesAddedHandler.cs` [0]; `Tv/SeriesScannedHandler.cs` [2] ma 1 test | `SeriesEditedService` decyduje, kiedy `SeriesEditedEvent` uruchamia `RefreshSeriesCommand`. To hamulec pętli skan → odświeżenie → skan ([cykle](cykle-w-aktywnych-obszarach.md), wiersz `MediaFiles ↔ Tv`). Ma 1 zależność (`IManageCommandQueue`) i 0 fixture'ów. Szew BUS ma 63% klas `Tv`, najwięcej w badanych obszarach. | Rozszerzenie warunku w `SeriesEditedService` (np. o monitorowanie) zamknie pętlę i żaden test tego nie zauważy. | **Unit**, tani: 1 mock i `Verify(Push(RefreshSeriesCommand), Times.Never)` dla zmian, które nie powinny odświeżać. To najszybszy z wartościowych testów na tej liście. |
| T10 | **Konfiguracja jako stan:** luźne mocki zwracają `false` | `IConfigService` w konstruktorze 46 klas (`Download` 29, `MediaFiles` 15). Przykłady: `Download/RedownloadFailedDownloadService.cs:41` (`AutoRedownloadFailed`), `Download/DownloadProcessingService.cs:49` i `DownloadMonitoringService.cs:154` (`EnableCompletedDownloadHandling`) | `MockBehavior.Default` (`src/NzbDrone.Test.Common/AutoMoq/AutoMoqer.cs:17`): nieustawiona flaga ma wartość `false`. | Test, który zapomni ustawić konfigurację, przejdzie gałęzią „wyłączone”, np. bez ponawiania pobrań. Wynik jest zielony, ale sprawdza inny scenariusz niż domyślna instalacja. | **Unit**, z pomocnikiem, który ustawia konfigurację na domyślne wartości `ConfigService`, zamiast `default(T)`. |
| T11 | **Baza:** repozytoria i SQL tylko na prawdziwej bazie (właściwe) | `Tv/EpisodeRepository.cs` [5], `Tv/SeriesRepository.cs` [6]; `Download/Pending/PendingReleaseRepository.cs` | `EpisodeRepository`: 7 fixture'ów `DbTest`, 39 testów, 0 mocków. Używa statycznych `SqlBuilderExtensions`, `SqlMapperExtensions`, `TableMapping` i zegara w SQL (`:112`, `:194`). Housekeepery z SQL na `PendingReleases` mają testy (`Housekeeping/Housekeepers/CleanupOrphanedPendingReleasesFixture.cs`, `CleanupDownloadClientUnavailablePendingReleasesFixture.cs`). `PendingReleaseRepository` nie ma testu. | Mock `IMainDatabase` nie ma sensu, bo logika to SQL. `DbTest` jest tu właściwym narzędziem i już działa. Postgres jest opcjonalny, więc różnice dialektów wychodzą tylko tam, gdzie CI go włącza (niesprawdzone). | **Integracja (`DbTest`)**. Dopisać `PendingReleaseRepository` (strefa ryzyka #1). |
| T12 | **Platforma w klientach i proces zewnętrzny** (niskie ryzyko) | `Thread.Sleep` w `Download/Clients/QBittorrent/QBittorrent.cs:233` (`WaitForTorrent`), `Aria2/Aria2.cs:202`, `rTorrent/RTorrent.cs:307`; `MediaFiles/ScriptImportDecider.cs` (`ImportScriptService` [3]: `IProcessProvider`, `IConfigFileProvider`, `ITagRepository`, 0 testów) | Skrypt `platform`: THREAD 5 typów, PROC 1 (`Environment.UserName` w `DownloadClientBase.cs:172`). | Test ścieżki „dodaj torrent i poczekaj” naprawdę śpi albo musi ją ominąć. Wynik skryptu importu użytkownika zależy od procesu. | Oczekiwanie: **unit** po wydzieleniu opóźnienia. `ImportScriptService`: **unit** z mockiem `IProcessProvider` (parsowanie wyjścia skryptu). Uruchomienie prawdziwego skryptu: ręcznie albo **akceptacyjny**. |

## Najbardziej podejrzane moduły

| Moduł | Commity | cc / LOC | Zależności DI | Szwy | Testy dziś | Ryzyka | Proponowany poziom |
|---|---|---|---|---|---|---|---|
| `MediaFiles/EpisodeImport/Manual/ManualImportService.cs` | 13 (10 poprawek) | 87 / 303 | 15 | DISK, FS `:90`, BUS, UTILS ×4 | 2 fixture'y, 3 testy, do 7 mocków | T2, T7 | szew FS, potem unit + integracja potoku importu |
| `Download/TrackedDownloads/DownloadMonitoringService.cs` | 2 | 28 / 68 | 9 | BUS ×2, Debouncer, 7 wejść z magistrali, EXT, konfiguracja | brak; tylko akceptacyjny `QueueFixture` | T1, T10 | unit z `MockDebouncer` + integracja pętli |
| `Download/CompletedDownloadService.cs` | 7 | 49 / 152 | 13 | BUS, EXT ×2, statyczny `OsInfo.IsWindows` | 3 fixture'y, 33 testy, 18 mocków (max 12) | T1, T6 | unit dla decyzji + integracja styku z `MediaFiles` |
| `Download/Pending/PendingReleaseService.cs` | 5 | 91 / 290 | 13 | statyczny `_pendingReleases`, TIME ×3, 8 handlerów, DB, EXT ×2, UTILS ×3 | 6 fixture'ów, 28 testów, 7 mocków | T5, T6, T8 | unit z resetem stanu; potem refaktor stanu |
| `Download/TrackedDownloads/TrackedDownloadService.cs` | 5 | 76 / 143 | 9 | `ICacheManager`, 6 handlerów, UTILS `Parser` | 1 fixture, 12 testów, 30 `Setup` | T6, T7 | unit; zmiana kształtu `TrackedDownload` wymaga testu odbiorców ([granice](granice-warstw.md)) |
| `Download/Clients/*/*Proxy.cs` (19 klas bez testu) | razem 3 (Sabnzbd, RQbit, Flood po 1) | do 58 / 123 (`QBittorrentProxyV1`) | 1–3 | HTTP, `Json` | 0; test adaptera ma tylko `QBittorrentProxyV2` [5] | T3 | adapter |
| `Download/Clients/QBittorrent/QBittorrent.cs` | 6 | 182 / 279 | 11 | HTTP, TIME, `Thread.Sleep`, `ITagRepository`, cache | 1 fixture, 98 testów | T3, T8, T12 | unit (jest); wzorzec adaptera dla innych klientów |
| `src/NzbDrone.Common/Http/Dispatchers/ManagedHttpDispatcher.cs` | 5 | 37 / 99 | 6 | NET: `SocketsHttpHandler` `:148`, `SendAsync` `:47` | brak; pośrednio `[IntegrationTest]` przez internet | T4 | integracja z lokalnym serwerem |
| `Download/DownloadProcessingService.cs` | 1 | 10 / 29 | 6 | BUS, konfiguracja `:49` | brak | T1, T10 | unit (tani) + integracja pętli |
| `Tv/SeriesEditedService.cs` | 2 | 5 / 4 | 1 | BUS | brak | T9 | unit (najtańszy) |
| `Tv/RefreshSeriesService.cs` | 6 | 30 / 141 | 10 | EXT `IProvideSeriesInfo` (SkyHook), BUS ×2, TIME `:56` | 1 fixture, 15 testów, 5 mocków | T8, T9 | unit; SkyHook ma osobny `[IntegrationTest]` (`SkyHookProxyFixture`) |
| `MediaFiles/ScriptImportDecider.cs` (`ImportScriptService`) | 3 | 29 / 129 | 7 | PROC (`IProcessProvider`), DISK, DB, konfiguracja ×2 | brak | T12 | unit z mockiem procesu |

Dla równowagi: miejsca **tanie w izolacji i dobrze pokryte**. Mają mało mocków albo nie mają ich wcale:

| Plik | Commity | Testy | Uwagi |
|---|---|---|---|
| `Parser/Parser.cs` (statyczny) | 23 | 35 plików testów, `ParserTests/` 1788 atrybutów | jedyna platforma: zegar `:1230` (T8) |
| `Parser/ParsingService.cs` | 9 | 3 fixture'y, 88 testów, 3 mocki | drogi w danych (68 `Setup`), nie w mockach |
| `Parser/QualityParser.cs`, `LanguageParser.cs`, `MediaFiles/MediaInfo/MediaInfoFormatter.cs` | 4, 3, 6 | wywołania statyczne z 3, 1 i 4 plików testów | metody statyczne bez szwów |
| `Download/FailedDownloadService.cs`, `RedownloadFailedDownloadService.cs`, `ProcessDownloadDecisions.cs` | 2, 1, 0 | 2, 3 i 3 mocki na fixture | fragmenty pętli ponawiania z testami jednostkowymi. Brakuje testu, który spina je razem (T1). |

## Co sprawdzić dalej

1. **Pokrycie zamiast dopasowania po nazwie.** NDepend importuje pokrycie (`IMethod.PercentageBranchCoverage` jest w
   API). Uruchomić `NzbDrone.Core.Test` i `NzbDrone.Common.Test` z `--collect "XPlat Code Coverage"` przez
   [`local-build/`](../../../../../local-build/README.md), zaimportować wynik do `Sonarr.ndproj` i powtórzyć tabelę
   modułów z prawdziwym pokryciem gałęzi. Dziś „test” znaczy „istnieje fixture z tym subjectem”.
2. **Test akceptacyjny całego łańcucha bez atrapy Newznaba.** `ReleaseFixture` jest wyłączony
   (`[Ignore("Need mock Newznab to test")]`). Za to `ReleasePushClient` jest gotowy (`IntegrationTestBase.cs:119`)
   i nieużywany. Sprawdzić, czy da się zrobić tak: push release'u → decyzja → Blackhole → plik w folderze → monitor →
   import → `EpisodeFile`. Tak samo przez v3 i v5, bo push jest sprzężeniem v3 ↔ v5 z mapy.
3. **Uruchomienie `NzbDrone.Integration.Test` na tej maszynie.** Smart App Control blokuje apphost `.exe`, a runner
   startuje `Sonarr.Console` z `_output/net10.0`, więc lokalnie prawdopodobnie nie ruszy (niesprawdzone). Sprawdzić
   w WSL. To odpowiada też na pytanie 6 z [planu](README.md): ta sama instancja mogłaby obsłużyć e2e frontendu.
4. **Harness magistrali dla T1.** Czy `EventAggregator` i `CommandQueueManager` da się złożyć w teście synchronicznie
   (bez wątków kolejki komend)? Od tego zależy, czy test pętli monitor ↔ `CompletedDownloadService` jest tani.
5. **Kontrakt błędów `IHttpClient` (T3, T4):** test z lokalnym serwerem. Co rzuca `IHttpClient` przy odmowie
   połączenia, błędzie DNS, timeoucie i TLS? Ten sam punkt jest w [granicach](granice-warstw.md). Wynik wyznaczy
   asercje testów adaptera.
6. **Domyślne wartości konfiguracji (T10):** ile fixture'ów ustawia `EnableCompletedDownloadHandling` i
   `AutoRedownloadFailed` jawnie, a ile polega na `false` z mocka.
7. **Ograniczenia detekcji:**
   - mocki liczone są w pliku fixture'u, więc mocki z klas bazowych w innych plikach (`DownloadClientFixtureBase`)
     się nie liczą;
   - wywołania statyczne przez inną klasę nie są widoczne: `ReleaseGroupParser` ma 0 bezpośrednich wywołań, ale jest
     testowany przez `Parser.ParseReleaseGroup` (`ReleaseGroupParserFixture.cs`);
   - statyczne wywołania `OsInfo` w lambdach giną, bo graf metod pomija metody wygenerowane przez kompilator. Wywołania
     platformy i pola statyczne są z lambd i metod `async` przypisane do typu, który je deklaruje;
   - podział na serwis, logikę i model to heurystyka (sufiks nazwy, przestrzeń nazw, cc ≥ 10);
   - 12 subjectów nierozpoznanych (`TSubject`, `TClient`, klasy testowe w rodzaju `TestIndexer`).

## Grafy

Dwa podgrafy dla dwóch ryzyk o największej wadze, które mają kształt grafu: T1 (pętla przez magistralę) i T3
(warstwa adapterów). T2 to jedna klasa z 15 zależnościami, więc lepiej opisuje go tabela niż gwiazda w grafie.
Żaden graf nie obejmuje całego `src/`. Zakres wyznaczają parametry
[`testability-graph.py`](../../../Scripts/Structure/Backend/README.md#grafy-testowalności).

- **Graphviz:** na Windows nie ma `dot.exe`, w WSL też nie. Render robi Graphviz 16.1.0 skompilowany do WASM
  (`@hpcc-js/wasm-graphviz-cli@1.11.4`), tak jak graf T4 frontendu. Składnię DOT (etykiety HTML, klastry) sprawdziłem
  w dokumentacji Graphviza przez Context7.
- **Kontrola wizualna:** zrzut ekranu SVG z Chrome headless.

### Graf T1: które ogniwa pętli monitora test uruchamia naprawdę?

![Graf T1: pętle przez DownloadMonitoringService.Refresh z kolorem testów](graf-petla-pobieranie-import.svg)

[`graf-petla-pobieranie-import.svg`](graf-petla-pobieranie-import.svg) odpowiada na jedno pytanie: **które kroki trzech
pętli przez `DownloadMonitoringService.Refresh()` wykonuje razem jakikolwiek test i gdzie działają warunki stopu?**

- **Zakres:** `--start DownloadMonitoringService.Refresh --via "CompletedDownloadService,RedownloadFailedDownloadService,ImportApprovedEpisodes" --max 24`.
  Dla każdej klasy z `--via` skrypt bierze najkrótszą ścieżkę na grafie metod: od `Refresh` do tej klasy i z powrotem.
  To te same reguły krawędzi co w `method-loops.py` (`cycleslib.method_edges`) i te same 3 pętle co w
  [cyklach](cykle-w-aktywnych-obszarach.md): 7, 13 i 9 kroków. Wynik to 20 metod w 10 klasach i 22 krawędzie. Metody
  interfejsów są złożone w implementacje (krok DI).
- **Jak czytać:**
  - klaster to klasa, a jego kolor to testy klasy z `testability.py`: zielony = własny fixture, czerwony = żadnego testu;
  - niebieska przerywana krawędź to zdarzenie, fioletowa komenda, kropkowana Debouncer;
  - zielona gruba krawędź to wywołanie między dwiema klasami, które w jednym fixture są prawdziwymi obiektami (subject
    albo `Mocker.Resolve<Prawdziwa>()`);
  - czerwona ramka z napisem STOP to warunek, który przerywa pętlę. Każdy odczytałem w kodzie, z `plik:linia`.
- **Wniosek:**
  - Razem w teście wykonują się tylko 2 z 22 kroków, oba w `MultiSeasonImportFixture`:
    `CompletedDownloadService.Import` → `DownloadedEpisodesImportService.ProcessPath` i `ProcessFolder` →
    `ImportApprovedEpisodes.Import`.
  - Żaden z 10 kroków przez magistralę (7 zdarzeń i komend, 3 przejścia Debouncera) nie wykonuje się w żadnym teście,
    a to one zamykają wszystkie trzy pętle.
  - `DownloadMonitoringService`, przez który przechodzą wszystkie pętle, nie ma testu: ma tylko akceptacyjny
    `QueueFixture`. Bez testu są też `DownloadProcessingService` i `EpisodeSearchService`.
  - Dwa z czterech warunków stopu siedzą w klasach bez testu: Debouncer 5 s z `Pause`/`Resume`
    (`DownloadMonitoringService.cs:56`, `:66`, `:86`) i bramka `ImportPending` (`DownloadProcessingService.cs:62`).
    Dwa pozostałe (`CompletedDownloadService.cs:352`, `RedownloadFailedDownloadService.cs:41`) są w klasach z testami
    jednostkowymi, ale ich skutek dla pętli widać dopiero po drugiej stronie zdarzenia.

  Dopisanie testów jednostkowych nie zamknie więc T1. Potrzebny jest test integracyjny z monitorem, z
  `DownloadProcessingService` i z synchroniczną magistralą.
- **Ograniczenia:** każda pętla to jedna najkrótsza ścieżka, więc równoległe ścieżki (np. `Check` zamiast `Import`)
  nie są narysowane. Zielona krawędź znaczy, że obie klasy są prawdziwe w jednym teście, a nie że test przechodzi tę
  gałąź. To pokaże dopiero pokrycie z punktu 1 w „Co sprawdzić dalej”.

### Graf T3: gdzie kończą się testy klientów pobierania?

![Graf T3: klient → proxy → IHttpClient z fixture'ami](graf-adaptery-klientow-pobierania.svg)

[`graf-adaptery-klientow-pobierania.svg`](graf-adaptery-klientow-pobierania.svg) odpowiada na pytanie: **czy warstwa
proxy (HTTP/JSON do API klienta pobierania) ma jakikolwiek test, czy testy klientów kończą się na jej interfejsie?**

- **Zakres:** tryb `adapters`, bez dodatkowych parametrów. Klient to nieabstrakcyjna klasa w
  `NzbDrone.Core.Download.Clients`, która dziedziczy po `DownloadClientBase`. Od niej skrypt idzie po zależnościach
  konstruktorów w tej przestrzeni nazw (interfejsy, ich implementacje i selektory przyjmujące konkretne
  `…ProxyV1`/`V2`) aż do `IHttpClient`. Zostają tylko węzły na ścieżce do `IHttpClient`.
  - Pominięci są klienci bez proxy (pliki zamiast HTTP): `TorrentBlackhole`, `UsenetBlackhole`, `Pneumatic`.
  - Wynik: 17 klientów w 15 klastrach (Vuze używa proxy Transmission, więc są razem).
- **Jak czytać:**
  - niebieska karta to fixture NUnit;
  - pomarańczowa przerywana krawędź to `GetMock<I…Proxy>()` w pliku fixture'u, zielona gruba to prawdziwa instancja;
  - szara elipsa to interfejs, czyli szew, na którym testy kończą;
  - `[N/M]` przy klasie i nagłówek klastra to commity i poprawki w oknie mapy;
  - mocki z `DownloadClientFixtureBase` (inny plik) nie są narysowane.
- **Wniosek:**
  - Fixture ma 14 z 17 klientów i każdy z tych fixture'ów mockuje interfejs proxy.
  - `IHttpClient` woła 20 klas, a test ma 1: `QBittorrentProxyV2`. Jest pomarańczowa, bo prawdziwa jest tylko
    w `QBittorrentFixture.cs:1144`. `QBittorrentProxyV1` tuż obok testu nie ma.
  - Dwie zielone klasy warstwy w DownloadStation (`SerialNumberProvider`, `SharedFolderResolver`) to resolvery
    testowane z mockiem proxy, a nie adaptery HTTP.
  - `Aria2`, `Flood` i `TriblerDownloadClient` są czerwone na całej długości łańcucha.
  - 19 plików proxy bez testu zmieniło się w oknie w 3 commitach, w tym 2 poprawkach: `7e627f6947` „Fixed: rqbit
    output path mapping” i `9614f74c5f` „Fixed: IPv6 Addresses for Download Clients”. Trzeci to `dd1026b945` „Parse
    SABnzbd queue and history responses in a single pass”, przepisanie parsowania odpowiedzi bez testu adaptera.
  - Pliki wszystkich folderów klientów mają 19 commitów, z tego 8 poprawek.
- **Ograniczenia:**
  - mocki liczone są per plik, a subject dopasowywany po nazwie (jak w `testability.py`);
  - commity klastra to suma plików klienta i jego warstwy, więc commit przekrojowy (np. IPv6) liczy się w kilku
    klastrach.

### Inne kandydatki

- **wachlarz `ManualImportService` (T2):** 14 interfejsów konstruktora pogrupowanych według obszaru, z liczbą
  fixture'ów, które je mockują. Tabela w „Najbardziej podejrzane moduły” mówi to samo krócej.
