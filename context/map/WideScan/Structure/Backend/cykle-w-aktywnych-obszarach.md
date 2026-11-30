# Cykle zależności w aktywnych obszarach backendu

Data: 2026-11-29. Lekcja m4l2-2, krok „cykle w obszarach aktywnych”. Zakres: `src/`, czyli assembly aplikacji
z `_output/net10.0` (bez testów, jak w [`ndepend/README.md`](../../../../../ndepend/README.md)). W raporcie są tylko cykle
dotykające 3 aktywnych obszarów backendu z [`artifact-1-territory.md`](../../../artifact-1-territory.md): `Download`,
`MediaFiles` i `Parser`. W [uzupełnieniu](#uzupełnienie-coretv-i-commonhttp) są dwa kolejne obszary wybrane według
aktywności i sygnałów z NDepend: `Core/Tv` i `Common/Http`. Frontendowy odpowiednik:
[`../Frontend/cykle-w-aktywnych-obszarach.md`](../Frontend/cykle-w-aktywnych-obszarach.md).

Źródła:
- **analiza NDepend 2027.1** `ndepend/NDependOut/NDependAnalysisResult_Sonarr_2026Nov28_22h38m26.ndar`: build w WSL
  z commita `6043407`, a `git diff 6043407 HEAD -- src` jest pusty, więc wynik odpowiada HEAD (`3467c71`);
- **reguły NDepend** ND1400 („Avoid namespaces mutually dependent”) i ND1401 („Avoid namespaces dependency cycles”)
  z `ndepend/NDependOut/IssueCheck.json` z tego samego przebiegu;
- **graf typ → typ** wyeksportowany z tej analizy przez NDepend.API: 3232 typy aplikacji, 16 858 krawędzi, każda
  z dowodem (pole, metoda, plik, linia);
- **graf metoda → metoda** z tej samej analizy (NDepend.API `MethodsCalled`, `OverriddensBase`): 11 396 metod
  z konstruktorami. Wywołanie przez interfejs prowadzi do każdej implementacji (DI), `new XxxEvent`/`new XxxCommand` do
  metod `Handle`/`Execute`, a `Debouncer.Execute` do metody przekazanej w konstruktorze. Każdą pętlę z tabel
  sprawdziłem dodatkowo w kodzie, łącznie z warunkami, przy których się zamyka;
- **aktywność plików:** `git log --no-merges` w oknie mapy terytorium (2025-11-28 → 2026-11-28), bez botów;
  aktywność obszarów z `hotspots.py` (te same filtry co w mapie).

Skrypty i opis wejść: [`Scripts/Structure/Backend/`](../../../Scripts/Structure/Backend/README.md).

Poziomy pętli:
- **folder:** przestrzenie nazw zależą od siebie nawzajem, ale przez różne typy (to widzą ND1400 i ND1401);
- **typ:** typy wskazują na siebie w kółko;
- **wywołanie:** wywołanie przez DI, zdarzenie albo komendę wraca do metody, od której wyszło.

**Najmniejsza realna pętla** to najkrótsza pętla na najgłębszym poziomie, na którym istnieje. Odpowiada to
rozróżnieniu runtime/typy we frontendzie. W C# pętla typów istnieje w skompilowanym kodzie, ale dopiero pętla
wywołań działa w czasie wykonania.

## Jak powtórzyć

Z katalogu głównego repo, PowerShell (NDepend i eksport w WSL, patrz [`ndepend/README.md`](../../../../../ndepend/README.md)):

```powershell
./ndepend/run-ndepend.ps1 -Build      # tylko gdy zmienił się src/: build w WSL i analiza (nadpisuje _output/net10.0)
./ndepend/run-ndepend.ps1 issues      # ND1400/ND1401 -> ndepend/NDependOut/IssueCheck.json
$g = (wsl -d Ubuntu -- wslpath -a (($env:TEMP -replace '\\','/') + '/nd-graph.json')).Trim()
wsl -d Ubuntu -- bash context/map/Scripts/Structure/Backend/export-graph.sh $g
python -I context/map/Scripts/Structure/Backend/nd-rules.py ndepend/NDependOut/IssueCheck.json
python -I context/map/Scripts/Structure/Backend/cycles.py $env:TEMP/nd-graph.json
python -I context/map/Scripts/Structure/Backend/method-loops.py $env:TEMP/nd-graph.json --max 24
# uzupełnienie: te same skrypty z --areas Core/Tv i --areas Common/Http
```

Aktywność plików (Git Bash): `bash context/map/Scripts/Structure/Backend/churn.sh src/NzbDrone.Core/Parser/Parser.cs ...`

## Najważniejsze obserwacje

1. **Ogólny obraz z NDepend nic nie mówi, dopiero zejście niżej coś pokazuje.**
   - ND1401 widzi w `Sonarr.Core` jeden cykl 90 przestrzeni nazw, a wszystkie trzy aktywne obszary są w środku.
   - ND1400 ma 203 naruszenia dotykające `Download`, `MediaFiles` lub `Parser`.
   - Na poziomie obszarów (`Core/X`) 46 obszarów tworzy jedną silnie spójną składową.
   - Na poziomie typów i wywołań zostaje 7 pętli: 5 pętli wywołań i 2 pętle typów.
   - Między assembly cykli nie ma, bo nie pozwala na to kompilator.
2. **`Parser` nie ma żadnej pętli typów ani wywołań.** Jego cykle kończą się na liściach, czyli polach modeli
   i statycznych pomocnikach. Z `Download` łączą go 3 krawędzie powrotne wobec 102 w drugą stronę, z `MediaFiles`
   6 wobec 123. Rozcięcie tych cykli to przeniesienie kilku typów. Problem z granicami jest gdzie indziej:
   - `Parser.Model` jest wspólnym modelem całego łańcucha `Parser → DecisionEngine → Download → MediaFiles`;
   - folder `Parser` mieści dwie warstwy: czyste parsowanie tekstu i dopasowanie do bazy przez `Tv`.
3. **Wszystkie pętle wywołań w `Download` zamykają się w `DownloadMonitoringService`**, czyli w strefie ryzyka #1
   z mapy terytorium.
   - Monitor obsługuje `EpisodeGrabbedEvent`, `EpisodeImportedEvent` i `ManualInteractionRequiredEvent`
     (`DownloadMonitoringService.cs:17-19`).
   - Każde z tych zdarzeń po 5 s (Debouncer) przez kolejkę komend uruchamia `Refresh`, a ten znowu wywołuje
     `CompletedDownloadService` i `FailedDownloadService`.
   - Najmniejsza pętla ma 2 serwisy, pętla ponawiania pobrań ma 7.
4. **`Download` ↔ `MediaFiles` to jedyna para aktywnych obszarów bez kierunku.**
   - Ma 40 krawędzi typów w jedną stronę i 65 w drugą. NDepend flaguje obie strony (ND1400 ×4 i ×3).
   - Ma pętlę wywołań przez 5 serwisów: zakończone pobranie → import → `EpisodeImportedEvent` → monitor → kolejny import.
   - To statyczny odpowiednik sprzężenia zmian z mapy terytorium (9 wspólnych commitów, 21%).
5. **Dwa cykle są świeże albo przypadkowe.**
   - `Parser` ↔ `Parser.Model` dołożyła 2026-10-30 funkcja paczek wielosezonowych (`SeasonNumbersFormatter`).
   - Cykl `RTorrent` ↔ `rTorrent` to jeden plik z inną wielkością litery w `namespace`
     (`RTorrentDirectoryValidator.cs:7`).

## Tabela

Ścieżki plików są względem `src/NzbDrone.Core/`, chyba że podano inaczej.

| Obszar | Co znalazłeś | Dowód z NDepend | Dlaczego to ważne przy zmianie | Związek z `artifact-1-territory.md` | Co sprawdzić dalej |
|---|---|---|---|---|---|
| **Download** (`TrackedDownloads` ↔ `Download`) | Pętla wywołań przez 2 serwisy: `DownloadMonitoringService.Refresh` → `CompletedDownloadService.Check` albo `.Import` → import zablokowany → `ManualInteractionRequiredEvent` → `Handle` w monitorze → po 5 s znowu `Refresh`. | ND1400 ×19 (`TrackedDownloads` używa `Download`), po 24 krawędzie typów w każdą stronę. `Download/TrackedDownloads/DownloadMonitoringService.cs:132` `_completedDownloadService.Check`; `:82` → `Download/DownloadProcessingService.cs:63` `Import`; `Download/CompletedDownloadService.cs:114`/`:122`/`:134` (`Check`) i `:155` (`Import`) → `SetStateToImportBlocked` → `:363` `PublishEvent`; `DownloadMonitoringService.cs:178` `Handle(ManualInteractionRequiredEvent)` → `_refreshDebounce.Execute()` (Debouncer 5 s, `:56`) → `:61` `RefreshMonitoredDownloadsCommand` → `:162` `Execute` → `Refresh`. Graf metod: 8 kroków. | Pętlę zatrzymuje tylko flaga `HasNotifiedManualInteractionRequired` (`CompletedDownloadService.cs:352`) i Debouncer. Kto zmienia reguły blokowania importu, musi rozumieć oba pliki naraz. Testy jednego serwisu na mockach tej pętli nie zobaczą. | Strefa ryzyka #1 (`TrackedDownloads` + `Pending`). `CompletedDownloadService.cs`: 7 commitów, 2 autorów, jest na liście lektur. | Kiedy flaga jest zerowana i czy `TrackedDownload` odtworzony po odświeżeniu ją gubi. Czy jakiś test przechodzi przez monitor i serwis razem. |
| **Download** (ponawianie, `Download` ↔ `IndexerSearch`) | Pętla wywołań przez 7 serwisów: monitor → `ProcessMonitoredDownloadsCommand` → `DownloadProcessingService` → `FailedDownloadService.ProcessFailed` → `DownloadFailedEvent` → `RedownloadFailedDownloadService` → `EpisodeSearchCommand`/`SeasonSearchCommand` → `EpisodeSearchService` → `ProcessDownloadDecisions` → `DownloadService.DownloadReport` → `EpisodeGrabbedEvent` → monitor. | ND1400 ×2 (`Download` używa `IndexerSearch`). `DownloadMonitoringService.cs:82`; `Download/DownloadProcessingService.cs:68`; `Download/FailedDownloadService.cs:135` → `:142`; `Download/RedownloadFailedDownloadService.cs:14`, `:57`/`:72`/`:88`; `IndexerSearch/EpisodeSearchService.cs:115`; `Download/ProcessDownloadDecisions.cs:204`; `Download/DownloadService.cs:186`; `DownloadMonitoringService.cs:173`. Graf metod: 16 kroków. | To zamierzona pętla biznesowa: nieudane pobranie → nowe wyszukiwanie → nowe pobranie. Jest jednak rozpięta na 2 komendy i 3 zdarzenia, więc nigdzie nie widać jej warunku stopu w całości. Zmiana tego, kiedy pobranie jest „nieudane” albo kiedy szukać ponownie, może dać powtarzane pobrania albo brak ponowienia. | Dokładnie mechanizm ze strefy ryzyka #1 („blocklista, ponawianie pobrań”). Dotyczą go wszystkie 4 otwarte zgłoszenia `Download` i odrzucone PR-y z poprawkami. | Warunki stopu w `RedownloadFailedDownloadService` (auto-redownload, `skipRedownload`) i w blocklistcie. Czy jakiś test idzie przez całą pętlę. |
| **Download ↔ MediaFiles** | Pętla wywołań przez 5 serwisów: monitor → `ProcessMonitoredDownloadsCommand` → `DownloadProcessingService` → `CompletedDownloadService.Import` → `DownloadedEpisodesImportService.ProcessPath` → `ImportApprovedEpisodes.Import` → `EpisodeImportedEvent` → monitor. Na poziomie typów brak kierunku: 40 krawędzi `Download → MediaFiles`, 65 w drugą stronę. | ND1400 ×4 (`MediaFiles` używa `Download`) i ×3 w drugą stronę, więc NDepend też nie umie wskazać niższej warstwy. `Download/DownloadProcessingService.cs:63`; `Download/CompletedDownloadService.cs:163`; `MediaFiles/DownloadedEpisodesImportService.cs:210`; `MediaFiles/EpisodeImport/ImportApprovedEpisodes.cs:170`; `DownloadMonitoringService.cs:18`, `:183`. Graf metod: 12 kroków. | Każda strona zna drugą. Zmiana kontraktu, np. tego, co niesie `EpisodeImportedEvent` albo `DownloadClientItem`, wymaga zmian po obu stronach. Jednej strony nie da się przetestować bez drugiej. | Para `Core/Download` + `Core/MediaFiles`: 9 wspólnych commitów (21%). Lektura #3 „styk pobranie → import”. Paczki wielosezonowe przechodzą przez oba obszary. | Rozbić 65 krawędzi `MediaFiles → Download` według typów (czy to głównie `DownloadClientItem` i `TrackedDownload`) i ustalić docelowy kierunek. |
| **Download** (model ↔ klienci) | Pętla typów: 4 typy w 3 plikach. `IDownloadClient` → `DownloadClientItem` → `DownloadClientItemClientInfo` → `DownloadClientBase<TSettings>` → `IDownloadClient`. | Silnie spójna składowa w grafie typów (`cycles.py types`). `Download/IDownloadClient.cs:13-15`; `Download/DownloadClientItem.cs:12`; `DownloadClientItem.cs:42`: statyczna fabryka `FromDownloadClient<TSettings>(DownloadClientBase<TSettings> …)`, istnieje od 2020 (`770b89c2b3`); `Download/DownloadClientBase.cs:21`. | `DownloadClientItem` to model danych zwracany przez każdego klienta. Używają go `LocalEpisode`, `TrackedDownload`, zdarzenia importu i historia. Przez jedną metodę zależy od klasy bazowej klientów, więc zmiana w `DownloadClientBase` dotyka modelu połowy łańcucha. | Połowa poprawek w `Download` to integracje z klientami (zewnętrzne API). | Czy `FromDownloadClient` da się przenieść do `DownloadClientBase`. To jedna metoda, a odwraca kierunek zależności. |
| **Download** (`Download.Clients.*`) | 5 cykli ND1401 wewnątrz folderów klientów. Po 3 przestrzenie nazw: `DownloadStation`, `NzbVortex`, `Sabnzbd`. Po 2: `FreeboxDownload`, `RTorrent`/`rTorrent`. Do tego 18 par typów `XSettings` ↔ `XSettingsValidator` i `UTorrentTorrent` ↔ jego `JsonConverter`. | ND1401 ×5; ND1400 ×21 (`DownloadStation` → `DownloadStation.Proxies`). `Download/Clients/rTorrent/RTorrentDirectoryValidator.cs:7` ma `namespace …Clients.rTorrent`, pozostałe 6 plików w tym folderze ma `…Clients.RTorrent`. Pary walidatorów: statyczne pole `Validator` w ustawieniach, np. `QBittorrentSettings.cs:30`. | Cykle zostają w obrębie jednego klienta (pary walidatorów nawet w jednym pliku), więc zmiana w nim się nie rozlewa. Wyjątek to `rTorrent`: przez literówkę istnieją dwie przestrzenie nazw różniące się wielkością litery i łatwo dopisać kod do złej. | Integracje z klientami to połowa poprawek `Download`. Te cykle są lokalne, więc nie zwiększają zasięgu tych poprawek. | Poprawić `namespace` w `RTorrentDirectoryValidator.cs` (1 linia plus `using` u użytkowników). Reszta to niski priorytet. |
| **MediaFiles** (wewnątrz: skan ↔ import) | 9 z 12 przestrzeni nazw `MediaFiles` tworzy jedną pętlę. Najmniejsza pętla wywołań ma 2 serwisy: `DiskScanService` → `ImportApprovedEpisodes.Import` → `RescanSeriesCommand` → `DiskScanService.Execute` → znowu `Import`. | ND1400: `EpisodeImport` → `MediaFiles` ×10, `MediaInfo` → `MediaFiles` ×8, `Events` → `MediaFiles` ×6, `Commands` → `EpisodeImport` ×3. `MediaFiles/DiskScanService.cs:143`; `MediaFiles/EpisodeImport/ImportApprovedEpisodes.cs:184` `Push(new RescanSeriesCommand(...))`; `DiskScanService.cs:33`, `:301`. Graf metod: 4 kroki. | Pętla zamyka się tylko w gałęzi `catch (DestinationAlreadyExistsException)` (`ImportApprovedEpisodes.cs:179-185`), czyli w obsłudze błędu, której zwykle nikt nie testuje. Zmiana tej obsługi albo zachowania skanu może dać powtarzane skany serialu. | `MediaFiles`: 43 commity. Trójka `DecisionEngine` + `MediaFiles` + `Parser`. `ImportApprovedEpisodes.cs`: 4 commity. | Czy import wywołany ze skanu (`newDownload: false`) może drugi raz rzucić ten sam wyjątek dla tego samego pliku. Czy jest na to test. |
| **MediaFiles ↔ Tv** | Pętla typów: 2 typy, `Tv.Episode` ↔ `MediaFiles.EpisodeFile` wzajemnie nawigują po sobie (ORM). Pętla wywołań przez 6 serwisów: `DiskScanService.Scan` → `SeriesScannedEvent` → `SeriesScannedHandler` → `EpisodeMonitoredService.SetEpisodeMonitoredStatus` → `SeriesService.UpdateSeries` → `SeriesEditedEvent` → `SeriesEditedService` → `RefreshSeriesCommand` → `RefreshSeriesService.RescanSeries` → `DiskScanService.Scan`. | ND1400 ×5 w każdą stronę, NDepend flaguje obie. Typy: `Tv/Episode.cs:44` `LazyLoaded<EpisodeFile>`; `MediaFiles/EpisodeFile.cs:28` `LazyLoaded<List<Episode>>`. Wywołania (graf metod: 11 kroków): `MediaFiles/DiskScanService.cs:199` `new SeriesScannedEvent`; `Tv/SeriesScannedHandler.cs:36` (tylko gdy `AddOptions != null`); `Tv/EpisodeMonitoredService.cs:32` `UpdateSeries`; `Tv/SeriesService.cs:260` `new SeriesEditedEvent`; `Tv/SeriesEditedService.cs:17-24`; `Tv/RefreshSeriesService.cs:218` → `:200` `_diskScanService.Scan`. | Relację odcinek ↔ plik trzeba zmieniać w obu modelach i w mapowaniu naraz. Pętla wywołań ma dwa hamulce. `SeriesEditedService` odświeża tylko przy zmianie typu serialu, języka albo typu sezonów, a ustawienie monitorowania ich nie zmienia. `SeriesScannedHandler` zeruje `AddOptions` (`:70`), więc kolejny skan idzie drugą gałęzią. Kto rozszerzy warunek w `SeriesEditedService` (np. o monitorowanie), może zamknąć pętlę skan → odświeżenie → skan. | `Tv` nie jest w TOP 10, ale to 6. obszar backendu (23 commity). `SeriesService.cs`: 8 commitów, `RefreshSeriesService.cs`: 6. `Episode.cs`/`EpisodeFile.cs`: 0. Paczki wielosezonowe (jeden plik na wiele odcinków) prawdopodobnie opierają się na relacji odcinek ↔ plik. | Czy jakiś test dodaje serial z opcjami monitorowania i przechodzi przez pierwszy skan. Przy zmianie liczności (plik ↔ wiele sezonów) zacząć od `Episode.cs`, `EpisodeFile.cs` i `Datastore/TableMapping.cs`. |
| **Parser** (`Parser.Model` ↔ `Download`, `MediaFiles`, `Indexers`, `History`, `CustomFormats`, `Blocklisting`) | Pętla tylko na poziomie folderów. Wracają przez pola modeli, które niosą dane przez łańcuch: `LocalEpisode`, `RemoteEpisode`, `ReleaseInfo`. Najmniejsza pętla: `Download` → `Parser.Model` (102 krawędzie, 50 typów) i jedno pole `LocalEpisode.DownloadItem` → `DownloadClientItem`. | ND1400: `Parser` używa `Indexers` ×4, `History` ×4, `Download` ×2, `CustomFormats`, `Blocklisting`, `MediaFiles` po ×1. `Parser/Model/LocalEpisode.cs:21` `DownloadClientItem`, `:25` `DeletedEpisodeFile`, `:30` `MediaInfoModel`, `:37` `CustomFormat`; `Parser/Model/RemoteEpisode.cs:23` `TorrentSeedConfiguration`; `Parser/Model/ReleaseInfo.cs:28` `DownloadProtocol`, `:47` `PendingReleaseReason` (od 2023). Pętli typów ani wywołań brak (`cycles.py pairs`, `method-loops.py`). | `Parser.Model` nie jest wynikiem parsera, tylko wspólnym modelem całego łańcucha. Pole dodane na potrzeby pobierania czy importu ląduje w folderze parsera i trafia do ponad 100 typów, które go używają. Logiki parsera to nie blokuje, ale zmiana parsera i zmiana kontraktu łańcucha dzieją się w tym samym miejscu. | Łańcuch `Parser → DecisionEngine → Download → MediaFiles` i trójka `DecisionEngine` + `MediaFiles` + `Parser` (5 wspólnych commitów). `LocalEpisode.cs` i `RemoteEpisode.cs`: po 2 commity. | Które z tych 5 commitów zmieniały `Parser/Model/*`. To rozstrzygnie, czy model jest kanałem tego sprzężenia. |
| **Parser** (rdzeń → pomocniki z `MediaFiles` i `Organizer`) | Pętla tylko na poziomie folderów. Najczęściej zmieniany plik backendu używa statycznych pomocników z innych obszarów: `MediaFiles.FileExtensions`, `MediaFileExtensions` i `Organizer.FileNameBuilder.Iso639BTMap`. | ND1400: `Parser` → `Organizer` ×2. Na poziomie dokładnych przestrzeni nazw `MediaFiles` → `Parser` ×8 i odwrotnie ×1, więc który kierunek jest „zły”, zależy od ziarnistości. `Parser/Parser.cs:685`/`:734`/`:742` `FileExtensions.RemoveFileExtension`; `Parser/QualityParser.cs:86`/`:439` `MediaFileExtensions.GetQualityForExtension`; `Parser/IsoLanguages.cs:105` `FileNameBuilder.Iso639BTMap`. | Wynik parsowania zależy od listy rozszerzeń i mapy języków utrzymywanych poza `Parser/`. Zmiana w `MediaFiles` albo w `FileNameBuilder` zmienia wynik parsera bez dotykania jego folderu, a `ParserTests` mogą wtedy padać „bez powodu”. Naprawa jest tania, bo to liście. | `Parser.cs` to plik #3 w repo (23 commity, 8 autorów). `Parser` ma 42% poprawek. `IsoLanguages.cs` zmieniała ostatnio poprawka „dotless i” (`d3eee35422`). `FileNameBuilder.cs` jest w TOP długu NDepend. | Czy `ParserTests` uruchamiają się przy zmianach w `MediaFiles/FileExtensions.cs` i `Organizer/FileNameBuilder.cs`. Przenieść oba pomocniki tam, skąd mogą z nich korzystać obie strony, np. do `Parser` albo `Common`. |
| **Parser ↔ Tv** | Pętla tylko na poziomie folderów. `Tv` używa statycznego `Parser.Parser` (4 typy), a `ParsingService` dostaje przez DI `ISeriesService` i `IEpisodeService` (16 krawędzi). Pętli wywołań brak, bo parser tylko czyta seriale. | ND1400 ×8 (`Tv` używa `Parser`). `Tv/SeriesService.cs:121`, `Tv/EpisodeService.cs:121`, `Tv/SeriesTitleNormalizer.cs:12` → `Parser.Parser`; `Parser/ParsingService.cs:29` `_seriesService`, `:69`/`:76`/`:79` `FindAllByTitle`/`FindByTvdbId`. | W folderze `Parser` są dwie warstwy: czyste parsowanie tekstu (`Parser.cs`, `QualityParser.cs`) i dopasowanie do bazy (`ParsingService` pyta `Tv`). Zmiana dopasowania tytułu do serialu trafia naraz do parsera i do `Tv`, a testy parsera muszą mockować serwisy bazy. | `ParsingService.cs`: 9 commitów, 4 autorów. `Tv/SeriesService.cs`: 8 commitów. Z `ParsingService` korzysta `TrackedDownloadService` ze strefy ryzyka #1 (`TrackedDownloadService.cs:136`/`:163`). | Ile testów w `ParserTests` idzie przez `ParsingService` (z mockami `Tv`), a ile przez statyczny `Parser`. |
| **Parser** (`Parser` ↔ `Parser.Model`, nowy) | Pętla tylko na poziomie folderów, wewnątrz obszaru. Model używa dwóch typów z `Parser`: `SeasonNumbersFormatter` i `InvalidSeasonException`. | ND1400 ×4 (`Parser.Model` używa `Parser`), 16 krawędzi w jedną stronę, 2 z powrotem. `Parser/Model/ParsedEpisodeInfo.cs:128` `SeasonNumbersFormatter.Format`, dodane 2026-10-30 w `9ad65e1e6b` „Display every season of multi-season packs”. `Parser/Model/LocalEpisode.cs:57`/`:62` `throw new InvalidSeasonException`, istnieje od 2017 (`e8c5e417b6`). | Mała rzecz, ale świeża: funkcja paczek wielosezonowych dołożyła ten cykl miesiąc temu. Bez bramki na nowe cykle kolejne zmiany w tym obszarze będą je dokładać po cichu. | Paczki wielosezonowe to strefa ryzyka z mapy (IX–XI 2026, zgłoszenia #9354, #9364). `ParsedEpisodeInfo.cs`: 6 commitów. | Przenieść `SeasonNumbersFormatter` do `Parser.Model`. Rozważyć bramkę jakości NDepend „nowe naruszenia ND1400 od bazy”. |

Cztery wiersze `Parser` też są tylko pętlami folderów. Zostały, bo ich krawędzie powrotne pokazują problem z granicą
obszaru: wspólny model łańcucha, dwie warstwy w jednym folderze, pomocniki spoza obszaru i świeży cykl.

**Pominięte, bo to tylko pętle folderów z cienką krawędzią powrotną, bez pętli wywołań i bez problemu z granicą:**
- `Download` ↔ `Datastore` (`TableMapping` mapuje wszystkie encje), `Validation`, `RemotePathMappings`, `Queue`,
  `Jobs`, `Tags`, `History`, `Indexers`, `Blocklisting`, `DecisionEngine`;
- `MediaFiles` ↔ `Extras`, `Organizer`, `CustomFormats`, `Configuration`, `Datastore`, `History`, `DecisionEngine`;
- `Parser` ↔ `DataAugmentation`, `Datastore`.

Pełne liczby krawędzi dla każdej pary daje `cycles.py overview` i `cycles.py pairs`.

## Pętle wywołań: graf klas a graf metod

Pierwsza wersja szukała pętli wywołań na grafie klas (klasa wstrzykuje interfejs → implementacje → zdarzenia, które
klasa publikuje). Dawała kandydatów, a nie pewniki: klasa, która ma `ISeriesService`, „mogła” wywołać `AddSeries`,
nawet jeśli tylko czyta seriale. Kandydatów sprawdzałem ręcznie, metoda po metodzie. Teraz robi to
`method-loops.py` na grafie metod z NDepend. Dla `Download`, `MediaFiles`, `Parser` i `Tv` przy limicie 24 kroków
znajduje dokładnie pętle z tabeli, a każdą sprawdziłem jeszcze w kodzie, łącznie z warunkami.

| Para (jak w `cycles.py`) | Graf metod (`--max 24`) | Ręczna weryfikacja grafu klas |
|---|---|---|
| `Download` ↔ `Download.TrackedDownloads` | 8 kroków (wiersz 1) | potwierdzona |
| `Download` ↔ `IndexerSearch` | 16 kroków: ponawianie (wiersz 2) | potwierdzona |
| `Download` ↔ `MediaFiles` | 12 kroków (wiersz 3) | potwierdzona. Graf klas pokazywał skrót przez `CompletedDownloadService.Check`, a import idzie przez `DownloadProcessingService` |
| `MediaFiles` ↔ `MediaFiles.EpisodeImport` | 4 kroki, tylko w gałęzi wyjątku (wiersz 6) | potwierdzona |
| `MediaFiles` ↔ `Tv` | 11 kroków przez `SeriesScannedHandler` i `SeriesEditedService` (wiersz 7) | graf klas wskazywał inną trasę (`MediaFileDeletionService` → `DeleteSeries`), odrzuconą: serwis woła tylko `GetSeries` (`MediaFileDeletionService.cs:108`) |
| `Parser` ↔ `Tv`, `Download` ↔ `Parser`, `MediaFiles` ↔ `Parser` | brak | odrzucone. Każda szła przez `ParsingService` → `SeriesService.AddSeries`/`DeleteSeries`, a `ParsingService` tylko czyta seriale (`FindAllByTitle`, `FindByTvdbId`) |
| `MediaFiles` ↔ `MediaFiles.Events` | brak | odrzucona: `MediaFileDeletionService.Handle(EpisodeFileDeletedEvent)` (`:216`) sprząta puste foldery i nie woła `MediaFileService` |
| `Download` ↔ `Jobs` | brak | odrzucona: `TaskManager` czyta ustawienia, ale ich nie zapisuje (nie woła `SaveConfigDictionary`) |
| `Download` ↔ `Download.Pending`, `MediaFiles` ↔ `Extras`, `MediaFiles.MediaInfo`, `EpisodeImport.Aggregation`, `Organizer`; `Tv` ↔ `MetadataSource`, `IndexerSearch`, `Profiles`, `Tv.Events` | brak | długie albo przez `SeriesService`; ręcznie nie sprawdzane, graf metod ich nie potwierdza |

## Uzupełnienie: `Core/Tv` i `Common/Http`

Oba obszary wybrałem po pierwszej części, z aktywności (`hotspots.py`) i grafu NDepend:
- **`Core/Tv`** (seriale i odcinki) to 6. obszar backendu: 23 commity, 8 autorów, 21% poprawek. Najwięcej obszarów
  od niego zależy (31), a aktywne obszary mają do niego 142 krawędzie typów. Przez jego `SeriesService` szły
  wszystkie odrzucone pętle z `Parser`.
- **`Common/Http`**: 15 commitów, 5 autorów, 26% poprawek, 3 commity wspólne z `Download` (integracje klientów).
  Należy do jedynego cyklu ND1401 w `Sonarr.Common` (15 przestrzeni nazw).

Odrzucone kandydatury i powód: `Core/DecisionEngine` (pary z aktywnymi obszarami już są w tabeli, 0 pętli typów
i wywołań), `Core/Datastore` (23 z 34 commitów to same migracje), API `Sonarr.Api.V3`/`V5` (osobne assembly, cykl
z `Core` niemożliwy, ND1401 nic w nich nie widzi), `Core/Notifications` (aktywne obszary nie mają do niego żadnej
krawędzi), `Sonarr.Http/Authentication` (poza cyklami ND1401). Hipoteza, że `Datastore/TableMapping` skleja wielki
cykl `Sonarr.Core`, odpada: bez `TableMapping` składowa ma 45 obszarów zamiast 46, a bez żadnych krawędzi wychodzących
z `Datastore` 43.

### Obserwacje

1. **`Tv` ma jedną nową pętlę wywołań (z `MediaFiles`, wiersz 7 tabeli) i jedną nową pętlę typów.** Pętla typów to
   `Series` → `QualityProfile` → `CustomFormat` → specyfikacja formatu → `CustomFormatInput` → `Series`.
   Pozostałe 9 par `Tv` z innymi obszarami to pętle folderów bez pętli wywołań, więc są na liście pominiętych pod
   tabelą. Ryzyko zmiany w `Tv` bierze się z liczby zależnych obszarów (31), a nie z pętli: zmiana kontraktu
   `SeriesService` rozchodzi się na zewnątrz, ale nic jej nie zawraca. Lepszą miarą niż cykle będzie policzenie
   w grafie metod, z ilu obszarów wołana jest każda metoda `ISeriesService` (materiał na krok o granicach warstw).
2. **Cykl ND1401 w `Sonarr.Common` nie ma jednego węzła.** 11 z 23 obszarów `Common` tworzy jedną składową. Po
   usunięciu krawędzi wychodzących z dowolnego jednego obszaru zostaje w niej co najmniej 8 obszarów. To gęsta sieć
   drobnych odwołań w bibliotece narzędziowej, głównie z `Extensions` (`PathExtensions` sięga do `Disk`,
   `EnsureThat` i `EnvironmentInfo`). Przez `Common/Http` nie przechodzi żadna pętla wywołań, a jego krawędzie do
   tej składowej są cienkie (lista pominiętych pod tabelą). Jeśli kiedyś to rozplątywać, to od podziału
   `PathExtensions` na część tekstową i część zależną od `Disk`/`EnvironmentInfo`. Całość to refaktor o niskim zysku.
3. **`Common/Http` w środku jest zdrowy.** Cykl `Http` ↔ `Http.Dispatchers` ↔ `Http.Proxy` i pętla typów
   `HttpRequestBuilder` ↔ `HttpRequestBuilderFactory` to naturalne pary klient ↔ dyspozytor i builder ↔ fabryka,
   które leżą w jednej przestrzeni nazw. Dla cykli to niski priorytet, dlatego `Common/Http` nie ma wiersza
   w tabeli. Najczęściej zmieniany plik obszaru, `ManagedHttpDispatcher.cs` (5 commitów), jest kandydatem do kroku
   o testowalności, razem z Happy Eyeballs i `NzbDrone.Common.Test/Http/HttpClientFixture.cs`.

### Tabela uzupełnienia

Ścieżki plików są względem `src/NzbDrone.Core/`, a dla `Common` względem `src/NzbDrone.Common/`.

| Obszar | Co znalazłeś | Dowód z NDepend | Dlaczego to ważne przy zmianie | Związek z `artifact-1-territory.md` | Co sprawdzić dalej |
|---|---|---|---|---|---|
| **Tv** (`Series` ↔ `Profiles` ↔ `CustomFormats`) | Pętla typów: 6 typów w 6 plikach. `Series.QualityProfile` → `QualityProfile.FormatItems` → `ProfileFormatItem.Format` → `CustomFormat.Specifications` → `ICustomFormatSpecification.IsSatisfiedBy(CustomFormatInput)` → `CustomFormatInput.Series`. | `cycles.py types --areas Core/Tv`. `Tv/Series.cs:61` `LazyLoaded<QualityProfile>`; `Profiles/Qualities/QualityProfile.cs:22` `List<ProfileFormatItem>`; `Profiles/ProfileFormatItem.cs:8` `CustomFormat Format`; `CustomFormats/CustomFormat.cs:24` `List<ICustomFormatSpecification>`; `CustomFormats/Specifications/ICustomFormatSpecification.cs:17`; `CustomFormats/CustomFormatInput.cs:11` `Series Series`. | Model serialu, profil jakości i formaty własne wskazują na siebie w kółko. Pętlę zamyka `CustomFormatInput.Series`: wejście specyfikacji formatu niesie cały serial zamiast potrzebnych pól. Zmiana `Series` dotyka więc kontraktu wszystkich specyfikacji formatów, a zmiana tego kontraktu dotyka modelu serialu. | Po stronie frontendu `Settings/Profiles` jest #10 w TOP (39 commitów). Backendowe pliki pętli są stabilne: `QualityProfile.cs`, `CustomFormat.cs`, `CustomFormatInput.cs` po 0 commitów, `Series.cs` 3. Ryzyko dotyczy przyszłych zmian. | Których pól `Series` używają specyfikacje przez `CustomFormatInput.Series`. Jeśli kilku, zastąpić je wąskim modelem. |

**Pominięte z tego samego powodu co w pierwszej części** (pętle tylko folderów, krawędź powrotna 1–6 krawędzi typów,
bez pętli wywołań do 24 kroków, `cycles.py pairs` i `method-loops.py` z `--areas`):
- `Tv` ↔ `AutoTagging`, `Datastore` (`TableMapping`), `IndexerSearch`, `MediaCover`, `MetadataSource`, `Organizer`,
  `Profiles`, `RootFolders`, `Validation`, a wewnątrz `Tv` ↔ `Tv.Events`. Krawędzie powrotne to pojedyncze serwisy,
  które wstrzykują serwis z drugiej strony albo pchają komendę wyszukiwania, np. `Tv/SeriesService.cs:54`
  `IAutoTaggingService`, `Tv/SeriesScannedHandler.cs:36` → komendy `IndexerSearch`,
  `Profiles/Qualities/QualityProfileService.cs:35` `ISeriesService`. Graf klas wskazywał przez nie 5 pętli, graf
  metod żadnej nie potwierdza (tabela w sekcji „Pętle wywołań: graf klas a graf metod”);
- `Common/Http` ↔ `Extensions` (`Extensions/ExceptionExtensions.cs:31` `WithData` → `HttpRequest`/`HttpResponse`,
  4 krawędzie) i `Serializer` (`HttpUriConverter`, `STJHttpUriConverter` → `HttpUri`, 2 krawędzie), a wewnątrz `Http`
  ↔ `Http.Dispatchers` (`Http/HttpClient.cs:50` `IHttpDispatcher`, 1 krawędź) ↔ `Http.Proxy`. Pętla typów
  `HttpRequestBuilder` ↔ `HttpRequestBuilderFactory` (`Http/HttpRequestBuilder.cs:145` `CreateFactory`) to builder
  i jego fabryka w jednej przestrzeni nazw, tak jak pary `XSettings` ↔ `XSettingsValidator` w `Download.Clients`.
  Szerszy cykl ND1401 w `Common` opisuje obserwacja 2.

## Niewiadome i ograniczenia

- **DI:** graf metod zakłada, że wywołanie metody interfejsu może trafić do każdej jej implementacji, bo rejestracja
  w kontenerze (DryIoc) jest w Sonarze automatyczna. Konfiguracji kontenera nie sprawdzałem.
- **Rozsyłanie zdarzeń i komend** jest modelowane, a nie śledzone. Handler dopasowuję po prostej nazwie typu
  wiadomości (`Handle(XxxEvent)`), więc dwa typy o tej samej nazwie w różnych przestrzeniach nazw by się skleiły.
  Zdarzenia generyczne (`ModelEvent<T>`, `ProviderUpdatedEvent<T>`, `ProviderDeletedEvent<T>`) są pominięte, tak samo
  jak bazowe `Command`/`Event`. Monitor obsługuje na przykład `ProviderUpdatedEvent<IDownloadClient>`, więc pętle
  przez takie zdarzenia są niewidoczne.
- **Delegaty:** śledzony jest tylko `Debouncer` (wywołanie `Execute` → metoda przekazana w konstruktorze). Inne
  delegaty, `Task.Run`, timery i wywołania przez refleksję są niewidoczne.
- **Limit długości:** `method-loops.py --max 24` nie szuka pętli dłuższych niż 24 kroki.
- **Częstość w działaniu:** nie mierzyłem, czy pętle faktycznie się powtarzają. Tabele pokazują, że kod na to
  pozwala, i warunki, które je zamykają.
- **Kierunek „zły” w ND1400** zależy od ziarnistości. NDepend liczy poziomy dla dokładnych przestrzeni nazw, a tabele
  agregują je do obszarów z mapy. Dlatego `Parser` ↔ `MediaFiles` ma w NDepend inny „zły” kierunek (×8) niż cienka
  strona na poziomie obszarów (6 krawędzi `Parser → MediaFiles`).
- **Krawędzie „tylko sygnatura / argument generyczny”** (puste `via`) to typy widziane w sygnaturach lub argumentach
  generycznych bez użycia w treści metody, np. `LazyLoaded<EpisodeFile>`.
- **Aktywność plików** pochodzi z prostego `git log` dla plików z tabel, a nie z `hotspots.json`. Dla plików
  `src/*.cs` filtry są te same (boty nie zmieniają kodu C#), ale masowe zmiany mechaniczne nie są tu odfiltrowane.
  Dzisiejszy `hotspots.py` ma 747 commitów zamiast 742 z mapy, bo doszły lokalne commity w `context/`. Żaden nie
  dotyka `src/`.
