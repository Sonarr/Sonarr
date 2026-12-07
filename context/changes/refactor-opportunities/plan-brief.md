# Refaktoryzacja K6 i K11: plan w skrócie

> Full plan: `context/changes/refactor-opportunities/plan.md`
> Research: `context/changes/refactor-opportunities/research.md`

## What & Why

Dwie najwyżej ocenione refaktoryzacje z rankingu badania, obie bez zmiany zachowania:

- **K6:** `/api/v5/parse` wystawia domenowy `ParsedEpisodeInfo` jako kontrakt API. `8f8226786b` zmienił przez to po
  cichu odpowiedź endpointu, a regresję UI naprawił dopiero #9330.
- **K11:** reguła „wszystkie odcinki pobrania zaimportowane” żyje w dwóch kopiach, w imporcie automatycznym i ręcznym.
  Poprawiano ją osobno w obu miejscach (`92c61701f2`, `417340c2c6`).

## Starting Point

- `ParseResource.cs:13` ma typ domenowy, przypisywany w `ParseController.cs:71,84`. Endpoint ma 0 testów.
- Wyrażenie kompletności jest w `CompletedDownloadService.cs:227-230` (bez null-safety, z fallbackiem z historii) i w
  `ManualImportService.cs:639-641` (z `?? 1`, bez fallbacku).
- Import ręczny ma 1 test kompletności, automatyczny ma 18.

## Desired End State

- `/api/v5/parse` zwraca własny zasób `ParsedTitleInfoResource` z JSON-em identycznym bajt w bajt. Zmiana modelu domeny
  nie zmienia już kontraktu.
- Reguła kompletności to jedna czysta funkcja `DownloadImportCompletion.AllEpisodesImported`, z własnymi testami. Oba
  importy z niej korzystają i każdy nadal sam liczy oczekiwaną liczbę odcinków.
- Import ręczny ma 6 testów kompletności zamiast 1.

## Key Decisions Made

| Decision | Choice | Why (1 sentence) | Source |
| --- | --- | --- | --- |
| Zakres | K6 i K11; K8 jako osobna zmiana | Dwie najmocniej uzasadnione pozycje. Uzasadnienie K8 osłabły R38 i R19 | Plan |
| Kształt K8 (na przyszłość) | Testy limitu głębokości + czysty helper; agregator odłożony | Agregator uruchomiłby się na 6 ścieżkach `Augment`, także w importerach dodatków | Plan |
| „JSON 1:1” w K6 | Identyczny HTTP JSON; nowa nazwa schematu w `openapi.json` | Konwencja `*Resource` i zasada z #8836; v5 nie jest stabilne (#9044) | Plan |
| Nazwa DTO | `ParsedTitleInfoResource`, mapper `ToParsedTitleInfoResource()` | Unikalny identyfikator schematu Swashbuckle; brak kolizji z `Release.ToResource` | Plan |
| Pola DTO | 28 pól domeny w tej samej kolejności; zagnieżdżone typy domenowe zostają | Kolejność deklaracji daje identyczny tekst JSON; tak samo robi v3 | Research + Plan |
| Test K6 | Przez `ParseController`, oba branche, literał JSON z dzisiejszego kodu | Test nie zmienia się przy przełączeniu typu, więc jest dowodem 1:1 | Plan |
| Kształt predykatu K11 | Statyczna funkcja w `NzbDrone.Core.Download`, oczekiwaną liczbę podaje wywołujący | Bez DI, bez mocka zwracającego `false`, bez zmiany null-safety | Research + Plan |
| Fallback z historii | Zostaje tylko w `CompletedDownloadService` | Dodanie go do importu ręcznego zmienia zachowanie, więc to decyzja opiekunów | Research |
| `openapi.json` | Bez ręcznej edycji; diff z PR bota przeglądany ręcznie | Bot `api_docs.yml` regeneruje plik po pushu do `develop` | Research |

## Scope

**In scope:** testy charakteryzujące `/api/v5/parse` i kompletności importu ręcznego; `ParsedTitleInfoResource` z
mapperem i przełączenie `ParseResource`/`ParseController`; predykat `DownloadImportCompletion` z testami w obu serwisach.

**Out of scope:** K8 oraz K1–K5, K7, K9 i K10; przycięcie pól v5 parse, frontend i `ParseModel.ts`; ręczna edycja
`openapi.json`; fallback z historii i liczenie bez powtórzeń w imporcie ręcznym; testy `ReleaseController` i fixture'y
migracji 053 i 204.

## Architecture / Approach

Dwie grupy faz bez wspólnych plików. K6 obejmuje fazy 1–2, K11 fazy 3–5. Każda grupa zaczyna od testu charakteryzującego,
a potem wprowadza zmianę strukturalną, przy której ten test zostaje niezmieniony i zielony. Fazy cofa się w odwrotnej
kolejności w obrębie grupy. Grupy są od siebie niezależne. Każda faza to jeden commit.

## Phases at a Glance

| Phase | What it delivers | Key risk |
| --- | --- | --- |
| 1. K6: test `/api/v5/parse` | Przypięty JSON obu gałęzi kontrolera | Literał musi pochodzić z dzisiejszego kodu, przed fazą 2 |
| 2. K6: DTO i przełączenie | Kontrakt v5 odcięty od domeny | Zła kolejność właściwości zmienia tekst JSON (test to wykryje) |
| 3. K11: testy importu ręcznego | 5 nowych testów kompletności | Test „dwa osobne `Execute`” celowo przypina brak fallbacku |
| 4. K11: predykat + `CompletedDownloadService` | Jedna reguła z testami, pierwszy wywołujący | Przypadkowe dodanie null-safety zmieniłoby zachowanie |
| 5. K11: predykat w `ManualImportService` | Drugi wywołujący, koniec duplikatu | Brak; osłona z fazy 3 |

**Prerequisites:** lokalny build przez `./local-build/build.ps1` (SAC blokuje zwykły `dotnet build`). Testy API tylko z
filtrem `FullyQualifiedName~NzbDrone.Api.Test.v5`. Testy Core (K11) tylko na buildzie Release
(`./local-build/build.ps1 -c Release`) w WSL, z wymaganą liczbą testów. Na Windows nie uruchamiają się, a Debug ma 10
znanych błędów. Push i PR wykonuje człowiek (`AGENTS.md`).
**Estimated effort:** ok. 2 sesje, po jednej na grupę, w 5 małych fazach. Kod produkcyjny: 2 nowe pliki i 4 zmienione.

## Open Risks & Assumptions

- Klienci codegen z `openapi.json` v5 (nieznani) zobaczą nowy typ i brak `readOnly` na 5 polach. Ryzyko przyjęte.
- Założenie: Swashbuckle bierze identyfikator schematu z nazwy klasy (`CustomSchemaIds`: 0 w `src`).
- Testy przypinają też być może niepożądany brak fallbacku w imporcie ręcznym. Jego zmiana to osobna zmiana.
- Aplikacji nie da się lokalnie uruchomić (SAC blokuje `Sonarr.Api.V3.dll`). Pełne potwierdzenie daje CI po pushu.
- Założenie: baseline Release testów Core w WSL jest zielony, jak w CI. Jeśli nie, faza 3 się nie zaczyna (krok 3.1).

## Success Criteria (Summary)

- `/api/v5/parse` zwraca ten sam JSON co przed zmianą. Przypina to test, którego nie edytowano między fazami 1 i 2.
- Reguła kompletności pobrania jest w jednym miejscu, a import ręczny ma pełną osłonę testową (6 testów).
- CI `build_v5` jest zielone, a diff `openapi.json` od bota dotyczy tylko schematu parse.
