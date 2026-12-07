# Refaktoryzacja K6 i K11: kontrakt `/api/v5/parse` i predykat kompletności pobrania. Plan implementacji

## Overview

Dwie niezależne refaktoryzacje z rankingu w `research.md` (sekcja 5, miejsca 1 i 2). Obie bez zmiany obserwowalnego
zachowania:

- **K6:** `/api/v5/parse` przestaje wystawiać domenowy `ParsedEpisodeInfo` jako kontrakt API. Dostaje własny zasób
  `ParsedTitleInfoResource`. Odpowiedź HTTP zostaje identyczna bajt w bajt.
- **K11:** reguła „wszystkie odcinki pobrania zaimportowane” jest dziś zdublowana w imporcie automatycznym i ręcznym.
  Trafia do jednego czystego predykatu `DownloadImportCompletion.AllEpisodesImported`.

Każda grupa zaczyna od testów charakteryzujących, które przypinają dzisiejsze zachowanie.

## Current State Analysis

**K6:**
- `src/Sonarr.Api.V5/Parse/ParseResource.cs:13`: właściwość `ParsedEpisodeInfo` jest typu domenowego
  `NzbDrone.Core.Parser.Model.ParsedEpisodeInfo`. Przypisują ją obie gałęzie kontrolera:
  - `ParseController.cs:71`: `remoteEpisode.ParsedEpisodeInfo`, gdy `Map` zwróci wynik;
  - `ParseController.cs:84`: surowy wynik parsera, gdy `Map` zwróci `null`.
- Ten sam typ ma trzy role: model domeny, JSON w bazie (`PendingRelease.cs:12`, `TableMapping.cs:205`) i kontrakt v5.
  - Zmiana jego publicznych właściwości po cichu zmienia JSON endpointu.
  - Tak było w `8f8226786b`. Regresję UI naprawił dopiero #9330.
- Zmiana tylko w Core nie uruchamia regeneracji `openapi.json`. Filtr ścieżek `api_docs.yml` obejmuje tylko
  `src/Sonarr.Api.*/**`, `src/Sonarr.Http/**` itd.
- `/api/v5/parse` ma 0 testów. `src/NzbDrone.Api.Test/v5` zawiera tylko `Episodes` i `Queue`.
- Konsument: `frontend/src/Parse/useParse.ts:7` i `ParseResult.tsx`. Czyta m.in. `seriesTitleInfo.year` bez `?.` (`:58`),
  `languages` (`:44`) i `isMultiSeason` (`:37`, `:138`). `ParseModel.ts:15-39` jest pisany ręcznie.

**K11:**
- `src/NzbDrone.Core/Download/CompletedDownloadService.cs:227-230`: odcinki zaimportowanych wyników ≥
  `Math.Max(1, trackedDownload.RemoteEpisode.Episodes.Count)`, bez null-safety.
  - Gałąź fallbacku z historii (`:262-293`) też ustawia `Imported` i publikuje `DownloadCompletedEvent` (`:290`).
  - Osłona: `ImportFixture.cs` ma 18 testów, w tym obie gałęzie (`:238`, `:298` `…_including_history`), plus
    `MultiSeasonImportFixture.cs:171,197,213`.
- `src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs:639-641`: to samo wyrażenie, z
  `RemoteEpisode?.Episodes?.Count ?? 1`. Liczy tylko wyniki bieżącego `Execute`, pogrupowane po `DownloadId` (`:619`).
  - Bez fallbacku z historii.
  - Zdarzenie niesie odcinki i wydanie z `LocalEpisode` (`:646-649`).
  - Osłona: 1 test (`ManualImportCompletionFixture.cs:103`, `RemoteEpisode` z jednym odcinkiem).
- Regułę liczenia poprawiano osobno w obu miejscach: `92c61701f2` (2019-11) i `417340c2c6` (2020-04). Null-safety
  dostał tylko import ręczny (`5a9df521ad`).

## Desired End State

- `ParseResource.ParsedEpisodeInfo` ma typ `ParsedTitleInfoResource?` z `Sonarr.Api.V5.Parse`.
  - Odpowiedź `/api/v5/parse` jest identyczna jak przed zmianą: nazwy, kolejność, wartości i pomijanie `null`.
    Przypina to `ParseControllerFixture`.
  - Zmiana publicznych właściwości domenowego `ParsedEpisodeInfo` nie zmienia już kontraktu v5.
  - `openapi.json` v5 regeneruje bot. Schemat `ParsedEpisodeInfo` zastępuje tam `ParsedTitleInfoResource` z tymi
    samymi 28 polami, bez flag `readOnly`.
- Reguła kompletności żyje w jednym miejscu, `DownloadImportCompletion.AllEpisodesImported`, i ma własne testy
  jednostkowe.
  - Korzystają z niej `CompletedDownloadService.VerifyImport` i `ManualImportService.Execute`.
  - Każde z nich nadal samo liczy oczekiwaną liczbę odcinków (bez i z null-safety).
  - Fallback z historii zostaje tylko w `CompletedDownloadService`.
  - Import ręczny ma testy charakteryzujące kompletności: 6 zamiast 1.
- Weryfikacja:
  - K6 (fazy 1–2): lokalny build `./local-build/build.ps1` i przefiltrowane `dotnet test --no-build` na Windows.
  - K11 (fazy 3–5): build Release `./local-build/build.ps1 -c Release` i `dotnet test` w WSL na
    `_tests/net10.0/Sonarr.Core.Test.dll`, z wymaganą liczbą uruchomionych testów.
  - CI `build_v5` na PR `refactor/refactor-opportunities` → `develop` otwartym przez człowieka (workflow działa tylko na push i PR do `develop`).

### Key Discoveries:

- Opcje `STJson` (`src/NzbDrone.Common/Serializer/System.Text.Json/STJson.cs:24-38`): camelCase, `WhenWritingNull`,
  enumy jako camelCase string. Odpowiedzi API serializuje się nimi (`src/NzbDrone.Host/Startup.cs:97-105`).
  `STJson.ToJson(object)` (`:92-95`) serializuje typ w czasie wykonania.
- System.Text.Json emituje właściwości w kolejności deklaracji. DTO z tymi samymi 28 właściwościami w tej samej
  kolejności co `ParsedEpisodeInfo.cs:12-116` da identyczny tekst JSON.
- Swashbuckle (`Sonarr.Host.csproj:10`) bez `CustomSchemaIds` (grep: 0) bierze identyfikator schematu z nazwy klasy.
  `ParsedTitleInfoResource` nie występuje w `openapi.json` ani w `src` (grep: 0).
- W `Sonarr.Api.V5.Release` jest już `ParsedEpisodeInfoResourceMapper.ToResource(this ParsedEpisodeInfo)`
  (`src/Sonarr.Api.V5/Release/ParsedEpisodeInfoResource.cs:25`). Precedens zasobu z zagnieżdżonymi typami domenowymi:
  v3 `src/Sonarr.Api.V3/Parse/ParsedEpisodeInfoResource.cs:9-82`.
- Precedens testu kontrolera v5: `src/NzbDrone.Api.Test/v5/Episodes/EpisodeControllerFixture.cs:14`
  (`TestBase<EpisodeController>`).
- Lokalnie SAC blokuje `Sonarr.Api.V3.dll`, ale `dotnet test src/NzbDrone.Api.Test/Sonarr.Api.Test.csproj --no-build
  --filter "FullyQualifiedName~NzbDrone.Api.Test.v5"` przechodzi (sprawdzone: 4/4). Zwykły `dotnet build` pada na
  CS8034, więc build idzie przez `./local-build/build.ps1` (`local-build/README.md`).
- Testy Core lokalnie na Windows nie uruchamiają się wcale. SAC blokuje `_tests/net10.0/Dapper.dll` (0x800711C7), a
  `dotnet test src/NzbDrone.Core.Test/Sonarr.Core.Test.csproj --no-build --filter …` wypisuje „No test matches the given
  testcase filter” i zwraca 0 (sprawdzone 2026-12-07).
  - W WSL testy się uruchamiają, ale na Debug 10 z 1236 w `NzbDrone.Core.Test.MediaFiles|NzbDrone.Core.Test.Download`
    pada już dziś, w tym 6 z 18 testów `ImportFixture`.
  - Przyczyna: `LoggingTest.cs:99-101` wywołuje `AssertNoUnexpectedLogs()` tylko przy `BuildInfo.IsDebug`, a Warn z
    `CompletedDownloadService.cs:354` (`ae7a61c106`) łamie te testy. CI buduje Release
    (`.github/actions/build/action.yml:99`), więc tego nie widzi.
  - `OutputPath` testów (`src/Directory.Build.props:51`) nie zależy od konfiguracji. Build Release trafia więc do tego
    samego `_tests/net10.0`.
- `ManualImportService` już używa `NzbDrone.Core.Download` (`:10`), a `CompletedDownloadService` leży w tej przestrzeni.
  Statyczny predykat w `NzbDrone.Core.Download` nie dodaje więc żadnej krawędzi zależności ani parametru konstruktora.

## What We're NOT Doing

- **K8** (sezon z folderu w `MultiSeasonPackSpecification`): wypada z tego planu i wraca jako osobna zmiana.
  Uzgodniony docelowy kształt na przyszłość: najpierw testy granicy `MaxFolderDepth` i zatrzymania na folderze paczki,
  potem czysty helper statyczny. Agregator i nowe pole `LocalEpisode` odłożone, bo uruchomiłyby się na 6 ścieżkach
  `Augment` (R19).
- **K1, K2, K3, K4, K5, K7, K9, K10:** odrzucone albo zatrzymane w `research.md` (tabela „Rozważone i odrzucone”).
- Przycięcie pól `/api/v5/parse`, dodanie `releaseType` do `ParseModel.ts` i jakakolwiek zmiana frontendu: to zmiany
  kontraktu albo UI, osobna zmiana.
- Ręczna edycja `src/Sonarr.Api.V5/openapi.json` i zmiana filtra `api_docs.yml`: plik regeneruje bot.
- Własne DTO dla zagnieżdżonych `QualityModel`, `Language` i `SeriesTitleInfo`: zostają typami domenowymi, jak w v3
  `ParsedEpisodeInfoResource`.
- Zmiany zachowania K11, do decyzji opiekunów (`repo-map.md`, strefa 2):
  - fallback z historii dla importu ręcznego;
  - liczenie bez powtórzeń po Id odcinka;
  - null-safety w `CompletedDownloadService`;
  - przełączenie importu ręcznego na `VerifyImport`, które ma inną treść zdarzenia.
- Testy charakteryzujące `ReleaseController` (K7) i fixture'y migracji 053 i 204 (K9). Są przydatne, ale nie należą do
  tej refaktoryzacji.

## Implementation Approach

Dwie grupy, K6 (fazy 1–2) i K11 (fazy 3–5), nie dzielą plików produkcyjnych ani testowych, więc można je realizować i
cofać niezależnie. Wewnątrz grupy fazy cofa się w odwrotnej kolejności: faza 5 przed 4, faza 2 przed 1. Każda faza to
jeden commit.

- **K6:** najpierw test przez kontroler, który przypina pełny JSON obu gałęzi. Potem nowy zasób i przełączenie w jednej
  fazie.
  - Test pozostaje bez zmian i jest jedyną osłoną.
  - Martwy krok „DTO jeszcze nieużywany” z badania wcielono do fazy 2, bo dawałby tylko sprawdzenie kompilacji.
- **K11** po kolei: testy charakteryzujące importu ręcznego, potem predykat z testami i jego użycie w
  `CompletedDownloadService` (osłona już istnieje), na końcu użycie w `ManualImportService`, osłonięte testami z
  fazy 3.

## Critical Implementation Details

- **Kolejność i przechwycenie JSON (K6):** oczekiwany JSON w `ParseControllerFixture` przechwytuje się z wyniku
  dzisiejszego kodu, przed fazą 2, i wkleja jako literał. Faza 2 nie może edytować tego pliku testu. To dowód, że JSON
  się nie zmienił.
- **Kolejność właściwości DTO:** `ParsedTitleInfoResource` deklaruje właściwości w kolejności z `ParsedEpisodeInfo.cs`,
  w tym wyliczane `IsMultiSeason` (po `IsPartialSeason`) oraz `IsDaily`…`ReleaseType` na końcu. Inna kolejność zmieni
  tekst JSON i test z fazy 1 to wykryje.
- **Nazwa metody mappera:** nie `ToResource`. Kolizja z `Sonarr.Api.V5.Release.ParsedEpisodeInfoResourceMapper.ToResource`
  dałaby niejednoznaczne wywołanie w pliku, który importuje obie przestrzenie.
- **Predykat statyczny (K11):** wstrzykiwany serwis dodałby parametr do konstruktora `ManualImportService` i
  `CompletedDownloadService`. AutoMocker w `ManualImportCompletionFixture` i `ImportFixture` podałby mock zwracający
  `false`, więc testy przeszłyby z fałszywym wynikiem.
- **Bramki testów Core (K11):** zwykły `dotnet test` na Windows niczego tu nie sprawdza, a Debug ma 10 znanych błędów
  (Key Discoveries). Dlatego każda bramka testów faz 3–5:
  - buduje Release: `./local-build/build.ps1 -c Release`;
  - uruchamia testy w WSL: `wsl -e /home/dariu/.dotnet/dotnet test /mnt/f/DevCode/10x/Sonarr/_tests/net10.0/Sonarr.Core.Test.dll --filter …`
    (pełna ścieżka, bo `dotnet` nie jest na PATH nieinteraktywnej powłoki WSL i samo `wsl dotnet` daje „command not found”);
  - nie przechodzi, gdy wyjście zawiera „No test matches” albo gdy `Total` w podsumowaniu różni się od oczekiwanego.
  - Oczekiwane liczby to baseline z kroku 3.1 plus testy dodane w fazach 3 i 4.
  - Jeśli baseline Release nie jest zielony, zatrzymaj się przed fazą 3 i zgłoś to człowiekowi. Naprawa istniejących
    testów nie należy do tego planu.

## Phase 1: K6, test charakteryzujący `/api/v5/parse`

### Overview

Przypina dzisiejszy JSON `parsedEpisodeInfo` w odpowiedzi `ParseController.Parse` dla obu gałęzi kontrolera, zanim
zmieni się typ.

### Changes Required:

#### 1. Test kontrolera v5 parse

**File**: `src/NzbDrone.Api.Test/v5/Parse/ParseControllerFixture.cs` (nowy; katalog `v5/Parse` do utworzenia)

**Intent**: Pierwsza osłona endpointu, który dziś ma 0 testów. Test idzie przez `ParseController`, a nie przez sam
`ParseResource`, więc jego kod nie zmienia się przy przełączeniu typu w fazie 2.

**Contract**: `[TestFixture] ParseControllerFixture : TestBase<ParseController>` w przestrzeni
`NzbDrone.Api.Test.v5.Parse`. Wynik `Subject.Parse(title, null).Value` serializowany przez `STJson.ToJson`. Test
porównuje tekst obiektu `parsedEpisodeInfo` z literałem przechwyconym z dzisiejszego kodu, co przypina nazwy, kolejność
i wartości. Obie strony porównania przechodzą przez `.ReplaceLineEndings("\n")`:
- `STJson` pisze z wcięciami (`STJson.cs:31`) i z `Environment.NewLine`;
- CI kompiluje testy na Linuksie, więc literał ma LF, i uruchamia je też na Windows, gdzie wyjście ma CRLF
  (`build_v5.yml:44-81`, `:139`).

Przypadki:
- `Series.Title.S01-S03.1080p.BluRay.x264-RlsGrp`, `IParsingService.Map` domyślnie zwraca `null`, więc gałąź `:84`.
  Oprócz literału jawne asercje: `isMultiSeason: true`, `releaseType: "multiSeasonPack"`, `fullSeason: true`,
  `seasonNumbers: [1,2,3]`.
- `Series.Title.S01E05.1080p.WEB-DL.x264-RlsGrp`, `Map` zwraca `RemoteEpisode` z przekazanym `ParsedEpisodeInfo` i
  pustą listą `Episodes`, więc gałąź `:71`. Jawne asercje: `releaseType: "singleEpisode"`, `isMultiSeason: false`,
  `episodeNumbers: [5]`.

### Success Criteria:

#### Automated Verification:

- Build passes: `./local-build/build.ps1`
- v5 API tests pass, including both new cases: `dotnet test src/NzbDrone.Api.Test/Sonarr.Api.Test.csproj --no-build --filter "FullyQualifiedName~NzbDrone.Api.Test.v5"`
- Production code untouched in this phase: `git diff --stat HEAD -- src/Sonarr.Api.V5 src/NzbDrone.Core` is empty

#### Manual Verification:

- Pinned `parsedEpisodeInfo` literals list only properties of `ParsedEpisodeInfo.cs`, in declaration order, with `null` fields omitted

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual
confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 2: K6, zasób `ParsedTitleInfoResource` i przełączenie

### Overview

Odcina kontrakt `/api/v5/parse` od modelu domeny. Nowy zasób z mapperem, a `ParseResource` i `ParseController`
przechodzą na niego. JSON się nie zmienia.

### Changes Required:

#### 1. Nowy zasób i mapper

**File**: `src/Sonarr.Api.V5/Parse/ParsedTitleInfoResource.cs` (nowy)

**Intent**: Własny kontrakt v5 dla wyniku parsowania. Odwzorowuje 1:1 dzisiejszy JSON (28 pól). Kształt v5
`Release/ParsedEpisodeInfoResource` się nie nadaje, bo brakuje mu 15 pól, a `ParseResult.tsx:58,64` czyta
`seriesTitleInfo` bez `?.`.

**Contract**:
- Klasa `ParsedTitleInfoResource`. 28 właściwości o nazwach i typach publicznych właściwości `ParsedEpisodeInfo`,
  w tej samej kolejności, wszystkie z publicznym `get; set;`, także te wyliczane w domenie.
- Nullable zgodnie z `<Nullable>enable</Nullable>` projektu: `string?`, `SeriesTitleInfo?`, `QualityModel?`, `int?`.
  Kolekcje bez `null`.
- Zagnieżdżone `SeriesTitleInfo`, `QualityModel` i `Language` zostają typami domenowymi.
- Mapper: statyczna klasa `ParsedTitleInfoResourceMapper` z `ToParsedTitleInfoResource(this ParsedEpisodeInfo? model)`.
  Dla `null` zwraca `null`, pozostałe pola przepisuje 1:1.

#### 2. Przełączenie zasobu i kontrolera

**File**: `src/Sonarr.Api.V5/Parse/ParseResource.cs`, `src/Sonarr.Api.V5/Parse/ParseController.cs`

**Intent**: Endpoint wystawia DTO zamiast typu domenowego.

**Contract**:
- `ParseResource.ParsedEpisodeInfo` dostaje typ `ParsedTitleInfoResource?`. Nazwa właściwości się nie zmienia, więc
  klucz JSON `parsedEpisodeInfo` zostaje.
- `ParseController.cs:71` i `:84` przypisują wynik `.ToParsedTitleInfoResource()`.
- Zbędny `using NzbDrone.Core.Parser.Model` w `ParseResource.cs` znika.
- `ParseControllerFixture.cs`, `ParseModel.ts` i `openapi.json` pozostają bez zmian.

### Success Criteria:

#### Automated Verification:

- Build passes: `./local-build/build.ps1`
- v5 API tests pass, including the unchanged Phase 1 cases: `dotnet test src/NzbDrone.Api.Test/Sonarr.Api.Test.csproj --no-build --filter "FullyQualifiedName~NzbDrone.Api.Test.v5"`
- Phase 1 test file unchanged (HEAD = Phase 1 commit): `git diff --stat HEAD -- src/NzbDrone.Api.Test/v5/Parse` is empty
- No API v5 property of domain type `ParsedEpisodeInfo`: `grep -rnE "ParsedEpisodeInfo\??\s+ParsedEpisodeInfo\s*\{" src/Sonarr.Api.V5` returns nothing

#### Manual Verification:

- After the human merges the PR into `develop` (`api_docs.yml` runs only on push to `develop`, `workflow_dispatch` or the weekly cron), the API Docs bot PR diff of `src/Sonarr.Api.V5/openapi.json` only replaces schema `ParsedEpisodeInfo` with `ParsedTitleInfoResource` (same 28 properties, `readOnly` dropped on 5) and repoints `ParseResource.parsedEpisodeInfo`
- CI `build_v5` is green on the human-opened PR `refactor/refactor-opportunities` → `develop` (`build_v5.yml` does not run on pushes to other branches)

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual
confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 3: K11, testy charakteryzujące kompletności importu ręcznego

### Overview

Wyrównuje asymetrię osłon: import ręczny ma dziś 1 test kompletności. Nowe testy przypinają dzisiejsze zachowanie
`ManualImportService.Execute` (`:619-651`) przed zmianą strukturalną.

### Changes Required:

#### 1. Testy kompletności importu ręcznego

**File**: `src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/Manual/ManualImportCompletionFixture.cs`

**Intent**: Przypiąć regułę liczenia i jej przypadki brzegowe. Zachowanie być może niepożądane, czyli brak fallbacku
z historii, też jest przypięte. Jego zmiana to osobna decyzja.

**Contract**: Helpery `GivenTrackedDownload` i `GivenFile` przyjmują liczbę odcinków `RemoteEpisode` (albo
`RemoteEpisode == null`) i listę `EpisodeIds` pliku. Istniejący test `:103` się nie zmienia. Nowe przypadki, każdy z
asercjami na `_completedEvents` i `TrackedDownload.State`:
- `RemoteEpisode` z 2 odcinkami, jeden plik z 1 odcinkiem: brak zdarzenia, stan bez zmian (`Downloading`).
- Ten sam `DownloadId`, dwa pliki po 1 odcinku w jednym `Execute`: dokładnie 1 zdarzenie, stan `Imported`, zdarzenie
  niesie 2 odcinki z `LocalEpisode`.
- Dwa osobne `Execute`, każdy z 1 plikiem tego samego pobrania: po obu brak zdarzenia i brak `Imported`. Nazwa testu
  mówi, że przypina brak fallbacku z historii.
- `RemoteEpisode == null`, jeden plik: 1 zdarzenie, stan `Imported` (`?? 1`).
- `RemoteEpisode` z 2 odcinkami, jeden plik z `EpisodeIds` [1, 2]: 1 zdarzenie, stan `Imported`. Liczą się odcinki,
  nie pliki (`417340c2c6`).

### Success Criteria:

#### Automated Verification:

- Release baseline is green before any change, with test counts recorded: run first, before editing anything: `./local-build/build.ps1 -c Release`, then `wsl -e /home/dariu/.dotnet/dotnet test /mnt/f/DevCode/10x/Sonarr/_tests/net10.0/Sonarr.Core.Test.dll --filter "FullyQualifiedName~NzbDrone.Core.Test.MediaFiles|FullyQualifiedName~NzbDrone.Core.Test.Download"` reports 0 failed; record its `Total` and the `Total` of the 4.2 and 5.2 filters
- Build passes: `./local-build/build.ps1 -c Release`
- Manual import completion tests pass (6 tests): `wsl -e /home/dariu/.dotnet/dotnet test /mnt/f/DevCode/10x/Sonarr/_tests/net10.0/Sonarr.Core.Test.dll --filter "FullyQualifiedName~ManualImportCompletionFixture"` reports `Total: 6`, 0 failed
- Production code untouched in this phase: `git diff --stat HEAD -- src/NzbDrone.Core` is empty

#### Manual Verification:

- Each new test's expected state matches the current `ManualImportService.cs:639-650` logic when read side by side

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual
confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 4: K11, predykat `DownloadImportCompletion` i użycie w `CompletedDownloadService`

### Overview

Wydziela regułę liczenia do czystej funkcji statycznej z własnymi testami. Pierwszym wywołującym jest
`CompletedDownloadService.VerifyImport`, osłonięte przez `ImportFixture` i `MultiSeasonImportFixture`.

### Changes Required:

#### 1. Predykat

**File**: `src/NzbDrone.Core/Download/DownloadImportCompletion.cs` (nowy)

**Intent**: Jedno miejsce dla reguły „odcinki z zaimportowanych wyników ≥ max(1, oczekiwana liczba)”. Oczekiwaną
liczbę podaje wywołujący, więc każde wywołanie zachowuje własną null-safety.

**Contract**: `public static class DownloadImportCompletion` w `NzbDrone.Core.Download` z
`public static bool AllEpisodesImported(IEnumerable<ImportResult> importResults, int expectedEpisodeCount)`. Liczy
`ImportDecision.LocalEpisode.Episodes` wyników z `Result == ImportResultType.Imported`, bez usuwania powtórzeń, i
zwraca `liczba >= Math.Max(1, expectedEpisodeCount)`. Brak DI.

#### 2. Testy predykatu

**File**: `src/NzbDrone.Core.Test/Download/DownloadImportCompletionFixture.cs` (nowy)

**Intent**: Bezpośrednie przypięcie reguły niezależnie od serwisów.

**Contract**: Przypadki:
- oczekiwane 0 i brak zaimportowanych: `false`;
- oczekiwane 0 i 1 odcinek: `true`;
- oczekiwane 2 i dwa wyniki po 1 odcinku: `true`;
- oczekiwane 2 i jeden wynik z 2 odcinkami: `true`;
- oczekiwane 2 i 1 odcinek: `false`;
- wyniki `Rejected` i `Skipped` z odcinkami nie są liczone.

#### 3. Użycie w imporcie automatycznym

**File**: `src/NzbDrone.Core/Download/CompletedDownloadService.cs`

**Intent**: `:227-230` woła predykat zamiast liczyć w miejscu.

**Contract**: `allEpisodesImported = DownloadImportCompletion.AllEpisodesImported(importResults,
trackedDownload.RemoteEpisode.Episodes.Count)`, bez dodawania `?.`. Gałąź fallbacku (`:253-293`), treść obu zdarzeń
i sygnatura `VerifyImport` się nie zmieniają.

### Success Criteria:

#### Automated Verification:

- Build passes: `./local-build/build.ps1 -c Release`
- Predicate and automatic import tests pass: `wsl -e /home/dariu/.dotnet/dotnet test /mnt/f/DevCode/10x/Sonarr/_tests/net10.0/Sonarr.Core.Test.dll --filter "FullyQualifiedName~DownloadImportCompletionFixture|FullyQualifiedName~CompletedDownloadServiceTests|FullyQualifiedName~MultiSeasonImportFixture"` reports 0 failed and `Total` = 3.1 baseline for this filter + the new `DownloadImportCompletionFixture` tests
- Inline rule removed from automatic import: `grep -n "Math.Max(1" src/NzbDrone.Core/Download/CompletedDownloadService.cs` returns nothing
- Existing automatic import tests unchanged: `git diff --stat HEAD -- src/NzbDrone.Core.Test/Download/CompletedDownloadServiceTests src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs` is empty

#### Manual Verification:

- Diff of `CompletedDownloadService.cs` touches only lines 227-230 (plus a `using` if needed)

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual
confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 5: K11, użycie predykatu w `ManualImportService`

### Overview

Drugi wywołujący przechodzi na wspólny predykat. Od tej chwili przyszła poprawka reguły liczenia ma jeden punkt
zamiast dwóch.

### Changes Required:

#### 1. Użycie w imporcie ręcznym

**File**: `src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs`

**Intent**: `:639-641` woła predykat. Oczekiwana liczba jest liczona jak dziś.

**Contract**: `allEpisodesImported = DownloadImportCompletion.AllEpisodesImported(importedResults,
trackedDownload.RemoteEpisode?.Episodes?.Count ?? 1)`. `importedResults` (`:635-637`) zostaje, bo służy też treści
zdarzenia (`:645-649`). Konstruktor (`:48-62`), grupowanie po `DownloadId` i treść `DownloadCompletedEvent` się nie
zmieniają.

### Success Criteria:

#### Automated Verification:

- Build passes: `./local-build/build.ps1 -c Release`
- Manual import, predicate and automatic import tests pass: `wsl -e /home/dariu/.dotnet/dotnet test /mnt/f/DevCode/10x/Sonarr/_tests/net10.0/Sonarr.Core.Test.dll --filter "FullyQualifiedName~ManualImportCompletionFixture|FullyQualifiedName~ManualImportServiceFixture|FullyQualifiedName~DownloadImportCompletionFixture|FullyQualifiedName~CompletedDownloadServiceTests"` reports 0 failed and `Total` = 3.1 baseline for this filter + 5 Phase 3 tests + the `DownloadImportCompletionFixture` tests
- Broader regression slice passes: `wsl -e /home/dariu/.dotnet/dotnet test /mnt/f/DevCode/10x/Sonarr/_tests/net10.0/Sonarr.Core.Test.dll --filter "FullyQualifiedName~NzbDrone.Core.Test.MediaFiles|FullyQualifiedName~NzbDrone.Core.Test.Download"` reports 0 failed and `Total` = 3.1 baseline + 5 Phase 3 tests + the `DownloadImportCompletionFixture` tests
- Inline rule removed from manual import: `grep -n "Math.Max(1" src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs` returns nothing
- Phase 3 tests unchanged: `git diff --stat HEAD -- src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/Manual` is empty

#### Manual Verification:

- CI `build_v5` (`unit_test` on 3 OSes and `unit_test_postgres`) is green on the human-opened PR `refactor/refactor-opportunities` → `develop`

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual
confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Testing Strategy

### Unit Tests:

- `ParseControllerFixture` (nowy): pełny JSON `parsedEpisodeInfo` dla paczki wielosezonowej i pojedynczego odcinka, po
  jednym przypadku na gałąź kontrolera.
- `DownloadImportCompletionFixture` (nowy): granica `Math.Max(1, …)`, pliki wieloodcinkowe, wyniki niezaimportowane.
- `ManualImportCompletionFixture` (+5 przypadków): częściowa partia, partia pełna, dwa osobne `Execute`,
  `RemoteEpisode == null` i plik wieloodcinkowy.

### Integration Tests:

- Bez nowych. Istniejące `ImportFixture` (18 testów) i `MultiSeasonImportFixture` (scenariusz z prawdziwym
  `ParsingService`, agregatorami i specyfikacjami) osłaniają `CompletedDownloadService` w fazie 4.

### Manual Testing Steps:

1. Po fazie 1 porównać przypięte literały JSON z listą właściwości `ParsedEpisodeInfo.cs:12-116`.
2. Po merge PR do `develop` (wykonanym przez człowieka) przejrzeć PR bota „Update API docs”: zmienia się tylko schemat parse.
3. Na PR `refactor/refactor-opportunities` → `develop` sprawdzić zielone CI `build_v5`.

## Performance Considerations

Bez znaczenia. K6 dodaje jedno skopiowanie obiektu na żądanie `/api/v5/parse`. K11 zastępuje wyrażenie wywołaniem
statycznym o tej samej złożoności.

## Migration Notes

Bez migracji danych: baza i `PendingReleases` nie są dotykane. Klienci HTTP `/api/v5/parse` dostają identyczny JSON.
Klienci generujący kod z `openapi.json` v5 zobaczą nową nazwę typu (`ParsedTitleInfoResource`) i brak `readOnly` na
5 polach. Ryzyko przyjęte świadomie, bo v5 nie jest stabilne (#9044).

## References

- Related research: `context/changes/refactor-opportunities/research.md`: sekcja 5 (ranking K6, K11), weryfikacja
  R1–R14 i R38, „Wpływ na pozycje kandydatów”
- Source analysis: `context/changes/multi-season-packages-analysis/research.md` (D8, D10)
- Similar implementation: `src/Sonarr.Api.V3/Parse/ParsedEpisodeInfoResource.cs:9-82` (zasób parse z mapperem, #8836)
- Test precedent: `src/NzbDrone.Api.Test/v5/Episodes/EpisodeControllerFixture.cs:14`,
  `src/NzbDrone.Api.Test/v3/Parse/ParsedEpisodeInfoResourceFixture.cs`
- Local build and test on SAC: `local-build/README.md`

## Progress

> Convention: `- [ ]` pending, `- [x]` done. Append ` — <commit sha>` when a step lands. Do not rename step titles. See `references/progress-format.md`.

### Phase 1: K6, test charakteryzujący `/api/v5/parse`

#### Automated

- [x] 1.1 Build passes: `./local-build/build.ps1` — 9a5d849d96
- [x] 1.2 v5 API tests pass, including both new cases — 9a5d849d96
- [x] 1.3 Production code untouched in this phase — 9a5d849d96

#### Manual

- [x] 1.4 Pinned `parsedEpisodeInfo` literals list only properties of `ParsedEpisodeInfo.cs`, in declaration order, with `null` fields omitted — 9a5d849d96

### Phase 2: K6, zasób `ParsedTitleInfoResource` i przełączenie

#### Automated

- [x] 2.1 Build passes: `./local-build/build.ps1` — 0bb2dc8bbd
- [x] 2.2 v5 API tests pass, including the unchanged Phase 1 cases — 0bb2dc8bbd
- [x] 2.3 Phase 1 test file unchanged — 0bb2dc8bbd
- [x] 2.4 No API v5 property of domain type `ParsedEpisodeInfo` — 0bb2dc8bbd

#### Manual

- [ ] 2.5 API Docs bot PR diff of `openapi.json` only replaces the parse schema
- [ ] 2.6 CI `build_v5` is green on the pushed commit

### Phase 3: K11, testy charakteryzujące kompletności importu ręcznego

#### Automated

- [x] 3.1 Release baseline is green before any change, with test counts recorded — a5aee17f35
- [x] 3.2 Build passes: `./local-build/build.ps1 -c Release` — a5aee17f35
- [x] 3.3 Manual import completion tests pass (6 tests) — a5aee17f35
- [x] 3.4 Production code untouched in this phase — a5aee17f35

#### Manual

- [x] 3.5 Each new test's expected state matches the current `ManualImportService.cs:639-650` logic — a5aee17f35

### Phase 4: K11, predykat `DownloadImportCompletion` i użycie w `CompletedDownloadService`

#### Automated

- [x] 4.1 Build passes: `./local-build/build.ps1 -c Release` — 192778b6e3
- [x] 4.2 Predicate and automatic import tests pass — 192778b6e3
- [x] 4.3 Inline rule removed from automatic import — 192778b6e3
- [x] 4.4 Existing automatic import tests unchanged — 192778b6e3

#### Manual

- [x] 4.5 Diff of `CompletedDownloadService.cs` touches only lines 227-230 — 192778b6e3

### Phase 5: K11, użycie predykatu w `ManualImportService`

#### Automated

- [x] 5.1 Build passes: `./local-build/build.ps1 -c Release` — b52883322c
- [x] 5.2 Manual import, predicate and automatic import tests pass — b52883322c
- [x] 5.3 Broader regression slice passes — b52883322c
- [x] 5.4 Inline rule removed from manual import — b52883322c
- [x] 5.5 Phase 3 tests unchanged — b52883322c

#### Manual

- [ ] 5.6 CI `build_v5` is green after the human pushes the K11 commits
