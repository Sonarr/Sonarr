---
date: 2026-12-06T13:58:35+01:00
researcher: Claude Code (claude-opus-5-5)
git_commit: 644a2d03d3a9bb37268cb26f52894f2f48c76db9
branch: develop
repository: darmedo/Sonarr
topic: "Paczki wielosezonowe: rozpoznanie, decyzja, pobranie i import release'u z kilkoma sezonami"
tags: [research, codebase, parser, parsing-service, decision-engine, download, tracked-downloads, episode-import, manual-import, migrations, api-v3, api-v5, multi-season]
status: complete
last_updated: 2026-12-06
last_updated_by: Claude Code (claude-opus-5-5)
last_updated_note: "m4l3-2, dwie rundy ast-grep 0.51.3 + grep (sekcja 9): 78 twierdzeń, 64 potwierdzone, 13 doprecyzowanych, 1 obalone. Runda 2 poprawiła kroki 10 i 21, punkty styku z frontendem, konstrukcję testów, B6, B9, B10, B13, I1, I10, I11 i U2"
---

# Badanie: paczki wielosezonowe (import release'u z kilkoma sezonami)

**Data**: 2026-12-06T13:58:35+01:00
**Badacz**: Claude Code (claude-opus-5-5)
**Commit**: 644a2d03d3a9bb37268cb26f52894f2f48c76db9
**Branch**: develop
**Repozytorium**: darmedo/Sonarr (fork `Sonarr/Sonarr`)

## Pytanie badawcze

> Przeanalizuj wybrany przepływ, zwracając szczególną uwagę na powiązane z nim obszary zdefiniowane w
> context/map/repo-map.md. Trzech równoległych sub-agentów: (1) trace e2e od entry pointu przez warstwy do zapisu/odczytu
> i z powrotem, z `file:line` i diagramem Mermaid; (2) luki w testach na tej ścieżce; (3) blast radius: szew
> interfejsu, warstwy generowane, model, migracje, testy, graf statyczny połączony z co-change z gita. Tylko analiza
> stanu obecnego. Raport z sekcjami Feature overview i Technical debt. Oddziel evidence od inference i unknown.

**Zakres:** strefa 4 mapy, „Paczki wielosezonowe” (`context/map/repo-map.md:225-234`), oraz strefy, przez które ta
funkcja przechodzi: 1 (śledzenie pobrań i ponawianie, `repo-map.md:183-196`), 2 (import, `repo-map.md:198-208`) i 5
(migracje, `repo-map.md:236-245`). Bez zmian w kodzie produkcyjnym.

**Konwencja dowodów:**
- Tekst w sekcjach 1–4 to **dowód** (E): przeczytany kod na HEAD, `git` albo graf NDepend, z kotwicą.
- Interpretacje mają numery **I1…** i są zebrane w [sekcji 6](#6-interpretacja-inference).
- Białe plamy mają numery **U1…** i są zebrane w [sekcji 7](#7-białe-plamy-unknown).
- Liczby strukturalne pochodzą z `grep`/`rg` i z grafu NDepend. Twierdzenia strukturalne zweryfikowano potem ast-grepem
  0.51.3 w dwóch rundach, z niezależnym grepem dla każdego wyniku, także zerowego
  ([sekcja 9](#9-weryfikacja-ast-grep-m4l3-2)).

## Podsumowanie

- **Projekt funkcji to „grab ręcznie, import automatycznie”.** Specyfikacja `MultiSeasonSpecification` odrzuca
  z typem `Permanent` każdy release, dla którego `IsMultiSeason == true`
  (`src/NzbDrone.Core/DecisionEngine/Specifications/MultiSeasonSpecification.cs:15-23`). Od `fad31c8de5` (2026-11-03) taki
  release, raz pobrany z wyszukiwania interaktywnego, importuje się automatycznie. O tym, czy plik trafi do biblioteki,
  decyduje `MultiSeasonPackSpecification`
  (`src/NzbDrone.Core/MediaFiles/EpisodeImport/Specifications/MultiSeasonPackSpecification.cs:22-58`).
- **Interaktywny grab nie sprawdza odrzuceń.** `DownloadRelease` nie czyta `Rejections`
  (`src/Sonarr.Api.V5/Release/ReleaseController.cs:88-188`, `src/Sonarr.Api.V3/Indexers/ReleaseController.cs:71-169`).
  Komunikat odrzucenia wprost kieruje użytkownika do tej ścieżki (`MultiSeasonSpecification.cs:23`). Kontrakt jest
  niejawny i bez testu ([D4](#4-technical-debt)).
- **Nośnikiem funkcji jest `ParsedEpisodeInfo.SeasonNumbers`** (`src/NzbDrone.Core/Parser/Model/ParsedEpisodeInfo.cs:16`).
  Odwołuje się do niego 49 linii w 15 plikach produkcyjnych, z czego 21 bierze tylko pierwszy sezon, m.in. identyfikacja
  serialu przez scene mapping i `MappedSeasonNumber` (`src/NzbDrone.Core/Parser/ParsingService.cs:72,130,165,202-216`).
- **Testy: rdzeń dobrze pokryty, krawędzie nie.** Parser, `ParsingService.GetMultiSeasonEpisodes`, reguła importu
  i ponawianie per sezon mają testy, które wchodzą w gałęzie wielosezonowe. Nie ma testów dla: limitu głębokości folderów
  (`MultiSeasonPackSpecification.cs:84`), odrzucenia pliku spoza zakresu paczki
  (`MatchesFolderSpecification.cs:64-76`), gałęzi `SceneOrigin == "tvdb"` (`ParsingService.cs:420-423`), bramki
  `InteractiveSearch` w ponawianiu (`RedownloadFailedDownloadService.cs:47-51`), wstecznej zgodności v3 w
  `ReleaseResource`, Discord i Slack ani całego frontendu (0 plików testowych).
- **Blast radius jest szeroki i w większości ukryty:** zmiana jednego pola modelu dotyka 3 równoległych mapowań API
  (v3 ×2, v5), JSON-a w `PendingReleases` (migracja 237), 7 linii w 6 plikach frontendu, które liczą wielosezonowość po swojemu,
  oraz zduplikowanego formatera C# ↔ TS. W 13 commitach funkcji było 115 plików. `openapi.json` dogenerowuje bot
  osobnym commitem; po `368a40acef` (zmiana tylko w Core) trwało to 14 dni, bo filtr workflow nie obejmuje
  `NzbDrone.Core` (`.github/workflows/api_docs.yml:10-16`).
- **Dwie korekty mapy:** cykl `Parser` ↔ `Parser.Model` istnieje od 2017 roku, a funkcja dołożyła tylko drugą krawędź
  powrotną. `MultiSeasonImportFixture` składa 15 prawdziwych klas, a nie 14 ([sekcja 8](#8-korekty-mapy-projektu)).
- **Weryfikacja ast-grep (m4l3-2, dwie rundy):** z 78 twierdzeń strukturalnych 64 potwierdzono, 13 doprecyzowano,
  a 1 obalono (liczba miejsc we frontendzie: 7 linii, nie 5). Runda 1 (38 twierdzeń) doprecyzowała ścieżki grabu
  (`DownloadReport` ma 7 miejsc wywołania, w tym grab pending z kolejki), filtr przed pending, listę migracji wołających
  parser, zapis `ReleaseType` w historii i SignalR kolejki. Runda 2 (40 twierdzeń) dodała, że `IsQualifiedReport`
  wymaga też odcinków, ponawianie ma 4 bramki i 3 miejsca `Push`, string `ReleaseType` czytają 4 miejsca (nie 1),
  frontend ma 7 plików spoza listy, a handlerów `EpisodeImportedEvent` jest 8. Jednego pliku testowego ast-grep nie
  parsuje poprawnie, więc dla niego rozstrzyga grep ([sekcja 9](#9-weryfikacja-ast-grep-m4l3-2)).

## 1. Feature overview

### Co to jest

Paczka wielosezonowa to jeden release albo jedno pobranie z kilkoma sezonami serialu, np. `Series.Title.S01-S03.1080p`.
Funkcja przecina cały łańcuch `Parser → DecisionEngine → Download → MediaFiles` (`repo-map.md:12-13`). Model niesie
listę sezonów (`ParsedEpisodeInfo.SeasonNumbers`), a `IsMultiSeason` to `SeasonNumbers.Count > 1`
(`ParsedEpisodeInfo.cs:24`).

### Historia

| Data | Commit | Autor | Zmiana |
|---|---|---|---|
| 2019-04-27 | `7991ed0154` | Mark McDowall | „New: Reject multi-season releases” |
| 2026-02-16 | `f91ebd4c07` | Mark McDowall | „New: Do not automatically import multi-season releases” |
| 2026-09-11 | `368a40acef` | Ion Bazan | pełny zakres sezonów w parserze, `SeasonNumbers` obok starego `SeasonNumber` |
| 2026-09-16 | `77ef058dca` | Jonza | paczki anime nazwane tytułem sezonu |
| 2026-10-04 | `da7fa1f8d7` | Nilo Silva | paczki anime z prefiksem grupy |
| 2026-10-11 | `b0bde26f81` | Ion Bazan (współautor Bogdan) | odcinki z wielu sezonów w `ParsingService`, specyfikacje wyszukiwania |
| 2026-10-21 | `8f8226786b` | Ion Bazan | usunięcie `SeasonNumber`, migracja 237 |
| 2026-10-30 | `9ad65e1e6b` | Ion Bazan | wyświetlanie każdego sezonu: kolejka v5, powiadomienia, `SeasonNumbersFormatter`, `FindSceneMappings` |
| 2026-10-30 | `39cc101890` | Ion Bazan | `ReleaseType.MultiSeasonPack` (Custom Formats, filtry UI) |
| 2026-10-30/31 | `8545d06e45`, `1222907baa` | Mark McDowall, Bogdan | wyszukiwanie wielu sezonów w BTN i HDBits |
| 2026-10-31 | `162dcb5834` | Mark McDowall | odrzucanie release'ów i importów pasujących do wielu seriali |
| 2026-11-03 | `fad31c8de5` | Ion Bazan | import paczek wielosezonowych (zamyka #8938) |
| 2026-11-17 | `21041246bf` | Ion Bazan | folder sezonu dla zagnieżdżonych plików anime |
| 2026-11-19 | `035d4c2c65` | Bogdan | wyświetlanie numerów sezonów w wyniku parsowania |

Ion Bazan jest autorem 7 z 13 commitów funkcji z tej tabeli (bez dwóch pierwszych wierszy). Zgadza się to z mapą:
„wiedza głównie u jednej osoby spoza rdzenia” (`repo-map.md:234`).

### Ścieżka krok po kroku

**[MS]** to gałąź specyficzna dla paczek wielosezonowych. **[shared]** to kod ogólny, przez który funkcja przechodzi.

| # | Krok | Kotwica | Rodzaj |
|---|---|---|---|
| 1 | Parsowanie tytułu, pętla po `ReportTitleRegex` | `src/NzbDrone.Core/Parser/Parser.cs:721`, `:787-796` | shared |
| 2 | Regex „Multi-season pack” (powtarzana grupa `season`) i wariant anime | `Parser.cs:220-222`, `Parser.cs:96-98` | MS |
| 3 | Wypełnienie `SeasonNumbers`: distinct i sortowanie (`:1154`); 1 albo więcej niż 2 sezony dają listę bez zmian (`:1156-1158`); dokładnie 2 sezony dają pełny zakres `Enumerable.Range` (`:1160-1162`); brak sezonu daje `[1]` i `IsMiniSeries` (`:1164-1168`) | `Parser.cs:1142-1168` | MS |
| 4 | Wartości pochodne: `IsMultiSeason` (`:24`), `ReleaseType.MultiSeasonPack` przy `FullSeason && IsMultiSeason` (`:109-111`), `ToString` przez `SeasonNumbersFormatter` (`:128`) | `ParsedEpisodeInfo.cs` | MS |
| 5 | Mapowanie: `Map` bierze pierwszy sezon do scene mappingu i `MappedSeasonNumber` (`:202-216`) | `ParsingService.cs:200` | shared |
| 6 | `GetEpisodes` przy `FullSeason && IsMultiSeason` woła `GetMultiSeasonEpisodes`: mappingi per sezon z `FindSceneMappings`, numeracja scene albo tvdb per sezon (`:420-435`), `DistinctBy` (`:440`) | `ParsingService.cs:293-300`, `:408-441`; `src/NzbDrone.Core/DataAugmentation/Scene/SceneMappingService.cs:128-155` | MS |
| 7 | Decyzja: `GetDecisions` (`:58`), `ParseTitle` (`:80`), `Map` (`:100`), specyfikacje grupowane po priorytecie (`:203-220`) | `src/NzbDrone.Core/DecisionEngine/DownloadDecisionMaker.cs` | shared |
| 8 | `MultiSeasonSpecification`: `Default`, `Permanent`, odrzucenie `MultiSeason`. Spec nie czyta źródła wyszukiwania, więc odrzuca też w wyszukiwaniu interaktywnym | `MultiSeasonSpecification.cs:15-23` | MS |
| 9 | Specyfikacje wyszukiwania przepuszczają paczkę zawierającą szukany sezon (`Contains`) | `src/NzbDrone.Core/DecisionEngine/Specifications/Search/SeasonMatchSpecification.cs:33-37`, `SingleEpisodeSearchMatchSpecification.cs:47-51` | MS |
| 10 | Ścieżka automatyczna (RSS, wyszukiwanie, push): `IsQualifiedReport` przepuszcza tylko `Approved \|\| TemporarilyRejected` z co najmniej jednym odcinkiem (`:164`), a `Rejected` oznacza „jest odrzucenie `Permanent`”. Dla `IsMultiSeason == true` nie ma więc grabu ani wpisu do pending. `_pendingReleaseService.Add`/`AddMany` są wołane w 3 miejscach w 2 metodach, każde po tym filtrze: `:121` w `ProcessDecisions` (filtr `GetQualifiedReports`, `:40`) oraz `:141` i `:150` w `ProcessDecision` (`:127`, filtr `IsQualifiedReport`, `:134`), którą woła push release'ów (`ReleasePushController` V3 `:73`, V5 `:77`) | `src/NzbDrone.Core/Download/ProcessDownloadDecisions.cs:161-165`; `src/NzbDrone.Core/DecisionEngine/DownloadDecision.cs:22-27` | shared |
| 11 | Ścieżka interaktywna: `GET /api/v5/release` (`:192`, `GetSeasonReleases` `:233-241`) zapisuje `RemoteEpisode` w cache na 30 min (`:282`). `POST` → `DownloadRelease` (`:88-188`) → `DownloadReport` (`:179`) bez sprawdzania `Rejections`. UI pyta o potwierdzenie tylko przy `!downloadAllowed` | `ReleaseController.cs` (V5); V3: `:71-169`, `:160`; `frontend/src/InteractiveSearch/InteractiveSearchResult.tsx:62-73` | shared |
| 12 | Grab: `DownloadService.DownloadReport` → `EpisodeGrabbedEvent`; historia zapisuje wiersz Grabbed na każdy odcinek ze wszystkich sezonów, z `ReleaseType` | `src/NzbDrone.Core/Download/DownloadService.cs:55`, `:186/:197`; `src/NzbDrone.Core/History/HistoryService.cs:144-146`, `:180` | shared |
| 13 | Śledzenie: `ProcessClientItem` (`:119-142`); `TrackDownload` ponownie parsuje tytuł (`:131`) i mapuje (`:135-137`), co prowadzi do kroku 6; fallback z historii (`:140-167`) | `src/NzbDrone.Core/Download/TrackedDownloads/DownloadMonitoringService.cs:64`; `TrackedDownloadService.cs:98` | shared |
| 14 | Import automatyczny: `Check` → `ImportPending` (`:140`) → `Import` (`:143`); `ProcessFolder` (`:180`) → `GetImportDecisions` (`:209`) → `Import` (`:210`). Twardą blokadę wielosezonową w obu serwisach usunął `fad31c8de5` | `src/NzbDrone.Core/Download/CompletedDownloadService.cs:72-143`; `src/NzbDrone.Core/MediaFiles/DownloadedEpisodesImportService.cs:180-210` | shared |
| 15 | Decyzja importu: `ReleaseType` z pobrania, folderu albo pliku (`:119-122`); puste `Episodes` dają odrzucenie przed specyfikacjami (`:126-139`); `AggregateEpisodes` nie bierze info z `FullSeason` jako źródła odcinków (`:38`, `:44`) | `src/NzbDrone.Core/MediaFiles/EpisodeImport/ImportDecisionMaker.cs:69-160`; `Aggregation/Aggregators/AggregateEpisodes.cs:35-48` | shared |
| 16 | `MultiSeasonPackSpecification`: pominięcie `ExistingFile` (`:24`), wykrycie paczki z info pobrania albo folderu (`:29-35`), odrzucenie pliku bez własnego sezonu (`:37-42`, `HasOwnSeason` `:60-78`), dla plików tylko z numeracją absolutną: sezon z folderu, do 3 poziomów w górę (`:13`, `:80-108`), i odrzucenie przy niezgodności (`:44-55`) | `MultiSeasonPackSpecification.cs` | MS |
| 17 | `MatchesFolderSpecification`: odcinki folderu obejmują wszystkie sezony paczki, a plik spoza nich dostaje `EpisodeUnexpected` | `src/NzbDrone.Core/MediaFiles/EpisodeImport/Specifications/MatchesFolderSpecification.cs:55-76` | shared |
| 18 | Zapis: `ImportApprovedEpisodes.Import` → `MediaFileService.Add` (insert `EpisodeFiles`, `EpisodeFileAddedEvent`) → `EpisodeService` ustawia `Episodes.EpisodeFileId` → `EpisodeImportedEvent` | `src/NzbDrone.Core/MediaFiles/EpisodeImport/ImportApprovedEpisodes.cs:57`, `:149`, `:170`; `src/NzbDrone.Core/MediaFiles/MediaFileService.cs:43-48`; `src/NzbDrone.Core/Tv/EpisodeService.cs:304-308` | shared |
| 19 | Weryfikacja: liczba zaimportowanych odcinków ≥ liczba odcinków `RemoteEpisode` ze wszystkich sezonów daje `DownloadCompletedEvent`; w przeciwnym razie ostrzeżenia per plik i `ImportBlocked` | `CompletedDownloadService.cs:225-248`, `:202-221`, `:348-364` | shared |
| 20 | Import ręczny: `GetMediaFiles` (`:116`) uruchamia specyfikacje; `ReprocessItem` z wybranymi odcinkami usuwa odrzucenie `MultiSeason` (`:198-203`); `Execute` (`:505`): nieśledzone importy grupowane po `(SeriesId, SeasonNumber)` (`:605-616`), śledzone kończy `allEpisodesImported` (`:639-649`) | `src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs` | MS (filtr), shared |
| 21 | Porażka: `DownloadFailedEvent` → 3 bramki (`:35-51`: `SkipRedownload`, `AutoRedownloadFailed`, `InteractiveSearch` `:47`) → skrót dla jednego odcinka (`:53-60`, paczki nie dotyczy) → grupowanie po sezonie (`:64-82`): pełny sezon daje `SeasonSearchCommand` (`:72`), reszta jeden `EpisodeSearchCommand` (`:88`) | `src/NzbDrone.Core/Download/FailedDownloadService.cs:138-159`; `src/NzbDrone.Core/Download/RedownloadFailedDownloadService.cs:33-89` | MS |
| 22 | Odczyt: kolejka v5 grupuje odcinki po sezonie (`QueueResource.Seasons`), kolejka v3 ma wiersz na odcinek; powiadomienia formatują listę sezonów | `src/Sonarr.Api.V5/Queue/QueueResource.cs:57-66`, `QueueSeasonResource.cs:3-8`; `src/NzbDrone.Core/Queue/ObsoleteQueueService.cs:45-58`; `src/NzbDrone.Core/Notifications/NotificationService.cs:65-81`, `:225`, `:269`; `Discord/Discord.cs:731-735`; `Slack/Slack.cs:287-291` | MS |
| 23 | Stare wiersze `PendingReleases`: migracja 237 odtwarza `seasonNumbers` z tytułu żywym parserem (`:43`) i usuwa `seasonNumber` (`:57`) | `src/NzbDrone.Core/Datastore/Migration/237_pending_releases_season_numbers.cs:26-69` | MS |

### Diagram

```mermaid
flowchart TD
  A["Tytuł release'u, np. Series.S01-S03"] --> P["Parser.ParseTitle Parser.cs:721<br/>SeasonNumbers :1142-1168<br/>IsMultiSeason, FullSeason"]
  P --> M["ParsingService.Map :200<br/>GetEpisodes :293 → GetMultiSeasonEpisodes :408"]
  M --> D["DownloadDecisionMaker :58 / :203"]
  D --> MS["MultiSeasonSpecification :20-23<br/>Reject MultiSeason, Permanent"]
  MS --> SRC{"Źródło"}
  SRC -->|"RSS, wyszukiwanie auto, push"| AUTO["IsQualifiedReport ProcessDownloadDecisions :164<br/>brak grabu, brak pending"]
  SRC -->|"GET /api/v5/release"| CACHE["ReleaseController V5 :192, cache :282"]
  CACHE -->|"POST /api/v5/release, Rejections nieczytane :88-179"| G["DownloadService.DownloadReport :55<br/>EpisodeGrabbedEvent"]
  G --> H[("History: wiersz Grabbed na odcinek<br/>HistoryService :146, ReleaseType :180")]
  G --> T["DownloadMonitoringService :119-142<br/>TrackedDownloadService.TrackDownload :98"]
  T --> CC["CompletedDownloadService.Check :72<br/>Import :143"]
  CC --> I["DownloadedEpisodesImportService.ProcessFolder :180<br/>ImportDecisionMaker :69 / :109"]
  I --> MSP{"MultiSeasonPackSpecification :22"}
  MSP -->|"plik ma własny sezon"| AP["ImportApprovedEpisodes :57<br/>EpisodeFiles insert, Episodes.EpisodeFileId<br/>EpisodeImportedEvent :170"]
  MSP -->|"brak sezonu :41 / niezgodny folder :53"| BL["ImportBlocked :202-221<br/>ManualInteractionRequiredEvent"]
  AP --> V{"VerifyImport :227-230<br/>wszystkie odcinki wszystkich sezonów?"}
  V -->|"tak"| DC["DownloadCompletedEvent :244"]
  V -->|"nie"| BL
  BL --> MI["ManualImportService<br/>ReprocessItem usuwa MultiSeason :201<br/>Execute :505"]
  MI --> DC
  T -->|"pobranie nieudane"| F["FailedDownloadService :138-159"]
  F --> RD["RedownloadFailedDownloadService :33<br/>per sezon :64 → SeasonSearchCommand :72"]
  RD -->|"SeasonSearch"| D
  DC --> N["NotificationService :225, Discord :735, Slack :291<br/>SeasonNumbersFormatter"]
  T --> Q["QueueService → V5 QueueResource.Seasons :57-66<br/>frontend QueueRow"]
```

### Punkty styku z frontendem

Frontend woła `/api/v5` (`frontend/src/Utilities/Fetch/fetchJson.ts:37`). Jedyny wyjątek, `/api/v3` dla akcji dostawców
(`Settings/useProviderOptions.ts:77`), leży poza ścieżką funkcji. SignalR kolejki nie niesie numerów sezonów.
W `Queue/` obu API jest 10 wywołań `BroadcastResourceChange`: 8 w `QueueController` i `QueueDetailsController` wysyła
`ModelAction.Sync` bez danych (V5 `QueueController.cs:426,432`, `QueueDetailsController.cs:68,74`; V3 `:406,412`,
`:66,72`), a 2 w `QueueStatusController` wysyłają `QueueStatusResource` (V5 `:65`, V3 `:72`), który ma tylko liczniki
i flagi (`src/Sonarr.Api.V5/Queue/QueueStatusResource.cs:7-13`).

| Obszar | Pliki |
|---|---|
| Kolejka | `Activity/Queue/QueueRow.tsx:232,244`, `EpisodeCellContent.tsx:24-25`, `EpisodeTitleCellContent.tsx:50`, `Details/QueueDetailsProvider.tsx:120`, `typings/Queue.ts:25-31,54` |
| Wyszukiwanie interaktywne | `InteractiveSearch/useReleases.ts:262-264` (filtr `multiSeason`), `InteractiveSearchResult.tsx:62-73`, `InteractiveSearchCard.tsx:59,98,101` i `InteractiveSearchReleaseRow.tsx:46,86,89` (przekazują `seasonNumbers` do `ReleaseSceneIndicator`), `ReleaseSceneIndicator.tsx:38`, `OverrideMatch/OverrideMatchModalContent.tsx:71,252` |
| Import interaktywny | `InteractiveImport/Episode/SelectEpisodeModalContent.tsx:67-77`, `Season/SelectSeasonModalContent.tsx`, `ReleaseType.ts:6`; przekazywanie listy sezonów: `Episode/SelectEpisodeModal.tsx`, `Season/SelectSeasonModal.tsx`, `Interactive/InteractiveImportRow.tsx:584`, `Interactive/InteractiveImportModalContent.tsx:1019` (te dwa przekazują listę jednoelementową) |
| Pozostałe | `Season/formatSeasonNumbers.ts:3-21`, `Parse/ParseResult.tsx`, `Episode/getReleaseTypeName.ts:14` |

## 2. Pokrycie testami

Analiza statyczna: test „pokrywa” gałąź, gdy jego dane wejściowe naprawdę w nią wchodzą. Testów nie uruchamiano
(build blokuje SAC), więc pokrycie w działaniu jest nieznane (U1).

### Tabela

| Produkcja | Test | Werdykt |
|---|---|---|
| Regex i zakres sezonów, `Parser.cs:220-222`, `:1154-1162` | `src/NzbDrone.Core.Test/ParserTests/SeasonParserFixture.cs:112-136` (14 przypadków), `:138-147` | pokryte; brak przypadku negatywnego dla tokenów zaraz po sezonie (I5) |
| `Parser.ParseSeasonFolder`, `Parser.cs:702-719` | tylko pośrednio: `MultiSeasonPackSpecificationFixture.cs:117-151`; `ParseSeasonFolder` w projektach testowych: 0 plików | częściowo |
| `IsMultiSeason`, `ReleaseType`, `ToString` (`ParsedEpisodeInfo.cs:24,95-129`) | `SeasonParserFixture.cs:134,145`; `ParsedEpisodeInfoFixture.cs:51-69`; `CustomFormats/.../ReleaseTypeFixture.cs` | pokryte |
| `SeasonNumbersFormatter.cs:8-23` | `SeasonNumbersFormatterFixture.cs:10-26` | częściowo: pusta lista (`.Last()` w `:17` rzuca) bez testu (I9) |
| `GetEpisodes` → `GetMultiSeasonEpisodes` (`ParsingService.cs:293-300`, `:408-441`) | `ParserTests/ParsingServiceTests/GetEpisodesFixture.cs:588-718` | częściowo: gałąź `SceneOrigin == "tvdb"` (`:420-423`) bez testu, `SceneOrigin` w fixture: 0 trafień |
| `FindSceneMappings` (`SceneMappingService.cs:128-155`) | `SceneMappingServiceFixture.cs:380,399,415` | częściowo: wczesne returny bez testu |
| `MultiSeasonSpecification.cs:20-26` | `MultiSeasonSpecificationFixture.cs:44,52,61` (także odrzucenie w interaktywnym) | pokryte |
| `SeasonMatchSpecification.cs:33-43`, `SingleEpisodeSearchMatchSpecification.cs:47-57` | `SeasonMatchSpecificationFixture.cs:31-54`; `SingleEpisodeSearchMatchSpecificationTests/StandardEpisodeSearch.cs:86,100` | częściowo: fallback do `MappedSeasonNumber` przy pustych `SeasonNumbers` bez testu |
| `MultiSeasonPackSpecification`: `ExistingFile`, wykrycie, `null`, daily, absolutna (anime / nie-anime), mini-series, sezon folderu zgodny / niezgodny | `MultiSeasonPackSpecificationFixture.cs:46-155` | pokryte |
| `MultiSeasonPackSpecification`: brak sezonów bez mini-series (`:77`), wyczerpanie limitu głębokości 3 (`:84`) | brak | niepokryte |
| `AggregateEpisodes.cs:37-48` | `AggregateEpisodesFixture.cs:58` (info pobrania i folderu naraz) | częściowo: brak wariantów „tylko pobranie” i „tylko folder” |
| `MatchesFolderSpecification.cs:64-76` z folderem wielosezonowym | tylko „accept” jako prawdziwa klasa w `MultiSeasonImportFixture`; w `MatchesFolderSpecificationFixture` 0 wejść wielosezonowych | częściowo: odrzucenie pliku spoza paczki bez testu |
| Import po usunięciu blokad (`DownloadedEpisodesImportService.cs:209`) | `DownloadedEpisodesImportServiceFixture.cs:509` `should_import_all_video_files_if_download_is_multi_season` | pokryte |
| `CompletedDownloadService.Import` z paczką | `MultiSeasonImportFixture.cs:171-227`; `CompletedDownloadServiceTests/ImportFixture.cs:342,356` | częściowo: jeden wynik odrzucony przez `MultiSeason` (`:187-200` → `RejectedImportService`) bez testu |
| `TrackedDownloadService.cs:131-167` | 0 wejść wielosezonowych w `TrackedDownloadServiceFixture` | niepokryte dla paczek (kod nie ma gałęzi wielosezonowej) |
| `RedownloadFailedDownloadService.cs:62-89` | `RedownloadFailedDownloadServiceFixture.cs:108,121,132` (żaden, same pełne, mieszane) | pokryte; bramki `SkipRedownload` (`:35-39`) i `InteractiveSearch` (`:47-51`) bez testu (`InteractiveSearch\|SkipRedownload` w fixture: 0) |
| `PendingReleaseService.cs:286,300` (`SequenceEqual`), `:383` | `RemovePendingFixture`, `RemovePendingObsoleteFixture.cs:73-148`: tylko jeden sezon | częściowo / `:383` niepokryte |
| Filtr w `ManualImportService.cs:198-203` | `ManualImportServiceFixture.cs:62,70` | pokryte |
| Migracja 237 | `237_pending_releases_season_numbersFixture.cs:36-98` (8 testów, prawdziwa baza) | pokryte; brak: kilka wierszy naraz, `"seasonNumbers": null` |
| Round-trip JSON `SeasonNumbers` | `Datastore/Converters/EmbeddedDocumentConverterFixture.cs:31` | pokryte |
| V5 `QueueResource.Seasons` | `NzbDrone.Api.Test/v5/Queue/QueueResourceFixture.cs:13,35` | częściowo: `BeEquivalentTo` nie sprawdza kolejności (`:27`), `Episodes == null` bez testu |
| V3 `Parse/ParsedEpisodeInfoResource.cs:56-65` | `NzbDrone.Api.Test/v3/Parse/ParsedEpisodeInfoResourceFixture.cs:12,22` | pokryte |
| V3 `Indexers/ReleaseResource.cs:124-125`, V5 `Release/ParsedEpisodeInfoResource.cs:33` | `ReleaseResource` w projektach testowych API: 0 plików | niepokryte |
| `NotificationService` grab i `DownloadCompletedEvent` | `NotificationServiceFixture.cs:73-109` | częściowo: `UntrackedDownloadCompletedEvent` w `NzbDrone.Core.Test`: 0 |
| Discord, Slack | `Discord\|Slack` w `NzbDrone.Core.Test`: 0 plików | niepokryte |
| BTN, HDBits: wyszukiwanie sezonu | `BroadcastheNetRequestGeneratorFixture.cs:131`, `HDBitsRequestGeneratorFixture.cs:61` | pokryte; warianty anime: 0 |
| Frontend | `git ls-files frontend` z `.test.`/`.spec.`: 0; `package.json` bez skryptu testów | niepokryte, brak runnera |

### Najważniejsze luki według skutku

1. **Plik w złym sezonie (anime):** limit głębokości 3 w `GetFolderSeason` (`MultiSeasonPackSpecification.cs:84`).
   Gdy folder „Season N” leży wyżej, specyfikacja nie znajduje sezonu i przyjmuje mapowanie absolutne (I6).
2. **Plik spoza zakresu paczki:** odrzucenie `EpisodeUnexpected` (`MatchesFolderSpecification.cs:64-76`) to jedyny
   strażnik „S04E01 w paczce S01-S03” wśród 6 specyfikacji z `MultiSeasonImportFixture` (pozostałych 9 nie
   sprawdzano pod tym kątem) i nie ma testu dla folderu wielosezonowego.
3. **Złe źródło numeracji jednego sezonu:** gałąź `SceneOrigin == "tvdb"` (`ParsingService.cs:420-423`).
4. **Pętla ponowień:** bramka `InteractiveSearch` (`RedownloadFailedDownloadService.cs:47-51`) decyduje, czy nieudana
   paczka wypuści po jednym `SeasonSearchCommand` na pełny sezon (`:72-76`). Domyślnie
   `AutoRedownloadFailedFromInteractiveSearch = true` (`src/NzbDrone.Core/Configuration/ConfigService.cs:155`).
5. **Paczka z jednym plikiem odrzuconym:** gałąź `importResults.Count == 1` (`CompletedDownloadService.cs:187-200`)
   oddaje decyzję do `RejectedImportService` bez testu dla paczki.
6. **Migracja 237 z `"seasonNumbers": null`** (`237_pending_releases_season_numbers.cs:41,57`): I7.

### Konstrukcja testów

- **`MultiSeasonImportFixture` to ukryty test integracyjny.** Ma 14 wywołań `Mocker.Resolve<>`
  (`src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs:144-167`) i `Subject`
  `CompletedDownloadService` (`:29`), czyli 15 prawdziwych klas, do tego statyczne `Parser` i `SceneChecker`.
  - Używa 6 z 15 specyfikacji importu (`:157-162`; implementacji `IImportDecisionEngineSpecification` jest 15) i 3
    agregatorów (`:148-150`).
  - `RemoteEpisode.Episodes` ustawia z góry (`:75`), więc mapowanie śledzonego pobrania jest pominięte.
  - Zdarzenia trafiają do mocka `IEventAggregator`, repozytoria i dysk są mockami. Bez magistrali, bazy i dysku.
  - Asercja na tekście komunikatu (`:209`, `Contains("multi-season pack")`) wiąże test z tekstem w
    `MultiSeasonPackSpecification.cs:41`.
- **Statyczny parser w testach innych obszarów:** `MultiSeasonPackSpecificationFixture.cs:27-28,34,48,84`,
  `AggregateEpisodesFixture.cs` (13 linii, po dwie w każdym teście; wielosezonowy jest `:60-61`),
  `MultiSeasonImportFixture.cs:76,216`. W produkcji
  `MultiSeasonPackSpecification.cs:90,98` woła statyczny `Parser`, którego nie da się zamockować.
- **Mylące nazwy:** test `MultiSeasonPackSpecificationFixture.cs:81` („file_has_no_season”) trafia w gałąź mini-series;
  plik `AggregateEpisodesFixture.cs` zawiera klasę `AugmentEpisodesFixture`.
- **Prawdziwa baza:** w tej ścieżce tylko fixture migracji 237 (`MigrationTest<T>`), na SQLite albo Postgresie zależnie od
  środowiska.

## 3. Blast radius

### Graf statyczny (NDepend, `C:\Users\dariu\AppData\Local\Temp\nd-graph.json`)

Graf zbudowano z commita `6043407`. `git log 6043407..HEAD -- src/` jest pusty, więc dla `src/` odpowiada HEAD. Nie
zawiera projektów testowych ani akcesorów auto-właściwości, dlatego dostęp do `SeasonNumbers` policzono grepem.

| Cel | Zależni bezpośredni | Rozkład |
|---|---|---|
| `ParsedEpisodeInfo` (typ) | 96 typów | MediaFiles 19, DecisionEngine 19, Extras 9, Download 9, Parser 7, CustomFormats 7, Api.V5 7, Api.V3 5, Notifications 4, migracje 3 (203, 204, 237), Queue 2, inne po 1 |
| `ReleaseType` (enum) | 44 typy | Api.V5 11, Api.V3 9, MediaFiles 7, CustomFormats 4, inne |
| `SeasonNumbersFormatter` | 4 metody | `ParsedEpisodeInfo.cs:128`, `NotificationService.cs:81`, `Discord.cs:735`, `Slack.cs:291` |
| `MultiSeasonPackSpecification`, `MultiSeasonSpecification` | 0 | tylko przez DI: `IEnumerable<>` w `ImportDecisionMaker.cs:35` (15 implementacji) i `DownloadDecisionMaker.cs:33` (38 implementacji). W imporcie jedno wywołanie `EvaluateSpec` po całej liście (`ImportDecisionMaker.cs:103`), a w nim `spec.IsSatisfiedBy` (`:189`) |

**Grep (pliki nie-testowe w `src/`, `grep -rnw --include=*.cs`):**
- `IsMultiSeason`: 12 linii. 2 definicje (`ParsedEpisodeInfo.cs:24`, `Sonarr.Api.V3/Parse/ParsedEpisodeInfoResource.cs:24`),
  3 w migracji 161 (2 deklaracje w zamrożonych DTO, `161_remove_plex_hometheater.cs:94,148`, i odczyt `:53`) oraz 7 odczytów: `ParsedEpisodeInfo.cs:111`,
  `ParsingService.cs:297`, `MultiSeasonSpecification.cs:20`, `MultiSeasonPackSpecification.cs:29,30,98`, V3
  `ParsedEpisodeInfoResource.cs:65`.
- `SeasonNumbers`: 58 linii w 20 plikach. 9 linii w 5 plikach to inna właściwość, `SeasonType.SeasonNumbers`. Zostaje
  49 linii w 15 plikach. 21 z nich bierze tylko pierwszy sezon (wzorzec `SeasonNumbers\.(First|FirstOrDefault)\(`):
  11 w `ParsingService.cs` (m.in. `:72,130,165,202`), 5 w `ParsedEpisodeInfo.cs`, `Parser.cs:715`,
  `DownloadDecisionMaker.cs:106`, `PendingReleaseService.cs:383`, V3 `ReleaseResource.cs:124`, V3
  `ParsedEpisodeInfoResource.cs:57`. Do tego migracja 237 porównuje pierwszy element lokalnej kopii listy
  (`parsedSeasonNumbers[0]`, `237_pending_releases_season_numbers.cs:45`). Żadne z tych wywołań nie jest rozbite na kilka
  linii (grep `SeasonNumbers\s*$`: 0).

### Co musi zmienić się razem

| # | Element | Musi zmienić się razem z | Rodzaj | Źródło |
|---|---|---|---|---|
| B1 | Kształt `SeasonNumbers` (`ParsedEpisodeInfo.cs:16`) | 49 linii w 15 plikach (wyżej); 116 linii w 25 plikach testowych, najwięcej `GetEpisodesFixture` (26), `TrackedDownloadServiceFixture` (16), `MatchesFolderSpecificationFixture` (11) | ręczna | grep |
| B2 | Persystencja tego pola | `PendingRelease.cs:12`, `TableMapping.cs:205` (`EmbeddedDocumentConverter<ParsedEpisodeInfo>`); nowa migracja JSON na wzór 237; `EmbeddedDocumentConverterFixture` | ręczna | graf + git |
| B3 | API v3 | `Parse/ParsedEpisodeInfoResource.cs:15-16,56-57,65`; `Indexers/ReleaseResource.cs:34-35,124-125`. Oba utrzymują `seasonNumber` = pierwszy sezon albo -1 | ręczna, ukryta (kopia) | graf + git |
| B4 | API v5 | `Release/ParsedEpisodeInfoResource.cs:12,33` (ręcznie); `Parse/ParseResource.cs:13` wystawia domenowy `ParsedEpisodeInfo` wprost, więc każda zmiana modelu zmienia kontrakt `/api/v5/parse` | ręczna + ukryta | graf + openapi |
| B5 | `openapi.json` v3 i v5 | regeneruje bot (`.github/workflows/api_docs.yml`) | regeneracja | git |
| B6 | Frontend dla pola | `useReleases.ts:67,262-264`, `InteractiveSearchCard.tsx:59,98,101`, `InteractiveSearchReleaseRow.tsx:46,86,89`, `Parse/ParseModel.ts:20,27`, `ParseResult.tsx`, `ReleaseSceneIndicator.tsx`, `OverrideMatchModalContent.tsx:71,252` | ręczna, ukryta (brak generatora typów) | git + grep + ast-grep |
| B7 | Definicja „wielosezonowości” | backend: `ParsedEpisodeInfo.cs:24` i `:111`; frontend liczy własne warunki w 7 liniach w 6 plikach: `useReleases.ts:264` (`fullSeason && seasonNumbers.length > 1`), `QueueRow.tsx:244` (`seasons.length > 1`), `SelectEpisodeModalContent.tsx:67,102`, `ReleaseSceneIndicator.tsx:38`, `OverrideMatchModalContent.tsx:252`, `Parse/ParseResult.tsx:86` | ukryta | ast-grep + grep |
| B8 | `ReleaseType.MultiSeasonPack` (`ReleaseType.cs:19`, wartość 4) | 4 pliki TS (`InteractiveImport/ReleaseType.ts:6`, `getReleaseTypeName.ts:14`, `ReleaseTypeFilterBuilderRowValue.tsx:33`, `SelectReleaseTypeModalContent.tsx:41`), `en.json:1548`, enum w openapi | ręczna + regeneracja | graf + git |
| B9 | `ReleaseType` jako dane | historia jako string (`ReleaseType.ToString()` w 5 miejscach: `HistoryService.cs:180,233,297,330,360`) ↔ 4 odczyty `Enum.TryParse` (`GrabbedReleaseInfo.cs:26`, `BlocklistService.cs:152`, `CustomFormatCalculationService.cs:93`, `ImportApprovedEpisodes.cs:102`); int w `EpisodeFiles`/`Blocklist` (`203_release_type.cs:17-18`) ↔ SQL `SeriesStatisticsRepository.cs:102` (SQLite) / `:113` (Postgres); CF `ReleaseTypeSpecification.cs:35`; `CustomScript.cs:88,139,190`; webhook `WebhookGrabbedRelease.cs:49` | ukryta (string, int, SQL, odbiorcy zewnętrzni) | grep + ast-grep |
| B10 | `SeasonNumbersFormatter` | 4 metody (wyżej); duplikat logiki w `frontend/src/Season/formatSeasonNumbers.ts:3-21` z kluczami `SeasonListToken`, `SeasonRangeToken` (dodane w `9ad65e1e6b`) i starszym `SeasonNumberToken` w `en.json` | ręczna, ukryta (duplikat) | graf + git |
| B11 | Reguła importu | `ImportRejectionReason.cs:41` ↔ filtr `ManualImportService.cs:201`; `Parser.ParseSeasonFolder`/`ParseTitle` (`MultiSeasonPackSpecification.cs:90,98`); `GetMultiSeasonEpisodes` | ukryta (DI + enum) | graf + git |
| B12 | Reguła grabu | `DownloadRejectionReason.cs:47`; ponawianie per sezon (`RedownloadFailedDownloadService.cs:64-76`); niejawny kontrakt grabu interaktywnego (`ReleaseController` V3 i V5) | ukryta (DI) | graf + kod |
| B13 | Kolejka v5 | `QueueResource.cs:57-66`, `QueueSeasonResource.cs` ↔ `typings/Queue.ts:25-31,54` ↔ `QueueRow.tsx`, `EpisodeCellContent.tsx`, `Details/QueueDetailsProvider.tsx:120`; `QueueResourceFixture` | ręczna + regeneracja | git + ast-grep |
| B14 | Regexy `Parser.cs` | 8 wywołań statycznego parsera w 6 migracjach: `Parser.Parser.ParseTitle` w `203_release_type.cs:41`, `204_add_release_hash.cs:50,55`, `237_pending_releases_season_numbers.cs:43`; `Parser.Parser.NormalizeTitle` w `053_add_series_sorttitle.cs:30`; `LanguageParser` w `195_…:32`, `198_…:65,74` | ukryta (w czasie) | graf (11 krawędzi migracje → `Parser`) + ast-grep + grep |
| B15 | Teksty UI | 6 kluczy w `en.json`; tłumaczenia dopisuje Weblate (ca, nl, pl, pt_BR w `e45e2e375f`, `71e95b541e`) | regeneracja | git |

### Co-change z gita

Zbiór: 13 commitów funkcji z tabeli w sekcji 1 (bez dwóch pierwszych wierszy), łącznie 115 plików (70 produkcyjnych
z frontendem i `en.json`, 45 testowych).

- Najczęściej zmieniane: `ParsedEpisodeInfo.cs` i `Parser.cs` (po 6 commitów), `ParsingService.cs`, `MapFixture`,
  `GetEpisodesFixture` (po 5), `SeasonParserFixture` (4).
- Pary obszarów: Parser + ParserTests 9; DecisionEngine + Parser 5; Api.V5 + Parser, Parser + frontend
  `InteractiveSearch`, Download + Parser, DecisionEngine + Download po 4; Api.V3 + Api.V5 3.
- **Sprzężenia bez krawędzi w grafie** (brak ścieżki w obie strony):
  - V3 `ReleaseResource` ↔ V3 `ParsedEpisodeInfoResource` ↔ V5 `ParsedEpisodeInfoResource`: każda para 3 razy razem;
  - `ParsedEpisodeInfo.cs` ↔ `useReleases.ts`: 3 razy;
  - `CompletedDownloadService` ↔ `ManualImportService`: 2 razy, łączy je tylko enum `ImportRejectionReason`;
  - jednorazowe, ale definiujące kontrakt: kolejka v5 ↔ `typings/Queue.ts`, formatter C# ↔ `formatSeasonNumbers.ts`,
    `ReleaseType.cs` ↔ 4 pliki TS i `en.json`.

### Warstwy generowane

Żaden z 13 commitów funkcji nie zmienił `openapi.json`. Schematy dogonił osobny commit:

| Commit | Autor | Data | Zmiana | Po commicie |
|---|---|---|---|---|
| `f278f17b5d` | bot | 2026-09-25 | v5 `ParsedEpisodeInfo` +`seasonNumbers` | `368a40acef` (2026-09-11) |
| `9215ed61d4` | bot | 2026-10-10 | v5 `ParsedEpisodeInfoResource` +`seasonNumbers` | `b0bde26f81` |
| `6d607b09aa` | Mark McDowall | 2026-10-12 | v3 ręcznie, +789/−81 | `77ef058dca`, `b0bde26f81` |
| `0494bb3075` | bot | 2026-10-21 | v5 −`seasonNumber` | `8f8226786b` |
| `98ab33b815` | bot | 2026-10-30 | enum +`multiSeasonPack`; kolejka v5 `seasonNumbers` → `seasons` | `9ad65e1e6b`, `39cc101890` |

Workflow reaguje na push tylko w `src/Sonarr.Api.*/**`, `src/Sonarr.Http/**`, `src/**/*.csproj`, `src/*`, plus
cotygodniowy cron (`.github/workflows/api_docs.yml:4-16`). Zmiana w `src/NzbDrone.Core` zmienia kontrakt v5 przez
`ParseResource.cs:13`, ale nie uruchamia regeneracji.

### Szwy serializacji

- **`PendingReleases`:** JSON przez `EmbeddedDocumentConverter` w camelCase. Stare dane naprawia migracja 237. SQL
  w runtime nie czyta treści tego JSON-a (grep: tylko migracje 161 i 237).
- **Historia:** zapisuje `ReleaseType` jako string, bez numerów sezonów, w 5 miejscach (`HistoryService.cs:180` przy
  grabie, `:233` przy imporcie, oraz `:297,330,360`).
- **API v3:** wsteczna zgodność `seasonNumber` w dwóch kopiach (`ParsedEpisodeInfoResource.cs:57`,
  `ReleaseResource.cs:124`).
- **API v5:** bez wstecznej zgodności. `seasonNumber` usunięty w `8f8226786b`, `seasonNumbers` w kolejce zastąpione
  przez `seasons` w `9ad65e1e6b`.
- **SignalR:** nie niesie sezonów (sekcja 1).

## 4. Technical debt

Każda pozycja ma kotwicę i podstawę: **E** (dowód w kodzie) albo **I** (interpretacja z sekcji 6).

| ID | Dług | Gdzie | Podstawa | Skutek | Strefa mapy |
|---|---|---|---|---|---|
| D1 | **Trzy definicje „wielosezonowości”.** Backend: liczba sezonów z parsera (`IsMultiSeason`) i `FullSeason && IsMultiSeason` (`ReleaseType`). Frontend: własny warunek w filtrze, liczba sezonów odcinków w kolejce i `seasonNumbers.length > 1` w pozostałych widokach (razem 7 linii w 6 plikach, B7) | `ParsedEpisodeInfo.cs:24,109-111`; `useReleases.ts:264`; `QueueRow.tsx:244` | E | reguły mogą się rozjechać bez żadnego błędu kompilacji (I8) | 4 |
| D2 | **Paczka wielosezonowa to gałąź, a nie pierwszorzędny przypadek modelu.** Identyfikacja serialu przez scene mapping, `MappedSeasonNumber`, pending i API v3 biorą pierwszy sezon. Obsługa wielu sezonów to jedna gałąź w `GetEpisodes` | `ParsingService.cs:72,130,165,202-216,297`; `DownloadDecisionMaker.cs:106`; `PendingReleaseService.cs:383`; V3 `ReleaseResource.cs:124` | E + I4 | serial dobierany po mappingu S1, gdy mappingi sezonów się różnią | 4 |
| D3 | **Niejednoznaczne rozwinięcie listy sezonów.** 2 sezony dają zakres, 1 albo więcej niż 2 dają listę. Test utrwala „S01 S04” → [1..4] i „S01 S03 S04” → [1,3,4]. Do tego otwarty #9364: „(Seasons 1-4 + Extras)” parsuje się jako S01E04 | `Parser.cs:1156-1162`; `SeasonParserFixture.cs:121-122` | E + I3, I5 | oczekiwane odcinki brakujących sezonów blokują import (`CompletedDownloadService.cs:227-230`) | 4 |
| D4 | **Niejawny kontrakt „odrzucone, ale do pobrania ręcznie”.** Przy `downloadAllowed == true` odrzucenie `Permanent` jest w UI tylko informacją (`InteractiveSearchResult.tsx:62-73`). `DownloadRelease` nie czyta `Rejections`, a test tego kontraktu nie istnieje (`ReleaseResource` w projektach testowych API: 0 plików) | `ReleaseController.cs` V5 `:88-188`, V3 `:71-169`; `MultiSeasonSpecification.cs:23` | E + I1 | zmiana w kontrolerze może po cichu zablokować grab interaktywny. `DownloadReport` ma 7 miejsc wywołania: automatyczne po filtrze (`ProcessDownloadDecisions.cs:204`), grab interaktywny (V3 `ReleaseController.cs:160`, V5 `:179`) i grab pending z kolejki (`QueueActionController` V3 `:33,51`, V5 `:34,52`). Nowa paczka wielosezonowa nie trafia do pending (krok 10), więc dla niej zostaje grab interaktywny | 4 |
| D5 | **Statyczny parser w specyfikacji importu i w migracjach.** `MultiSeasonPackSpecification` woła `Parser.ParseSeasonFolder` i `Parser.ParseTitle`. Migracja 237 woła żywy `Parser.ParseTitle`, podobnie 203 i 204; łącznie statyczny parser woła 6 migracji (B14) | `MultiSeasonPackSpecification.cs:90,98`; `237_pending_releases_season_numbers.cs:43`; `203_release_type.cs:41`; `204_add_release_hash.cs:50,55` | E | brak szwu do testów; zmiana regexu zmienia wynik aktualizacji starej bazy | 4, 5 |
| D6 | **Model formatuje tekst dla ludzi.** `ParsedEpisodeInfo.ToString` woła `SeasonNumbersFormatter` z angielskim „Season/Seasons” na sztywno. Daje to drugą krawędź `Parser.Model` → `Parser` (pierwsza: `LocalEpisode` → `InvalidSeasonException`, 2017) | `ParsedEpisodeInfo.cs:128`; `SeasonNumbersFormatter.cs:14,19,22`; `LocalEpisode.cs:57,62` | E | cykl przestrzeni nazw; tekst powiadomień bez lokalizacji | 4 |
| D7 | **Duplikat formatera C# ↔ TS.** Backend robi `Distinct` i `Order`, frontend zakłada posortowane, unikalne wejście | `SeasonNumbersFormatter.cs:10`; `formatSeasonNumbers.ts:3-21` | E + I10 | rozjazd wyświetlania sezonów między powiadomieniami a UI | 4 |
| D8 | **Równoległe mapowania API z kopiowaną wsteczną zgodnością.** v3 utrzymuje `seasonNumber` w dwóch miejscach, jedno bez testu. v5 wystawia model domenowy wprost, a regeneracja `openapi.json` nie reaguje na `NzbDrone.Core` | V3 `ParsedEpisodeInfoResource.cs:56-57`, `ReleaseResource.cs:124-125`; V5 `ParseResource.cs:13`; `api_docs.yml:10-16` | E | dokumentacja kontraktu v5 opóźniona (14 dni po `368a40acef`); klienci v3 dostają -1 zamiast 0 (I11) | `Api.V3` ↔ `Api.V5` (`repo-map.md:260`) |
| D9 | **Sprzężenie przez enum odrzucenia.** Import ręczny „wie”, które odrzucenie usunąć, po `ImportRejectionReason.MultiSeason`. Plik bez sezonu może jednak dostać wcześniej `InvalidSeasonOrEpisode`, którego filtr nie usuwa. Otwarty #9354: import ręczny paczki nadaje wszystkim plikom jeden sezon i odcinek | `ManualImportService.cs:198-203`; `ImportDecisionMaker.cs:126-139`; `MultiSeasonPackSpecification.cs:41,53` | E + I2 | poprawka reguły importu wymaga zmiany w dwóch serwisach bez wspólnego kontraktu | 2, 4 |
| D10 | **Dwa liczniki „wszystko zaimportowane”.** Import automatyczny porównuje z odcinkami całego `RemoteEpisode`. Import ręczny liczy tylko bieżącą partię | `CompletedDownloadService.cs:227-230`; `ManualImportService.cs:639-641` | E + I12 | dokończenie paczki ręcznie po częściowym imporcie zależy od kolejnego `Check` | 1, 2 |
| D11 | **Ponawianie per sezon za nietestowaną bramką.** Nieudana paczka daje po jednym `SeasonSearchCommand` na pełny sezon; uruchamia się to przy domyślnej konfiguracji dla grabów interaktywnych. #8508 ostrzegał przed pętlą pobrań przy sezonach o różnej jakości | `RedownloadFailedDownloadService.cs:47-51,64-76`; `ConfigService.cs:155` | E + I13 | zła zmiana bramki daje serię wyszukiwań albo brak ponowienia | 1 |
| D12 | **Zmiana semantyki Custom Format „Season Pack”.** `ReleaseTypeSpecification` porównuje równością, więc warunek „Season Pack” nie łapie już S01-S03 (test `ReleaseTypeFixture.should_not_match_multi_season_pack_as_season_pack`). Wartość 4 trafia jako int do `EpisodeFiles` i `Blocklist` i jako string do historii | `ReleaseTypeSpecification.cs:35`; `ReleaseType.cs:19`; `203_release_type.cs:17-18`; `HistoryService.cs:180` | E | CF „Season Pack” przestał pasować do paczek wielosezonowych; `39cc101890` nie ma migracji (`git show --stat`: 0 plików w `Datastore/Migration`) | 4 |
| D13 | **Ukryty test integracyjny zamiast testu kompozycji.** `MultiSeasonImportFixture` składa 15 prawdziwych klas, ale tylko 6 z 15 specyfikacji, bez magistrali, bazy i dysku, z odcinkami ustawionymi z góry | `MultiSeasonImportFixture.cs:29,75,144-167,209` | E | zielony test nie dowodzi działania składu produkcyjnego; asercja na tekście komunikatu | 1, 4 |
| D14 | **Nietestowane krawędzie reguły importu i mapowania** (sekcja 2) | `MultiSeasonPackSpecification.cs:77,84`; `MatchesFolderSpecification.cs:64-76`; `ParsingService.cs:420-423`; `CompletedDownloadService.cs:187-200` | E + I6 | plik w złym sezonie albo spoza paczki bez sygnału z testów | 2, 4 |
| D15 | **Frontend funkcji bez testów.** 0 plików testowych, brak runnera (0 wywołań `describe`/`it`/`test`/`expect` z frameworka testów); warunek wielosezonowości jest w 7 liniach UI (B7) | `frontend/package.json`; `formatSeasonNumbers.ts`; `useReleases.ts:264` | E | regresje wyświetlania i filtrów wykrywa dopiero użytkownik | 6 (brak testów frontendu) |

## 5. Architektura w skrócie

- **Rozdzielenie grabu i importu** wynika z dyskusji w odrzuconych PR-ach: #8508 (tylko auto-import, zamknięty
  2026-08-07) dostał ostrzeżenie przed pętlą pobrań przy różnej jakości sezonów, a #8668 (zamknięty 2026-08-28)
  dostał prośbę, żeby nie trzymać naraz `SeasonNumber` i `SeasonNumbers`. Scalona implementacja usunęła `SeasonNumber`
  (`8f8226786b`) i zostawiła odrzucenie grabu (`MultiSeasonSpecification.cs:20-23`).
- **Specyfikacje są rejestrowane konwencją** (`src/NzbDrone.Common/Composition/Extensions.cs:27-29`) i oceniane
  wszystkie, bez przerywania (`ImportDecisionMaker.cs:101-106`). Graf nie widzi tych wywołań, więc
  `MultiSeasonPackSpecification` ma w nim 0 zależnych.
- **W sprawdzonych zapisach (kroki 12 i 18) nie ma encji paczki.** Zapis idzie per plik i per odcinek (`EpisodeFiles`,
  `Episodes.EpisodeFileId`, wiersz historii na odcinek). Listę sezonów przechowuje JSON w `PendingReleases` i
  `RemoteEpisode.ParsedEpisodeInfo` w pamięci `TrackedDownload`; historia zapisuje tylko `ReleaseType`.

## 6. Interpretacja (inference)

- **I1.** Każde odrzucenie `Permanent`, nie tylko `MultiSeason`, da się pobrać z wyszukiwania interaktywnego, gdy
  `downloadAllowed == true` (`ReleaseController.cs` V5 `:88-188`; `InteractiveSearchResult.tsx:62-73`). Dowód
  strukturalny: jedyne przypisanie `DownloadAllowed` w Core to `remoteEpisode.Episodes.Any()`
  (`DownloadDecisionMaker.cs:134`), więc flaga nie zależy od odrzuceń (C45). To zamierzona cecha UI, a paczki
  wielosezonowe są pierwszą funkcją, która na niej opiera główną ścieżkę.
- **I2.** #9354 (otwarte, v5 5.0.0.3041) wskazuje na import ręczny i mapowanie. Przyczyny nie ustalono (U5).
- **I3.** Paczka „S01 + S04” (bez S02 i S03) dostanie oczekiwane odcinki S01–S04, więc `VerifyImport`
  (`CompletedDownloadService.cs:227-230`) zablokuje import. Wynika to z `Parser.cs:1160-1162` i testu
  `SeasonParserFixture.cs:122`; nie sprawdzono na prawdziwym release'ie.
- **I4.** Gdy scene mappingi różnią się między sezonami, serial jest dobierany po mappingu pierwszego sezonu
  (`ParsingService.cs:72,202-203`); `GetMultiSeasonEpisodes` koryguje to dopiero na poziomie odcinków.
- **I5.** Emulacja samego regexu `Parser.cs:221` w Pythonie dopasowuje „Series.Title.S01.3D…” jako sezony (01, 3) i
  „S02.5.1” jako (02, 5). Pełnego `ParseTitle` nie uruchamiano (wcześniejsze regexy i preprocessing mogą to zmienić).
  Jeśli się potwierdzi, release dostaje permanentne odrzucenie grabu.
- **I6.** Plik anime zagnieżdżony głębiej niż 3 poziomy pod folderem „Season N” zostanie przyjęty według mapowania
  absolutnego (`MultiSeasonPackSpecification.cs:84`), czyli potencjalnie do innego sezonu. Z kolei gałąź `:49` z pustym
  `Episodes` jest w ścieżce automatycznej nieosiągalna, bo puste `Episodes` odrzuca wcześniej
  `ImportDecisionMaker.cs:126-139`.
- **I7.** W migracji 237 `parsedEpisodeInfo["seasonNumbers"] == null` (`:41`) to porównanie referencji. Dla wartości
  JSON `null` warunek jest fałszywy, więc migracja usunie `seasonNumber` i zostawi `seasonNumbers: null`, a odczyt da
  NRE w `ParsedEpisodeInfo.cs:24`. Prawdopodobieństwo jest niskie, bo właściwość ma inicjalizator `[]` (`:16`).
- **I8.** Dziś trzy definicje wielosezonowości dają ten sam wynik dla paczek pełnosezonowych. Rozjadą się dla
  release'u z `SeasonNumbers.Count > 1` bez `FullSeason`, jeśli parser kiedyś taki wyprodukuje (U4).
- **I9.** `SeasonNumbersFormatter.Format` rzuca dla pustej listy (`:17`), ale na sprawdzonych ścieżkach wywołania
  lista ma co najmniej jeden element (`NotificationService.cs:65`, `CompletedDownloadService.cs:227-230`).
- **I10.** `formatSeasonNumbers.ts` ma 3 miejsca wywołania (C61). Dostaje dziś posortowane wejście z `QueueResource.cs:57-66` i
  `OverrideMatchModalContent.tsx:72` (`new Set(…).sort`), ale `ReleaseSceneIndicator.tsx` przekazuje kolejność z parsera, która też jest
  posortowana (`Parser.cs:1154`). Rozjazd pojawi się przy nowym źródle danych.
- **I11.** Starszy klient v3 dostanie -1 zamiast 0 dla braku sezonu. Starszy build po downgradzie przeczyta
  `"MultiSeasonPack"` z historii jako `Unknown` we wszystkich 4 odczytach `Enum.TryParse` (B9), a migracja 203 na starej bazie wpisze `ReleaseType = 4`.
- **I12.** Po częściowym imporcie i ręcznym dokończeniu `Execute` liczy tylko bieżącą partię
  (`ManualImportService.cs:639-641`), więc zakończenie pobrania wykryje dopiero kolejny `Check`. Nie sprawdzono
  w działaniu.
- **I13.** Z 7 miejsc wywołania `DownloadReport` (D4) nowa paczka wielosezonowa może przejść tylko przez grab
  interaktywny: ścieżka automatyczna ją odrzuca, a grab z kolejki dotyczy pending, do którego nie trafia (krok 10).
  Wyjątkiem mogą być stare wiersze `PendingReleases`, które migracja 237 przepisała na wiele sezonów; RSS usuwa je przy
  ponownej ocenie (`PendingReleaseService.cs:668-670`), ale do tego czasu da się je pobrać z kolejki. Ponawianie per sezon
  zależy więc od bramki `InteractiveSearch` (`RedownloadFailedDownloadService.cs:47`). Pobrań dodanych poza Sonarrem nie
  sprawdzano. Każdy `SeasonSearchCommand` wraca do kroku 7, gdzie paczka wielosezonowa jest znowu
  odrzucana, więc ponowienie znajdzie najwyżej paczki jednosezonowe albo odcinki.

## 7. Białe plamy (unknown)

- **U1.** Pokrycie testami w działaniu: testów nie uruchamiano. Lokalnie blokuje je SAC (Sonarr.Api.V3.dll), a nie
  sprawdzono, czy testy przechodzą na HEAD.
- **U2.** Kolejność synchronicznych handlerów z tym samym `EventHandleOrder` wynika z enumeracji DI i nie da się jej
  ustalić statycznie (`EventAggregator.cs:32-33`). Dla `EpisodeImportedEvent` jest 8 takich handlerów, żaden nie ma
  `[EventHandleOrder]` (C65): `DownloadHistoryService`, `DownloadMonitoringService`, `HistoryService`,
  `NotificationService` oraz `EpisodeControllerWithSignalR` i `SeriesController` w V3 i V5.
- **U3.** Czy System.Text.Json zapisuje wyliczane `isMultiSeason` i `releaseType` do JSON-a w `PendingReleases` i czy
  ignoruje je przy odczycie (`EmbeddedDocumentConverter.cs:18-21`): nie uruchamiano.
- **U4.** Czy parser może zwrócić `SeasonNumbers.Count > 1` bez `FullSeason` (np. odcinki z dwóch sezonów w jednym
  tytule): nie przeszukano wszystkich regexów `ReportTitleRegex`.
- **U5.** Przyczyna #9354: logów z gista nie czytano.
- **U6.** Wynik CI na Postgresie dla migracji 237 i różnice SQLite ↔ Postgres w `SeriesStatisticsRepository.cs:102,113`.
- **U7.** Zewnętrzni klienci v3, którzy polegają na `seasonNumber = 0`, i konsumenci webhooków z `releaseType`.
- **U8.** Zachowanie z prawdziwymi klientami pobierania i indekserami (BTN, HDBits): nic nie uruchamiano.
- **U9.** Krawędzie test ↔ produkcja w grafie: graf nie zawiera projektów testowych.

## 8. Korekty mapy projektu

| Twierdzenie mapy | Werdykt | Dowód |
|---|---|---|
| Strefa 4: „GitHub: #9354 i #9364” (`repo-map.md:231`) | potwierdzone, oba otwarte | `gh issue view` na `Sonarr/Sonarr` |
| „Odrzucone konkurencyjne implementacje (#8667/#8668, #8508)” (`repo-map.md:231`) | potwierdzone | #8667 zamknięty po 10 minutach i otwarty ponownie jako #8668; #8668 i #8508 zamknięte automatycznie |
| „Nowy cykl `Parser` ↔ `Parser.Model` (`9ad65e1e6b`)” (`repo-map.md:232`, `repo-map.md:166`) | częściowo: cykl przestrzeni nazw istnieje od `e8c5e417b6` (2017-12-28) przez `LocalEpisode` → `InvalidSeasonException` (`LocalEpisode.cs:57,62`); `9ad65e1e6b` dodał drugą krawędź (`ParsedEpisodeInfo.cs:128`). ast-grep: w `Parser/Model` są dokładnie 3 linie z typami z `Parser/*.cs`, czyli te 2 krawędzie | graf + `git blame` + ast-grep (C18) |
| „Przeniesienie `SeasonNumbersFormatter` do `Parser.Model` → znika świeży cykl” (`artifact-2-structure-backend.md:227`) | sprzeczne: po przeniesieniu cykl zostaje przez `InvalidSeasonException` | jw. |
| „Fixture składa 14 prawdziwych klas” (`repo-map.md:233`) | częściowo: 14 wywołań `Resolve<>` plus `Subject`, czyli 15 | `MultiSeasonImportFixture.cs:29,144-167` |
| „Fixture jest ukrytym testem integracyjnym” (`repo-map.md:233`) | potwierdzone, z zastrzeżeniem: bez magistrali, bazy i dysku | sekcja 2 |
| „Wiedza głównie u jednej osoby spoza rdzenia” (`repo-map.md:234`) | potwierdzone: 7 z 13 commitów to Ion Bazan | `git log` |
| „Razem w teście wykonują się 2 z 22 kroków, oba w `MultiSeasonImportFixture`” (`artifact-2-structure-backend.md:199-200`) | nie sprawdzano | — |

## 9. Weryfikacja ast-grep (m4l3-2)

**Metoda.** Weryfikacja szła w dwóch rundach. Runda 1 (C1–C37) objęła liczby i listy z sekcji 1–4 i 8. Runda 2
(C38–C77) objęła twierdzenia, które runda 1 pominęła: kroki ścieżki, punkty styku z frontendem, kotwice testów
z sekcji 2, B2–B13 oraz strukturalną część I1, I7, I10 i U2. C78 sprawdza samo narzędzie. Każde twierdzenie dostało
regułę ast-grep 0.51.3 (C#, TSX, TypeScript, JSON) i niezależny grep (GNU grep 3.x z Git for Windows, regex po liniach). Skrypt porównuje zbiory `plik:linia` z obu
narzędzi i wypisuje różnice. Dla każdego zera sprawdzono też, że skanowana ścieżka istnieje i nie jest pusta (kontrola
pozytywna), bo zła ścieżka daje 0 w obu narzędziach. Skrypt i pełny wynik leżą w folderze zmiany:
`context/changes/multi-season-packages-analysis/ast-grep/verify.py` i `verify-output.txt`.

**Pułapki znalezione po drodze** (każda dałaby fałszywe zero albo fałszywą liczbę):
- Wzorzec `$X.IsMultiSeason` nie łapie `a?.IsMultiSeason`, bo dostęp warunkowy to w tree-sitter osobny węzeł
  (`member_binding_expression`). Reguły liczą więc węzły `identifier` albo oba rodzaje dostępu.
- Wzorzec klasy z ciałem `{ $$$ }` nie parsuje się w C#; implementacje interfejsów szuka reguła `class_declaration` →
  `base_list`.
- `grep.exe` z Git (MSYS) wywołany z procesu natywnego globbuje argumenty z `?`, `*`, `[` i zjada ukośniki wsteczne,
  co dało 0 trafień przy 22 prawdziwych (C3). Wzorzec idzie teraz przez plik (`-f`).
- Przy jednym pliku grep pomija nazwę pliku w wyniku, co dało 0 przy 14 trafieniach (C10). Teraz zawsze `-H`.
- (runda 2) **tree-sitter C# nie parsuje `BroadcastheNetRequestGeneratorFixture.cs`.** Interpolowany napis verbatim
  z podwojonymi cudzysłowami (`$@"""Name"":""{expected}"""`, `:72`) psuje drzewo i od `:75` do końca pliku są węzły
  `ERROR`. Reguła na metody testowe dała tam 0, choć metoda `:131` istnieje (C77); rozstrzygnął grep. W skanowanym
  zakresie takie pliki są 3 z 3013 `.cs` i 0 TS/TSX (C78).
- (runda 2) W TS `string_fragment` z `inside … stopBy: end` w `translate(...)` złapał też `', '` z zagnieżdżonego
  `join(', ')` (4 klucze zamiast 3). Reguła wymaga teraz bezpośredniego argumentu: `string` → `arguments` → wywołanie.
- (runda 2) JSON w napisie C#: w fixture 237 jest `\"seasonNumber\":null` (liczba pojedyncza, `:82`). Luźny wzorzec
  `seasonNumbers?` uznałby brakujący przypadek `"seasonNumbers": null` za pokryty. Zero potwierdza kontrola pozytywna
  na liczbie pojedynczej (C51).
- (runda 2) Grep z cudzysłowami wokół `ParsedEpisodeInfo` nie widzi tej nazwy w środku zdania (3 komunikaty logów
  w `MatchesFolderSpecification.cs`); węzły napisów ast-grep je łapią (C57).

**Wyniki rundy 1.** „ag” to ast-grep. „=” oznacza, że ast-grep i grep zwróciły ten sam zbiór linii.

| # | Twierdzenie (gdzie) | ag | grep | Werdykt i dokładne miejsca |
|---|---|---|---|---|
| C1 | `IsMultiSeason`: 12 linii = 2 definicje + 3 w migracji 161 + 7 odczytów (sekcja 3) | 12 linii | = | **potwierdzone.** Deklaracje właściwości: `ParsedEpisodeInfo.cs:24`, V3 `ParsedEpisodeInfoResource.cs:24`, zamrożone DTO `161_…:94,148`; dostęp `a.b`/`a?.b`: `161_…:53`, `MultiSeasonSpecification.cs:20`, `MultiSeasonPackSpecification.cs:29,30,98`, `ParsingService.cs:297`, V3 `ParsedEpisodeInfoResource.cs:65`; goły identyfikator: `ParsedEpisodeInfo.cs:111` |
| C2 | `SeasonNumbers`: 58 linii / 20 plików, z tego 9 / 5 to `SeasonType`, reszta 49 / 15 (sekcja 3) | 58 / 20 | = | **potwierdzone.** 49 linii w 15 plikach, najwięcej `ParsingService.cs` (15), `ParsedEpisodeInfo.cs` (8), `Parser.cs` (7). Wykluczone 9 linii w 5 plikach `SeasonType*.cs` i `SkyHookProxy.cs` dotyczy innego typu |
| C3 | 21 linii bierze tylko pierwszy sezon (sekcja 3) | 22 | = | **potwierdzone.** 21 wywołań `SeasonNumbers.First/FirstOrDefault` (lista w sekcji 3) plus `parsedSeasonNumbers[0]` na lokalnej kopii w `237_…:45`. 0 wywołań rozbitych na kilka linii |
| C4 | `ReleaseType.MultiSeasonPack` ma jednego producenta (krok 4, D12) | 1 | = | **potwierdzone:** `ParsedEpisodeInfo.cs:111` |
| C5 | `ImportRejectionReason.MultiSeason`: producenci `MultiSeasonPackSpecification.cs:41,53`, jedyny konsument filtr `ManualImportService.cs:201` (B11, D9) | 3 | = | **potwierdzone.** Jedyne porównanie `!=` z tą wartością: `ManualImportService.cs:201` |
| C6 | `DownloadRejectionReason.MultiSeason`: tylko producent `MultiSeasonSpecification.cs:23` (B12) | 1 | = | **potwierdzone.** 0 porównań z tą wartością |
| C7a | `_pendingReleaseService.Add`/`AddMany`: 3 wywołania (krok 10) | 3 z 12 `*pending*.Add` | 11 | **potwierdzone:** `ProcessDownloadDecisions.cs:121,141,150`. Pozostałe 9 to inne listy: lokalna `pending` (`ProcessDownloadDecisions.cs:193`), `HealthCheckService`, `ImportListSyncService`, `QueueController` V3/V5. Różnica 12 vs 11: ast-grep łapie też `pendingSeries.Tags.Add` (`ImportListSyncService.cs:277`), którego regex grepa nie obejmuje |
| C7b | „wszystkie po filtrze `GetQualifiedReports` (`:40-41`)” (dawna sekcja weryfikacji) | 1 z 3 w `ProcessDecisions` | — | **doprecyzowane.** `:121` w `ProcessDecisions` po `GetQualifiedReports` (`:40`); `:141` i `:150` w `ProcessDecision` (`:127`) po `IsQualifiedReport` (`:134`), wołanej z `ReleasePushController` V3 `:73`, V5 `:77`. Wniosek „paczka nie trafia do pending” się trzyma |
| C8 | `DownloadRelease` (V3, V5) nie czyta `Rejections` (krok 11, D4) | 2 | = | **potwierdzone.** W metodach (V3 `:69-169`, V5 `:86-188`, zakres z atrybutami `[HttpPost]`) z `Rejections`, `Rejected`, `Approved`, `TemporarilyRejected`, `DownloadAllowed` występuje tylko `DownloadAllowed` przy budowie override (V3 `:100`, V5 `:119`) |
| C9a | 15 implementacji `IImportDecisionEngineSpecification` (sekcja 2, 3) | 15 | = | **potwierdzone** (zgodne też z grafem NDepend) |
| C9b | 38 implementacji `IDownloadDecisionEngineSpecification` (sekcja 3) | 38 | = | **potwierdzone** |
| C10 | `MultiSeasonImportFixture`: 14 × `Mocker.Resolve<>`, 6 specyfikacji, 3 agregatory (sekcja 2, 8) | 14 | = | **potwierdzone:** `:144-167`; specyfikacje `FullSeason`, `MultiSeasonPack`, `MatchesFolder`, `MatchesGrab`, `AlreadyImported`, `Upgrade`; agregatory `ReleaseInfo`, `Quality`, `Episodes` |
| C11 | `SeasonNumbersFormatter.Format`: 4 miejsca (B10) | 4 | = | **potwierdzone:** `ParsedEpisodeInfo.cs:128`, `NotificationService.cs:81`, `Discord.cs:735`, `Slack.cs:291` |
| C12a | Statyczny parser w `MultiSeasonPackSpecification.cs:90,98` (D5) | 2 | = | **potwierdzone** |
| C12b | Migracje z żywym parserem: `237:43`, `203:41`, `204:36,41` (B14, D5) | 8 w 6 migracjach | = | **doprecyzowane.** Linie 204 to `:50,55`, nie `:36,41`. Lista była niepełna: dochodzą `053_add_series_sorttitle.cs:30` (`NormalizeTitle`), `195_…:32` i `198_…:65,74` (`LanguageParser`) |
| C13 | Frontend: 5 miejsc z własnym warunkiem wielosezonowości (B7, D1, D15) | 7 linii / 6 plików | = | **obalone:** 7 linii. Brakowało `OverrideMatchModalContent.tsx:252` i `Parse/ParseResult.tsx:86`. Wariant `(seasonNumbers?.length ?? 0) > 1` (`SelectEpisodeModalContent.tsx:102`) łapie dopiero wzorzec z `?.` |
| C14 | Frontend: 0 testów (sekcja 2, D15) | 1 | = | **potwierdzone.** Jedyne trafienie `test(...)` to akcja „Test” ustawień dostawcy (`Settings/useProviderSettings.ts:355`), a nie framework testów |
| C15a | `ParseSeasonFolder` w projektach testowych: 0 | 0 | 0 | **potwierdzone** (13 katalogów `src/*Test*`) |
| C15b | `SceneOrigin` w `GetEpisodesFixture`: 0 | 0 | 0 | **potwierdzone** |
| C15c | `InteractiveSearch`/`SkipRedownload` w `RedownloadFailedDownloadServiceFixture`: 0 | 0 | 0 | **potwierdzone** (także `AutoRedownloadFailedFromInteractiveSearch`: 0) |
| C15d | `ReleaseResource` w testach API: 0 | 0 | 0 | **potwierdzone** (`NzbDrone.Api.Test`, `Sonarr.Http.Test`) |
| C15e | `UntrackedDownloadCompletedEvent` w `NzbDrone.Core.Test`: 0 | 0 | 0 | **potwierdzone** |
| C15f | Discord, Slack w `NzbDrone.Core.Test`: 0 | 0 | 0 | **potwierdzone** (identyfikatory `Discord*`/`Slack*`) |
| C15g | Wejścia wielosezonowe w `TrackedDownloadServiceFixture`, `MatchesFolderSpecificationFixture`, `Download/Pending`: 0 | 0 | 0 | **potwierdzone** (`SeasonNumbers` z ≥ 2 elementami albo tytuł typu „S01-S03”, „S01 S04”, „Season 1-3”) |
| C15i | `AnimeSeasonSearchCriteria` w fixture BTN i HDBits: 0 | 0 | 0 | **potwierdzone** |
| C15j | `Episodes = null` w `QueueResourceFixture`: 0 | 0 | 0 | **potwierdzone** |
| C15k | Fallback do `MappedSeasonNumber` przy pustych `SeasonNumbers` bez testu (sekcja 2) | 0 jawnych pustych list | 0 | **potwierdzone.** Jedyny `new ParsedEpisodeInfo()` bez `SeasonNumbers` (`AnimeSearchFixture.cs:21`) używa `AnimeEpisodeSearchCriteria`, czyli innej gałęzi niż `SingleEpisodeSearchMatchSpecification.cs:47-51` |
| C16 | `SeasonNumbers` w testach: 116 linii / 25 plików; 26, 16, 11 (B1) | 116 / 25 | = | **potwierdzone** |
| C17 | `MultiSeasonPackSpecification`, `MultiSeasonSpecification`: 0 zależnych (sekcja 3) | 4 | = | **potwierdzone.** Tylko własne deklaracje klasy i konstruktora |
| C18 | `Parser.Model` → `Parser`: 2 krawędzie (sekcja 8, D6) | 18 / 3 istotne | = | **potwierdzone.** 15 trafień to `namespace NzbDrone.Core.Parser.Model` i właściwość `string Resolution` (`ReleaseInfo.cs:38`); typy z `Parser/*.cs` występują w 3 liniach: `LocalEpisode.cs:57,62`, `ParsedEpisodeInfo.cs:128` |
| C19 | V5 `ParseResource.cs:13` wystawia domenowy `ParsedEpisodeInfo` (B4, D8) | 1 | = | **potwierdzone.** To jedyna właściwość tego typu w `Sonarr.Api.V3` i `Sonarr.Api.V5` |
| C20 | Grab interaktywny to jedyna ścieżka wysyłki paczki (D4, I13) | 7 | = | **doprecyzowane.** `DownloadReport` ma 7 miejsc wywołania: `ProcessDownloadDecisions.cs:204`, `ReleaseController` V3 `:160`, V5 `:179`, `QueueActionController` V3 `:33,51`, V5 `:34,52` (grab pending z kolejki) |
| C21 | `ImportDecisionMaker` ocenia wszystkie specyfikacje (sekcja 5) | 1 | — | **potwierdzone:** jedno wywołanie `EvaluateSpec` po `_specifications.Select` (`:103`), `spec.IsSatisfiedBy` w `:189` |
| C23 | Historia zapisuje `ReleaseType` jako string (`HistoryService.cs:180`) (B9, D12) | 5 | = | **doprecyzowane:** 5 miejsc, `HistoryService.cs:180,233,297,330,360` |
| C29 | SignalR kolejki: tylko `ModelAction.Sync` bez danych (sekcja 1) | 10 | = | **doprecyzowane.** 8 wywołań wysyła `Sync` bez danych; 2 w `QueueStatusController` (V5 `:65`, V3 `:72`) wysyłają `QueueStatusResource` z licznikami i flagami (`QueueStatusResource.cs:7-13`). Numerów sezonów nie ma w żadnym |
| C32 | `should_parse_multi_season_release`: 14 przypadków (sekcja 2) | 14 | = | **potwierdzone:** metoda `SeasonParserFixture.cs:112-136` |
| C36 | `GetFullSeasonMessage`: 3 wywołania (I9) | 3 | +1 | **potwierdzone:** `NotificationService.cs:67,225,269`; grep dodatkowo trafia w deklarację `:77` |
| C37 | `EpisodeUnexpected` to jedyny strażnik „S04E01 w paczce S01-S03” wśród 6 specyfikacji fixture (sekcja 2) | 2 | = | **potwierdzone.** `ImportRejectionReason.EpisodeUnexpected` zwraca tylko `MatchesFolderSpecification.cs:72,75`, w całym kodzie nietestowym |

**Podsumowanie rundy 1:** 38 twierdzeń: 32 potwierdzone, 5 doprecyzowanych (C7b, C12b, C20, C23, C29), 1 obalone
(C13). Poprawki naniesiono w kroku 10 i opisie SignalR (sekcja 1), w sekcji 3 (B7, B9, B14, lista odczytów pierwszego
sezonu, historia), w D1, D4, D5, D15, I13 i w wierszu o cyklu w sekcji 8. Twierdzenia historyczne w kolumnie
„Twierdzenie” zostawiono w pierwotnym brzmieniu, żeby było widać, co poprawiono (tak samo w rundzie 2).

**Wyniki rundy 2.** Oznaczenia jak wyżej; „+n” to dodatkowe trafienia grepa w deklaracje.

| # | Twierdzenie (gdzie) | ag | grep | Werdykt i dokładne miejsca |
|---|---|---|---|---|
| C38 | „3 równoległe mapowania API (v3 ×2, v5)” dla `SeasonNumbers` (Podsumowanie, B3, B4) | 13 linii / 5 plików | = | **potwierdzone.** Poza `SeasonTypeResource` (inny typ) `SeasonNumbers` jest w 3 plikach: V3 `Parse/ParsedEpisodeInfoResource.cs:15,56,57`, V3 `Indexers/ReleaseResource.cs:35,124,125`, V5 `Release/ParsedEpisodeInfoResource.cs:12,33` |
| C39 | v3 utrzymuje `seasonNumber` = pierwszy sezon albo -1 w dwóch kopiach (B3, D8, szwy serializacji) | 2 | = | **potwierdzone:** `SeasonNumber = ….SeasonNumbers.FirstOrDefault(-1)` w V3 `ParsedEpisodeInfoResource.cs:57` i `ReleaseResource.cs:124`. W V5: 0 (grep 0; kontrola pozytywna: 9 innych przypisań `SeasonNumber =` w V5) |
| C40 | `GetEpisodes` przy `FullSeason && IsMultiSeason` woła `GetMultiSeasonEpisodes`, a ta `FindSceneMappings` (krok 6) | 1 + 1 | +3 | **potwierdzone.** Po jednym wywołaniu: `ParsingService.cs:299`, pod zagnieżdżonymi `if` z `FullSeason` (`:295`) i `IsMultiSeason` (`:297`), oraz `:411`. Grep trafia dodatkowo w deklaracje (`ParsingService.cs:408`, `SceneMappingService.cs:21,128`) |
| C41 | `MultiSeasonSpecification` nie czyta źródła wyszukiwania (krok 8) | 0 | 0 | **potwierdzone.** W ciele `IsSatisfiedBy` nie ma `information`, `SearchCriteria`, `InteractiveSearch`, `UserInvokedSearch` ani `ReleaseSource`; grep trafia tylko w deklarację parametru (`:18`). Kontrola pozytywna: ta sama reguła z `subject` daje `:20,22` |
| C42 | Specyfikacje wyszukiwania przepuszczają paczkę przez `Contains` (krok 9) | 2 | = | **potwierdzone:** `SeasonMatchSpecification.cs:36`, `SingleEpisodeSearchMatchSpecification.cs:50`; to jedyne `Contains` na liście sezonów w `DecisionEngine`. Fallback `== MappedSeasonNumber` przy pustej liście: `:37`, `:51` |
| C43 | `ProcessDecision` woła tylko push (krok 10) | 2 | = | **potwierdzone:** `ReleasePushController` V3 `:73`, V5 `:77`. `ProcessDecisions` ma 6 wywołań, wszystkie w ścieżce automatycznej: `RssSyncService.cs:46`, `EpisodeSearchService.cs:97,115`, `SeasonSearchService.cs:26`, `SeriesSearchService.cs:54,69` |
| C44 | `IsQualifiedReport` przepuszcza tylko `Approved \|\| TemporarilyRejected` (krok 10) | 1 | = | **doprecyzowane:** `return (Approved \|\| TemporarilyRejected) && RemoteEpisode.Episodes.Any()` (`ProcessDownloadDecisions.cs:164`), użycia `:134`, `:158`. `Rejected` to `Rejections.Any(r => r.Type == Permanent)` (`DownloadDecision.cs:26`). Wniosek „brak grabu i pending” się trzyma |
| C45 | `downloadAllowed` nie zależy od odrzuceń (I1, D4) | 5 | = | **potwierdzone:** jedyne przypisanie w Core to `remoteEpisode.DownloadAllowed = remoteEpisode.Episodes.Any()` (`DownloadDecisionMaker.cs:134`); 4 pozostałe to kopie w API (V3 `ReleaseController.cs:100`, `ReleaseResource.cs:148`; V5 `ReleaseController.cs:119`, `ReleaseResource.cs:53`) |
| C46 | UI pyta o potwierdzenie tylko przy `!downloadAllowed` (krok 11) | 4 / 2 pliki | = | **potwierdzone:** `downloadAllowed` czyta tylko `InteractiveSearchResult.tsx:35,63,73`; czwarte trafienie to typ w `useReleases.ts:55` |
| C47 | Ponawianie: bramki `:35-51`, potem pełny sezon → `SeasonSearchCommand`, reszta → jeden `EpisodeSearchCommand` (krok 21) | 4 `if` / 3 `Push` | = | **doprecyzowane.** Bramek z `return` są 4: `SkipRedownload` `:35`, `AutoRedownloadFailed` `:41`, `InteractiveSearch` `:47` i skrót „jeden odcinek” `:53` z własnym `EpisodeSearchCommand` (`:57`). `Push` jest więc w 3 miejscach (`:57`, `:72`, `:88`); paczki (więcej niż jeden odcinek) dotyczą `:72` i `:88` |
| C48 | Import ręczny grupuje nieśledzone po `(SeriesId, SeasonNumber)` (krok 20) | 2 | = | **potwierdzone:** `ManualImportService.cs:605`; drugie `GroupBy` (`:619`) grupuje śledzone po `DownloadId` |
| C49 | `SeasonNumbersFormatterFixture`: brak przypadku pustej listy (sekcja 2, I9) | 0 | 0 | **potwierdzone.** 8 przypadków `TestCase` (`:10-14`, `:20-22`), 0 pustych tablic i list. Kontrola pozytywna: 8 tablic `new[] { … }` |
| C50 | `MultiSeasonSpecificationFixture.cs:44,52,61` (sekcja 2) | 3 | +1 | **potwierdzone:** dokładnie 3 metody testowe; grep trafia też w `Setup` (`:21`) |
| C51 | Fixture migracji 237: 8 testów, brak „kilku wierszy naraz” i `"seasonNumbers": null` (sekcja 2) | 8 / 1 / 0 | 0 | **potwierdzone.** 8 testów, każdy woła `MigratePendingRelease` raz, a helper wstawia jeden wiersz (`.Row(`, `:21`). `\"seasonNumbers\":null`: 0. Kontrola pozytywna: `\"seasonNumber\":null` (liczba pojedyncza) w `:82` |
| C52 | `SequenceEqual` na `SeasonNumbers` w `PendingReleaseService.cs:286,300` (sekcja 2) | 4 | = | **potwierdzone.** Całą listę porównują też `OtherExtraService.cs:130` i `SubtitleService.cs:143` |
| C53 | Statyczny parser w testach: `MultiSeasonPackSpecificationFixture.cs:27-28,34,48,84`, `AggregateEpisodesFixture.cs:60-61`, `MultiSeasonImportFixture.cs:76,216` (sekcja 2) | 20 / 3 pliki | = | **doprecyzowane.** `AggregateEpisodesFixture.cs` woła `Parser.Parser.ParseTitle` w 13 liniach (`:41,42,60,61,80,81,100,101,119,120,138,139,157`), czyli w każdym teście; wielosezonowy jest tylko `:60-61`. Pozostałe pliki zgodne (5 i 2 linie) |
| C54 | `AggregateEpisodesFixture.cs` zawiera klasę `AugmentEpisodesFixture` (sekcja 2) | 1 | = | **potwierdzone:** `:17`, jedyna klasa w pliku |
| C55 | Prawdziwa baza tylko w fixture migracji 237 (sekcja 2) | 1 | = | **potwierdzone.** Z 27 klas fixture z tabeli sekcji 2 (znalezione wszystkie) tylko `pending_releases_season_numbersFixture` dziedziczy po `MigrationTest<>` (`:15`); `DbTest`, `IntegrationTest`: 0 |
| C56 | Listę sezonów trwale trzyma tylko JSON w `PendingReleases`; nie ma encji paczki (B2, sekcja 5) | 7 / 1 | = | **potwierdzone.** 7 właściwości typu `ParsedEpisodeInfo` w 5 klasach (`CustomFormatInput`, `PendingRelease`, `UntrackedDownloadCompletedEvent`, `LocalEpisode` ×3, `RemoteEpisode`); z 42 `Mapper.Entity<>` encją jest tylko `PendingRelease`. Jeden konwerter `EmbeddedDocumentConverter<ParsedEpisodeInfo>` (`TableMapping.cs:205`). Żadna klasa z właściwością `SeasonNumbers` nie jest encją |
| C57 | SQL w runtime nie czyta JSON-a `ParsedEpisodeInfo`, robią to tylko migracje 161 i 237 (szwy serializacji) | 14 / 4 SQL | 11 / 4 | **potwierdzone.** SQL z tą nazwą: `161_…:26,72`, `237_…:26,68`. Pozostałe literały to definicja kolumny (`054_…:27`), komunikaty logów (`MatchesFolderSpecification.cs:45,51,60`) i właściwości NLog (`ParsingService.cs:557…659`) |
| C58 | `multiSeasonPack` w 4 plikach TS i `en.json:1548` (B8) | 4 | = | **potwierdzone:** `ReleaseType.ts:6`, `getReleaseTypeName.ts:14`, `ReleaseTypeFilterBuilderRowValue.tsx:33`, `SelectReleaseTypeModalContent.tsx:41`; klucz `translate('MultiSeasonPack')` w 4 miejscach (także etykieta filtra `useReleases.ts:237`); `en.json:1548` (ast-grep, język JSON) |
| C59 | `ReleaseType` jako string ↔ `GrabbedReleaseInfo.cs:26` (`Enum.TryParse`) (B9) | 4 | = | **doprecyzowane.** String z historii parsują z powrotem 4 miejsca: `GrabbedReleaseInfo.cs:26`, `BlocklistService.cs:152`, `CustomFormatCalculationService.cs:93`, `ImportApprovedEpisodes.cs:102`. `ReleaseType.ToString()`: 8 linii (`HistoryService.cs` ×5, `CustomScript.cs:88,139,190`) |
| C60 | Formatter TS: klucze `SeasonListToken`, `SeasonRangeToken` (B10); brak sortowania i deduplikacji (D7) | 3 / 0 | – / 0 | **doprecyzowane (B10), potwierdzone (D7).** `formatSeasonNumbers.ts` używa 3 kluczy: `SeasonNumberToken` (`:8`, starszy), `SeasonRangeToken` (`:12`), `SeasonListToken` (`:18`). Sortowanie i deduplikacja: 0 (grep 0; kontrola pozytywna: `join` `:19` i `new Set(…).sort` w `OverrideMatchModalContent.tsx:72`). Backend: `Distinct().Order()` (`SeasonNumbersFormatter.cs:10`) |
| C61 | Wejścia `formatSeasonNumbers` (I10) | 3 | +1 | **potwierdzone:** `EpisodeCellContent.tsx:25`, `OverrideMatchModalContent.tsx:253`, `ReleaseSceneIndicator.tsx:39` |
| C62 | Angielskie „Season/Seasons” na sztywno w `SeasonNumbersFormatter.cs:14,19,22` (D6) | 3 | = | **potwierdzone** |
| C63 | `ReleaseTypeSpecification` porównuje równością (`:35`) (D12) | 1 | = | **potwierdzone:** jedyne wyrażenie binarne w pliku |
| C64 | Domyślnie `AutoRedownloadFailedFromInteractiveSearch = true` (`ConfigService.cs:155`) (D11) | 1 (+1) | = | **potwierdzone.** Bramka wcześniej, `AutoRedownloadFailed`, też ma domyślnie `true` (`:148`) |
| C65 | Handlery `EpisodeImportedEvent`: „np. `DownloadMonitoringService`, `HistoryService`, `NotificationService`” z tym samym `EventHandleOrder` (U2) | 8 | = | **doprecyzowane.** 8 synchronicznych handlerów: w Core `DownloadHistoryService`, `DownloadMonitoringService`, `HistoryService`, `NotificationService`; w API `EpisodeControllerWithSignalR` i `SeriesController` (V3, V5). Asynchronicznych: 0. `[EventHandleOrder]` nie ma żaden (kontrola pozytywna: 3 atrybuty w kodzie, `RedownloadFailedDownloadService.cs:32`, `MediaFileDeletionService.cs:215`, `SeriesService.cs:398`), więc wszystkie mają tę samą kolejność |
| C66 | Specyfikacje tylko przez DI jako `IEnumerable<>` (`ImportDecisionMaker.cs:35`, `DownloadDecisionMaker.cs:33`) (sekcja 3) | 4 | = | **potwierdzone:** pole i konstruktor w obu klasach (`:26` i `:33`/`:35`). Inne użycia nazw interfejsów to ich deklaracje i parametr `EvaluateSpec` (`DownloadDecisionMaker.cs:222`, `ImportDecisionMaker.cs:185`) |
| C67 | Jedna pętla po `ReportTitleRegex` (`Parser.cs:787`); regexy „Multi-season pack” (`:96`, `:220`) (kroki 1–2) | 1 / 2 | = | **potwierdzone** (deklaracja tablicy `:21`) |
| C68 | Limit głębokości 3 (`MultiSeasonPackSpecification.cs:13`, `:84`); `AggregateEpisodes` pomija info z `FullSeason` (`:38`, `:44`) (kroki 15–16) | 2 / 2 | = | **potwierdzone:** `MaxFolderDepth` tylko w `:13` i `:84`; `!downloadClientEpisodeInfo.FullSeason` `:38`, `!folderEpisodeInfo.FullSeason` `:44` |
| C69 | Asercja `Contains("multi-season pack")` (`MultiSeasonImportFixture.cs:209`) wiąże test z `MultiSeasonPackSpecification.cs:41` (sekcja 2) | 3 / 1 | = | **potwierdzone.** Tekst jest w 3 literałach (`:39`, `:41`, `:51`), ale argumentem `Reject(...)` jest tylko `:41`; pozostałe idą do loggera |
| C70 | `InvalidSeasonOrEpisode` (D9) i `RejectedImportService` przy `Count == 1` (luka 5) | 1 / 2 | = | **potwierdzone:** jedyny producent to `ImportDecisionMaker.cs:138`; `_rejectedImportService.Process` w `CompletedDownloadService.cs:191` (pod `Count == 1`) i `:319` |
| C71 | Wiersz `Grabbed` na odcinek z `ReleaseType` (krok 12); kolejka v3: wiersz na odcinek (krok 22) | 1 / 1 / 2 | – | **potwierdzone:** `foreach` po `message.Episode.Episodes` (`HistoryService.cs:146`), w nim `Data.Add("ReleaseType", …)` (`:180`); `yield` na odcinek w `ObsoleteQueueService.cs:52` (bez odcinków `:57`) |
| C72 | Lista plików frontendu (sekcja 1 „Punkty styku”, B6, B13) | 89 linii / 23 pliki | = | **doprecyzowane.** Raport pomijał 7 plików: `InteractiveSearchCard.tsx:59,98,101` i `InteractiveSearchReleaseRow.tsx:46,86,89` (czytają `seasonNumbers` release'u i przekazują do `ReleaseSceneIndicator`), `Activity/Queue/Details/QueueDetailsProvider.tsx:120` (czyta `seasons` kolejki v5) oraz przekazywanie propsów w imporcie: `SelectEpisodeModal.tsx:11,24,37`, `SelectSeasonModal.tsx:11`, `InteractiveImportRow.tsx:584`, `InteractiveImportModalContent.tsx:1019`. Bez `Series/`, `AddSeries/` i `SeasonTypeSelectInput` (inne pojęcie) |
| C73 | Test utrwala „S01 S04” → [1..4] i „S01 S03 S04” → [1,3,4] (`SeasonParserFixture.cs:121-122`) (D3) | 2 | = | **potwierdzone:** `:121` (`[1,3,4]`), `:122` (`[1,2,3,4]`) |
| C74 | Migracja 237 sprawdza tylko `== null` (`:41`) (I7) | 1 / 0 | 0 | **potwierdzone (część strukturalna):** jedyne porównanie z `null` to `parsedEpisodeInfo["seasonNumbers"] == null` (`:41`); `JTokenType.Null`: 0 (kontrola pozytywna: `JTokenType.Integer`, `:51`) |
| C75 | Cache `RemoteEpisode` na 30 min (krok 11) | 2 | = | **potwierdzone:** V5 `ReleaseController.cs:282`, V3 `:245` |
| C76 | Frontend woła `/api/v5` (`fetchJson.ts:37`) (sekcja 1) | 2 | = | **doprecyzowane:** jedyny inny korzeń to `/api/v3/${provider}/action/${action}` w `Settings/useProviderOptions.ts:77` (akcje dostawców, poza ścieżką funkcji) |
| C77 | Kotwice testów w tabeli sekcji 2 to metody testowe (27 linii w 16 plikach) | 26 | 27 | **potwierdzone.** Wszystkie 27 linii to metody testowe. ast-grep nie widzi `BroadcastheNetRequestGeneratorFixture.cs:131`, bo plik źle się parsuje (C78); grep potwierdza tam `should_search_each_season_of_a_multi_season_search` |
| C78 | Kontrola narzędzia: pliki z węzłami `ERROR` w skanowanym zakresie | 3 z 3013 `.cs`; TS/TSX 0 | – | **pułapka:** `BroadcastheNetRequestGeneratorFixture.cs` (od `:75`), `DnsEndPointExtensions.cs`, `225_mediainfo_multiple_streams.cs`. Twierdzenia o pierwszym pliku (C15i, C77) rozstrzyga grep; dwa pozostałe nie leżą na ścieżce funkcji, a w migracjach C12 ast-grep i grep dały ten sam zbiór |

**Podsumowanie rundy 2:** 40 twierdzeń (C38–C77): 32 potwierdzone, 8 doprecyzowanych (C44, C47, C53, C59, C60, C65,
C72, C76), 0 obalonych; do tego kontrola narzędzia C78. Runda 1 uruchomiona ponownie dała identyczny wynik. Poprawki
naniesiono w krokach 10 i 21 i w punktach styku z frontendem (sekcja 1), w konstrukcji testów (sekcja 2), w B6, B9,
B10, B13, I1, I10, I11 i U2.

**Razem:** 78 twierdzeń: 64 potwierdzone, 13 doprecyzowanych, 1 obalone.

**Poza zasięgiem ast-grep** (dopasowuje składnię, nie zna typów): liczby zależnych typów z grafu NDepend (96 dla
`ParsedEpisodeInfo`, 44 dla `ReleaseType`), rozróżnienie `ParsedEpisodeInfo.SeasonNumbers` od `SeasonType.SeasonNumbers`
bez wykluczenia po pliku, twierdzenia z historii gita (13 commitów, 115 plików, 6 kluczy `en.json` z B15, które
potwierdza `git show` na tych commitach), pliki, których tree-sitter nie parsuje (C78), zachowanie w działaniu
(U1–U9) i hipoteza I5.

## Code References

- `src/NzbDrone.Core/Parser/Parser.cs:220-222` – regex paczki wielosezonowej
- `src/NzbDrone.Core/Parser/Parser.cs:1142-1168` – wypełnienie i rozwinięcie `SeasonNumbers`
- `src/NzbDrone.Core/Parser/Parser.cs:702-719` – `ParseSeasonFolder`
- `src/NzbDrone.Core/Parser/Model/ParsedEpisodeInfo.cs:16,24,109-111,128` – nośnik, `IsMultiSeason`, `ReleaseType`, `ToString`
- `src/NzbDrone.Core/Parser/ParsingService.cs:200-257,293-300,408-441` – mapowanie i odcinki z wielu sezonów
- `src/NzbDrone.Core/Parser/SeasonNumbersFormatter.cs:8-23` – formatowanie listy sezonów
- `src/NzbDrone.Core/DecisionEngine/Specifications/MultiSeasonSpecification.cs:15-23` – odrzucenie grabu
- `src/NzbDrone.Core/Download/ProcessDownloadDecisions.cs:161-165` – filtr grabu automatycznego i pending
- `src/Sonarr.Api.V5/Release/ReleaseController.cs:88-188` – grab interaktywny bez sprawdzania odrzuceń
- `src/NzbDrone.Core/Download/CompletedDownloadService.cs:143-248` – import i weryfikacja kompletności
- `src/NzbDrone.Core/MediaFiles/EpisodeImport/Specifications/MultiSeasonPackSpecification.cs:22-108` – reguła importu
- `src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs:198-203,605-649` – import ręczny
- `src/NzbDrone.Core/Download/RedownloadFailedDownloadService.cs:33-89` – ponawianie per sezon
- `src/NzbDrone.Core/Datastore/Migration/237_pending_releases_season_numbers.cs:26-69` – migracja `PendingReleases`
- `src/Sonarr.Api.V5/Queue/QueueResource.cs:57-66` – sezony w kolejce v5
- `src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs:144-167` – skład ukrytego testu integracyjnego

## Historical Context (from prior changes)

- `context/changes/csharp-import-graph-tool/research.md` – wybór NDepend jako narzędzia grafu; stąd pochodzi eksport
  `nd-graph.json` użyty w sekcji 3. Innych badań o sezonach w `context/changes/**` i `context/archive/**` nie ma.

## Related Research

- `context/map/repo-map.md` (strefy 1, 2, 4, 5) i `context/map/artifact-2-structure-backend.md`.

## Open Questions

Do opiekunów (`repo-map.md:307`: Ion Bazan, Mark McDowall):
1. Czy „S01 S04” → [1..4] to zamierzona semantyka, skoro „S01 S03 S04” daje [1,3,4]? (D3)
2. Czy grab interaktywny mimo odrzucenia `Permanent` to kontrakt, który ma test? (D4)
3. Czy ponawianie per sezon dla nieudanej paczki ma się uruchamiać przy domyślnym
   `AutoRedownloadFailedFromInteractiveSearch = true`? (D11)
4. Czy zmiana zachowania Custom Format „Season Pack” wobec paczek wielosezonowych była świadoma? (D12)

Do sprawdzenia narzędziem:
5. ~~Weryfikacja ast-grep (m4l3-2)~~: wykonana w dwóch rundach, wyniki w [sekcji 9](#9-weryfikacja-ast-grep-m4l3-2).
6. Uruchomienie `Parser.ParseTitle` na tytułach z I5 („S01.3D”, „S02.5.1”) w teście parsera.

## Weryfikacja i jak powtórzyć

- **Główny kontekst sprawdził ponownie:** `Parser.cs:1138-1170` i `:218-222`, `ProcessDownloadDecisions.cs:158-167`,
  `DownloadDecision.cs:20-30`, `LocalEpisode.cs:45-68`, `RedownloadFailedDownloadService.cs:30-92`,
  `ReleaseController.cs` V5 `:86-186` (grep `reject` w obu kontrolerach: tylko `DownloadAllowed`),
  `ImportDecisionMaker.cs:115-160`, `ParsingService.cs` (11 linii i `:405-442`), `CompletedDownloadService.cs:185-232`,
  `ManualImportService.cs:198-203,600-650`, `MultiSeasonPackSpecification.cs` (14 linii),
  `MatchesFolderSpecification.cs:55-76`, migracja 237 `:24-60`, `ConfigService.cs:152-157`,
  `ReleaseTypeSpecification.cs:28-38`, `api_docs.yml:1-20`, `SeasonNumbersFormatter.cs`, `NotificationService.cs:62-84,214-228`,
  oraz liczby grep: `IsMultiSeason` 12, `SeasonNumbers` 58/20 (−9 linii `SeasonType`), odczyty pierwszego sezonu 21
  (subagent podał 23; `ParsingService.cs:285` i `Parser.cs:713` to `Empty()` i wzorzec `Count: 1`, nie odczyt
  pierwszego sezonu), specyfikacje 15 i 38, testy frontendu 0, `Resolve<>` 14, wywołania `Add`/`AddMany` pending 3
  (każde po filtrze kwalifikacji: `:121` po `GetQualifiedReports`, `:141,150` po `IsQualifiedReport`; C7b w sekcji 9).
  Pozostałe kotwice pochodzą z raportów subagentów, którzy czytali pliki na HEAD.
- **ast-grep (m4l3-2):** 78 twierdzeń w dwóch rundach (C1–C37, C38–C77) i kontrola parsowania (C78), wyniki w sekcji 9. Ponowne uruchomienie z dowolnego katalogu:
  `python -I context/changes/multi-season-packages-analysis/ast-grep/verify.py [C1 C2 ...]` (bez argumentów: wszystkie).
  Wymaga ast-grep ≥ 0.51 (`npm i -g @ast-grep/cli`) i GNU grep; ścieżki do binarek można podać w `AST_GREP` i `GREP`.
  Wynik z HEAD `644a2d03d3`: `ast-grep/verify-output.txt`.
- **Komendy:**
  - `grep -rnw --include=*.cs IsMultiSeason src | grep -v -E '\.Test/|Test\.'`
  - `grep -rnw --include=*.cs SeasonNumbers src | grep -v -E '\.Test/|Test\.' | grep -c -E 'SeasonType|SkyHookProxy'`
  - `grep -rlE ':\s*IImportDecisionEngineSpecification' src/NzbDrone.Core | wc -l` (oraz `IDownloadDecisionEngineSpecification`)
  - `git ls-files frontend | grep -cE '\.(test|spec)\.[jt]sx?$'`
  - `git log --since=2026-09-01 -S IsMultiSeason` (oraz `-S SeasonNumbers`, `-S MultiSeason`)
  - `git blame -L57,57 src/NzbDrone.Core/Parser/Model/LocalEpisode.cs`
  - skrypty grafu i co-change subagentów (poza repo):
    `C:\Users\dariu\AppData\Local\Temp\claude\s\984811714220\scratchpad\deps.py`, `cochange.py`, `edgecheck.py`,
    `oapi_diff.py`, `msregex.py`; przykład: `python -I <scratchpad>\deps.py C:/Users/dariu/AppData/Local/Temp/nd-graph.json types -v`.
    Katalog tymczasowy może zostać wyczyszczony.
