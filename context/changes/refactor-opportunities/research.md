---
date: 2026-12-06T21:38:39+01:00
researcher: Claude Code (claude-opus-5-5)
git_commit: 644a2d03d3a9bb37268cb26f52894f2f48c76db9
branch: develop
repository: darmedo/Sonarr
topic: "Refactor opportunities: które problemy z analizy paczek wielosezonowych warto naprawić, w jakim kształcie i w jakiej kolejności"
tags: [research, refactor, ranking, multi-season, parser, api-v5, api-v3, decision-engine, episode-import, manual-import, migrations, frontend, verified]
status: complete
last_updated: 2026-12-07
last_updated_by: Claude Code (claude-opus-5-5)
verification_commit: 644a2d03d3a9bb37268cb26f52894f2f48c76db9
verification_tool: "ast-grep 0.51.3 + GNU grep 3.0 (context/changes/refactor-opportunities/ast-grep/verify.py)"
last_updated_note: "m4l4-3: weryfikacja ast-grep 38 twierdzeń strukturalnych rankingu (R1-R38): 28 potwierdzonych, 9 doprecyzowanych, 1 obalone. Liczby i linie poprawione w miejscu jako 'X (raport: Y)'. Sekcja 5 i werdykty intencjonalności bez zmian"
---

# Badanie: refactor opportunities z analizy paczek wielosezonowych

**Data**: 2026-12-06T21:38:39+01:00
**Badacz**: Claude Code (claude-opus-5-5)
**Commit**: 644a2d03d3a9bb37268cb26f52894f2f48c76db9
**Branch**: develop
**Repozytorium**: darmedo/Sonarr (fork `Sonarr/Sonarr`)

## Pytanie badawcze

Raport `context/changes/multi-season-packages-analysis/research.md` opisuje dług techniczny i ryzyka strukturalne
paczek wielosezonowych. Ta zmiana ustala, które z tych problemów warto naprawić, w jakim docelowym kształcie i w jakiej
kolejności. Każdego kandydata zbadano z trzech perspektyw: obecny kształt, historia i intencjonalność, wykonalność
migracji. Bez zmian w kodzie i bez decyzji. Ranking jest propozycją dla osobnej sesji planowania.

Priory: raport źródłowy (dalej „raport”, D1–D15, I1–I13, U1–U9, B1–B15) oraz `context/map/repo-map.md` (strefy 1, 2, 4
i 5) i `context/map/artifact-2-structure-backend.md`. Ustalenia raportu przyjęto jako dowody. Gdzie kod na HEAD im
przeczy, mówi o tym [sekcja 4](#4-korekty-raportu-źródłowego).

## 1. Problemy z raportu i klasyfikacja

**KANDYDAT** to problem, którego naprawa zmieniłaby strukturę kodu produkcyjnego: gdzie żyje logika, jakie są zależności
i abstrakcje. Pozostałe problemy (brakujący test, błąd zachowania, decyzja produktowa, konfiguracja CI, ryzyko ludzi) nie
są kandydatami. Służą jako wejście do oceny osłon, kosztu i wykonalności.

### Kandydaci

| ID | Problem z raportu | Krótko |
|---|---|---|
| K1 | D1 (B7) | Trzy definicje „wielosezonowości”: dwie w backendzie i własne warunki w 7 liniach w 6 plikach frontendu |
| K2 | D7 (B10) | Formater sezonów osobno w C# (`SeasonNumbersFormatter`) i w TS (`formatSeasonNumbers`) |
| K3 | D6 | `ParsedEpisodeInfo.ToString` formatuje tekst, co daje krawędź `Parser.Model` → `Parser` (cykl przestrzeni nazw) |
| K4 | D2 (I4, sekcja 5 raportu) | Paczka wielosezonowa to gałąź, a nie pierwszorzędny przypadek modelu; 21 odczytów samego pierwszego sezonu |
| K5 | D8, część 1 (B3) | API v3 utrzymuje wsteczną zgodność `seasonNumber` w dwóch kopiach |
| K6 | D8, część 2 (B4) | V5 `ParseResource` wystawia domenowy `ParsedEpisodeInfo` jako kontrakt API |
| K7 | D4 (I1, I13) | Niejawny kontrakt „odrzucone `Permanent`, ale do pobrania ręcznie” |
| K8 | D5, część 1 | Statyczny parser w `MultiSeasonPackSpecification` |
| K9 | D5, część 2 (B14, strefa 5 mapy) | Migracje wołają żywy parser |
| K10 | D9 (B11) | Import ręczny zdejmuje odrzucenie po wartości enuma `ImportRejectionReason.MultiSeason` |
| K11 | D10 (I12) | Dwa liczniki „wszystko zaimportowane”: import automatyczny i ręczny |

### Nie są kandydatami (wejście do oceny)

| Problem | Etykieta w raporcie | Dlaczego nie jest kandydatem | Gdzie wraca |
|---|---|---|---|
| D3, otwarte #9364 | dług, zgłoszenie | Semantyka parsera („S01 S04” → [1..4]); naprawa zmienia zachowanie, a decyzja należy do opiekunów | pytanie otwarte 1 raportu |
| D8, część 3 | dług | Filtr ścieżek w `.github/workflows/api_docs.yml:10-16` to konfiguracja CI | K6 (efekt uboczny) |
| D11 (I13) | dług | Brak testu bramki ponawiania oraz pytanie produktowe o domyślne `AutoRedownloadFailedFromInteractiveSearch` | osłony K7 |
| D12 | dług | Decyzja produktowa: czy Custom Format „Season Pack” ma łapać paczki wielosezonowe | — |
| D13 | dług | Dotyczy budowy testu (`MultiSeasonImportFixture`), a nie kodu produkcyjnego | osłony K8, K11 |
| D14 | dług | Brakujące testy krawędzi | prerekwizyty K8, K11 |
| D15 | dług | Frontend bez testów i bez runnera | osłony K1, K2 |
| B6 | blast radius | Brak generatora typów TS z `openapi.json` to narzędzie builda | osłony K1, K6 |
| B9 | blast radius | `ReleaseType` zapisany jako string, int i w SQL to kontrakt danych i odbiorców zewnętrznych | K1 (pojęcie B) |
| I5 | hipoteza | Możliwy błąd regexu („S01.3D”), wymaga testu parsera | — |
| I7 | błąd latentny | Migracja 237: porównanie `== null` dla JSON `null` | K9 |
| I9 | błąd latentny | `SeasonNumbersFormatter` rzuca dla pustej listy | K2 |
| I11 | zgodność | Klient v3 dostaje -1; downgrade czyta `MultiSeasonPack` jako `Unknown` | K5 |
| #9354 | otwarty błąd | Import ręczny nadaje jeden sezon; przyczyna nieustalona (U5) | K10 (nie mieszać) |
| Mylące nazwy testów | higiena | `MultiSeasonPackSpecificationFixture.cs:81`, klasa `AugmentEpisodesFixture` w `AggregateEpisodesFixture.cs` | — |
| Wiedza u jednej osoby | ryzyko ludzi | `repo-map.md:234` | recenzja planu |
| U2 | niewiadoma | Kolejność 8 handlerów `EpisodeImportedEvent`; brak dowodu defektu | — |

Pozostałe pozycje B1–B5, B7, B8 i B10–B15 opisują zasięg kandydatów, a nie osobne problemy. Uwaga z sekcji 5 raportu
(„w sprawdzonych zapisach nie ma encji paczki”) należy do K4.

## Podsumowanie

- **Ranking (propozycja dla planowania):**
  1. **K6**: osobny DTO dla `/api/v5/parse`, JSON 1:1 z dzisiejszym.
  2. **K11**: wspólny predykat kompletności pobrania dla importu automatycznego i ręcznego.
  3. **K8**: sezon z folderu liczony przez agregator, a specyfikacja tylko go czyta.
  - Wszystkie trzy to przypadkowa złożoność z dowodem kosztu. Każdy da się przeprowadzić jako czysty refaktor w 3–4
    krokach, które można cofnąć osobno.
  - Każdy zaczyna od testu charakteryzującego, bo dziś osłony brakuje: v5 parse ma 0 testów
    (`src/NzbDrone.Api.Test/v5` zawiera tylko `Episodes` i `Queue`), import ręczny ma 1 test kompletności
    (`ManualImportCompletionFixture.cs:103`), a limit głębokości `MaxFolderDepth` nie ma testu (tabela sekcji 2 raportu: „niepokryte”).
- **Zatrzymane, bo prawdziwa naprawa to przeprojektowanie pojęć biznesowych:**
  - **K4:** identyfikację serialu po pierwszym sezonie świadomie przyjęto w recenzji #9072: „risk is low enough to assume
    it follows the first season”.
  - **K7:** „Permanent” w Sonarrze znaczy „silnik nie pobierze sam”. Grab ręczny odrzuconych release'ów działa od 2013
    roku. Dla release'u ze zmapowanymi odcinkami dotyczy w ten sam sposób wszystkich 32 specyfikacji `Permanent`.
- **Świadome decyzje, których refaktor nie może złamać:**
  - kontrakt v3 `seasonNumber` = pierwszy sezon albo -1 (#8836);
  - polityka migracji „snapshot in time” z wyjątkiem dla parserów o prostym wejściu (#5964);
  - niezmiennik `LocalEpisode` „jeden plik = jeden sezon” (`e8c5e417b6`, #2255);
  - `MultiSeasonPack` wymaga `FullSeason` (#9073).
- **Odrzucone z powodu wartości:**
  - K1: częściowo decyzja biznesowa, a frontend nie ma osłony; K6 jest jego prerekwizytem;
  - K2, K3, K5: niski koszt długu;
  - K9: świadoma polityka, a zamrożenie `ParseTitle` to ok. 2,8 tys. linii;
  - K10: filtr wpływa tylko na UI.
- **Korekty raportu źródłowego** ([sekcja 4](#4-korekty-raportu-źródłowego)):
  - D10: oba liczniki porównują bieżący przebieg z `RemoteEpisode.Episodes`, a różni je fallback z historii;
  - D9: `InvalidSeasonOrEpisode` nie powstaje w `ReprocessItem`;
  - sprzężenie `CompletedDownloadService` ↔ `ManualImportService` przez enum jest historyczne;
  - D1: pojęć jest co najmniej 4, nie 3;
  - mapa repo: migracji z żywą logiką domeny jest 12 (raport: 8), nie 7.
- **Weryfikacja ast-grep (m4l4-3):** z 38 twierdzeń strukturalnych rankingu 28 potwierdzono, 9 doprecyzowano, 1 obalono.
  Pozycji kandydatów nie zmieniono. Trzy ustalenia dotyczą uzasadnienia albo zasięgu K8 i K11 i są oznaczone „do decyzji na
  etapie planowania” ([sekcja weryfikacji](#weryfikacja-twierdzeń-ast-grep)).

## 2. Metoda

- **Sub-agenci:** sześciu, tylko do odczytu (typ Explore): trzy perspektywy × dwie grupy kandydatów. Grupa A (K1–K6):
  model, API, frontend. Grupa B (K7–K11): decyzja, import, migracje. Każdego kandydata badali więc trzej agenci.
  - Obecny kształt: kod na HEAD, kotwice `plik:linia`.
  - Historia: `git log -L`, `blame`, `log -S`, `show`, opisy i recenzje PR-ów oraz zgłoszenia w `Sonarr/Sonarr` przez
    `gh` (tylko odczyt).
  - Wykonalność: osłony, CI, ścieżka, prerekwizyt.
- **Konwencja:** **[E]** evidence: przeczytany kod, git, PR. **[I]** inference. **[U]** unknown.
- **Pochodzenie kotwic:** kotwice pochodzą z raportów sub-agentów. Kotwice sprawdzone ponownie w głównym kontekście
  wymienia sekcja [Weryfikacja](#weryfikacja-i-jak-powtórzyć).
- **ADR-y:** w repo ich nie ma. `git ls-files` bez trafień dla `adr|decision|design|architecture` poza `src/` i
  `frontend/`. `CONTRIBUTING.md` mówi tylko „Discuss before building large features” i „Follow existing code structure”.
- **CI** (`.github/workflows/build_v5.yml`):
  - push i PR do `develop`;
  - backend: build;
  - frontend: `yarn lint`, `stylelint`, `build`, `typecheck` (`:95-118`), bez testów;
  - `unit_test` na ubuntu, macos i windows z filtrem `TestCategory!=ManualTest&…&TestCategory!=IntegrationTest&TestCategory!=AutomationTest` (`:126-153`);
  - `unit_test_postgres` na PG 16, 17 i 18 z tym samym filtrem (`:155-174`);
  - `integration_test` (`:176-212`).
  - Brak narzędzia pokrycia i reguł architektury w CI.
  - Według sub-agentów fixture'y z `NzbDrone.Core.Test` i `NzbDrone.Api.Test` wymienione niżej nie mają kategorii
    wykluczonej przez filtr. Fixture'y migracji mają `DbMigrationTest` i `DbTest` (`MigrationTest.cs:11-12`), których
    filtr nie wyklucza. Te fixture'y biegną więc w `unit_test` i `unit_test_postgres`. Wyjątek to integracyjny
    `NzbDrone.Integration.Test/ApiTests/ReleaseFixture.cs`, oznaczony `[Ignore]` (`:10`).
- **Bez uruchamiania:** buildów i testów nie uruchamiano (lokalnie blokuje je SAC; U1 raportu nadal obowiązuje).

## 3. Kandydaci

### K1 (D1): definicje „wielosezonowości”

**Obecny kształt**
- [E] Backend:
  - `IsMultiSeason => SeasonNumbers.Count > 1` (`ParsedEpisodeInfo.cs:24`);
  - `ReleaseType.MultiSeasonPack` wymaga pustych `EpisodeNumbers` i `AbsoluteEpisodeNumbers` (`:99-107`) oraz
    `FullSeason && IsMultiSeason` (`:109-111`).
  - Osobno liczą to też powiadomienia: `NotificationService.cs:65` (różne sezony zmapowanych odcinków > 1),
    `Discord.cs:731-733` i `Slack.cs:287-289` (`Count > 1` po własnym `Distinct().Order()`).
- [E] 7 linii frontendu i warunki backendu kodują co najmniej 4 różne pojęcia:
  - **A. Tytuł wymienia więcej niż jeden sezon** (`Count > 1`): `MultiSeasonSpecification.cs:20`,
    `MultiSeasonPackSpecification.cs:29-30,98`, `ParsingService.cs:297`, V3 `ParsedEpisodeInfoResource.cs:65`, pole
    `isMultiSeason` w `/api/v5/parse`.
  - **B. Paczka wielosezonowa** (`ReleaseType`): zapisywane w historii (`HistoryService.cs:180`), w
    `CustomScript.cs:88`, `WebhookGrabbedRelease.cs:49` i `CustomFormatCalculationService.cs:45`.
    `useReleases.ts:264` (`fullSeason && seasonNumbers.length > 1`) to B bez warunku na numery odcinków.
  - **C. Zmapowane odcinki obejmują więcej niż jeden sezon:** `QueueRow.tsx:244` (sezony z `GroupBy` odcinków w
    `QueueResource.cs:57-59`), `NotificationService.cs:65`, Discord, Slack.
  - **D. Prezentacja albo stan wyboru w UI:** `ParseResult.tsx:86`, `OverrideMatchModalContent.tsx:252`,
    `ReleaseSceneIndicator.tsx:38` i `SelectEpisodeModalContent.tsx:67,102`. Do tego ostatniego obaj wywołujący z importu
    ręcznego przekazują listę jednoelementową `[seasonNumber]` (`InteractiveImportModalContent.tsx:1019-1023` (raport: `:1019-1022`),
    `InteractiveImportRow.tsx:584`). [I] Gałąź wielosezonowa jest więc osiągalna tylko z trzeciego wywołującego,
    OverrideMatch (`:359`).
- [E] Pole pochodne jest dostępne tylko w części zasobów:
  - V5 `Release/ParsedEpisodeInfoResource.cs:6-21` nie ma ani `releaseType`, ani `isMultiSeason`; ma `FullSeason` (`:11`) i
    `SeasonNumbers` (`:12`);
  - V5 `QueueResource` ma `IsFullSeason` (`:42` (raport: `:91`, czyli przypisanie w mapperze)), ale nie `releaseType`;
  - `/api/v5/parse` już wysyła `isMultiSeason` i `releaseType` (schemat `ParsedEpisodeInfo` w `src/Sonarr.Api.V5/openapi.json`, 28 pól).
  - `ParseResult.tsx` czyta `isMultiSeason` (`:37`, `:138`), a w `:86` mimo to liczy `seasonNumbers.length > 1`.
- [E] We frontendzie nie ma wspólnego helpera „czy wielosezonowe”. Wzorzec `[...new Set(…seasonNumber)].sort` powtarza
  się w `InteractiveSearchReleaseRow`, `InteractiveSearchCard` i `OverrideMatchModalContent`.

**Historia i intencjonalność**
- [E] `IsMultiSeason` jako wartość wyliczana powstał w `368a40acef` (#8941) po sugestii Marka McDowalla z #8508.
  `MultiSeasonPack` i `useReleases.ts:264` pochodzą z `39cc101890` (#9073). Linie kolejki, wyboru odcinków,
  `ReleaseSceneIndicator` i OverrideMatch pochodzą z `9ad65e1e6b` (#9072), a `ParseResult.tsx:86` z `035d4c2c65` (#9330).
- [E] `isMultiSeason={seasons.length > 1}` w `QueueRow` pochodzi z patcha recenzenta dołączonego do #9072. Kolejność
  sprawdzeń w `ReleaseSceneIndicator` też wymusił recenzent. W #9073 Ion Bazan wyjaśnił, że `Show.S01-S03.Specials` ma
  zostać `Unknown`, więc `IsMultiSeason` jest sprawdzane dopiero w gałęzi `FullSeason`.
- [E] W recenzjach #9072, #9073 i #9330 nikt nie proponował wysłania pola pochodnego z backendu.
- **Werdykt:** przypadkowa złożoność (pewność średnio-wysoka). UI liczy samo, bo zasoby release nie wystawiają pola.
  Decyzje nośne:
  - `MultiSeasonPack` wymaga `FullSeason` i braku odcinków;
  - w `ReleaseSceneIndicator` sprawdzenie odcinków i numeracji absolutnej idzie przed zakresem sezonów;
  - format `SxEE` w kolejce tylko dla paczek wielosezonowych.
- [I] Przykład z #9073 wskazuje tytuł, dla którego A ≠ B (`IsMultiSeason == true`, `ReleaseType == Unknown`). Nie
  uruchamiano parsera, więc U4 raportu pozostaje otwarte.

**Wykonalność**
- **Docelowy kształt:** backend liczy A i B raz i wysyła je tam, gdzie UI ich potrzebuje. Warunki prezentacji (D) idą
  przez jeden helper TS.
  - Abstrakcje już istnieją: `ReleaseType` (enum backendu i unia TS `InteractiveImport/ReleaseType.ts:6`) oraz
    `isMultiSeason` w v5 parse.
- **Charakter zmiany:**
  - helpery TS z obecną semantyką: czysty refaktor;
  - `releaseType` w v5 Release: addytywna zmiana kontraktu;
  - ujednolicenie A i B albo przełączenie filtra `useReleases.ts:262-268` na `releaseType`: zmiana zachowania;
  - to, które pojęcie steruje auto-grabem i filtrem, jest decyzją biznesową.
- **Osłony:**
  - backend: `SeasonParserFixture.cs:125-146`, `ParsedEpisodeInfoFixture.cs:62-69`,
    `MultiSeasonSpecificationFixture.cs:44-52`, `ReleaseTypeFixture.cs:26,34,58`;
  - frontend: 0 testów; CI daje tylko `tsc` i `eslint`;
  - brak przypadku A ≠ B.
- **Koszt:** 6–7 plików frontendu, 1–2 backendu, `openapi.json` regeneruje bot.
- **Kolejność Mikado:** K6 przed K1. Dopóki `/parse` wystawia typ domenowy, zmiana nazwy publicznej właściwości
  `ParsedEpisodeInfo` zmienia JSON tego endpointu.

### K2 (D7): formater C# ↔ TS

**Obecny kształt**
- [E] C# `SeasonNumbersFormatter.cs:8-23`: `Distinct().Order()` (`:10`), angielski tekst na sztywno (`:14,19,22`).
  `.Last()` w `:17` rzuca dla pustej listy. Formater ma 4 wywołania produkcyjne. Discord (`:731`) i Slack (`:287`)
  przed wywołaniem same robią `Distinct().Order()`.
- [E] TS `formatSeasonNumbers.ts:3-21` używa kluczy `SeasonNumberToken` (`:8`), `SeasonRangeToken` (`:12`) i `SeasonListToken`
  (`:18`) i ma 3 wywołania. `ReleaseSceneIndicator.tsx:42-43` i `formatSeason.ts:15` powtarzają gałąź jednego sezonu.
- [E] Backend ma lokalizację: `ILocalizationService.GetLocalizedString(phrase, tokens)` (`LocalizationService.cs:19-26`).
  - Te same 3 klucze są w backendowym `en.json:2213,2215,2229`.
  - Discord (`:23-25`) i Slack (`:18-20`) mają wstrzyknięty serwis, ale używają go tylko przy walidacji
    (`Discord.cs:647`, `Slack.cs:229`).
  - `NotificationService` go nie wstrzykuje.
- [I] Brak sortowania w TS dziś nie szkodzi: 3 wywołania dostają dane posortowane i unikalne (`QueueResource.cs:59`,
  `OverrideMatchModalContent.tsx:71-75`, `Parser.cs:1154`). Potwierdza to I10 raportu.

**Historia i intencjonalność**
- [E] Oba formatery powstały w tym samym PR #9072 (`9ad65e1e6b`). Wersja C# trafiła najpierw do `Notifications`, a w
  ostatnim commicie PR przeniesiono ją do `Parser`.
- [E] Angielski na sztywno to odziedziczona konwencja: `GetFullSeasonMessage` zwraca `"{0} - Season {1} [{2}]"` od
  `a83b521766` (#6937, 2024).
- [E] Duplikatu nikt nie omawiał.
- **Werdykt:** duplikat to przypadkowa złożoność (pewność średnia). Decyzja nośna: teksty powiadomień i logów, które
  przypinają `NotificationServiceFixture` i `SeasonNumbersFormatterFixture`.

**Wykonalność**
- **Docelowy kształt:** jeden kontrakt w dwóch runtime'ach: normalizacja wewnątrz formatera i zdefiniowane zachowanie
  dla pustej listy. Nie jedna implementacja.
- **Charakter zmiany:**
  - normalizacja w TS: czysty refaktor (idempotentna dla dzisiejszych wejść);
  - pusta lista w C#: poprawka błędu (I9);
  - lokalizacja treści powiadomień: decyzja produktowa.
- **Osłony:** `SeasonNumbersFormatterFixture.cs:10-26` (8 przypadków, bez pustej listy), `NotificationServiceFixture.cs:72-113`.
  Discord i Slack: 0 testów. TS: 0 testów.
- **Koszt:** 1 plik C#, 2 pliki TS, 2–3 testy. Ryzyko niskie, wartość niska.

### K3 (D6): `Parser.Model` → `Parser`

**Obecny kształt**
- [E] Obie krawędzie potwierdzone: `ParsedEpisodeInfo.cs:128` → `SeasonNumbersFormatter` (przestrzeń
  `NzbDrone.Core.Parser`, `:4`) oraz `LocalEpisode.cs:57,62` → `InvalidSeasonException` (`:3`). Wyjątek łapie tylko
  `NotSampleSpecification.cs:41` (grep w `src/NzbDrone.Core`).
- [E] `ToString()` trafia do logów:
  - przez `{0}`: `Parser.cs:632,891,1272`, `ParsingService.cs:883`, `EpisodeRequestedSpecification.cs:31`;
  - przez właściwości NLog w `ParsingService.cs:557…659`, które `SentryTarget.cs:302` zamienia na tekst.
- [E] `Parser.Model` zależy też od innych przestrzeni (`LocalEpisode.cs:5-11`, `RemoteEpisode.cs:4-8`, `ReleaseInfo.cs:5-7` (raport: `:5`)).
  Usunięcie dwóch krawędzi nie zrobi z niego liścia.
- [E] W repo i w CI nie ma testów architektury.

**Historia i intencjonalność**
- [E] Podpięcie formatera w `ToString` to odpowiedź na uwagę recenzenta w #9072: „Same range/list logic as
  SeasonNumbersFormatter, can this use it?”.
- [E] `InvalidSeasonException` (`e8c5e417b6`, 2017, „Fixes #2255”) zastąpił `.Single()`, który dawał HTTP 500 w imporcie
  ręcznym.
- [U] Dlaczego formater trafił do `Parser`, a nie do `Parser.Model`.
- **Werdykt:**
  - konsolidacja formatowania: świadoma;
  - kierunek zależności: przypadkowy (pewność średnia);
  - niezmiennik `LocalEpisode` „jeden plik = jeden sezon”: świadomy i nośny (pewność wysoka).

**Wykonalność**
- **Docelowy kształt:** oba typy w `Parser.Model` albo w neutralnej przestrzeni.
- Czysty refaktor: 2 przeniesienia, 4–5 `using`, 1 test na obecny komunikat wyjątku.
- Ryzyko bardzo niskie, wartość bardzo niska. Bez reguły architektury efekt nie zostanie przypięty.

### K4 (D2): pierwszy sezon zamiast listy

**Obecny kształt**
- [E] 21 odczytów potwierdzonych. Według roli:
  - **Identyfikacja serialu przez scene mapping:** `ParsingService.cs:72,130,165,202`. `:202` zasila
    `FindSceneMapping` (`:203`), a wynik wybiera serial w `FindSeries` (`:521-534`). `DownloadDecisionMaker.cs:106`
    buduje tylko komunikat.
  - **Źródło `MappedSeasonNumber`:** `ParsingService.cs:202,290`, `PendingReleaseService.cs:383`.
  - **Ścieżki jednego sezonu albo odcinka:** `ParsingService.cs:329,481,783,785,789,843`. [I] Dla paczek są
    nieosiągalne, bo gałąź `FullSeason` wraca wcześniej (`:295-303`).
  - **Właściwości modelu:** `ParsedEpisodeInfo.cs:74,87,132,140,142`.
  - **`Parser.cs:715`:** chronione warunkiem `Count: 1` (`:713`).
  - **Zgodność v3:** 2 odczyty.
- [E] Żaden z 21 odczytów nie leży w specyfikacji. `SeasonMatchSpecification.cs:34-37` i
  `SingleEpisodeSearchMatchSpecification.cs:48-51` używają `Contains` na całej liście.
- [E] `MappedSeasonNumber` to pojedynczy `int?` (`RemoteEpisode.cs:17`). Odczyty: `ParsingService.cs:253,256`,
  `SeasonMatchSpecification.cs:37`, `SingleEpisodeSearchMatchSpecification.cs:51` (zapasowo przy pustej liście).
- [E] Encji ani klucza „paczki” nie ma. „Season pack” w konfiguracji to `FullSeason` (`SeasonPackOnlySpecification.cs:33`,
  `SeedConfigProvider.cs:52-61`).
- [E] `FindSceneMappings(IEnumerable<int>)` (`SceneMappingService.cs:21,128`) wołane jest tylko w `ParsingService.cs:411`.

**Historia i intencjonalność**
- [E] `368a40acef` (#8941) wprowadził `SeasonNumber` jako akcesor `FirstOrDefault(0)` bez zmiany zachowania.
  `8f8226786b` (#9044) to zamiana mechaniczna. Opis PR: „Callers that need a single season use the first entry… with no
  change in how releases are matched”.
- [E] W #9072 próbowano identyfikacji po wszystkich sezonach. Po recenzji wycofano się do pierwszego sezonu.
  - Mark McDowall: „Trying every season here means a mapping that only covers a later season can pick the series for
    the whole pack”.
  - Mark McDowall: „I think the risk is low enough to assume it follows the first season, otherwise it's going to be a
    mess to unravel”.
  - Opis PR: „the series itself is still identified from the first season”.
- **Werdykt:** identyfikacja serialu po pierwszym sezonie to **świadoma decyzja nośna** (pewność wysoka). Ryzyko I4
  przyjęto świadomie. Pozostałe odczyty są mechaniczne i działają na ścieżkach jednego sezonu.

**Wykonalność: zatrzymane**
- Prawdziwa naprawa to **przeprojektowanie pojęć biznesowych**, a nie struktury kodu. Trzeba by rozstrzygnąć:
  - czy paczka S01-S03 z mappingiem dla S2 może wskazać inny serial;
  - co znaczy „mapped season” dla paczki;
  - jak dopasowuje się wyszukiwanie sezonu.
  To przedmiot osobnej, późniejszej analizy.
- [E] Regułę „pierwszy sezon” celowo przypinają testy `GetEpisodesFixture.cs:739-755,757-771` (raport: `757-768`) i
  `MapFixture.cs:435-460` (raport: `435-459`), `463-479` (raport: `463-477`).
- Jedyny bezpieczny ruch strukturalny to nazwanie reguły („sezon identyfikujący”) jedną właściwością zamiast około 7
  kopii. Byłby to czysty refaktor, ale nie naprawa długu.

### K5 (D8, część 1): dwie kopie zgodności v3

**Obecny kształt**
- [E] V3 `ReleaseResource` jest płaski i nie składa `ParsedEpisodeInfoResource`. Ten ostatni używa tylko V3
  `ParseResource.cs:13`.
- [E] Oba mapowania kopiują te same 14 pól. `ReleaseResource` jest też wejściem (`ToModel` `:169-204`), więc jego JSON to
  kontrakt.
- [E] V5 `ReleaseResource` składa podzasoby (`:13-16`).
- [E] Testy: tylko dla Parse (`ParsedEpisodeInfoResourceFixture.cs:14-26`). Integracyjny `ReleaseFixture.cs:10` ma
  `[Ignore]`.

**Historia i intencjonalność**
- [E] `ReleaseResource` spłaszcza pola parsowania od 2013 roku (`7297c1b8e4` w 2017). Parse v3 wystawiał typ domenowy od
  `cfefed34fc` (2015) do `77ef058dca` (#8836, 2026-09-16).
- [E] -1 zaproponował Bogdan („since 0 is used as special season”). Mark McDowall: „Null and v3 API falls back to `-1`
  seems reasonable to me”. Test przypina -1.
- **Werdykt:**
  - kontrakt v3 (int, pierwszy sezon, -1 przy braku sezonu): **świadoma decyzja nośna** (pewność wysoka);
  - dwie kopie: przypadkowa złożoność (pewność średnia), skutek dwóch endpointów o różnej historii.

**Wykonalność**
- Wspólny helper w `Sonarr.Api.V3` to czysty refaktor 2 linii z testem `[2,3,4] → 2`, `[] → -1`.
- Frontend nie woła v3 poza akcjami dostawców (`useProviderOptions.ts:77`).
- Wartość znikoma.

### K6 (D8, część 2): v5 Parse wystawia typ domenowy

**Obecny kształt**
- [E] `src/Sonarr.Api.V5/Parse/ParseResource.cs:13`; przypisania w `ParseController.cs:71,84`. W obu API to jedyna
  właściwość typu `ParsedEpisodeInfo` (C19 raportu). V3 wystawia wynik parsowania przez zasób (V3 `ParseResource.cs:13`).
- [E] Ten sam typ ma trzy role naraz:
  - model domeny;
  - JSON w bazie (`PendingRelease.cs:12`, `TableMapping.cs:205`);
  - kontrakt v5.
- [E] Pola:
  - schemat domenowy w `openapi.json` v5 ma 28 pól;
  - V5 `Release/ParsedEpisodeInfoResource` ma 13;
  - brakuje 15: `releaseTitle`, `seriesTitleInfo`, `specialAbsoluteEpisodeNumbers`, `languages`, `isPartialSeason`,
    `isMultiSeason`, `isSeasonExtra`, `isSeasonTitle`, `isSplitEpisode`, `isMiniSeries`, `seasonPart`,
    `releaseTokens`, `dailyPart`, `isPossibleSceneSeasonSpecial`, `releaseType`.
- [E] `/api/v5/parse` konsumuje we frontendzie `useParse.ts:7` i `ParseResult.tsx`.
  - `ParseResult.tsx` czyta m.in. `seriesTitleInfo.year` (`:58`, bez `?.`), `seriesTitleInfo.allTitles` (`:64`),
    `languages` (`:44`) i `isMultiSeason` (`:37`, `:138`).
  - `ParseModel.ts:15-39` jest pisany ręcznie, więc `tsc` nie wykryje zmiany kształtu.
- [E] W `src` nie ma `CustomSchemaIds` (grep), więc identyfikator schematu to nazwa klasy. [I] Druga klasa o nazwie
  `ParsedEpisodeInfoResource` w dokumencie v5 dałaby konflikt schematów.

**Historia i intencjonalność**
- [E] V5 `ParseResource` powstał w `19a65d672f` („Add v5 parse endpoint”, #8171, 2025-11-10, bez recenzji). To kopia 1:1
  ówczesnego v3, z typem domenowym.
- [E] Zasada recenzenta „better to have a ParsedEpisodeInfoResource” (#8836, 2026-09-07) objęła tylko v3.
- [E] Skutek: `8f8226786b` po cichu zmienił odpowiedź `/api/v5/parse`, a PR #9330 to naprawił: „Fixing regression since
  8f8226786b… due to change from `seasonNumber` to `seasonNumbers`”.
- [E] Filtr ścieżek `api_docs.yml` ustawiono w `3840e97da2` (#5612). `Sonarr.Http` doszedł w #5821. W historii pliku
  (`git log -p`) `src/NzbDrone.Core` nie pojawił się w filtrze, a w przeczytanych PR-ach nikt o tym nie dyskutował.
  Siatką jest cotygodniowy cron.
- **Werdykt:** przypadkowa złożoność (pewność średnio-wysoka). Decyzja nośna: v5 nie jest stabilne (#9044: „not in a
  stable release yet”). Przycięcie pól byłoby więc dopuszczalne, ale to osobna zmiana.

**Wykonalność:** w rankingu na miejscu 1 ([sekcja 5](#5-refactor-opportunities)).

### K7 (D4): odrzucone `Permanent`, ale do pobrania ręcznie

**Obecny kształt**
- [E] Typ odrzucenia należy do specyfikacji, a nie do decyzji (`IDownloadDecisionEngineSpecification.cs:7`,
  `DownloadDecisionMaker.cs:230`).
  - `RejectionType` ma tylko `Permanent` i `Temporary` (`RejectionType.cs:5-6`).
  - Z 38 implementacji `IDownloadDecisionEngineSpecification` 6 ma `Temporary`, a 32 `Permanent` (grep plików w
    `DecisionEngine/Specifications`; sprawdzone w głównym kontekście).
- [E] `MultiSeasonSpecification` ma `Type => Permanent` (`:16`) i nie czyta `information` (`:18-27` (raport: `:18-24`)). Źródło
  wyszukiwania jest jednak dostępne: `ReleaseDecisionInformation.SearchCriteria` (`:7-8`) i
  `SearchCriteriaBase.InteractiveSearch` (`:23`). Korzystają z niego np. `PendingSpecification.cs:27,32` i
  `DelaySpecification.cs:34` (obie `Temporary`).
- [E] `DownloadRelease` (V5 `:88-188`, V3 `:71-169`) nie czyta ani `Rejections`, ani `DownloadAllowed`. Cache grabu
  trzyma samo `RemoteEpisode`, bez decyzji (V5 `:282`, `:90`). [I] Kontroler strukturalnie nie widzi odrzuceń.
- [E] UI potwierdza tylko przy `!downloadAllowed`, z komunikatem o nieznanym serialu lub odcinku
  (`InteractiveSearchResult.tsx:62-73,122`). Odrzucenia służą tylko do ikon i filtrów (`ReleaseStatusIcons.tsx:22,89-96`).

**Historia i intencjonalność**
- [E] Oś czasu:
  - `6c91639d64` (2013): przycisk grabu znika tylko przy `Series == null`;
  - `e00ec8b01b` (2015): `DownloadAllowed = Episodes.Any()`;
  - `8aecec507e` (2019, #395): wymuszony grab z potwierdzeniem przy `!downloadAllowed`;
  - #5043 (2022), Mark McDowall: „assume the user knows what they're doing”;
  - #8938, Mark McDowall: „avoiding them for automatic grabs is a reasonable first step” i „Interactive Search shows
    the same rejections that Automatic searches do… important limitation for debugging”;
  - PR #9075 (`fad31c8de5`): „Multi-season packs are still not grabbed automatically”.
- **Werdykt: świadome ograniczenie, decyzja nośna** (pewność wysoka). Refaktor nie może złamać trzech rzeczy:
  1. Specyfikacja odrzuca paczkę również w wyszukiwaniu interaktywnym, co służy diagnostyce.
  2. Grab interaktywny ignoruje odrzucenia. Bramką jest obecność odcinków: `DownloadAllowed = Episodes.Any()`
     (`DownloadDecisionMaker.cs:134`) w UI oraz 404 bez odcinków w kontrolerze (V5 `ReleaseController.cs:174-177`).
  3. `Permanent` oznacza brak grabu automatycznego i brak wpisu do pending.

**Wykonalność: zatrzymane**
- „Permanent” w Sonarrze znaczy „silnik nie pobierze sam”, a nie „zabronione”. [I] Release z odrzuceniem dowolnej z 32
  specyfikacji `Permanent` da się pobrać ręcznie w ten sam sposób, o ile ma zmapowane odcinki. Kontroler nie widzi
  odrzuceń, bo cache trzyma samo `RemoteEpisode`. MultiSeason wyróżnia tylko komunikat w `:23`, który od `fad31c8de5` obiecuje obejście.
- Jawna kategoria typu „wymaga decyzji użytkownika” to **przeprojektowanie pojęcia produktowego**, a nie struktury
  kodu. Zatrzymuję się.
- Niezależnie od decyzji warto dopisać testy charakteryzujące. Nie są refaktorem.
  - API: `TestBase<ReleaseController>` (precedens `EpisodeControllerFixture.cs:14`). `DownloadRelease` dla
    `RemoteEpisode` z cache z sezonami 1–3 woła `DownloadReport` raz.
  - Core: dla S01-S03 i `InteractiveSearch = true` oczekiwane jest `Rejected == true`, `TemporarilyRejected == false`
    i `DownloadAllowed == true`.
  - Test `ReleaseController`, który da się uruchomić, dziś nie istnieje (`ReleaseFixture.cs:10` ma `[Ignore]`).

### K8 (D5, część 1): statyczny parser w specyfikacji importu

**Obecny kształt**
- [E] `MultiSeasonPackSpecification` przyjmuje w konstruktorze tylko `Logger` (`:17-20`).
- [E] `GetFolderSeason` (`:80-108`) robi tylko operacje na łańcuchach (`Path.GetDirectoryName`, `Path.GetFileName`), bez
  dysku.
  - Sprawdza folder rodzica i maksymalnie dwa poziomy wyżej: `MaxFolderDepth = 3` (`:13`), pętla `depth < 3` (`:84`).
  - Na każdym poziomie woła `Parser.ParseSeasonFolder` (`:90`), który sam woła `ParseTitle` (`Parser.cs:711`), oraz
    `ParseTitle(...)?.IsMultiSeason` jako warunek stopu na folderze paczki (`:98`).
- [E] W `src/NzbDrone.Core/MediaFiles/EpisodeImport/Specifications/` wywołania statycznych parserów (`Parser.Parser`,
  `QualityParser`, `LanguageParser`, `ReleaseGroupParser`, `SceneChecker`) występują tylko w `:90` i `:98` tej klasy
  (grep). `MatchesFolderSpecification` używa wstrzykniętego `IParsingService`.
- [E] `IParsingService` (`ParsingService.cs:14-24`) nie opakowuje `ParseTitle` ani `ParseSeasonFolder`.
- [E] Agregatory to istniejący szew: `IAggregateLocalEpisode` (`IAggregateLocalEpisode.cs:6`), wstrzykiwane jako
  `IEnumerable<>` do `AggregationService.cs:22,28`. Agregację wołają oba wejścia importu: prywatne `GetDecision`
  (`ImportDecisionMaker.cs:124`) i `ReprocessItem` (`ManualImportService.cs:187` (raport: `:185`)).

**Historia i intencjonalność**
- [E] Pierwsze wywołanie `ParseSeasonFolder` pochodzi z `fad31c8de5`. Przechodzenie w górę, stop na folderze paczki i
  `MaxFolderDepth = 3` dodał `21041246bf` (#9270, 2026-11-17). Bogdan w recenzji: „Maybe a max depth of 3 is
  reasonable?”.
- [E] `81e385bebf` (2018) przeniósł parsowanie ze specyfikacji do `LocalEpisode`: `-Parser.Parser.ParseTitle(dirInfo.Name)`
  → `localEpisode.FileEpisodeInfo`. Ten sam commit wprowadził `IAggregateLocalEpisode` i `AggregationService`.
- [E] Statyczny parser poza specyfikacjami to przyjęty wzorzec w MediaFiles: `ParsePath` w `ImportDecisionMaker` (2014),
  `ManualImportService` (2015), agregatory (2020).
- **Werdykt:** statyczny parser jako taki to przyjęty wzorzec. Parsowanie folderów wewnątrz specyfikacji to odejście od
  kierunku z 2018 roku bez dyskusji, czyli **przypadkowa złożoność** (pewność średnia). Decyzje nośne:
  - zatrzymanie na folderze paczki;
  - istnienie limitu głębokości. Wartość 3 to heurystyka recenzenta.

**Wykonalność:** w rankingu na miejscu 3 ([sekcja 5](#5-refactor-opportunities)).

### K9 (D5, część 2): migracje wołają żywy parser

**Obecny kształt**
- [E] 8 wywołań w 6 migracjach potwierdzone (B14). Żywą logikę domeny wołają też migracje 163
  (`VideoFileInfoReader.GetHdrFormat` `:369`, `FileExtensions.RemoveFileExtension` `:814`) i 166
  (`SeriesTitleNormalizer.Normalize` `:30`). Takich migracji jest więc 12 (raport: 8; dochodzą 102, 111, 155 i 169, które
  wołają `Language.FindById`), a nie 7 (`repo-map.md`, strefa 5).
- [E] Wzorce zamrożenia już istnieją:
  - wersjonowane klasy zagnieżdżone, np. `ParsedEpisodeInfo161/162` w 161, `MediaInfo162/163` w 163,
    `EpisodeFile225` w 225;
  - prywatne kopie metod w 163;
  - `198:63-86` to niemal kopia `AggregateSubtitleInfo.cs:46-70`, która nadal woła żywy `LanguageParser`.
- [E] Zależności migracje dostają tylko statycznie (`MigrationController.cs:44-67`, `NzbDroneMigrationBase.cs:10-15`).

**Historia i intencjonalność**
- [E] Mark McDowall w #5964 (2023-11-19): „The migration should be a snapshot in time and instead of calling this
  function we should extract the necessary pieces into a function in this migration”. W tym samym PR (2023-12-15):
  „we do use parsers elsewhere, but their inputs are usually pretty basic, so should be safe”.
- [E] Recenzje migracji z `ParseTitle`:
  - #6567 (203): tylko wydajność;
  - #6573 (204): recenzent sam zaproponował `ParseTitle`;
  - #9044 (237): wzorowano się na 203 i dodano porównanie `parsedSeasonNumbers[0] == seasonNumber` z fallbackiem
    (`237:45-54`).
- [E] W historii gita migracji 053, 163, 195, 198, 203, 204 i 237:
  - 203, 204, 195 i 237 po utworzeniu się nie zmieniły;
  - 198 dostała tylko obsługę `null`;
  - poprawki 053 i 163 były kompilacyjne (zmiany nazw, API, bump biblioteki);
  - żadna z tych poprawek nie wynikała ze zmiany zachowania parsera.
- **Werdykt: świadome ograniczenie, decyzja nośna** (pewność wysoka): modele i serwisy domeny w migracji zamrażać, ale
  statyczne parsery z prostym wejściem są dopuszczone.

**Wykonalność**
- Zamrożenie `ParseTitle` wymagałoby skopiowania ok. 2,8 tys. linii: `Parser`, `LanguageParser`, `QualityParser`,
  `ReleaseGroupParser` i `ParserCommon`, w tym 109 (raport: 110) regexów w `Parser.cs:21-468` (raport: `:21-469`). [I] Podzbiór regexów zmieniłby wynik,
  bo liczy się kolejność dopasowań.
- [E] Dryf już nastąpił: migracja 237 powstała 2026-10-21, a 13 dni później `fad31c8de5` zmienił regex używany przez
  `ParseTitle`.
- [E] Czujniki dryfu istnieją: fixture'y migracji 195, 198, 203 i 237 biegną w CI na SQLite i na PG 16/17/18. Migracje
  053 i 204 fixture'ów nie mają.
- Zamrożenie 053 (3 regexy) i 195 (1 regex) jest wykonalne, ale ma niską wartość. Migracje 203, 204 i 237 mają
  bezpieczne fallbacki (`203:43`, `204:58`, `237:45-54`), a `ParseTitle` łapie wyjątki (`Parser.cs:839-848`).

### K10 (D9): filtr `MultiSeason` w imporcie ręcznym

**Obecny kształt**
- [E] `ReprocessItem` z wybranymi odcinkami (`ManualImportService.cs:157-204`) wykonuje kolejno:
  1. buduje `LocalEpisode`;
  2. wywołuje agregację;
  3. przywraca wartości wybrane przez użytkownika;
  4. woła publiczne `GetDecision` (`ImportDecisionMaker.cs:101-107`), które uruchamia same specyfikacje;
  5. filtr `:201` usuwa `MultiSeason`.
  - `InvalidSeasonOrEpisode` powstaje tylko w prywatnym `GetDecision` przy pustych `Episodes` (`:126-139`), którego
    używa skan (`ManualImportService.cs:292,367`). W `ReprocessItem` ten powód nie powstaje.
- [E] `Execute` buduje `new ImportDecision(localEpisode)` bez odrzuceń (`:573`), a ważność wiersza w UI nie zależy od
  odrzuceń (`InteractiveImportRow.tsx:147-154`). [I] Filtr wpływa więc tylko na to, co widać w UI.
- [E] Filtr po enumie występuje w kodzie tylko w `:201`. `RejectedImportService.cs:33,41,47,53` rozgałęzia się po enumie.
  `ImportRejection` ma tylko `Reason`, `Message` i `Type` (raport: `Reason` i `Type`), dziedziczone z `Rejection<T>`. Enum jest w kontrakcie v5 (`ManualImportResource.cs:79`).
- [E] `CompletedDownloadService.cs`: 0 odwołań do `ImportRejectionReason` (grep).

**Historia i intencjonalność**
- [E] `f91ebd4c07` (#8417): import ręczny „won't show the rejection because it's not checked for each file”, czyli jest
  drogą ucieczki.
- [E] Specyfikacja per plik z `fad31c8de5` sprawiła, że odrzucenie zaczęło się pokazywać, i dodano filtr („cleared once
  episodes are picked”) z testami `should_drop_multi_season_rejection…` i `should_keep_other_rejections…`. Recenzenci
  tego nie komentowali.
- [E] #9354 nie ma komentarzy.
- **Werdykt:**
  - cel: świadomy (pewność wysoka);
  - mechanizm filtrowania po enumie: przypadkowa złożoność (pewność średnia);
  - decyzja nośna: po ręcznym wyborze odcinków `MultiSeason` znika, a pozostałe odrzucenia zostają.
  - [U] Czy pominięcie analogicznej podpowiedzi w `FullSeasonSpecification.cs:26` („manually import”) jest celowe.

**Wykonalność**
- Odrzucenie niosące cechę „rozstrzygalne ręcznym wyborem odcinków” wymaga nowej abstrakcji.
- Czysty refaktor, jeśli cechę dostanie tylko `MultiSeason`. Rozszerzenie na inne powody zmienia zachowanie.
- Koszt: 2–3 pliki produkcyjne. Ryzyko niskie, wartość niska.

### K11 (D10): dwa liczniki „wszystko zaimportowane”

**Obecny kształt**
- [E] Import automatyczny: `VerifyImport` (`CompletedDownloadService.cs:225-297`, publiczne w interfejsie, `:24`).
  - Warunek `:227-230`: odcinki zaimportowane w bieżącym przebiegu ≥ `Max(1, RemoteEpisode.Episodes.Count)`, bez
    ochrony przed `null`.
  - Fallback z historii przez `ITrackedDownloadAlreadyImported.IsImported` (`:262-263`).
  - `DownloadCompletedEvent` niesie serial i odcinki z `RemoteEpisode` (`:244-248`).
  - Woła go też `DownloadedEpisodesCommandService.cs:58`.
- [E] Import ręczny (`ManualImportService.cs:619-651`):
  - grupuje po `DownloadId`;
  - warunek `:639-641` ma to samo wyrażenie, z `?.` i `?? 1`;
  - nie ma fallbacku z historii;
  - zdarzenie niesie odcinki i wydanie z `LocalEpisode` (`:646-649`);
  - konstruktor nie przyjmuje ani `IHistoryService`, ani `ICompletedDownloadService`.
- [E] Zdarzenie obsługują `DownloadEventHub`, `DownloadHistoryService` i `NotificationService`.

**Historia i intencjonalność**
- [E] Oś czasu:
  - `4ac9fd939a` (2014-12): licznik w `CompletedDownloadService`;
  - `6dd22e7dcb` (2015): kopia wyrażenia w imporcie ręcznym;
  - `3916495329` (2019-05): fallback z historii, tylko w `CompletedDownloadService`.
- [E] Regułę liczenia poprawiano osobno w obu miejscach. Oba commity dotyczą plików wieloodcinkowych:
  - `92c61701f2` (2019-11-16): „Fixed: Imports of multi-episode files did not trigger the download completion event…”;
  - `417340c2c6` (2020-04-25): „Fixed: Manual imports of multi-episode files being treated as fully imported”.
- [E] `0b1e99991e` (2020-04-29) wydzielił publiczne `VerifyImport`, ale import ręczny nie został na nie przełączony.
  Null-safety w imporcie ręcznym doszło w `5a9df521ad` (#4831). Treść zdarzenia poprawiono w `69fd6f1344` i `8c50e4469e`
  (#9051, #9297).
- **Werdykt: przypadkowa złożoność** (duplikacja, pewność średnio-wysoka). [U] Uzasadnienie rozdzielenia. Decyzje
  nośne:
  - stan `Imported` dopiero po wszystkich odcinkach `RemoteEpisode`, ze wszystkich sezonów;
  - null-safety w imporcie ręcznym;
  - serial w `DownloadCompletedEvent` (#9051, #9297).

**Wykonalność:** w rankingu na miejscu 2 ([sekcja 5](#5-refactor-opportunities)).

## 4. Korekty raportu źródłowego

Każde twierdzenie oceniono osobno. Raportu źródłowego nie edytowano.

| Twierdzenie raportu | Werdykt | Dowód |
|---|---|---|
| D10: „Import automatyczny porównuje z odcinkami całego `RemoteEpisode`. Import ręczny liczy tylko bieżącą partię” | **częściowo sprzeczne.** Oba liczą odcinki z bieżącego przebiegu i porównują z `RemoteEpisode.Episodes.Count`. Różnice: fallback z historii (tylko `CompletedDownloadService.cs:262-263`), źródło treści zdarzenia, null-safety. Wniosek I12 (dokończenie zależy od kolejnego `Check`) zostaje jako niesprawdzona hipoteza, bo fallback może zadziałać przy następnym `Check` | `CompletedDownloadService.cs:227-230`, `ManualImportService.cs:639-641` (sprawdzone w głównym kontekście) |
| D9: „Plik bez sezonu może jednak dostać wcześniej `InvalidSeasonOrEpisode`, którego filtr nie usuwa” | **sprzeczne dla `ReprocessItem`, prawdziwe dla skanu.** W skanie plik z pustymi `Episodes` dostaje `InvalidSeasonOrEpisode` przed specyfikacjami. Po ręcznym wyborze odcinków publiczne `GetDecision` uruchamia same specyfikacje, więc ten powód nie powstaje i filtr nie ma czego usuwać | `ImportDecisionMaker.cs:101-107,126-139`; `ManualImportService.cs:184-203` |
| Sekcja 3: „`CompletedDownloadService` ↔ `ManualImportService`… łączy je tylko enum `ImportRejectionReason`” | **historyczne.** Na HEAD `CompletedDownloadService.cs` ma 0 odwołań do enuma; usunął je `fad31c8de5` | grep |
| D1: „Trzy definicje wielosezonowości” | **doprecyzowane.** Pojęcia są co najmniej 4 (A–D w K1). `MultiSeasonPack` wymaga też braku numerów odcinków. W backendzie liczą to również `NotificationService.cs:65`, Discord i Slack | `ParsedEpisodeInfo.cs:99-111` (sprawdzone) |
| D4 / I1: każde odrzucenie `Permanent` da się pobrać ręcznie | **potwierdzone i wzmocnione.** Cache grabu trzyma samo `RemoteEpisode` bez decyzji, więc kontroler strukturalnie nie widzi odrzuceń. Cecha istnieje od 2013 roku i jest świadoma | V5 `ReleaseController.cs:90,282`; historia K7 |
| D6: „tekst powiadomień bez lokalizacji” | **potwierdzone, z uzupełnieniem.** `ILocalizationService` i klucze `Season*Token` w backendowym `en.json` istnieją, ale treści powiadomień ich nie używają | `LocalizationService.cs:19-26`; `en.json:2213,2215,2229` |
| D8: opóźnienie `openapi.json` dla zmian w Core | **potwierdzone.** W historii `api_docs.yml` `NzbDrone.Core` nie pojawił się w filtrze (`3840e97da2`, #5612, #5821). Skutek dla v5 parse: regresja UI naprawiona w #9330 | `gh pr view 9330` (sprawdzone) |
| Mapa, strefa 5: „7 migracji woła kod domeny” | **doprecyzowane:** 12 (raport: 8). Dochodzą 166 (`SeriesTitleNormalizer.Normalize`, `:30`) oraz 102, 111, 155 i 169 (`Language.FindById`) | grep sub-agenta; ast-grep R30 |
| Mapa: „Przeniesienie `SeasonNumbersFormatter` do `Parser.Model` → znika świeży cykl” | **sprzeczne** (jak już ustalił raport). Krawędź `LocalEpisode` → `InvalidSeasonException` zostaje | K3 |

## 5. Refactor opportunities

Kryterium: koszt długu poparty dowodem (regresja, poprawki w dwóch miejscach, luka testowa o najwyższym skutku) wobec
kosztu zmiany (pliki, kontrakty, osłony). Kandydaci, których prawdziwa naprawa to decyzja biznesowa albo którzy są
świadomą decyzją nośną, nie wchodzą do rankingu. Każda faza jest czystym refaktorem. Zmiana zachowania, nawet
sąsiednia, jest wymieniona osobno jako odrębna zmiana.

### 1. K6: osobny DTO dla `/api/v5/parse`

- **Obecny kształt:** `ParseResource.ParsedEpisodeInfo` jest typu domenowego (`src/Sonarr.Api.V5/Parse/ParseResource.cs:13`;
  `ParseController.cs:71,84`). Ten typ jest jednocześnie modelem, JSON-em w `PendingReleases` i kontraktem v5.
- **Docelowy kształt:** zasób v5 w `Sonarr.Api.V5/Parse` z mapperem. JSON ma być 1:1 z dzisiejszym (28 pól), a klasa
  musi mieć unikalną nazwę (nie `ParsedEpisodeInfoResource`). Istniejący zasób Release się nie nadaje, bo brakuje mu 15
  pól, a `ParseResult.tsx:58,64` czyta `seriesTitleInfo` bez `?.`.
- **Dlaczego miejsce 1:**
  - **Koszt długu potwierdzony:** `8f8226786b` zmienił odpowiedź `/api/v5/parse` bez dotykania plików
    `Sonarr.Api.V5/Parse`, a regresję UI trzeba było naprawić w #9330.
    - `ParsedEpisodeInfo` ma 96 zależnych typów (NDepend). Zmiana jego publicznych właściwości, robiona z myślą o tych
      typach, trafia do kontraktu `/api/v5/parse`.
    - Zmiana tylko w Core nie uruchamia regeneracji `openapi.json`. Po `368a40acef` trwało to 14 dni.
  - **Koszt zmiany niski:** 3 pliki produkcyjne i 1 test. Bez Core, bazy i frontendu, jeśli JSON zostanie 1:1. Tańsze
    są tylko K3 i K5, ale ich koszt długu jest znikomy.
  - **Prerekwizyt dla innych prac:** to krok Mikado przed K1 i przed każdą przyszłą pracą nad K4, bo odcina kontrakt od
    modelu.
  - [I] **Efekt uboczny:** po zmianie kontrakt parse żyje w `src/Sonarr.Api.V5/**`, który jest w filtrze
    `api_docs.yml`. Opóźnienie dokumentacji z D8 przestaje dotyczyć tego endpointu bez zmiany konfiguracji CI.
- **Blast radius:**
  - endpoint `/api/v5/parse` i jego konsumenci: `useParse.ts`, `ParseResult.tsx`, `ParseModel.ts` oraz nieznani klienci
    zewnętrzni;
  - `openapi.json` v5: zmieni się nazwa schematu i mogą zniknąć flagi `readOnly` pól wyliczanych. Diff przygotuje bot;
  - bez zmian w bazie i Core.
- **Ścieżka** (każdy krok osobno odwracalny):
  1. Test charakteryzujący serializację `ParseResource` (krok prerekwizyt).
  2. Nowy DTO i mapper, jeszcze nieużywane.
  3. Przełączenie `ParseResource.cs:13` i `ParseController.cs:71,84`. Test z kroku 1 ma zostać zielony.
  4. Przegląd diffu `openapi.json` wygenerowanego przez bota.
  5. Osobna zmiana, poza refaktorem: ewentualne przycięcie pól albo dodanie `releaseType` do `ParseModel.ts`. v5 nie jest
     stabilne (#9044), ale to zmiana kontraktu.
- **Pierwszy krok-prerekwizyt:** w `src/NzbDrone.Api.Test/v5/Parse/` (katalog do utworzenia; dziś `v5` ma tylko
  `Episodes` i `Queue`) test serializacji `ParseResource` opcjami STJson projektu (`STJson.cs`). Ma przypiąć:
  - dla wyniku `Parser.ParseTitle("Series.Title.S01-S03.1080p…")`: zestaw 28 nazw pól, `isMultiSeason: true`,
    `releaseType: "multiSeasonPack"`, `seasonNumbers: [1,2,3]`;
  - drugi przypadek: pojedynczy odcinek.

### 2. K11: wspólny predykat kompletności pobrania

- **Obecny kształt:** to samo wyrażenie „odcinki zaimportowane w przebiegu ≥ `Max(1, RemoteEpisode.Episodes.Count)`”
  jest w dwóch miejscach:
  - `CompletedDownloadService.cs:227-230`: bez null-safety, z fallbackiem z historii (`:262-263`);
  - `ManualImportService.cs:639-641`: z `?.` i `?? 1`, bez fallbacku.
  - Publiczne `VerifyImport` (`:24`) istnieje od 2020 roku, ale import ręczny z niego nie korzysta.
- **Docelowy kształt:** jeden czysty predykat kompletności, np. w `CompletedDownloadService` albo w
  `Download/TrackedDownloads`. Liczbę oczekiwanych odcinków podaje wywołujący, a oba miejsca z niego korzystają. Fallback
  z historii zostaje tam, gdzie jest dziś.
- **Dlaczego miejsce 2:**
  - **Koszt długu potwierdzony:** regułę liczenia poprawiano osobno w obu miejscach, `92c61701f2` (2019-11) i
    `417340c2c6` (2020-04), a null-safety tylko w jednym (`5a9df521ad`).
    - Oba pliki leżą w strefach ryzyka 1 i 2 mapy.
    - Artefakt 2 mapy nazywa `ManualImportService` „najbardziej podejrzanym modułem backendu”: 13 commitów, z tego 10
      poprawek, i 3 testy (`artifact-2-structure-backend.md:111`; `repo-map.md`, strefa 2).
  - **Koszt zmiany niski:** 2–3 pliki produkcyjne, bez API i bazy.
  - **Dlaczego nie wyżej:** czysty refaktor obejmuje tylko predykat. Główna różnica, brak fallbacku z historii w imporcie
    ręcznym, to zmiana zachowania. Wartość samego refaktoru to jeden punkt dla przyszłej poprawki zamiast dwóch.
  - **Osłona jest asymetryczna:**
    - `CompletedDownloadService`: 18 atrybutów `[Test]` w `ImportFixture.cs` oraz `MultiSeasonImportFixture.cs:171,197,213`;
    - import ręczny: 1 test kompletności (`ManualImportCompletionFixture.cs:103`, jeden odcinek).
    Większość pracy to więc prerekwizyt.
- **Blast radius:**
  - `CompletedDownloadService.cs`, `ManualImportService.cs` i ewentualnie interfejs;
  - handlery `DownloadCompletedEvent` (`DownloadEventHub`, `DownloadHistoryService`, `NotificationService`) bez zmian,
    jeśli treść zdarzenia zostaje;
  - bez kontraktów API i bazy.
- **Ścieżka:**
  1. Testy charakteryzujące importu ręcznego (krok prerekwizyt).
  2. Wydzielenie predykatu i użycie go w `CompletedDownloadService.cs:227-230`. Testy `CompletedDownloadService` mają
     zostać zielone.
  3. Użycie predykatu w `ManualImportService.cs:639-641`, z oczekiwaną liczbą liczoną jak dziś (`?? 1`).
  4. Osobna zmiana, po decyzji opiekunów: fallback z historii dla importu ręcznego (`ITrackedDownloadAlreadyImported`) i
     ewentualnie distinct po Id odcinka.
- **Pierwszy krok-prerekwizyt:** testy w `ManualImportCompletionFixture`, dla `TrackedDownload` z `RemoteEpisode` z
  dwoma odcinkami:
  - import jednego pliku: brak `DownloadCompletedEvent`, stan bez zmian;
  - import drugiego pliku w osobnym `Execute`: dziś brak `Imported`; test przypina brak fallbacku;
  - `RemoteEpisode == null` z jednym plikiem: `Imported` (`?? 1`).

### 3. K8: sezon z folderu liczony przez agregator

- **Obecny kształt:** specyfikacja sama przechodzi po folderach i woła statyczny parser
  (`MultiSeasonPackSpecification.cs:80-108`, `:90`, `:98`). Na każdym poziomie parsuje ten sam folder do dwóch razy. To
  jedyna specyfikacja importu, która woła `Parser.Parser.*`.
- **Docelowy kształt:** powrót do wzorca z `81e385bebf`. Sezon z folderu liczy agregator (`IAggregateLocalEpisode`) i
  zapisuje go w polu `LocalEpisode`, a specyfikacja tylko je czyta. Zatrzymanie na folderze paczki i limit głębokości
  przechodzą do agregatora bez zmian.
- **Dlaczego miejsce 3:**
  - **Koszt długu:**
    - kod jest świeży (`fad31c8de5`, `21041246bf`, 2 tygodnie między nimi);
    - odchodzi od przyjętego kierunku;
    - test nie przypina limitu głębokości, czyli luki nr 1 według skutku z raportu (plik anime w złym sezonie, I6);
    - gałąź `:77` też jest bez testu;
    - testy wołają statyczny parser (`MultiSeasonPackSpecificationFixture.cs:27-28,34,48,84`).
  - **Koszt zmiany:**
    - 1–3 pliki produkcyjne, tylko Core;
    - funkcja jest deterministyczna, więc refaktor jest czysty;
    - osłony są dobre: 13 metod w `MultiSeasonPackSpecificationFixture.cs:46-160` i `MultiSeasonImportFixture`.
  - **Dlaczego niżej niż K11:** dług dotyczy jednej klasy z jednym konsumentem, a nie reguły zdublowanej w dwóch
    hotspotach.
- **Blast radius:**
  - `MultiSeasonPackSpecification`, nowy agregator (wpięty przez `IEnumerable<IAggregateLocalEpisode>` w
    `AggregationService.cs:22,28`), nowe pole `LocalEpisode`;
  - testy: `MultiSeasonPackSpecificationFixture` i `MultiSeasonImportFixture`, który ustawia agregatory na sztywno
    (`:146-151`). Nowy agregator trzeba tam dodać;
  - bez API i bazy.
- **Pułapki:**
  - [I] Jeśli fixture nie zarejestruje nowego agregatora, pole zostanie puste i gałąź absolutna przejdzie po cichu
    (`folderSeason == null` → akceptacja).
  - [I] AutoMocker poda mock zwracający `null`, jeśli specyfikacja dostanie wstrzykniętą zależność.
  - Branch by Abstraction z fallbackiem chroni przed oboma.
- **Ścieżka:**
  1. Testy brzegowe (krok prerekwizyt).
  2. Wydzielenie `GetFolderSeason` do czystego statycznego helpera, bez zmiany wywołań.
  3. Agregator wypełnia pole `LocalEpisode`. Specyfikacja czyta pole, a gdy jest puste, liczy po staremu (fallback). Nowy
     agregator trafia do `MultiSeasonImportFixture.cs:146-151`.
  4. Usunięcie fallbacku i statycznych wywołań ze specyfikacji.
- **Pierwszy krok-prerekwizyt:** testy w `MultiSeasonPackSpecificationFixture` dla anime z numeracją absolutną, gdzie
  odcinki mapują się na sezon inny niż folder:
  - plik w `Pack/Season 2/A/B/`: folder sezonu znaleziony na trzecim sprawdzanym poziomie, wynik odrzucenie;
  - plik w `Pack/Season 2/A/B/C/`: folder sezonu jest czwarty w górę, więc pętla go nie sprawdza, wynik akceptacja;
  - `FileEpisodeInfo` z pustymi `SeasonNumbers`, które nie jest mini-series, numeracją absolutną ani dzienną: odrzucenie
    `MultiSeason` (`:77`).

### Kolejność i niezależność

K6, K11 i K8 zmieniają różne pliki produkcyjne i można je planować osobno. Wspólna jest tylko osłona
`MultiSeasonImportFixture`, którą K8 rozszerza o agregator. Każda faza każdego z nich da się cofnąć niezależnie.
K6 jest prerekwizytem Mikado dla odłożonego K1.

### Rozważone i odrzucone

| Kandydat | Powód |
|---|---|
| K4 (D2) | **Zatrzymane: przeprojektowanie pojęć biznesowych.** Identyfikację serialu po pierwszym sezonie świadomie przyjęto w #9072, a testy ją przypinają. Naprawa wymaga decyzji, co identyfikuje paczkę i co znaczy „mapped season”. Temat na osobną analizę |
| K7 (D4) | **Zatrzymane: decyzja nośna i pojęcie produktowe.** „Permanent” znaczy „nie pobieraj automatycznie”. Grab ręczny działa świadomie od 2013 roku i dla release'u ze zmapowanymi odcinkami dotyczy wszystkich 32 specyfikacji `Permanent`. Testy charakteryzujące `ReleaseController` warto dopisać niezależnie |
| K1 (D1) | **Odłożony.** Część wartościowa (które pojęcie steruje filtrem i auto-grabem) to decyzja biznesowa. Część mechaniczna (helpery TS) nie ma osłony, bo frontend nie ma runnera, a wartość ma niską. K6 jest prerekwizytem |
| K9 (D5b) | **Odrzucony: świadoma polityka.** „Snapshot in time” z wyjątkiem dla parserów o prostym wejściu (#5964). Zamrożenie `ParseTitle` to ok. 2,8 tys. linii. Czujniki dryfu (4 fixture'y w CI) już istnieją. Tani krok poza refaktorem: fixture'y dla 204 i 053 |
| K10 (D9) | **Odrzucony: niski koszt długu.** Cel jest świadomy, a filtr wpływa tylko na UI, z jednym konsumentem. Sprzężenie z `CompletedDownloadService` jest historyczne |
| K2 (D7) | **Odrzucony: niski koszt długu.** Dwa runtime'y to uzasadniony podział, a dziś nie ma rozjazdu (I10). Pusta lista (I9) to osobna poprawka błędu |
| K3 (D6) | **Odrzucony: znikoma wartość.** `Parser.Model` zależy od wielu przestrzeni, a bez reguły architektury efektu nic nie przypnie. Można to zrobić przy okazji K2 |
| K5 (D8, część 1) | **Odrzucony: znikoma wartość.** Kontrakt v3 jest świadomy, a duplikat to 2 linie w API, którego frontend nie używa |

## Code References

- `src/Sonarr.Api.V5/Parse/ParseResource.cs:13`, `ParseController.cs:71,84`: typ domenowy w kontrakcie v5 (K6)
- `src/Sonarr.Api.V5/Release/ParsedEpisodeInfoResource.cs:6-21`: okrojony zasób v5 (13 pól) (K1, K6)
- `frontend/src/Parse/ParseResult.tsx:37,58,64,86,138`, `frontend/src/Parse/ParseModel.ts:15-39`: konsument v5 parse (K1, K6)
- `src/NzbDrone.Core/Download/CompletedDownloadService.cs:225-297`: `VerifyImport` z fallbackiem z historii (K11)
- `src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs:157-204,619-651`: `ReprocessItem` z filtrem i licznik importu ręcznego (K10, K11)
- `src/NzbDrone.Core/MediaFiles/EpisodeImport/ImportDecisionMaker.cs:101-107,109-183` (raport: `109-160`): publiczne i prywatne `GetDecision` (K10)
- `src/NzbDrone.Core/MediaFiles/EpisodeImport/Specifications/MultiSeasonPackSpecification.cs:13,22-108`: reguła importu ze statycznym parserem (K8)
- `src/NzbDrone.Core/MediaFiles/EpisodeImport/Aggregation/AggregationService.cs:22,28`, `Aggregators/IAggregateLocalEpisode.cs:6`: szew agregatorów (K8)
- `src/NzbDrone.Core/Parser/Model/ParsedEpisodeInfo.cs:24,95-116,128`: `IsMultiSeason`, `ReleaseType`, `ToString` (K1, K3)
- `src/NzbDrone.Core/Parser/SeasonNumbersFormatter.cs:8-23`, `frontend/src/Season/formatSeasonNumbers.ts:3-21`: dwa formatery (K2)
- `src/NzbDrone.Core/Parser/ParsingService.cs:72,130,165,202-216,290,408-441`: identyfikacja serialu po pierwszym sezonie (K4)
- `src/NzbDrone.Core/DecisionEngine/Specifications/MultiSeasonSpecification.cs:15-27` (raport: `15-24`), `src/Sonarr.Api.V5/Release/ReleaseController.cs:88-188,282`: grab interaktywny (K7)
- `src/NzbDrone.Core/Datastore/Migration/203_release_type.cs:41`, `204_add_release_hash.cs:50,55`, `237_pending_releases_season_numbers.cs:43-54`: migracje z żywym parserem (K9)
- `src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs:146-151`: agregatory ustawione na sztywno (pułapka K8)
- `src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/Manual/ManualImportCompletionFixture.cs:103`: jedyny test kompletności importu ręcznego znaleziony przez sub-agenta wykonalności; plik ma 1 `[Test]` (K11)
- `.github/workflows/build_v5.yml:95-212`: joby CI (osłony)

## Architecture Insights

- **Dwa runtime'y, jeden kontrakt pisany ręcznie.** Frontend nie ma generatora typów z `openapi.json` (B6).
  Wielosezonowość i format listy sezonów, których zasoby release i kolejki v5 nie wysyłają, frontend liczy sam (K1, K2). Odcięcie kontraktu od domeny (K6) to warunek, żeby
  dało się to porządkować bez cichych regresji.
- **Specyfikacje czytają przygotowane dane.** Od 2018 roku (`81e385bebf`) parsowanie idzie do agregatorów i pól
  `LocalEpisode`. Według grepa statycznych parserów w `Specifications/` K8 to jedyne odstępstwo wśród specyfikacji
  importu na HEAD.
- **Regułę „co znaczy odrzucenie” niesie typ, a nie decyzja.** `RejectionType` jest stały dla specyfikacji, a odrzucenia
  nie mają cech (K7, K10). [I] Nowa semantyka odrzuceń, np. „wymaga decyzji użytkownika”, to zmiana pojęcia, a nie
  refaktor.
- **Świadome decyzje są w recenzjach PR-ów, a nie w dokumentach.** Repo nie ma ADR-ów. Decyzje nośne (K4, K5, K7, K9)
  znaleziono w komentarzach recenzentów #5964, #8836, #8938 i #9072. Plan powinien je cytować, bo inaczej refaktor
  może je złamać nieświadomie.

## Historical Context (from prior changes)

- `context/changes/multi-season-packages-analysis/research.md`: raport źródłowy (dług D1–D15, blast radius B1–B15,
  weryfikacja ast-grep C1–C78). Korekty: [sekcja 4](#4-korekty-raportu-źródłowego).
- `context/changes/csharp-import-graph-tool/research.md`: wybór NDepend, źródło liczby 96 zależnych typów
  `ParsedEpisodeInfo`. Nie czytano ponownie.
- `context/archive/`: nic o tych obszarach (`context/archive/` zawiera tylko README).

## Related Research

- `context/map/repo-map.md`: strefy 1, 2, 4 i 5, sekcja „Kogo zapytać”.
- `context/map/artifact-2-structure-backend.md`: `Parser.Model` jako model łańcucha dla 19 obszarów; kandydatki na
  przeniesienia (`:226-232`).

## Open Questions

Dla sesji planowania:
1. K6: czy ktoś generuje kod z `openapi.json` v5? Zmiana nazwy schematu dotknie takich klientów [U]. Czy przy okazji
   wydania v5 przyciąć pola (osobna zmiana)?
2. K11: czy import ręczny ma dostać fallback z historii? To zmiana zachowania, pytanie do opiekunów (`repo-map.md`,
   strefa 2: Bogdan, Mark McDowall).
3. K8: czy nowe pole `LocalEpisode` jest akceptowalne, czy wystarczą kroki 1–2 (testy i czysty helper)?

Do osobnej analizy (pojęcia biznesowe):
4. K4: co identyfikuje serial dla paczki wielosezonowej i co znaczy „mapped season”.
5. K7: czy potrzebna jest kategoria odrzucenia „wymaga decyzji użytkownika”.
6. K1: które pojęcie (A: tytuł z wieloma sezonami, B: paczka) ma sterować filtrem UI i auto-grabem. Czy parser daje
   A ≠ B (U4; przykład `Show.S01-S03.Specials` z #9073)?

Niewiadome przeniesione z raportu: U1 (testy nieuruchomione), U4, U7 (zewnętrzni klienci v3 i webhooków).

## Weryfikacja twierdzeń (ast-grep)

**Zakres.** Sprawdzono twierdzenia strukturalne, na których stoją ranking z sekcji 5 i odrzucenia z tabeli „Rozważone i
odrzucone”:
- liczności: metody, pola, wywołania, implementacje;
- relacje typu „ma X, ale nie Y”;
- pary lustrzanych typów i wyrażeń;
- kotwice `plik:linia`.

Nie sprawdzano twierdzeń historycznych (git, PR-y), liczby 96 typów zależnych z grafu NDepend, konfiguracji CI ani
szacunków kosztu („3 pliki produkcyjne i 1 test”). ast-grep dopasowuje składnię, a nie typy ani historię.

**Metoda.** Każde twierdzenie (R1–R38) ma regułę ast-grep 0.51.3 (C#, TSX, TypeScript, JSON). Obok niej działa niezależny
GNU grep 3.0 z Git for Windows (regex po liniach). Skrypt porównuje zbiory `plik:linia` z obu narzędzi i wypisuje
różnice. Każde zero z ast-grep potwierdzono grepem: 12 zer, wszystkie potwierdzone (R2, R4, R6, R7, R9, R11, R12, R18, R24,
R25, R31, R32). R0 kontroluje samo narzędzie.

Uruchomienie z dowolnego katalogu: `python -I context/changes/refactor-opportunities/ast-grep/verify.py [R1 R2 ...]`.
Wynik z HEAD `644a2d03d3` jest w `ast-grep/verify-output.txt`. Kod produkcyjny i testy nie zmieniły się między zapisem
raportu a weryfikacją (ten sam commit).

**Wynik.** Z 38 twierdzeń 28 potwierdzono, 9 doprecyzowano, a 1 obalono. „Doprecyzowane” znaczy: kierunek twierdzenia
jest trafny, ale liczba, linia, zakres albo uzasadnienie wymagały korekty. Błędne liczby i linie poprawiono w miejscu,
w formacie „X (raport: Y)”, w sekcjach 1–4, w Podsumowaniu i w Code References. Sekcji 5 ani werdyktów intencjonalności nie
zmieniano, więc ich rozbieżności opisuje tylko ta sekcja.

W kolumnie „Metoda”: „=” oznacza, że ast-grep i grep zwróciły ten sam zbiór linii; „ag” to ast-grep.

| ID | Twierdzenie (kandydat) | Werdykt | Dowód (plik:linia) | Metoda (wzorzec/reguła) |
|---|---|---|---|---|
| R0 | Kontrola narzędzia: pliki, których tree-sitter nie parsuje w skanowanym zakresie | informacyjne | Węzły `ERROR` są tylko w `225_mediainfo_multiple_streams.cs`, tak jak w C78 raportu źródłowego. W skanowanym TSX, TS i JSON (`openapi.json` v5, `en.json`) jest 0. Plik 225 nie leży na ścieżce żadnego twierdzenia | `kind: ERROR` |
| R1 | K6: v5 `ParseResource.ParsedEpisodeInfo` to jedyna właściwość typu `ParsedEpisodeInfo` w API v3 i v5. Przypisania: `ParseController.cs:71,84` | potwierdzone | V5 `Parse/ParseResource.cs:13`; V5 `Parse/ParseController.cs:71,84` | `property_declaration` + `has: {field: type, regex: ^ParsedEpisodeInfo\??$}` w `Sonarr.Api.V3` i `V5`; `assignment_expression` z `left: ^ParsedEpisodeInfo$`. ag 1 i 2 = grep |
| R2 | K6/K1: v5 `Release/ParsedEpisodeInfoResource` ma 13 pól, bez `ReleaseType` i `IsMultiSeason`. `FullSeason` jest w `:11`, `SeasonNumbers` w `:12` | potwierdzone | V5 `Release/ParsedEpisodeInfoResource.cs:6-21`, pola `:8-20` | `property_declaration` + `inside: class_declaration ^ParsedEpisodeInfoResource$` (`stopBy: end`), 13 = grep. Zero `ReleaseType\|IsMultiSeason`: ag 0, grep 0 |
| R3 | K6: schemat domenowy w `openapi.json` v5 ma 28 pól, zasób Release 13, brakuje 15 (lista z K6) | potwierdzone | `openapi.json:11508` (`ParsedEpisodeInfo`, 28 pól) i `:11636` (`ParsedEpisodeInfoResource`, 13 pól). Lista 15 brakujących pól zgadza się z K6. 28 = liczba publicznych właściwości `ParsedEpisodeInfo.cs`. 5 pól ma `readOnly`: `isMultiSeason`, `isDaily`, `isAbsoluteNumbering`, `isPossibleSpecialEpisode`, `isPossibleSceneSeasonSpecial` | JSON: `pair` inside `object` inside `pair "properties"` inside `object` inside `pair "ParsedEpisodeInfo"`; kontrola `json.load` dała te same nazwy. C#: `property_declaration` z `modifier ^public$` daje 28, grep 23: grep nie widzi 5 wieloliniowych właściwości wyliczanych (`:44,56,68,83,95`) |
| R4 | K6: para lustrzana. Istnieją dwie klasy `ParsedEpisodeInfoResource` (v3 Parse i v5 Release). W `src` nie ma `CustomSchemaIds`, więc identyfikator schematu to nazwa klasy | potwierdzone | V3 `Parse/ParsedEpisodeInfoResource.cs:9`, V5 `Release/ParsedEpisodeInfoResource.cs:6`. Schemat `ParsedEpisodeInfoResource` już jest w `openapi.json:11636`, więc nowy DTO o tej nazwie dałby konflikt | `class_declaration` + `name ^ParsedEpisodeInfoResource$`: 2 = grep. `identifier`/`member_access ^CustomSchemaIds$`: ag 0, grep 0 (`*.cs`, `*.json`, `*.props`, `*.csproj`) |
| R5 | K6/K1: `ParseResult.tsx` czyta `seriesTitleInfo.year` (`:58`, bez `?.`), `.allTitles` (`:64`), `languages` (`:44`) i `isMultiSeason` (`:37`, `:138`). `useParse.ts:7` woła `/parse` | potwierdzone | `ParseResult.tsx:58,64,65` (nigdzie `?.` na `seriesTitleInfo`), `:21,44` (`languages`), `:37,138`; `useParse.ts:7` | TSX: `member_expression` + `object: ^seriesTitleInfo$`; `identifier` i `shorthand_property_identifier_pattern`; TS: `string ^'/parse'$`. ag = grep |
| R6 | K6: `ParseModel.ts:15-39` to ręcznie pisany interfejs, bez generatora typów | potwierdzone | `ParseModel.ts:15-39` (23 pola) | TS: `interface_declaration ^ParsedEpisodeInfo$` i `property_signature`. Zero `import_statement` z `openapi\|generated`: ag 0, grep 0 |
| R7 | K6: v5 parse ma 0 testów, a `NzbDrone.Api.Test/v5` zawiera tylko `Episodes` i `Queue` | potwierdzone | katalog `src/NzbDrone.Api.Test/v5`: `Episodes`, `Queue` | `using_directive Sonarr.Api.V5.Parse` i `identifier ^(ParseController\|ParseResource)$` w projektach testowych: ag 0, grep 0 |
| R8 | K6: `ParsedEpisodeInfo` jest też JSON-em w bazie (`PendingRelease.cs:12`, `TableMapping.cs:205`) | potwierdzone | `PendingRelease.cs:12`; `TableMapping.cs:205` (`EmbeddedDocumentConverter<ParsedEpisodeInfo>`) | `property_declaration` typu `ParsedEpisodeInfo` w Core (7 w 5 plikach); `object_creation_expression` + `type: ^EmbeddedDocumentConverter<ParsedEpisodeInfo>$` = grep |
| R9 | K11: publiczne `VerifyImport` (`:24`, ciało `:225-297`) wołają `CompletedDownloadService` i `DownloadedEpisodesCommandService.cs:58`. Import ręczny go nie woła | potwierdzone | `CompletedDownloadService.cs:24,225-297`; wywołania: `CompletedDownloadService.cs:168`, `DownloadedEpisodesCommandService.cs:58` | `method_declaration ^VerifyImport$`; `invocation_expression` z funkcją `a.X`, `a?.X` albo `X`: 2 = grep. W `ManualImportService.cs`: ag 0, grep 0 |
| R10 | K11: para lustrzanych predykatów „zaimportowane ≥ `Max(1, RemoteEpisode.Episodes.Count)`”: `CompletedDownloadService.cs:227-230` bez null-safety, `ManualImportService.cs:639-641` z `?.` i `?? 1` | potwierdzone | `CompletedDownloadService.cs:227-230` (`RemoteEpisode.Episodes.Count`), `ManualImportService.cs:639-641` (`RemoteEpisode?.Episodes?.Count ?? 1`). Reguła trafia też w `SeriesFolderAsRootFolderValidator` v3/v5 (inne wyrażenie, poza tematem) | `binary_expression` z `>=` i `right: invocation ^Math\.Max\(\s*1\s*,`. Grep `Math\.Max\(\s*1\s*,` trafia w ostatnią linię wyrażeń wieloliniowych i dodatkowo w `QualityProfileRankService.cs`, gdzie `Math.Max(1,` nie stoi w porównaniu |
| R11 | K11: fallback z historii (`ITrackedDownloadAlreadyImported.IsImported`) jest tylko w `CompletedDownloadService` (`:262-263`) | potwierdzone | `CompletedDownloadService.cs:263` (wywołanie), `:35,49` (pole i konstruktor) | `invocation` + nazwa `^IsImported$`: 1 = grep. `identifier ^(ITrackedDownloadAlreadyImported\|_trackedDownloadAlreadyImported)$` w `ManualImportService.cs`: ag 0, grep 0 |
| R12 | K11: konstruktor `ManualImportService` nie przyjmuje ani `IHistoryService`, ani `ICompletedDownloadService` | potwierdzone | `ManualImportService.cs:48-62` (15 parametrów, bez tych dwóch typów) | `parameter` + `inside: constructor_declaration ^ManualImportService$`. Zero obu typów: ag 0, grep 0 |
| R13 | K11: `DownloadCompletedEvent` obsługują `DownloadEventHub`, `DownloadHistoryService` i `NotificationService`. Zdarzenie niesie dane z `RemoteEpisode` (`:244-248`) albo z `LocalEpisode` (`ManualImportService.cs:646-649`) | doprecyzowane | Handlery: `DownloadEventHub.cs:9`, `DownloadHistoryService.cs:19`, `NotificationService.cs:20`. Zdarzenie publikują 3 miejsca, a nie 2: `CompletedDownloadService.cs:244-248`, `:290` (gałąź fallbacku z historii) i `ManualImportService.cs:649` | `object_creation_expression` + `type: ^DownloadCompletedEvent$`: 3 = grep. `class_declaration` z `base_list IHandle<DownloadCompletedEvent>`: 3 = grep |
| R14 | K11: osłona jest asymetryczna. `ImportFixture.cs` ma 18 `[Test]`, do tego `MultiSeasonImportFixture.cs:171,197,213`. Import ręczny ma 1 test kompletności (`ManualImportCompletionFixture.cs:103`). `ManualImportService` ma 3 testy (mapa) | potwierdzone | `Download/CompletedDownloadServiceTests/ImportFixture.cs`: 18 metod (`:141`…`:541`). `MultiSeasonImportFixture.cs:171,197,213`: asercje `TrackedDownloadState` w `:178,204,223`. `ManualImportCompletionFixture.cs:103`. `ManualImportServiceFixture.cs:62,70` | `method_declaration` z `attribute_list`/`attribute ^(Test\|TestCase\|TestCaseSource)$`; liczba atrybutów = grep `\[Test\]` |
| R15 | K8: konstruktor `MultiSeasonPackSpecification` przyjmuje tylko `Logger` (`:17-20`) | potwierdzone | `MultiSeasonPackSpecification.cs:17-20`, jedyny parametr `Logger logger` | `parameter` + `inside: constructor_declaration ^MultiSeasonPackSpecification$` |
| R16 | K8: `MaxFolderDepth = 3` (`:13`), pętla `:84` w `GetFolderSeason` (`:80-108`); dług obejmuje jedną klasę z jednym konsumentem | potwierdzone | `:13`; pętla `for :84-105` z warunkiem `depth < MaxFolderDepth`; `GetFolderSeason :80-108` ma 1 wywołanie (`:47`) | `field_declaration` + regex `MaxFolderDepth\s*=\s*\d+`; `for_statement` inside `GetFolderSeason`; wywołania `^GetFolderSeason$`: 1 = grep |
| R17 | K8: w `EpisodeImport/Specifications` statyczne parsery występują tylko w `:90` i `:98`, a oba wywołania są w pętli, więc folder jest parsowany do dwóch razy na poziom. `MatchesFolderSpecification` używa wstrzykniętego `IParsingService` | potwierdzone | `MultiSeasonPackSpecification.cs:90` (`ParseSeasonFolder`) i `:98` (`ParseTitle`), oba inside `for :84-105`; `MatchesFolderSpecification.cs:17` | `invocation_expression` + `function: member_access` z `expression ^(Parser\.Parser\|Parser\|QualityParser\|LanguageParser\|ReleaseGroupParser\|SceneChecker)$`: 2 = grep. Kontekst: poza `Specifications` w `MediaFiles` takie wywołania są w 11 plikach (agregatory, `ImportDecisionMaker`, `ManualImportService`) |
| R18 | K8: `ParseSeasonFolder` woła `ParseTitle` (`Parser.cs:711`). `IParsingService` (`ParsingService.cs:14-24`) nie opakowuje ani `ParseTitle`, ani `ParseSeasonFolder` | potwierdzone | `Parser.cs:711` w `ParseSeasonFolder :702-719`. `IParsingService :14-24` ma 8 metod: `GetSeries`, `GetSeriesMatch`, 3× `Map`, `GetEpisodes`, 2× `ParseSpecialEpisodeTitle` | wywołanie `^ParseTitle$` inside `method ^ParseSeasonFolder$`; `method_declaration` inside `interface_declaration ^IParsingService$`. Zero w interfejsie: ag 0, grep 0 |
| R19 | K8: szew agregatorów to `IAggregateLocalEpisode` (`:6`), wstrzykiwane jako `IEnumerable<>` (`AggregationService.cs:22,28`). Agregację wołają oba wejścia importu: `ImportDecisionMaker.cs:124` i `ReprocessItem` (`ManualImportService.cs:185`) | doprecyzowane | `IAggregateLocalEpisode.cs:6`; `AggregationService.cs:22,28`; `ReprocessItem`: `ManualImportService.cs:187` (raport: `:185`). `IAggregationService.Augment(localEpisode, …)` ma jednak 6 wywołań, nie 2: także `ManualImportService.cs:554` (`Execute`) i importery dodatków `ExistingMetadataImporter.cs:73`, `ExistingOtherExtraImporter.cs:57`, `ExistingSubtitleImporter.cs:55`. Dziś jest 7 implementacji `IAggregateLocalEpisode` | `generic_name ^IEnumerable<IAggregateLocalEpisode>$`: 2 = grep. `_aggregationService.Augment(...)`: 12 wywołań w 10 plikach = grep (6 przez `IAggregationService`, 6 przez `IRemoteEpisodeAggregationService`). `class_declaration` z `base_list IAggregateLocalEpisode` |
| R20 | K8: `MultiSeasonPackSpecificationFixture` ma 13 metod (`:46-160`), testy wołają statyczny parser (`:27-28,34,48,84`), a żaden test nie przypina limitu głębokości | potwierdzone | 13 metod `:46-160`; `Parser.Parser.ParseTitle` w `:27,28,34,48,84`. W ścieżkach testowych folder sezonu leży najwyżej na poziomie 1 (`:119`; poziom 0 to folder pliku). Ścieżka w `:149` ma `Season 2` na poziomie 2, ale nad folderem paczki, więc test sprawdza zatrzymanie (`:98`), a nie limit `MaxFolderDepth` | `method_declaration` z atrybutem `Test\|TestCase`; statyczny parser: 5 = grep; głębokość liczona z `verbatim_string_literal` ścieżek w atrybutach i w setupie |
| R21 | K8: `MultiSeasonImportFixture.cs:146-151` ustawia agregatory na sztywno | potwierdzone | `:146-151`: `AggregateReleaseInfo` (`:148`), `AggregateQuality` (`:149`), `AggregateEpisodes` (`:150`) | `invocation_expression ^Mocker\.SetConstant<IEnumerable<IAggregateLocalEpisode>>` i wewnątrz niego `Mocker.Resolve<Aggregate\w+>()` |
| R22 | K7: 38 implementacji `IDownloadDecisionEngineSpecification`, z tego 6 `Temporary` i 32 `Permanent` | potwierdzone | `Temporary`: `BlockedIndexerSpecification.cs:27`, `MinimumAgeSpecification.cs:20`, `RssSync/DelaySpecification.cs:30`, `RssSync/DeletedEpisodeFileSpecification.cs:26`, `RssSync/PendingSpecification.cs:21`, `SceneMappingSpecification.cs:17` | `class_declaration` z `base_list \bIDownloadDecisionEngineSpecification\b` (38 klas w 3 katalogach) + `property_declaration ^Type$` z `RejectionType\.(\w+)`. Grep: 38 / 32 / 6, te same pliki |
| R23 | K7: `RejectionType` ma tylko `Permanent` i `Temporary` (`:5-6`) | potwierdzone | `RejectionType.cs:5,6` | `enum_member_declaration` inside `enum_declaration ^RejectionType$` |
| R24 | K7: `MultiSeasonSpecification` nie czyta `information`. Źródło wyszukiwania jest dostępne i korzystają z niego np. `PendingSpecification.cs:27,32` i `DelaySpecification.cs:34` | doprecyzowane | `MultiSeasonSpecification.cs:16` (`Permanent`); `IsSatisfiedBy :18-27` (raport: `:18-24`) nie używa `information`. `PendingSpecification.cs:27` czyta `subject.ReleaseSource`. `PendingSpecification.cs:32` i `DelaySpecification.cs:34` czytają `SearchCriteria is { UserInvokedSearch: true }`. `InteractiveSearch` czyta wśród specyfikacji tylko `SceneMappingSpecification.cs:35` (też `Temporary`) | Zero `identifier ^information$` poza `parameter` w `IsSatisfiedBy`: ag 0, grep 0. `identifier ^(InteractiveSearch\|UserInvokedSearch)$`, który łapie też wzorzec właściwości `is { …: true }`: 3 = grep. Pierwsza wersja reguły (`member_access .InteractiveSearch`) dała 0 w obu narzędziach |
| R25 | K7: `DownloadRelease` (V5 `:88-188`, V3 `:71-169`) nie czyta ani `Rejections`, ani `DownloadAllowed`. Cache grabu trzyma samo `RemoteEpisode` (V5 `:282`, `:90`). Bez odcinków zwraca 404 (V5 `:174-177`) | doprecyzowane | `Rejections`: 0 odczytów. `DownloadAllowed` występuje raz w każdej wersji, tylko jako kopia do klonu `new RemoteEpisode { … }` przy override (V5 `ReleaseController.cs:119`, V3 `:100`). Żaden warunek go nie sprawdza. Cache: V5 `:90` `Find`, `:282` `Set`; V3 `:73`, `:245`. 404: V5 `:174-177`, V3 `:155-158`. Wniosek „kontroler strukturalnie nie widzi odrzuceń” się trzyma | `member_access`/`identifier ^(Rejections\|DownloadAllowed\|Approved\|Rejected\|TemporarilyRejected)$` inside `DownloadRelease`, z rolą ustaloną przez `inside: object_creation_expression RemoteEpisode`. Zero `if_statement`/`conditional_expression` na tych polach: ag 0, grep 0. `_remoteEpisodeCache.(Set\|Find\|Get)`: 4 = grep |
| R26 | K7: `DownloadAllowed = Episodes.Any()` (`DownloadDecisionMaker.cs:134`) to jedyny producent tej wartości w Core | potwierdzone | `DownloadDecisionMaker.cs:134`. Pozostałe 4 przypisania to kopie w API: V3 `ReleaseController.cs:100`, `ReleaseResource.cs:148`; V5 `ReleaseController.cs:119`, `ReleaseResource.cs:53` | `assignment_expression` + `left (^\|\.)DownloadAllowed$`: 5 = grep |
| R27 | K4: 21 odczytów samego pierwszego sezonu i żaden w specyfikacji. `FindSceneMappings(IEnumerable<int>)` jest wołane tylko w `ParsingService.cs:411`. Odczyty `MappedSeasonNumber` | potwierdzone | 22 linie = 21 z listy K4 + `237_pending_releases_season_numbers.cs:45` (lokalna kopia, jak w C3 raportu źródłowego). 0 w katalogach `Specifications`. `ParsingService.cs:411`. Odczyty `MappedSeasonNumber`: `ParsingService.cs:253,256`, `SeasonMatchSpecification.cs:37`, `SingleEpisodeSearchMatchSpecification.cs:51` | `invocation` `SeasonNumbers.(First\|FirstOrDefault\|Single\|SingleOrDefault\|Min\|ElementAt)` + `element_access SeasonNumbers[`: 22 = grep. Wywołania `^FindSceneMappings$`: grep ma +2, czyli deklaracje `SceneMappingService.cs:21,128` |
| R28 | K4: regułę „pierwszy sezon” przypinają testy `GetEpisodesFixture.cs:739-755,757-768` i `MapFixture.cs:435-459,463-477` | doprecyzowane (zakresy) | `GetEpisodesFixture.cs:739-755` (`should_only_use_first_season_to_find_scene_mapping_of_a_multi_season_pack`) i `:757-771` (raport: `757-768`; `…_to_find_tvdb_id_…`). `MapFixture.cs:435-460` (raport: `435-459`; `should_ignore_scene_mapping_for_multi_season_pack_…`) i `:463-479` (raport: `463-477`; `should_not_apply_xem_mapping_of_later_season_to_first_season_…`) | metody testowe przecinające zakres z raportu; zakres liczony od deklaracji do zamykającej klamry |
| R29 | K1: frontend liczy własne warunki w 7 liniach w 6 plikach. Wzorzec `[...new Set(…seasonNumber)].sort` powtarza się w 3 plikach. W backendzie liczą to `NotificationService.cs:65`, `Discord.cs:731-733` i `Slack.cs:287-289` | potwierdzone | `QueueRow.tsx:244`, `SelectEpisodeModalContent.tsx:67,102`, `OverrideMatchModalContent.tsx:252`, `ReleaseSceneIndicator.tsx:38`, `useReleases.ts:264`, `ParseResult.tsx:86`. `new Set`: `InteractiveSearchCard.tsx:85`, `InteractiveSearchReleaseRow.tsx:72`, `OverrideMatchModalContent.tsx:72`. Backend: `NotificationService.cs:65`, `Discord.cs:731,733`, `Slack.cs:287,289` | TSX/TS: `binary_expression` z `> 1` i lewą stroną `(?i)season\w*\??\.length(\s*\?\?\s*0\))?$`: 7 = grep. Pierwsza wersja reguły (lewa strona `member_expression`) i grep `\.length` dały po 6: obie pominęły `(seasonNumbers?.length ?? 0) > 1` w `:102`. `call_expression .sort` na `array` ze `spread_element new Set(` |
| R30 | K9: 8 wywołań statycznego parsera w 6 migracjach. Migracji z żywą logiką domeny jest 8, nie 7. W `Parser.cs:21-469` jest 110 regexów. Parsery mają ok. 2,8 tys. linii. Fixture'y mają 195, 198, 203 i 237, a nie mają 053 i 204 | doprecyzowane | Parsery: 8 wywołań w 6 migracjach (= grep). Migracji z kodem domeny jest 12 (raport: 8): 053, 163, 166, 195, 198, 203, 204, 237 oraz 102, 111, 155 i 169, które wołają `Language.FindById` (`NzbDrone.Core.Languages`). Aktywnych regexów w tablicy `ReportTitleRegex` (`Parser.cs:21-468`) jest 109 (raport: 110); grep liczy też zakomentowany wiersz `:25`. Linie: 1388 + 530 + 725 + 87 + 71 = 2801. Fixture'y mają 195, 198, 203 i 237; nie mają 053, 163, 166 i 204 | `invocation` + `function: member_access` z `expression ^(Parser\.Parser\|[A-Z]\w+)$` w `Datastore/Migration`. Po odfiltrowaniu fluent API migracji i BCL zostało 37 linii ocenionych ręcznie. `object_creation_expression` + `type ^Regex$` kontra grep `new Regex\(`: 143 vs 144. `variable_declarator ^ReportTitleRegex` |
| R31 | K10: filtr po enumie jest tylko w `ManualImportService.cs:201`, rozgałęzienia w `RejectedImportService.cs:33,41,47,53`. `CompletedDownloadService.cs` ma 0 odwołań do `ImportRejectionReason`. `ImportRejection` ma tylko `Reason` i `Type`. Enum jest w kontrakcie v5 (`ManualImportResource.cs:79`). `Execute` buduje `new ImportDecision(localEpisode)` (`:573`). `InvalidSeasonOrEpisode` powstaje tylko w prywatnym `GetDecision`. Skan to `:292,367` | doprecyzowane | Filtr (lambda na `.Reason`) jest tylko w `ManualImportService.cs:201`. Rozgałęzienia `RejectedImportService.cs:41,47,53` działają na `rejectionReason` z `:33`. W `CompletedDownloadService.cs`: ag 0, grep 0. `ImportRejection` ma `Reason`, `Message` i `Type` (raport: `Reason` i `Type`), wszystkie z `Rejection.cs:5-7`. `ManualImportResource.cs:79`. `:573` leży w `Execute :505-652`; drugie takie wywołanie, `:407`, jest w innej metodzie. `ImportDecisionMaker.cs:138` leży w prywatnym `GetDecision :109-183`. Skan: `:292,367` | `binary_expression` z `(==\|!=) ImportRejectionReason.X`: 4 = grep; `lambda_expression` z `.Reason`; `property_declaration` inside klasy `Rejection\|ImportRejection` = grep |
| R32 | K2: `SeasonNumbersFormatter` ma 4 wywołania produkcyjne, `formatSeasonNumbers` 3. `.Last()` w `:17` rzuca wyjątek dla pustej listy. Discord i Slack używają lokalizacji tylko przy walidacji (`:647`, `:229`), a `NotificationService` jej nie wstrzykuje. Klucze są w `en.json:2213,2215,2229`. Fixture ma 8 przypadków, bez pustej listy | potwierdzone | C#: `Discord.cs:735`, `NotificationService.cs:81`, `Slack.cs:291`, `ParsedEpisodeInfo.cs:128`. TS: `EpisodeCellContent.tsx:25`, `OverrideMatchModalContent.tsx:253`, `ReleaseSceneIndicator.tsx:39`. `.Last()` w `:17` (i w `:19`). `GetLocalizedString` tylko w metodach `Test*` (`Discord.cs:647`, `Slack.cs:229`). `en.json:2213,2215,2229`. 8 `[TestCase]`, żaden z pustą tablicą | `invocation SeasonNumbersFormatter.Format` = grep; TSX `call_expression ^formatSeasonNumbers$` = grep; `invocation GetLocalizedString` inside `method ^Test\w*$`; zero w `NotificationService`: ag 0, grep 0; JSON `pair` z kluczem `Season*Token` |
| R33 | K3: krawędzie `Parser.Model` → `Parser` to `ParsedEpisodeInfo.cs:128` i `LocalEpisode.cs:57,62`. Wyjątek łapie tylko `NotSampleSpecification.cs:41`. `Parser.Model` zależy też od innych przestrzeni | doprecyzowane (kotwica) | `ParsedEpisodeInfo.cs:128`, `LocalEpisode.cs:57,62`: dokładnie 3 linie, jak C18. `catch` tylko w `NotSampleSpecification.cs:41`. `using` spoza `System` i `Parser`: `LocalEpisode.cs:4-11`, `RemoteEpisode.cs:4-8`, `ReleaseInfo.cs:5-7` (raport: `:5`) | `identifier ^(SeasonNumbersFormatter\|InvalidSeasonException)$` w `Parser/Model`; `catch_clause` z `catch_declaration InvalidSeasonException` = grep; `using_directive` + `not: regex ^using\s+(System\|NzbDrone\.Core\.Parser)` |
| R34 | K5: v3 `ReleaseResource` i v3 `ParsedEpisodeInfoResource` kopiują te same 14 pól, a fallback `-1` jest w 2 kopiach. v3 `ParsedEpisodeInfoResource` używa tylko v3 `ParseResource.cs:13`. `ToModel` to `:169-204`. v5 `ReleaseResource` składa podzasoby (`:13-16`) | potwierdzone | 14 wspólnych pól, od `Quality` do `Special`: wszystkie 14 pól, które `ReleaseResource` bierze z `ParsedEpisodeInfo`, są też w zasobie Parse (28 pól). `FirstOrDefault(-1)`: V3 `ReleaseResource.cs:124` i `ParsedEpisodeInfoResource.cs:57`. `ParseResource.cs:13`. `ToModel :169-204`. V5 `ReleaseResource.cs:13-16`, do tego `:29` (`SceneMapping`) | `assignment_expression` z `right ^parsedEpisodeInfo\.` albo `^model\.` inside `ToResource`: 14 i 28 = grep; `invocation SeasonNumbers.FirstOrDefault(-1)`: 2 = grep; `identifier ^ParsedEpisodeInfoResource$` poza własną klasą |
| R35 | K5: frontend nie woła v3 poza akcjami dostawców (`useProviderOptions.ts:77`) | potwierdzone | `useProviderOptions.ts:77`. Pozostałe 2 trafienia to dane SVG i base64 (`customIcons.tsx:61`, `SeriesBanner.tsx:5`) | TS/TSX: `string`/`template_string` z `v3`: 3 = grep |
| R36 | K10: `ReprocessItem` z wybranymi odcinkami (`ManualImportService.cs:157-204`) wykonuje kolejno: agregację, przywrócenie wartości, publiczne `GetDecision` i filtr `:201` | potwierdzone | gałąź `if (episodeIds.Any())` `:157-204` w `ReprocessItem :144-237`. Kroki: `:184` (CF), `:187` (agregacja), `:190-196` (przywrócenie wartości), `:198` (`GetDecision`), `:201` (filtr) | wywołania inside `ReprocessItem`; grep ma +1, czyli `:554` w `Execute`, poza tą metodą |
| R37 | K1: `SelectEpisodeModal` ma 3 wywołujących. Oba wywołania z importu ręcznego podają listę jednoelementową, a trzeci wywołujący to OverrideMatch (`:359`). v5 `QueueResource` ma `IsFullSeason` (`:91`), a sezony liczy przez `GroupBy` (`:57-59`) | doprecyzowane (kotwice) | `InteractiveImportModalContent.tsx:1015-1028`, atrybut `:1019-1023` (raport: `:1019-1022`). `InteractiveImportRow.tsx:579-589` (`:584`). `OverrideMatchModalContent.tsx:354-364` (`:359`). `IsFullSeason` jest zadeklarowane w `QueueResource.cs:42` (raport: `:91`, czyli przypisanie w mapperze). `GroupBy` w `:57-58` | TSX: `jsx_self_closing_element`/`jsx_opening_element` z `name ^SelectEpisodeModal$`: 3 = grep; `jsx_attribute ^seasonNumbers=`. C#: wywołanie `^GroupBy$`. Pierwsza wersja helpera nie widziała `a?.GroupBy(...)` (`conditional_access_expression`); po poprawce cały zestaw uruchomiono ponownie |
| R38 | K8 (sekcja 5, „Koszt długu”): „gałąź `:77` też jest bez testu” | **obalone** | `:77` (`return SeasonNumbers.Any() && !IsMiniSeries`) ma pokryte oba wyniki. `true`: `should_accept_if_file_has_season_number` (`MultiSeasonPackSpecificationFixture.cs:54-58`, plik `S02E05` z setupu). `false`: testy `:80-88` i `:90-98` z plikiem `Series.Title.E05`; parser ustawia wtedy `SeasonNumbers = [1]` i `IsMiniSeries = true` (`Parser.cs:1167-1168`), a `:95` to asercja. Bez testu zostaje tylko podprzypadek: puste `SeasonNumbers` bez mini-series. [I] Parser raczej go nie tworzy, bo brak sezonu przy numerach odcinków daje mini-series | `return_statement` inside `HasOwnSeason`; `assignment_expression result.(IsMiniSeries = true\|SeasonNumbers = [1])` inside `if` z warunkiem `!result.AbsoluteEpisodeNumbers.Any() && result.EpisodeNumbers.Any()`: 2 = grep. Testy z `GivenFileName("…E\d+")`: 2 = grep. Parsera nie uruchamiano: ścieżkę wyprowadzono z kodu |

### Wpływ na pozycje kandydatów

Żaden wynik nie przestawia kolejności K6 → K11 → K8 sam z siebie. Trzy ustalenia dotykają uzasadnienia albo zasięgu
kandydatów z rankingu. Sekcja 5 zostaje bez zmian, a te punkty trafiają do planowania:

1. **K8 (miejsce 3), R38 (obalone): do decyzji na etapie planowania.** Argument „gałąź `:77` też jest bez testu” z
   uzasadnienia miejsca 3 nie trzyma się.
   - Trzeci przypadek pierwszego kroku-prerekwizytu („`FileEpisodeInfo` z pustymi `SeasonNumbers`…”) da się zbudować tylko
     ręcznie, nie przez parser.
   - Koszt długu K8 opiera się teraz na czterech punktach: świeży kod, odejście od kierunku z 2018 roku, brak testu limitu
     głębokości (R20 to potwierdza) i statyczny parser w testach.
   - Do rozstrzygnięcia: czy to nadal uzasadnia miejsce 3 i czy trzeci przypadek prerekwizytu zostaje jako test na ręcznie
     zbudowanym `ParsedEpisodeInfo`.
2. **K8 (miejsce 3), R19 (doprecyzowane): do decyzji na etapie planowania.** Nowy `IAggregateLocalEpisode` uruchomi się
   na każdej ścieżce `IAggregationService.Augment(localEpisode, …)`, czyli w 6 miejscach, a nie 2. Poza wejściami importu
   są to `Execute` importu ręcznego (`ManualImportService.cs:554`) i trzy importery dodatków.
   - Blast radius jest szerszy, niż podaje sekcja 5 („`MultiSeasonPackSpecification`, nowy agregator…”).
   - Do kosztu dochodzi parsowanie folderów dla plików dodatków.
   - Do rozstrzygnięcia: agregator czy wydzielony czysty helper wołany tylko ze specyfikacji (kroki 1–2 ścieżki bez kroku
     3; pytanie otwarte 3).
3. **K11 (miejsce 2), R13 (doprecyzowane): do decyzji na etapie planowania.** `DownloadCompletedEvent` publikują 3
   miejsca. Gałąź fallbacku z historii (`CompletedDownloadService.cs:290`) też ustawia `Imported` i publikuje zdarzenie.
   - Krok 2 ścieżki K11 dotyczy `:227-230`, a gałęzi `:290` nie rusza.
   - Testy charakteryzujące i plan muszą jednak objąć obie gałęzie `VerifyImport`.
   - Do rozstrzygnięcia: czy wspólny predykat obejmuje też warunek z fallbacku.

Pozostałe korekty nie dotyczą pozycji w rankingu:
- **K7 (R24, R25):** wniosek „kontroler nie widzi odrzuceń” się trzyma, bo `DownloadAllowed` jest tylko kopiowane.
- **K9 (R30):** 12 migracji zamiast 8 wzmacnia obraz „świadomej polityki”, ale nie zmienia odrzucenia.
- **K4 (R28), K3 (R33), K10 (R31), K1 (R37):** poprawione kotwice i listy.

### Pułapki narzędzia

1. **`a?.Metoda()` w C#.** Węzeł to `invocation_expression(function: conditional_access_expression(…,
   member_binding_expression))`, a nie `member_binding_expression` wprost. Helper `call_named` uwzględnia to od R37. Cały
   zestaw uruchomiono po tej poprawce ponownie.
2. **Zgodność ast-grep i grep nie dowodzi kompletności.**
   - `(seasonNumbers?.length ?? 0) > 1` (R29) pominęły obie pierwsze wersje: reguła z `member_expression` i regex
     `\.length`.
   - Wzorzec właściwości `is { InteractiveSearch: true }` (R24) dał 0 w obu narzędziach, dopóki reguła szukała dostępu
     `.InteractiveSearch`.
   - Wnioski: zero trzeba sprawdzać też inną składnią tego samego pojęcia, nie tylko drugim narzędziem.
3. **Grep liczy kod zakomentowany** (`Parser.cs:25`, R30) i nie widzi wyrażeń ani właściwości wieloliniowych (R3, R10).
   ast-grep wskazuje linię początku węzła, grep linię dopasowania.
4. **ERROR w drzewie** ma tylko `225_mediainfo_multiple_streams.cs` (R0), który nie leży na ścieżce żadnego twierdzenia.

## Weryfikacja i jak powtórzyć

- **Sprawdzone ponownie w głównym kontekście** (po raportach sub-agentów):
  - `ImportDecisionMaker.cs:95-160` i `ManualImportService.cs:155-236` (K10, korekta D9);
  - `CompletedDownloadService.cs:225-240,258-266` i `ManualImportService.cs:619-651` (K11, korekta D10);
  - grep `ImportRejectionReason` w Core (0 w `CompletedDownloadService.cs`);
  - `ParsedEpisodeInfo.cs:93-118` (warunki `ReleaseType`);
  - `ParseResult.tsx`/`ParseModel.ts` (grep `isMultiSeason|seasonNumbers|releaseType`) i schematy `openapi.json` v5
    (skrypt Python: 28 vs 13 pól);
  - grep `CustomSchemaIds` w `src` (0);
  - `MultiSeasonPackSpecification.cs:22-108` (semantyka pętli głębokości);
  - `ParseController.cs` (grep), `ParseResult.tsx:58,64`;
  - `ManualImportCompletionFixture.cs` (1 test, `:103`), `ImportFixture.cs` (18 `[Test]`),
    `MultiSeasonImportFixture.cs:146-151`;
  - `git show 81e385bebf -- '*Specification.cs'` (przeniesienie parsowania ze specyfikacji);
  - tematy `92c61701f2`, `417340c2c6`, `0b1e99991e`, `19a65d672f`;
  - `ls src/NzbDrone.Api.Test/v5` (`Episodes`, `Queue`);
  - `.github/workflows/build_v5.yml` i `.github/actions/test/action.yml`.
- **Cytaty z GitHuba sprawdzone przez `gh`:**
  - #9072: opis PR i komentarze recenzji o pierwszym sezonie;
  - #9330: opis „Fixing regression since 8f8226786b”;
  - #5964: „snapshot in time” i „parsers elsewhere”;
  - #8938: „reasonable first step”.
- **Pozostałe kotwice** pochodzą z raportów sześciu sub-agentów, którzy czytali pliki na HEAD i historię przez `git`/`gh`.
  Zakres każdego raportu i jego luki:
  - obecny kształt: niesprawdzony layout targetu plikowego NLog; nieczytane w całości `FindSeries` i fixture'y grupy B;
  - historia: rozmowy poza GitHubem (Discord) niedostępne; nieprzeczytane #8133, #8188, #5817, #8958 i #8941
    (część w grupie B);
  - wykonalność: niesprawdzony konflikt `schemaId` w działaniu; nieznana minimalna wersja bazy dla upgrade'u (053).
- **Komendy:**
  - `gh pr view 9072 -R Sonarr/Sonarr --json body`
  - `gh api repos/Sonarr/Sonarr/pulls/9072/comments --paginate`
  - `gh api repos/Sonarr/Sonarr/pulls/5964/comments --paginate`
  - `grep -rn "Parser\.Parser\." src/NzbDrone.Core/MediaFiles/EpisodeImport/Specifications/`
  - `grep -c ImportRejectionReason src/NzbDrone.Core/Download/CompletedDownloadService.cs`
  - `git log -1 --format='%h %ad %s' --date=short 92c61701f2 417340c2c6 0b1e99991e`
- **ast-grep (m4l4-3):** 38 twierdzeń (R1–R38) i kontrola parsowania (R0), wyniki w
  [sekcji weryfikacji](#weryfikacja-twierdzeń-ast-grep).
  - Uruchomienie z dowolnego katalogu: `python -I context/changes/refactor-opportunities/ast-grep/verify.py [R1 R2 ...]`
    (bez argumentów: wszystkie).
  - Wymaga ast-grep ≥ 0.51 (`npm i -g @ast-grep/cli`) i GNU grep. Ścieżki do binarek można podać w `AST_GREP` i `GREP`.
  - Wynik z HEAD `644a2d03d3`: `ast-grep/verify-output.txt`.
