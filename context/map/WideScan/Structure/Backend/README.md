# Struktura backendu (C#): plan i punkt startowy

Status: **w toku.** Gotowe są cykle w aktywnych obszarach (2026-11-29, NDepend + NDepend.API, z uzupełnieniem
o `Core/Tv` i `Common/Http`), granice warstw i ryzyka testowalności (oba 2026-11-30, te same obszary). Do zrobienia
zostaje podsumowanie `artifact-2-structure-backend.md`. Ten folder dostaje dokumenty dowodowe analizy struktury `src/`, tak jak
[`../Frontend/`](../Frontend/) dla `frontend/src`. Plan przeniesiony z sesji frontendu
([`artifact-2-structure-frontend.md`](../../../artifact-2-structure-frontend.md), 2026-11-29). Wejście do całego
artefaktu 2: [`artifact-2-structure.md`](../../../artifact-2-structure.md).

## Docelowy układ

Te same kroki i nazwy plików co we frontendzie, żeby dokumenty dało się czytać obok siebie:

| Krok | Frontend (gotowe) | Backend (ten folder) |
|---|---|---|
| Konfiguracja narzędzia i wynik bazowy | [`dependency-cruiser.md`](../Frontend/dependency-cruiser.md) | `<narzędzie>.md`, np. `roslyn-usinggraph.md` albo `ndepend.md` |
| Cykle w aktywnych obszarach | [`cykle-w-aktywnych-obszarach.md`](../Frontend/cykle-w-aktywnych-obszarach.md) | [`cykle-w-aktywnych-obszarach.md`](cykle-w-aktywnych-obszarach.md) (gotowe) |
| Granice warstw | [`granice-warstw.md`](../Frontend/granice-warstw.md) | [`granice-warstw.md`](granice-warstw.md) (gotowe) |
| Ryzyka testowalności | [`ryzyka-testowalnosci.md`](../Frontend/ryzyka-testowalnosci.md) | [`ryzyka-testowalnosci.md`](ryzyka-testowalnosci.md) (gotowe, z grafami [T1](graf-petla-pobieranie-import.svg) i [T3](graf-adaptery-klientow-pobierania.svg)) |
| Skrypty | [`Scripts/Structure/Frontend/`](../../../Scripts/Structure/Frontend/README.md) | [`Scripts/Structure/Backend/`](../../../Scripts/Structure/Backend/README.md) (cykle, granice, testowalność) |
| Podsumowanie | [`artifact-2-structure-frontend.md`](../../../artifact-2-structure-frontend.md) | `artifact-2-structure-backend.md` |

Wspólne dla obu części:

- rozpoznanie stosów i narzędzi: [`rozpoznanie-konfiguracji-i-narzedzi-grafu-zaleznosci.md`](../rozpoznanie-konfiguracji-i-narzedzi-grafu-zaleznosci.md);
- aktywność plików i obszarów: `hotspots.json` z [`Scripts/Terytorium/hotspots.py`](../../../Scripts/Terytorium/README.md).

## Zakres

Ta sama analiza dla `src/`: konfiguracja narzędzia → cykle w aktywnych obszarach → granice warstw → ryzyka
testowalności. Aktywne obszary backendu z [artefaktu 1](../../../artifact-1-territory.md): `NzbDrone.Core/Parser`
(45), `Download` (44), `MediaFiles` (43), plus `DecisionEngine` i równoległe `Sonarr.Api.V3` / `Sonarr.Api.V5`.

## Narzędzia (rozpoznane)

Pełne porównanie: [`context/changes/csharp-import-graph-tool/research.md`](../../../../changes/csharp-import-graph-tool/research.md).

| Narzędzie | Poziom grafu | Stan na tej maszynie |
|---|---|---|
| Skrypt Roslyn `dotnet run plik.cs` (`Microsoft.CodeAnalysis.CSharp`) | składniowy (`using`: plik → przestrzeń nazw); semantyczny po rozbudowie | sprawdzony: 3013 plików w ~2 s, [smoke test](../../../../changes/csharp-import-graph-tool/smoke-test/) dla `NzbDrone.Core.Download` |
| NDepend 2027.1 ([`ndepend/`](../../../../../ndepend/README.md)) | semantyczny (typ → typ) na zbudowanych assembly, CQLinq | działa przez WSL (`ndepend/run-ndepend.ps1`), licencja ewaluacyjna do ok. 2026-12-06; konsola nie eksportuje grafu, więc graf typów eksportuje NDepend.API ([`export-graph.sh`](../../../Scripts/Structure/Backend/README.md)); użyty do cykli |
| CSharpDepsGraph (`csdg`, MIT) | semantyczny, JSON/DGML/DOT | nieuruchamiany |

Narzędzia na poziomie projektów (`dotnet list reference`, DependenSee) nie wystarczą: `NzbDrone.Core/Download` leży
w całości w jednym `.csproj`.

## Czym backend różni się od frontendu (do uwzględnienia w metodyce)

- **W C# nie ma importów plików.** `using` importuje przestrzeń nazw, więc graf składniowy jest grubszy od grafu
  dependency-cruisera. Krawędzie typ → typ daje dopiero analiza semantyczna.
- **Podział runtime / typy z frontendu nie przenosi się wprost.** Odpowiednik pytania „czy ta krawędź istnieje w
  działającym kodzie” to raczej `using` bez użycia kontra realne użycie typu (do sprawdzenia).
- **Składanie przez DI.** Backend używa DryIoc (`DryIoc.dll`, `DryIoc.Microsoft.DependencyInjection`). Statyczny graf
  pokazuje zależności od interfejsów, ale nie to, która implementacja zostanie wstrzyknięta. Granice warstw trzeba
  będzie czytać z tym zastrzeżeniem.
- **Backend ma testy.** 13 projektów `*.Test` (m.in. `NzbDrone.Core.Test`, `NzbDrone.Integration.Test`,
  `NzbDrone.Automation.Test`), NUnit + Moq + FluentAssertions. Analiza testowalności zmienia się więc z „ile kosztuje
  pierwszy test” na „gdzie testy są, a gdzie ich brakuje względem ryzyka”.
- **Ograniczenia środowiska:** Smart App Control blokuje apphost .NET i analizator `Sentry.SourceGenerators`, dlatego
  build idzie przez [`local-build/build.ps1`](../../../../../local-build/README.md), a NDepend przez WSL.

## Pytania do sprawdzenia na backendzie

1. **Czy łańcuch zmian `Parser` → `DecisionEngine` → `Download` → `MediaFiles` z artefaktu 1 jest też łańcuchem
   zależności?** Czy `Download` ↔ `MediaFiles` (21% wspólnych commitów) ma pokrycie w kodzie, czy tworzy cykl?
   Częściowa odpowiedź: tak, to pętla wywołań przez 5 serwisów i para bez kierunku (40 / 65 krawędzi), patrz
   [`cykle-w-aktywnych-obszarach.md`](cykle-w-aktywnych-obszarach.md).
2. **`Download/TrackedDownloads` + `Download/Pending` (strefa ryzyka #1):** fan-in, fan-out, cykle, ile zależności
   wstrzykiwanych przez konstruktor i jak są pokryte testami.
3. **`Sonarr.Api.V3` ↔ `Sonarr.Api.V5`** (88–100% wspólnych zmian): czy dzielą kod przez `Sonarr.Http`, czy go
   duplikują?
4. **Granice projektów i przestrzeni nazw:** czy `NzbDrone.Common` nie zależy od `NzbDrone.Core`, czy API nie sięga
   do wnętrza `Core` z pominięciem serwisów.
   Odpowiedź: assembly czyste (0 naruszeń). API sięga do repozytorium w 1 walidatorze v5. Najsłabsze granice to niejawny
   kontrakt błędów `IHttpClient` i migracje wołające kod domeny, patrz [`granice-warstw.md`](granice-warstw.md).
5. **Kontrakt SignalR:** porównać 21 nazw wiadomości z `SignalRListener.tsx` z tym, co publikuje `src/NzbDrone.SignalR`
   i serwisy backendu.
6. **`NzbDrone.Integration.Test`:** czy uruchamia prawdziwą instancję Sonarra, której mogłyby użyć testy e2e frontendu.
   Częściowa odpowiedź: tak. `NzbDroneRunner` startuje proces `Sonarr.Console` z `_output/net10.0` i czeka na API.
   Lokalnie Smart App Control prawdopodobnie go zablokuje (niesprawdzone), patrz
   [`ryzyka-testowalnosci.md`](ryzyka-testowalnosci.md#co-sprawdzić-dalej).
