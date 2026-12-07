<!-- PLAN-REVIEW-REPORT -->
# Plan Review: Refaktoryzacja K6 i K11 (/api/v5/parse + predykat kompletności)

- **Plan**: context/changes/refactor-opportunities/plan.md
- **Mode**: Deep
- **Date**: 2026-12-07
- **Verdict**: REVISE
- **Findings**: 2 critical, 0 warnings, 0 observations

## Verdicts

| Dimension | Verdict |
|-----------|---------|
| End-State Alignment | PASS |
| Lean Execution | PASS |
| Architectural Fitness | PASS |
| Blind Spots | FAIL |
| Plan Completeness | FAIL |

Formalnie dwa wymiary mają FAIL, ale oba problemy da się naprawić lokalnie. Każdy dotyczy sposobu weryfikacji, a nie podejścia. Dlatego werdykt to REVISE, a nie RETHINK.

## Grounding
Grounding: 12/12 paths ✓, 10/10 symbols ✓, brief↔plan ✓

Potwierdzone w kodzie:
- W odpowiedzi jest 28 pól, z czego 5 ma `readOnly`. Schemat `ParsedEpisodeInfo` ma w v5 `openapi.json` tylko jedno odwołanie, z `ParseResource`.
- Swashbuckle działa bez `CustomSchemaIds` i bez `SupportNonNullableReferenceTypes`.
- Opcje STJson są te same w API (Startup.cs:97-105).
- `Parser.ParseTitle` daje dla obu tytułów wartości z planu. Dla `S01-S03`: FullSeason, SeasonNumbers [1,2,3], MultiSeasonPack. Uruchomiono to na prawdziwym parserze.
- Poza `frontend/src/Parse` nie ma innych konsumentów `ParseResource.ParsedEpisodeInfo`.
- `ImportFixture` ma 18 testów. `MultiSeasonImportFixture` :171, :197 i :213 przechodzą przez `VerifyImport`.

Notatka implementacyjna, bez osobnego ustalenia: `IParsingService.Map` ma 5 parametrów, w tym opcjonalny `SearchCriteriaBase`. `Setup` w Moq musi podać wszystkie 5 argumentów, inaczej kompilacja kończy się błędem CS0854.

## Findings

### F1 — Bramki testów K11 nic lokalnie nie sprawdzają

- **Severity**: ❌ CRITICAL
- **Impact**: 🔬 HIGH — architectural stakes; think carefully before deciding
- **Dimension**: Plan Completeness
- **Location**: Fazy 3–5, Automated Verification (3.2, 4.2, 5.2, 5.3); Desired End State, linia „Weryfikacja”
- **Detail**:
  - **Windows.** SAC blokuje `_tests/net10.0/Dapper.dll` (0x800711C7) i NUnit pomija cały `Sonarr.Core.Test.dll`. `dotnet test src/NzbDrone.Core.Test/Sonarr.Core.Test.csproj --no-build --filter "FullyQualifiedName~ManualImportCompletionFixture"` wypisuje „No test matches the given testcase filter” i zwraca EXIT=0 (sprawdzono 2026-12-07). Bramki 3.2, 4.2, 5.2 i 5.3 przejdą więc bez uruchomienia ani jednego testu. „6 tests” z 3.2 nie sprawdza żadne polecenie. Rebuild nie pomoże, bo plik jest identyczny bajt w bajt z kopią z NuGet.
  - **WSL, te same binaria Debug.** Testy się uruchamiają, ale już dziś są czerwone: 8 z 36 w filtrach faz 4 i 5 i 10 z 1236 w szerszym wycinku. W tym 6 z 18 testów `ImportFixture`, które plan nazywa osłoną fazy 4, między innymi `…_including_history` (:298) dla gałęzi fallbacku.
  - **Przyczyna błędów w Debug.** `LoggingTest.cs:99-101` uruchamia `AssertNoUnexpectedLogs()` tylko przy `BuildInfo.IsDebug`. Warn z `CompletedDownloadService.cs:354` (ae7a61c106) łamie te testy. CI buduje Release (`.github/actions/build/action.yml:99`), więc tego nie widzi.
- **Fix A ⭐ Recommended**: Bramki Core w WSL na buildzie Release, z wymaganą liczbą testów. Build `./local-build/build.ps1 -c Release`, potem `wsl dotnet test /mnt/f/DevCode/10x/Sonarr/_tests/net10.0/Sonarr.Core.Test.dll --filter …`. Bramka nie przechodzi przy „No test matches” albo przy liczbie testów innej niż oczekiwana. Dodać krok „baseline zielony” przed fazą 3.
  - Strength: Ta sama konfiguracja co CI. Testy naprawdę się uruchamiają, a osłona fazy 4 jest pełna (18/18).
  - Tradeoff: Pełny build Release i przełączanie się na WSL przy każdej bramce K11.
  - Confidence: MED. Uruchomienie w WSL jest potwierdzone na Debug. Wynik zielony na Release wywnioskowano z CI, lokalnie go nie sprawdzono.
  - Blind spot: Nie sprawdzono, czy `-c Release` zapisuje do tego samego `_tests/net10.0` i czy obejście analizatora Sentry działa z Release.
- **Fix B**: Zostać przy Debug w WSL i zapisać 10 znanych błędów jako baseline. Bramka brzmi wtedy „brak nowych błędów względem baseline”.
  - Strength: Działa od razu, na sprawdzonych już binariach.
  - Tradeoff: 6 z 18 testów osłony fazy 4 (w tym fallback z historii) zostaje czerwonych i nic nie mówi. Osłona jest słabsza, niż twierdzi plan.
  - Confidence: HIGH. Dokładnie te polecenia uruchomiono.
  - Blind spot: Jeden z błędów zależy od kolejności testów, więc baseline będzie niestabilny.
- **Decision**: FIXED (Fix A). Bramki Core faz 3–5 to Release + `wsl dotnet test …/Sonarr.Core.Test.dll` z wymaganym `Total`. Nowy krok 3.1 to zielony baseline Release; dawne 3.1–3.4 to teraz 3.2–3.5. Procedura jest w Critical Implementation Details, a dowody w Key Discoveries. Sprawdzono w triage: `src/Directory.Build.props:51` daje `_tests\` bez segmentu konfiguracji, więc Release trafia do tego samego `_tests/net10.0`.

### F2 — Literał JSON z wcięciami rozjedzie się na Windows CI

- **Severity**: ❌ CRITICAL
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Blind Spots
- **Location**: Faza 1 — Contract `ParseControllerFixture`
- **Detail**:
  - Test porównuje tekst z `STJson.ToJson`, czyli JSON z wcięciami (`WriteIndented = true`, STJson.cs:31), z literałem.
  - Według Microsoft Learn `JsonSerializerOptions.NewLine` domyślnie ma wartość `Environment.NewLine`.
  - CI buduje wszystkie artefakty testów na ubuntu-latest, także `tests-win-x64` (build_v5.yml:44-81), a uruchamia je na windows-latest (:139). Wieloliniowy literał skompilowany na Linuksie ma LF (`* text=auto`), a serializer na Windows pisze CRLF. Test będzie czerwony tylko na Windows CI.
  - Lokalnie przejdzie (autocrlf=true daje CRLF w pliku i CRLF na wyjściu). Wyjdzie to więc dopiero w kroku 2.6, kiedy faza 2 nie może już zmienić pliku testu.
- **Fix**: W Contract fazy 1 dopisać porównanie niezależne od systemu: obie strony przez `.ReplaceLineEndings("\n")` albo porównanie w zwartej postaci (obiekt `parsedEpisodeInfo` serializowany bez wcięć, literał w jednej linii).
- **Decision**: FIXED (wariant `.ReplaceLineEndings("\n")` po obu stronach). Zwarta postać wymagałaby innych opcji serializacji niż `STJson`, więc odpadła.
