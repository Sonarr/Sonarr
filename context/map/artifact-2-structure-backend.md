# Artefakt 2: Struktura backendu (graf zależności)

Podsumowanie sesji szerokiego skanu struktury `src/` (C#) za pomocą NDepend i NDepend.API. Część artefaktu 2
(wejście: [`artifact-2-structure.md`](artifact-2-structure.md)). Szczegóły, tabele i metodyka są w dokumentach z
[`WideScan/Structure/Backend/`](WideScan/Structure/Backend/README.md), a skrypty w
[`Scripts/Structure/Backend/`](Scripts/Structure/Backend/README.md). Aktywność plików i obszarów pochodzi z
[`artifact-1-territory.md`](artifact-1-territory.md). Część frontendowa:
[`artifact-2-structure-frontend.md`](artifact-2-structure-frontend.md).

- **Data:** 2026-11-28 (analiza NDepend) → 2026-11-30
- **Zakres:** `src/`, czyli assembly aplikacji z `_output/net10.0`, bez projektów testowych. Pliki testów czyta osobno
  skrypt testowalności.
- **Źródła:**
  - NDepend 2027.1, analiza `ndepend/NDependOut/NDependAnalysisResult_Sonarr_2026Nov28_22h38m26.ndar` z buildu w WSL
    z commita `6043407`. `git diff 6043407 HEAD -- src` jest pusty (sprawdzone 2026-11-30 na `e2edfac8da`), więc
    wynik odpowiada HEAD;
  - graf typ → typ i metoda → metoda wyeksportowany przez NDepend.API (`export-graph.sh`), każda krawędź z dowodem
    (pole albo metoda, plik, linia), oraz reguły ND1400, ND1401, ND1403, ND1404, ND1407 z `IssueCheck.json`;
  - aktywność: `Scripts/Terytorium/hotspots.py --since 2025-11-28`, czyli te same filtry co w mapie terytorium;
  - testy: 635 plików `.cs` z 13 projektów testowych i konfiguracja CI (`build_v5.yml`, `scripts/test.sh`);
  - ręczny odczyt każdej pętli, warunku stopu i miejsca wskazanego przez skrypty (numery linii w dokumentach).

## Zakres danych

| Miara | Wartość |
|---|---|
| Typy | 3232 typy aplikacji, z tego 2365 w `Sonarr.Core` |
| Krawędzie | 16 858 typ → typ, 38 826 typ aplikacji → typ zewnętrzny (System.IO, System.Net.Http, Dapper, ASP.NET Core…) |
| Metody | 11 396 metod z konstruktorami. Krawędzie: wywołanie, interfejs → implementacje (DI), `new XxxEvent`/`XxxCommand` → `Handle`/`Execute`, Debouncer → przekazana metoda |
| Cykle assembly | 0 (nie pozwala na nie kompilator) |
| Reguły NDepend | ND1401: 1 cykl 90 przestrzeni nazw w `Sonarr.Core`, 1 cykl 15 przestrzeni w `Sonarr.Common`, 5 cykli w folderach klientów pobierania. ND1400: 203 naruszenia dotykające `Download`, `MediaFiles` lub `Parser`. ND1403/ND1404 i ND1407: 0 |
| Badane obszary | 3 aktywne z artefaktu 1: `Core/Parser` (45), `Core/Download` (44), `Core/MediaFiles` (43). Do tego 2 wybrane z aktywności i grafu: `Core/Tv` (23) i `Common/Http` (15). W analizie testowalności 482 klasy |
| Testy | 13 projektów, 521 fixture'ów (NUnit + Moq + AutoMoqer), subject dopasowany w 414 z 426. W badanych obszarach 117 fixture'ów i 1437 atrybutów `[Test]`/`[TestCase]` |
| Reguły granic | 13 własnych reguł w `layers.py` (model warstw wywnioskowany z grafu, projekt go nie dokumentuje) |

- **Jednostka obszaru:** jeden poziom pod projektem (`NzbDrone.Core.Download.Pending` → `Core/Download`), tak jak w
  mapie terytorium.
- **Poziomy pętli:** folder (przestrzenie nazw zależą od siebie przez różne typy), typ (typy wskazują na siebie
  w kółko) i wywołanie (wywołanie przez DI, zdarzenie albo komendę wraca do metody, od której wyszło). Pętla wywołań
  to odpowiednik cyklu runtime z frontendu, a pętla folderów odpowiednik cyklu „tylko z typów”.
- **Zasada:** graf liczony jest na pełnym `src/`, a filtrowany jest dopiero wynik.

## Najważniejsze wnioski

1. **Ogólny obraz z NDepend nic nie mówi, dopiero zejście do metod coś pokazuje.**
   - ND1401 widzi w `Sonarr.Core` jeden cykl 90 przestrzeni nazw, a na poziomie obszarów 46 obszarów tworzy jedną
     silnie spójną składową. Wszystkie aktywne obszary są w środku.
   - Na poziomie typów i wywołań zostaje 5 pętli wywołań i 3 pętle typów (bez lokalnych par w rodzaju
     `XSettings` ↔ `XSettingsValidator`).
   - Pierwsza wersja szukała pętli na grafie klas i dawała fałszywych kandydatów. Graf metod odrzucił m.in. wszystkie
     pętle `Parser` przez `ParsingService`, bo ten tylko czyta seriale.
2. **Wszystkie pętle wywołań w `Download` zamykają się w `DownloadMonitoringService`**, czyli w strefie ryzyka #1
   z mapy terytorium.
   - Najmniejsza ma 2 serwisy (import zablokowany → `ManualInteractionRequiredEvent` → Debouncer 5 s → `Refresh`),
     pętla ponawiania pobrań ma 7 serwisów, 2 komendy i 3 zdarzenia.
   - Warunki stopu są rozproszone: flaga `HasNotifiedManualInteractionRequired` (`CompletedDownloadService.cs:352`),
     Debouncer z `Pause`/`Resume`, bramka `ImportPending` (`DownloadProcessingService.cs:62`) i `AutoRedownloadFailed`
     (`RedownloadFailedDownloadService.cs:41`). Nigdzie nie widać ich w całości.
   - Monitor i `DownloadProcessingService` nie mają testu. Na grafie T1 razem w teście wykonują się 2 z 22 kroków
     pętli, a żaden z 10 kroków przez magistralę zdarzeń i komend.
3. **`Download` ↔ `MediaFiles` to jedyna para aktywnych obszarów bez kierunku.** 40 krawędzi typów w jedną stronę,
   65 w drugą, NDepend flaguje obie. Do tego pętla wywołań przez 5 serwisów: zakończone pobranie → import →
   `EpisodeImportedEvent` → monitor. To statyczny odpowiednik sprzężenia zmian z artefaktu 1 (9 wspólnych commitów, 21%).
4. **`Parser` nie ma żadnej pętli typów ani wywołań, ale ma problem z granicami.**
   - `Parser.Model` nie jest wynikiem parsera, tylko wspólnym modelem łańcucha `Parser → DecisionEngine → Download →
     MediaFiles`: używa go 19 obszarów (544 krawędzie).
   - W folderze są dwie warstwy: czyste parsowanie tekstu (10 z 17 typów bez bazy i serwisów) i dopasowanie do bazy
     (`ParsingService` → `Tv`).
   - Wynik parsowania zależy od pomocników spoza folderu (`MediaFiles.FileExtensions`, `Organizer.FileNameBuilder`).
   - Statyczny parser wykonuje się naprawdę w testach innych obszarów (używa go 11 klas) i w migracjach bazy.
5. **Twarde granice trzymają się.** Assembly: 0 naruszeń, 0 krawędzi między `Api.V3` i `Api.V5`. Core nie używa
   stosu HTTP .NET ani konkretnego `HttpClient`, tylko fasady `IHttpClient` (21 obszarów). Rdzeń `Download` nie zna
   żadnego konkretnego klienta pobierania. Do `Tv` wchodzi się przez interfejsy serwisów (102 krawędzie z 18 obszarów,
   0 do klas serwisów, 3 do repozytoriów).
6. **Największa niespodzianka: kontrakt błędów `IHttpClient` jest niejawny.**
   - 18 typów `Download` łapie wyjątki transportowe .NET, które przechodzą przez fasadę. Dyspozytor tłumaczy na
     `WebException` tylko błąd odczytu i timeout (`ManagedHttpDispatcher.cs:124`, `:135`), a `HttpRequestException`
     z `SendAsync` przepuszcza.
   - 15 typów łapie tylko `WebException`, więc to, czy brak połączenia oznaczy klienta jako niedostępnego, zależy od
     klienta.
   - Dyspozytor (5 commitów) i 38 plików klientów (19 commitów) mają 0 wspólnych commitów. Tak to już raz zadziałało:
     `4c0fe62dda` „Use modern HttpClient” (2021), potem `f946d78153` „Fixed: Exception when request to SABnzbd times
     out” (2023).
   - Test tego kontraktu jest dziś niemożliwy bez sieci: dyspozytor nie ma szwu na `HttpMessageHandler`, a 19 z 20
     klas proxy klientów nie ma testu adaptera.
7. **Migracje bazy wołają żywy kod domeny.** 7 migracji używa `Parser.Parser`, `LanguageParser`,
   `VideoFileInfoReader`, `FileExtensions` albo `SeriesTitleNormalizer`. Migrację `163_mediainfo_to_ffmpeg.cs` w oknie
   poprawiano 2 razy przez zmiany w domenie. Testy mają 3 z 7. Zmiana parsera (42% poprawek) zmienia więc po cichu
   wynik starych migracji dla kogoś, kto aktualizuje starą bazę.
8. **Część zależności jest poza grafem.** 20 housekeeperów wykonuje SQL zapisany w stringach na tabelach innych
   obszarów, w tym na `PendingReleases` ze strefy ryzyka #1. NDepend widzi to tylko jako „używa Dappera”. Wbudowane
   ND1403/ND1404 mają 0 wyników, bo szukają assembly `System.Data`, a ADO.NET w .NET 10 leży w `System.Data.Common`
   (523 krawędzie). Reguły są ślepe, a nie spełnione.
9. **Backend ma testy, więc pytanie brzmi „gdzie brakuje ich względem ryzyka”.**
   - **tanie i dobrze pokryte:** `Core/Parser` (statyczne klasy, `ParserTests/` 1788 atrybutów);
   - **średnie:** `Core/MediaFiles` (86% serwisów z fixture'em) i `Core/Tv` (66%), mediana 1–1,5 mocka;
   - **drogie:** rdzeń `Core/Download` (24 z 69 serwisów ma co najmniej 8 zależności, 12 z 24 serwisów rdzenia bez
     testu) i `Common/Http` (dyspozytor testowany tylko przez internet).
   - Koszt testu leży w ustawianiu mocków, a nie w ich tworzeniu (AutoMoqer). Luźne mocki zwracają `false`, więc test,
     który zapomni o konfiguracji, sprawdza gałąź „wyłączone” (46 klas ma `IConfigService`). Zegar jest w 27 typach bez
     żadnej abstrakcji czasu.

## Terytorium × struktura

Zestawienie aktywności z artefaktu 1 z tym, co pokazał graf.

| Obszar (commity) | Co mówi graf | Wniosek |
|---|---|---|
| `Core/Parser` (45, 42% poprawek) | 0 pętli typów i wywołań, cykle folderów kończą się na liściach (pola modeli, statyczne pomocniki). `Parser.Model` to model łańcucha dla 19 obszarów. `ParsingService` → `Tv` to druga warstwa w tym samym folderze. Świeży cykl `Parser` ↔ `Parser.Model` z paczek wielosezonowych. | Najtańszy w teście i dobrze pokryty. Ryzyko leży na zewnątrz: zmiana parsera zmienia wynik testów `Tv`, `Download`, `MediaFiles` i starych migracji, a zmiana kontraktu łańcucha dzieje się w folderze parsera. |
| `Core/Download` (44, 36%) | Wszystkie pętle wywołań przez `DownloadMonitoringService`. `TrackedDownloads` czyta 8 obszarów, `Pending` jest schowany za `IPendingReleaseService`. Rdzeń zna 0 klientów, ale 18 typów polega na niejawnym kontrakcie błędów HTTP. | Strefa ryzyka #1 ma przyczynę strukturalną: rozproszone warunki stopu i węzeł bez testu. Integracje z klientami (połowa poprawek) są lokalne w kodzie, ale ich warstwa proxy nie ma testów adaptera. |
| `Core/MediaFiles` (43) | Para bez kierunku z `Download` (40 / 65). Pętla skan ↔ import tylko w `catch (DestinationAlreadyExistsException)`. `ManualImportService`: 15 zależności, ukryte I/O (`:90`). 86% serwisów z fixture'em. | Średnio tani w teście, z wyjątkiem `ManualImportService` (13 commitów, 10 poprawek, 3 testy): najbardziej podejrzany moduł backendu. |
| `Core/Tv` (23) | Wejście przez `ISeriesService`/`IEpisodeService`, 31 zależnych obszarów. Pętla typów `Series` → `QualityProfile` → `CustomFormat` → `CustomFormatInput.Series`. Hamulec pętli skan → odświeżenie → skan (`SeriesEditedService`) bez testu. | Koszt zmiany wyznacza liczba zależnych, a nie pętle. Tu jest najtańszy wartościowy brakujący test (1 mock). |
| `Common/Http` (15, 26%) | Najczystsza granica backendu (fasada, 0 użyć wnętrza poza 2 portami i enumem). Kontrakt błędów niejawny. Dyspozytor bez szwu, testowany przez `httpbin.servarr.com` w osobnym jobie CI. OIDC ma drugi stos HTTP w `Sonarr.Http`. | Zmiana w `ManagedHttpDispatcher.cs` zmienia zachowanie klientów pobierania bez zmiany ich plików. |
| `Api.V3` ↔ `Api.V5` (88–100% wspólnych zmian) | 0 krawędzi między wersjami. Z 90 typów Core używanych przez API 84 używają obie. Świeży walidator v5 sięga do `ISeriesRepository`. `QueueController` w obu czyta `TrackedDownload` wprost. | Sprzężenie nie bierze się ze wspólnego kodu, tylko z jednego kontraktu Core: zmiana modelu Core wymaga zmian w obu API. |
| `Core/Datastore` (na granicy progu) | 7 migracji woła kod domeny, 20 housekeeperów ma SQL na cudzych tabelach, ND1403/ND1404 ślepe. Hipoteza, że `TableMapping` skleja wielki cykl `Sonarr.Core`, odpada (bez niego 45 obszarów zamiast 46). | Zależności, których graf nie widzi albo widzi tylko jako „Dapper”. |
| Paczki wielosezonowe (strefa z mapy) | Dołożyły cykl `Parser` ↔ `Parser.Model` (`9ad65e1e6b`, 2026-10-30). Opierają się na relacji odcinek ↔ plik (pętla typów `Episode` ↔ `EpisodeFile`). `MultiSeasonImportFixture` składa 14 prawdziwych klas, czyli jest ukrytym testem integracyjnym. | Bez bramki na nowe cykle kolejne zmiany w tym obszarze będą je dokładać po cichu. |

## Pytania z planu

Plan i pytania: [`WideScan/Structure/Backend/README.md`](WideScan/Structure/Backend/README.md#pytania-do-sprawdzenia-na-backendzie).

| # | Pytanie | Odpowiedź | Stan |
|---|---|---|---|
| 1 | Czy łańcuch zmian `Parser → DecisionEngine → Download → MediaFiles` jest łańcuchem zależności? | Tak. `Download` ↔ `MediaFiles` to pętla wywołań przez 5 serwisów i para bez kierunku, a `Parser.Model` niesie dane przez cały łańcuch. | odpowiedziane |
| 2 | `TrackedDownloads` + `Pending`: fan-in, fan-out, cykle, DI, testy | `TrackedDownloads` czyta 8 obszarów, `Pending` za interfejsem (poza SQL housekeeperów). Pętle przez monitor. Serwisy mają 9–13 zależności. Monitor, `DownloadProcessingService` i `PendingReleaseRepository` bez testu, statyczny cache w `PendingReleaseService`. | odpowiedziane |
| 3 | Czy `Api.V3` i `Api.V5` dzielą kod, czy go duplikują? | Nie zależą od siebie, dzielą kontrakt Core (84 z 90 typów). Mapperów zasobów nie porównywano. | częściowo |
| 4 | Granice projektów i przestrzeni nazw | Assembly czyste. API sięga do repozytorium w 1 walidatorze v5. Najsłabsze granice: kontrakt błędów `IHttpClient` i migracje wołające domenę. | odpowiedziane |
| 5 | Kontrakt SignalR z `SignalRListener.tsx` | — | nie sprawdzone |
| 6 | Czy `NzbDrone.Integration.Test` da prawdziwą instancję dla e2e frontendu? | Tak, `NzbDroneRunner` startuje `Sonarr.Console` z `_output/net10.0` i czeka na API. Lokalnie Smart App Control prawdopodobnie go zablokuje. | częściowo, niesprawdzone lokalnie |

## Dokumenty

Osobnego dokumentu o konfiguracji narzędzia (odpowiednika frontendowego `dependency-cruiser.md`) nie ma. Setup
NDepend opisuje [`ndepend/README.md`](../../ndepend/README.md), a eksporter NDepend.API
[`Scripts/Structure/Backend/README.md`](Scripts/Structure/Backend/README.md).

### [README.md](WideScan/Structure/Backend/README.md): plan i punkt startowy

- **Narzędzia:** NDepend 2027.1 (semantyczny graf typ → typ na zbudowanych assembly) przez WSL, bo Smart App Control
  blokuje go na Windows. Konsola nie eksportuje grafu, więc graf eksportuje NDepend.API. Skrypt Roslyn (`using`)
  i CSharpDepsGraph rozpoznane, ale nieużyte. Graf projektów nie wystarcza, bo `Download` leży w jednym `.csproj`.
- **Różnice metodyki względem frontendu:** `using` importuje przestrzeń nazw, a nie plik; składanie przez DryIoc
  (graf widzi interfejsy, nie implementacje); backend ma testy.
- **6 pytań** z odpowiedziami (tabela wyżej).

### [cykle-w-aktywnych-obszarach.md](WideScan/Structure/Backend/cykle-w-aktywnych-obszarach.md): cykle w aktywnych obszarach

- **Pętle wywołań (5):** `TrackedDownloads` ↔ `Download` (2 serwisy), ponawianie pobrań przez `IndexerSearch`
  (7), `Download` ↔ `MediaFiles` (5), skan ↔ import w `MediaFiles` (2, tylko w gałęzi wyjątku), `MediaFiles` ↔ `Tv`
  (6, przez `SeriesScannedHandler` i `SeriesEditedService`). Każda z warunkami, które ją zamykają.
- **Pętle typów (3):** model ↔ klienci pobierania (`DownloadClientItem.FromDownloadClient`), `Episode` ↔
  `EpisodeFile` (ORM), `Series` → profile → formaty własne → `CustomFormatInput.Series`.
- **Pętle tylko folderów z problemem granicy:** 4 wiersze `Parser` (model łańcucha, dwie warstwy, pomocniki spoza
  obszaru, świeży cykl). Reszta pominięta z listą par i powodem.
- **Graf klas a graf metod:** tabela potwierdzonych i odrzuconych kandydatów z powodem odrzucenia.
- **Uzupełnienie `Core/Tv` i `Common/Http`:** cykl ND1401 w `Sonarr.Common` nie ma jednego węzła (po usunięciu
  dowolnego obszaru zostaje co najmniej 8), `Common/Http` w środku zdrowy. Odrzucone kandydatury: `DecisionEngine`,
  `Datastore`, API, `Notifications`, `Sonarr.Http/Authentication`.
- **Literówka:** cykl `RTorrent` ↔ `rTorrent` to jeden plik z inną wielkością litery w `namespace`
  (`RTorrentDirectoryValidator.cs:7`).

### [granice-warstw.md](WideScan/Structure/Backend/granice-warstw.md): granice warstw

- **Model warstw wywnioskowany z grafu** (od dołu): Common → infrastruktura Core (`Datastore`, `Messaging`,
  `Configuration`, `ThingiProvider`…) → domena Core → wtyczki (`Download.Clients.*`, `Indexers.*`,
  `Notifications.*`) → web (`Sonarr.SignalR` ← `Sonarr.Http` ← API v3/v5) → host. DryIoc zna tylko 7 typów.
  `Common/Http` ma 2 porty implementowane przez Core (proxy, walidacja certyfikatów).
- **13 reguł, wynik:**
  - czysto: assembly, fasada `Common/Http`, stos HTTP .NET w Core (1 wyjątek: Twitter), wtyczki (rdzeń zna 0
    klientów), `Tv` przez interfejsy;
  - prawie czysto: baza poza `Datastore` i repozytoriami (24 typy, 20 to housekeepery), repozytoria poza obszarem
    (`Tv` 3 obejścia, `Tags` przez repozytorium z konwencji), system plików (1 ukryte I/O w `MediaFiles`, 1 w
    `Common/Http`), `Parser`, API (1 walidator v5);
  - złamane: wyjątki transportowe przez fasadę (34 typy, 18 w `Download`), infrastruktura → domena (50 krawędzi,
    z niespodzianką w migracjach).
- **Powierzchnia obszarów:** `Download.TrackedDownloads` publiczny de facto (8 obszarów), `Parser.Model` 19 obszarów,
  `Tv` 30, `Common/Http` 19. Wnętrze potoku importu (`EpisodeImport`) jest częścią kontraktu `Download` → `MediaFiles`.
- **Drugi stos HTTP:** kanał zwrotny OIDC (`AuthenticationBuilderExtensions.cs:209`) ma własny `SocketsHttpHandler`
  i omija ustawienia proxy Sonarra oraz Happy Eyeballs (kampania K4).
- **Kandydatki na stałe reguły CQLinq** (dziś 0 trafień): stos HTTP .NET tylko w `Common/Http`, brak konkretnego
  `Common.Http.HttpClient` poza `Common`, rdzeń `Download` bez konkretnych klientów, poprawione ND1403/ND1404.
  Do `Sonarr.ndproj` nie trafiły.

### [ryzyka-testowalnosci.md](WideScan/Structure/Backend/ryzyka-testowalnosci.md): gdzie testów brakuje względem ryzyka

- **Pojęcia:** szwy w pięciu poziomach (ZEWNĘTRZNE, AKCJE, STAN, PLATFORMA, UTILSY) i cztery poziomy testu (unit,
  integracja z `DbTest`, adapter, akceptacyjny przez `NzbDrone.Integration.Test`).
- **Tabela obszarów:** klasy, zależności DI, odsetek klas z każdym szwem, serwisy z fixture'em i bez testu, mocki na
  fixture.
- **12 ryzyk (T1–T12):** od pętli przez magistralę bez testu węzła, `ManualImportService`, proxy klientów bez
  testów adaptera i dyspozytora bez szwu, przez statyczny cache `_pendingReleases` i szerokie konstruktory, po
  statyczny parser w testach innych obszarów, zegar bez abstrakcji, hamulce pętli w `Tv`, luźne mocki konfiguracji,
  repozytoria na prawdziwej bazie (właściwe) i `Thread.Sleep` w klientach.
- **Najbardziej podejrzane moduły:** `ManualImportService.cs`, `DownloadMonitoringService.cs`,
  `CompletedDownloadService.cs`, `PendingReleaseService.cs`, `TrackedDownloadService.cs`, warstwa `*Proxy.cs`,
  `QBittorrent.cs`, `ManagedHttpDispatcher.cs`, z proponowanym poziomem testu. Dla równowagi lista tanich
  i dobrze pokrytych.
- **[Graf T1](WideScan/Structure/Backend/graf-petla-pobieranie-import.svg):** 3 pętle przez
  `DownloadMonitoringService.Refresh()`, 20 metod w 10 klasach, kolor klas według testów i ramki STOP z `plik:linia`.
  Razem w teście wykonują się 2 z 22 kroków, oba w `MultiSeasonImportFixture`. Testy jednostkowe nie zamkną T1,
  potrzebna jest integracja z synchroniczną magistralą.
- **[Graf T3](WideScan/Structure/Backend/graf-adaptery-klientow-pobierania.svg):** 17 klientów → proxy →
  `IHttpClient`. 14 z 17 klientów ma fixture i każdy mockuje interfejs proxy. Z 20 klas wołających `IHttpClient` test
  ma 1 (`QBittorrentProxyV2`). `Aria2`, `Flood` i `TriblerDownloadClient` są bez testu na całej długości.
- **Render grafów:** Graphviz w WASM, bo `dot` nie ma ani na Windows, ani w WSL.

## Strefy ryzyka

| Strefa | Dlaczego | Źródła dowodów |
|---|---|---|
| Pętla monitora pobrań: `DownloadMonitoringService` + `CompletedDownloadService`, `FailedDownloadService`, `RedownloadFailedDownloadService`, `DownloadProcessingService` | Wszystkie pętle wywołań `Download` przechodzą przez monitor. 4 warunki stopu w 4 klasach, rozpięte na 2 komendy i 3 zdarzenia. Węzeł bez testu, 0 z 10 kroków przez magistralę wykonuje się w teście. Zmiana tego, kiedy pobranie jest „nieudane”, może dać powtarzane pobrania albo brak ponowienia. | graf metod, ręczny odczyt, testowalność, [graf T1](WideScan/Structure/Backend/graf-petla-pobieranie-import.svg) |
| Kontrakt błędów `IHttpClient` + warstwa proxy klientów | Niejawny: zależy od tego, który wyjątek łapie dany klient (15 typów tylko `WebException`). Zmiana dyspozytora zmienia 18 typów `Download` bez zmiany ich plików (0 wspólnych commitów). 19 z 20 klas proxy bez testu adaptera, dyspozytor testowany tylko przez internet. | `layers.py httpexc`, testowalność, [graf T3](WideScan/Structure/Backend/graf-adaptery-klientow-pobierania.svg), historia gita |
| Styk pobranie → import (`Download` ↔ `MediaFiles`) i `ManualImportService.cs` | Para bez kierunku (40 / 65), pętla przez 5 serwisów, wnętrze `EpisodeImport` w kontrakcie `Download`. `ManualImportService`: 13 commitów (10 poprawek), 15 zależności, 3 testy, I/O z pominięciem `IDiskProvider` (`:90`). | cykle, ND1400, reguła `fs`, testowalność |
| Stan śledzenia pobrań: model `TrackedDownload` i `PendingReleaseService` | `TrackedDownload` czyta 8 obszarów, w tym powiadomienia i historia, więc zmiana jego kształtu nie zostanie lokalna. `_pendingReleases` to jedyny zmienny stan statyczny w badanych obszarach (test bez „resetu” zależy od kolejności). SQL housekeeperów na `PendingReleases` jest poza grafem. `PendingReleaseRepository` bez testu. | powierzchnia, reguła `db`, `grep` nazw tabel, testowalność |
| Migracje wołające kod domeny | 7 migracji, 163 poprawiana 2 razy w oknie przez zmiany w domenie, testy ma 3 z 7. Zmiana `Parser.cs` albo `VideoFileInfoReader.cs` zmienia wynik migracji dla starych baz. | reguła `infra`, historia gita, testy migracji |
| `Parser.Model` i statyczny parser poza `Parser/` | Model łańcucha dla 19 obszarów (544 krawędzie). Statyczny parser wykonuje się w testach `Tv`, `Download` i `MediaFiles`, a sam zależy od pomocników z `MediaFiles` i `Organizer`. Przy 42% poprawek w `Parser` testy innych obszarów mogą padać „bez powodu”. | cykle, reguła `parser`, testowalność (`utils`) |
| `Tv`: szeroki kontrakt i hamulce pętli bez testu | 31 zależnych obszarów, `ISeriesService` wołany z 17. Rozszerzenie warunku w `SeriesEditedService` (np. o monitorowanie) zamknie pętlę skan → odświeżenie → skan i żaden test tego nie zauważy. | reguła `tv`, graf metod, testowalność |
| Kanał zwrotny OIDC | Drugi stos HTTP poza `ManagedHttpDispatcher`: omija ustawienia proxy Sonarra i Happy Eyeballs. Kampania K4, 5 commitów w `AuthenticationBuilderExtensions.cs`. | reguła `http`, historia gita |

## Tanie poprawki wskazane przez analizę

Nie wprowadzone. Każda jest mała, a jej efekt da się zmierzyć ponownym przebiegiem NDepend i skryptów.

| Poprawka | Efekt |
|---|---|
| `namespace …Clients.RTorrent` w `RTorrentDirectoryValidator.cs:7` | znika cykl ND1401 `RTorrent` ↔ `rTorrent` i druga przestrzeń nazw różniąca się wielkością litery |
| `SeasonNumbersFormatter` do `Parser.Model` | znika świeży cykl `Parser` ↔ `Parser.Model` |
| `DownloadClientItem.FromDownloadClient` do `DownloadClientBase` | odwrócony kierunek zależności, znika pętla typów model ↔ klienci |
| `DownloadClientException`, `DownloadClientUnavailableException`, `TorrentSeedConfiguration` z `Download.Clients` do `NzbDrone.Core.Download` | rdzeń i `Parser.Model` bez pozornej zależności od folderu klientów |
| `FileExtensions`, `MediaFileExtensions`, `Iso639BTMap` tam, gdzie mogą z nich korzystać obie strony (`Parser` albo `Common`) | wynik parsera nie zależy od `MediaFiles` i `Organizer` |
| `_diskProvider.FolderExists(series.Path)` zamiast `directoryInfo.Exists` w `ManualImportService.cs:90` | test idzie tą samą gałęzią co produkcja |
| `SeriesSeasonTypeValidator` (v5) przez `ISeriesService.GetSeries` | API bez krawędzi do repozytoriów |
| Unit test `SeriesEditedService`: `Verify(Push(RefreshSeriesCommand), Times.Never)` | pilnowany hamulec pętli skan → odświeżenie → skan (1 mock) |
| Unit test monitora z `MockDebouncer` (wzorzec z `HealthCheckServiceFixture`) | pierwszy test węzła wszystkich pętli `Download` |
| Test fasady `IHttpClient` z lokalnym serwerem HTTP: odmowa połączenia, DNS, timeout, TLS | jawny kontrakt błędów, a z niego asercje testów adaptera |
| Własna reguła CQLinq zamiast ND1403/ND1404 (`System.Data.Common`, `Dapper`, `System.Data.SQLite`, `Npgsql`) + reguły z 0 trafień jako stałe + bramka „nowe ND1400 od bazy” w `Sonarr.ndproj` | dotrzymane dziś granice zostają pilnowane, nowe cykle nie przychodzą po cichu |

## Lektura na pierwszy dzień (backend)

Ścieżki względem `src/NzbDrone.Core/`, chyba że podano inaczej.

1. `Download/TrackedDownloads/DownloadMonitoringService.cs` (`:56`, `:132`, `:178`), `Download/CompletedDownloadService.cs`
   (`:352`) i `Download/DownloadProcessingService.cs` (`:62`): węzeł wszystkich pętli wywołań i ich warunki stopu.
2. `Download/FailedDownloadService.cs` + `Download/RedownloadFailedDownloadService.cs` (`:41`): pętla ponawiania pobrań.
3. `src/NzbDrone.Common/Http/Dispatchers/ManagedHttpDispatcher.cs` (`:124`, `:135`, `:148`) z
   `Download/Clients/Sabnzbd/SabnzbdProxy.cs:233` i `Download/TorrentClientBase.cs:200`: niejawny kontrakt błędów.
   Wzorzec testu adaptera: `src/NzbDrone.Core.Test/Download/DownloadClientTests/QBittorrentTests/QBittorrentFixture.cs:1144`.
4. `MediaFiles/EpisodeImport/Manual/ManualImportService.cs` (`:90`) i `MediaFiles/EpisodeImport/ImportApprovedEpisodes.cs`
   (`:170`, `:179-185`), a do nich `MultiSeasonImportFixture`: styk pobranie → import.
5. `Download/Pending/PendingReleaseService.cs` (`:66`, `:641`) + `Housekeeping/Housekeepers/CleanupOrphanedPendingReleases.cs`:
   stan statyczny i SQL poza grafem.
6. `Parser/Model/LocalEpisode.cs`, `RemoteEpisode.cs`, `ParsedEpisodeInfo.cs` i `Parser/ParsingService.cs`: model
   łańcucha i warstwa dopasowania do bazy.
7. `Datastore/Migration/163_mediainfo_to_ffmpeg.cs` i `204_add_release_hash.cs`: migracje wołające kod domeny.
8. `Tv/SeriesEditedService.cs` + `Tv/SeriesScannedHandler.cs`: hamulce pętli skan → odświeżenie → skan.

## Niewiadome

- **DI:** graf metod zakłada, że wywołanie metody interfejsu może trafić do każdej implementacji. Konfiguracji DryIoc
  nie sprawdzano. „Klasa serwisu” to para `X`/`IX` w jednej przestrzeni nazw (253 pary), a nie odczyt rejestracji.
- **Rozsyłanie zdarzeń i komend jest modelowane, a nie śledzone:** handler dopasowany po nazwie typu wiadomości.
  Zdarzenia generyczne (`ProviderUpdatedEvent<IDownloadClient>`, `ModelEvent<T>`) są pominięte, więc pętle przez nie
  są niewidoczne. Inne delegaty niż Debouncer, `Task.Run`, timery i refleksja też. Limit długości pętli: 24 kroki.
- **Częstość w działaniu:** nie mierzono, czy pętle faktycznie się powtarzają. Tabele pokazują, że kod na to pozwala,
  i warunki, które je zamykają.
- **Kierunek „zły” w ND1400 zależy od ziarnistości** (dokładne przestrzenie nazw kontra obszary mapy).
- **SQL i inne stringi są niewidoczne dla NDepend.** Zależności housekeeperów znaleziono `grep`-em po nazwach tabel.
  Zależności przez nazwy kolumn w repozytoriach (`SqlBuilder`) mogą istnieć.
- **Wyjątek z `ConnectCallback`** (Happy Eyeballs, `HttpHappyEyeballs.cs:31`) .NET prawdopodobnie opakowuje
  w `HttpRequestException`. Nie testowano.
- **Model warstw to wniosek z grafu**, a nie z dokumentacji. Upstream nie ma reguł struktury.
- **„Test” znaczy „istnieje fixture z tym subjectem”**, a nie pokrycie gałęzi. Mocki z klas bazowych w innych plikach
  (`DownloadClientFixtureBase`) się nie liczą, 12 subjectów nierozpoznanych, podział serwis / logika / model to
  heurystyka.
- **„Razem 0” nie znaczy, że zależność jest błędna.** Ryzyko zaskoczenia to wniosek, nie pomiar.
- **Postgres w CI:** nie sprawdzono, gdzie CI go włącza, więc różnice dialektów SQL są niezbadane.
- **`NzbDrone.Integration.Test` na tej maszynie:** prawdopodobnie zablokowany przez Smart App Control (niesprawdzone).
- **Nie sprawdzono:** kontrakt SignalR z frontendem (pytanie 5), różnice mapperów zasobów v3 i v5 (pytanie 3).
- **Aktywność plików w dokumencie o cyklach** pochodzi z prostego `git log`, a nie z `hotspots.json`. Dla `src/*.cs`
  filtry są te same, ale masowe zmiany mechaniczne nie są tam odfiltrowane.

## Narzędzia i skrypty

NDepend: [`ndepend/`](../../ndepend/README.md) (`Sonarr.ndproj`, uruchamiany przez WSL, licencja ewaluacyjna do ok.
2026-12-06). Build z obejściem Smart App Control: [`local-build/`](../../local-build/README.md). Skrypty w
[`Scripts/Structure/Backend/`](Scripts/Structure/Backend/README.md), uruchamiane z katalogu głównego repo. Eksport
grafu idzie w WSL, skrypty Pythona są bez zależności (`python -I`) i działają na Windows i w WSL.

| Skrypt | Do czego |
|---|---|
| `ndexport/Program.cs`, `export-graph.sh` | Eksporter na NDepend.API: typy, krawędzie typ → typ z dowodem, metody z wywołaniami, krawędzie do typów zewnętrznych (`ext`), sekcja `testability` (konstruktory, wywołania platformy, pola statyczne, cc) |
| `cycleslib.py` | Wspólne: wczytanie grafu, obszary, SCC, krawędzie metoda → metoda (`call`, `impl`, `dispatch`, `delegate`) |
| `cycles.py` | Cykle statyczne: assembly, SCC obszarów, pary wzajemne, cienka strona pary, SCC typów |
| `method-loops.py` | Najkrótsze pętle wywołań dla par z `cycles.py`, z plikiem i linią każdej metody |
| `nd-rules.py` | ND1400 według par obszarów i wszystkie cykle ND1401 z rozmiarem |
| `churn.sh` | Commity i autorzy na plik w oknie mapy, bez merge'y i botów |
| `layers.py` | 13 reguł granic z dowodem i aktywnością (`asm`, `db`, `repo`, `http`, `httpint`, `httpexc`, `fs`, `plugins`, `parser`, `infra`, `tv`, `api`, `surface`) |
| `testability.py` | Szwy, zależności DI, fixture'y, mocki, `Setup`/`Verify` na klasę i obszar |
| `testability-graph.py` | Grafy T1 (`loop`) i T3 (`adapters`) do DOT, render przez Graphviz w WASM |

```powershell
./ndepend/run-ndepend.ps1 -Build      # tylko po zmianie src/: build w WSL i analiza
./ndepend/run-ndepend.ps1 issues      # reguły -> ndepend/NDependOut/IssueCheck.json
$g = (wsl -d Ubuntu -- wslpath -a (($env:TEMP -replace '\\','/') + '/nd-graph.json')).Trim()
wsl -d Ubuntu -- bash context/map/Scripts/Structure/Backend/export-graph.sh $g
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out $env:TEMP/hotspots.json
python -I context/map/Scripts/Structure/Backend/nd-rules.py ndepend/NDependOut/IssueCheck.json
python -I context/map/Scripts/Structure/Backend/cycles.py $env:TEMP/nd-graph.json
python -I context/map/Scripts/Structure/Backend/method-loops.py $env:TEMP/nd-graph.json --max 24
python -I context/map/Scripts/Structure/Backend/layers.py $env:TEMP/nd-graph.json $env:TEMP/hotspots.json
python -I context/map/Scripts/Structure/Backend/testability.py $env:TEMP/nd-graph.json $env:TEMP/hotspots.json --json $env:TEMP/testability.json
```

Komendy grafów T1 i T3 (z adnotacjami warunków stopu) są w
[`Scripts/Structure/Backend/README.md`](Scripts/Structure/Backend/README.md#grafy-testowalności).

## Następny krok

- **Domknięcie artefaktu 2:** kontrakt SignalR (21 rodzajów wiadomości z `SignalRListener.tsx` kontra
  `src/NzbDrone.SignalR` i serwisy backendu) to jedyne pytanie ze styku frontend ↔ backend w
  [`artifact-2-structure.md`](artifact-2-structure.md), na które żadna część nie odpowiedziała.
- **Do sprawdzenia przy okazji** (z „Co sprawdzić dalej” w
  [`ryzyka-testowalnosci.md`](WideScan/Structure/Backend/ryzyka-testowalnosci.md#co-sprawdzić-dalej)): import
  pokrycia gałęzi do NDepend zamiast dopasowania po nazwie, synchroniczny harness magistrali dla testu pętli monitora,
  uruchomienie `NzbDrone.Integration.Test` w WSL. Licencja ewaluacyjna NDepend kończy się ok. 2026-12-06, więc
  powtórne przebiegi po tej dacie wymagają licencji.
- **Krok 3:** ludzie (`artifact-3-contributors.md`), potem synteza `repo-map.md` z artefaktów 1–3.
