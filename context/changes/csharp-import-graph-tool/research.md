---
date: 2026-11-28T22:08:24+01:00
researcher: Claude Code (claude-opus-5-5)
git_commit: 6043407c0860749bb9541853d49bece741d6e0da
branch: develop
repository: darmedo/Sonarr
topic: "Narzędzie CLI do statycznego grafu importów wybranego fragmentu backendu C#"
tags: [research, tooling, dependency-graph, csharp, roslyn, ndepend, nzbdrone-core]
status: complete
last_updated: 2026-11-28
last_updated_by: Claude Code (claude-opus-5-5)
last_updated_note: "Konfiguracja NDepend skopiowana do ndepend/; poprawka PathMap w analizie NDepend"
---

# Badanie: narzędzie CLI do statycznego grafu importów wybranego fragmentu backendu C#

**Data**: 2026-11-28T22:08:24+01:00
**Badacz**: Claude Code (claude-opus-5-5)
**Commit**: 6043407c0860749bb9541853d49bece741d6e0da
**Branch**: develop
**Repozytorium**: darmedo/Sonarr

## Pytanie badawcze

> znajdź narzędzie które tworzy statyczny graf importów wybranego fragmentu kodu dla backendu napisanego w C#. Mogę być też narzędzia wersje trial, ale priorytetem są wersje darmowe. Ważne aby była możliwosc obsługi przez konsole, czyli CLI i wygodne dla agenta

Kryteria przyjęte w badaniu:
- graf na poziomie kodu (plik, typ albo przestrzeń nazw), nie tylko referencje między projektami;
- możliwość zawężenia do fragmentu, np. `src/NzbDrone.Core/Download` (od czego zależy i kto zależy od niego);
- obsługa z wiersza poleceń, bez interakcji, z wynikiem czytelnym dla maszyny (JSON, CSV, DOT);
- najpierw narzędzia darmowe, potem wersje trial.

## Podsumowanie

**W C# nie ma importów plików, jak w JS.** Dyrektywa `using` importuje przestrzeń nazw, a nie plik
([Microsoft Learn: using directive](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/using-directive)).
Odpowiednik dependency-cruiser ma więc dwa poziomy:
- **składniowy**: krawędzie plik → przestrzeń nazw, z dyrektyw `using`. Szybki, działa na samym kodzie źródłowym.
- **semantyczny**: krawędzie typ → typ albo przestrzeń nazw → przestrzeń nazw. Wymaga Roslyn z kompilacją albo analizy zbudowanych assembly.

Ranking dla tego repozytorium i tej maszyny:

1. **Darmowe, sprawdzone tutaj: własny skrypt .NET 10 uruchamiany przez `dotnet run plik.cs` z pakietem `Microsoft.CodeAnalysis.CSharp`.**
   - Działa na tej maszynie: w jednym przebiegu przeanalizował 3013 plików `.cs` z `src/` w 1924 ms i zwrócił JSON dla fragmentu `NzbDrone.Core.Download` ([wynik](smoke-test/output-NzbDrone.Core.Download.json)).
   - Ograniczenia: testowana wersja skryptu daje poziom składniowy (`using`), a Smart App Control wymusił w tym teście `#:property UseAppHost=false` (sekcja 2).
   - Format plików jednoplikowych z dyrektywą `#:package` jest oficjalnie wspierany od .NET 10 SDK ([file-based apps](https://learn.microsoft.com/en-us/dotnet/core/sdk/file-based-apps)).
2. **Darmowe, gotowe: CSharpDepsGraph (`csdg`, MIT).**
   - Daje graf semantyczny (Roslyn) w JSON, DGML lub DOT, na poziomie przestrzeni nazw i typów.
   - Ma filtry węzłów przez glob ([README](https://github.com/Vasek-gh/CSharpDepsGraph)).
   - Wymaga wcześniejszego zbudowania projektu.
   - To wersja 0.9.1 z kwietnia 2026 jednego autora. Tutaj nie była uruchamiana.
3. **Trial: NDepend (licencja ewaluacyjna już jest, ważna do ok. 2026-12-06).**
   - Konsola nie eksportuje grafu.
   - Da się to zrobić przez własny program na NDepend.API: CQLinq (`TypesUsed`, `TypesUsingMe`) plus `ExportQueryResult` do JSON lub CSV ([NDepend.API](https://www.ndepend.com/docs/ndepend-api-quickstart)).
   - Na tej maszynie działa w WSL, bo na Windows blokuje go Smart App Control (`ndepend/README.md:7-9`). Analizuje zbudowane assembly.
4. **Trial: SciTools Understand.**
   - `und export -dependencies file|class|arch ... csv|matrix|cytoscape` działa z CLI na samym kodzie źródłowym ([docs](https://docs.scitools.com/und/export.html)).
   - Długości trialu i jakości analizy C# nie zweryfikowano.

Narzędzia na poziomie projektów (DependenSee, dotnet-depends, `dotnet list reference`, MSBuild `-graph`) nie widzą krawędzi wewnątrz jednego `.csproj`. Fragment `src/NzbDrone.Core/Download` leży w całości w `Sonarr.Core.csproj`, więc te narzędzia na to pytanie nie odpowiadają (sekcja 5).

## Szczegółowe ustalenia

### 1. Co pokazuje graf z `using` w Sonarr

Według dokumentacji Microsoft ([using directive](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/using-directive), [namespaces](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/types/namespaces)) graf zbudowany z `using`:
- pomija odwołania w pełni kwalifikowane i te objęte `global using` (także generowanymi z `<ImplicitUsings>`);
- pomija odwołania do typów z tej samej i nadrzędnej przestrzeni nazw. Ten punkt to reguła wyszukiwania nazw ze specyfikacji C#; w tym badaniu nie znalazłem do niego cytatu;
- pokazuje fałszywe krawędzie dla nieużywanych `using`;
- nie odwzorowuje folderów: kompilator kieruje się deklaracją `namespace`, nie nazwą folderu.

Zmierzone w tym repozytorium (grep, commit `6043407c08`):
- `global using` w `src/**/*.cs`: 0 wystąpień.
- `ImplicitUsings` występuje raz w `src/Directory.Build.props` i `src/*/*.csproj`: `src/Sonarr.Api.V5/Sonarr.Api.V5.csproj:5` (`enable`). W tym projekcie graf z `using` pominie przestrzenie dołączane niejawnie.
- W `src/NzbDrone.Core/Download` (259 plików `.cs`):
  - aliasy `using X = ...` i `using static`: 0;
  - odwołania w pełni kwalifikowane `NzbDrone.(Core|Common).X.Y` poza liniami `using` i `namespace`: 0.
- Pliki spoza `src/NzbDrone.Core/Download/` z `using NzbDrone.Core.Download*` (193 pliki, liczone po usunięciu BOM) według projektu:

  | Projekt | Pliki |
  |---|---|
  | NzbDrone.Core | 84 |
  | NzbDrone.Core.Test | 82 |
  | Sonarr.Api.V5 | 13 |
  | Sonarr.Api.V3 | 13 |
  | NzbDrone.Host.Test | 1 |

Wniosek: dla tego fragmentu graf z `using` dobrze przybliża zależności na poziomie przestrzeni nazw. Nie daje krawędzi plik → plik ani typ → typ.

### 2. Test na tej maszynie: skrypt Roslyn uruchamiany przez `dotnet run`

Skrypt i wynik są w [smoke-test/](smoke-test/). Skrypt parsuje składnię (bez kompilacji), bierze pierwszą deklarację `namespace` w pliku oraz dyrektywy `using` bez aliasów i bez `static` (`smoke-test/usinggraph.cs:29-37`).

Wynik dla `NzbDrone.Core.Download` (`smoke-test/output-NzbDrone.Core.Download.json`):
- Przeanalizowane pliki: `filesParsed` 3013. Pliki fragmentu: `filesInFragment` 258, czyli pliki, których pierwsza deklaracja przestrzeni nazw zaczyna się od `NzbDrone.Core.Download`.
- W folderze jest 259 plików `.cs`. Brakujący plik to `src/NzbDrone.Core/Download/Clients/Tribler/Models/TriblerSettingsApi.cs`: deklaruje `NzbDrone.Core.Indexers.Tribler`.
- Czas: `elapsedMs` 1924 dla parsowania i agregacji w ponownym przebiegu, po wcześniejszym restore i buildzie skryptu.
- Zależności wychodzące, czyli liczba plików fragmentu z danym `using` (pierwsze pozycje): `System.Collections.Generic` 105, `System` 83, `NLog` 66, `NzbDrone.Common.Extensions` 61.
- Zależności przychodzące, czyli liczba par (plik spoza fragmentu, `using` wskazujący na fragment) w przestrzeni nazw pliku (pierwsze pozycje): `NzbDrone.Core.MediaFiles.EpisodeImport.Specifications` 15, `NzbDrone.Core.HealthCheck.Checks` 14.

Trzy przeszkody napotkane w tym przebiegu i ich obejścia:

1. **Brak źródeł NuGet.** `dotnet nuget list source` poza repozytorium zwrócił „No sources found”, a pierwsze uruchomienie skończyło się błędem `NU1100`. Obejście: lokalny `smoke-test/nuget.config` z nuget.org.
2. **Domyślna publikacja AOT.** Pliki jednoplikowe w .NET domyślnie mają `PublishAot`, przez co restore pobierał ILCompiler. Obejście: `#:property PublishAot=false` (`smoke-test/usinggraph.cs:2`).
3. **Smart App Control.** Zablokował świeżo zbudowany `usinggraph.exe` z komunikatem „An Application Control policy has blocked this file”. Obejście: `#:property UseAppHost=false` (`smoke-test/usinggraph.cs:3`). Program uruchamia się wtedy przez podpisany `dotnet.exe` i zadziałał.

Wniosek z punktu 3: na tej maszynie mogą zostać zablokowane także inne narzędzia, które uruchamiają własny niepodpisany `.exe`, np. podkładka (shim) globalnego narzędzia `dotnet tool`. To wniosek, nie wynik testu.

Test działał pod SDK 11.0.100, bo folder tymczasowy leżał poza `global.json`. Uruchomiony z `context/changes/csharp-import-graph-tool/smoke-test/` skrypt dostanie SDK 10.0.404 z `global.json:3`. Tego wariantu nie testowałem.

Poziomu semantycznego (krawędzie typ → typ z `SemanticModel`, `MSBuildWorkspace`) nie testowałem.

### 3. Narzędzia darmowe na poziomie kodu

Daty i wersje są takie, jak na stronach źródłowych w dniu 2026-11-28.

| Narzędzie | Licencja | Poziom i wejście | Wyjście i zawężenie | Werdykt | Źródło |
|---|---|---|---|---|---|
| Własny skrypt Roslyn (`dotnet run deps.cs`) | MIT (Roslyn), część SDK | Dowolny. Składniowy z samego kodu źródłowego; semantyczny wymaga kompilacji | Dowolne; zawężenie przez prefiks przestrzeni nazw lub ścieżkę | **Pasuje**, sprawdzone tutaj (sekcja 2) | [file-based apps](https://learn.microsoft.com/en-us/dotnet/core/sdk/file-based-apps) |
| CSharpDepsGraph `csdg` 0.9.1 | MIT | Assembly, przestrzeń nazw, typ, członek; wymaga wcześniejszego buildu (README:37) | JSON, DGML (pełna hierarchia), DOT (jeden poziom: assembly lub przestrzeń nazw); `--node-filter hide\|dissolve\|skip,<glob>` (README:73), `--hide-external` | **Pasuje lub pasuje częściowo**, nieprzetestowane | [GitHub](https://github.com/Vasek-gh/CSharpDepsGraph), [NuGet](https://www.nuget.org/packages/CSharpDepsGraph.Cli) |
| TypeDependencies `type-dep` 1.3.2 | GPL-3.0 | Typ; czyta zbudowane DLL | DOT, JSON, Mermaid; zapytania `dependents-of`, `dependencies-of`, warianty przechodnie, cykle; tryb MCP | Pasuje częściowo; filtra przestrzeni nazw nie potwierdzono | [NuGet](https://www.nuget.org/packages/TypeDependencies) |
| CodeGraph (vibe-codeGraph) 0.8.0 | MIT | Typ (`DependsOn`); Roslyn po `dotnet restore` | JSON, SQLite, Markdown; `--namespace`, `--file`, `impact` (zależności odwrotne) | Pasuje częściowo; ciężkie (daemon, MCP) | [GitHub](https://github.com/droosma/vibe-codeGraph) |
| ast-grep 0.51.3 | MIT (nie sprawdzono na stronie) | Składniowy; C# jest na liście języków | `--json`; graf trzeba złożyć własnym skryptem | Pasuje częściowo; to natywny plik binarny, a zachowanie pod Smart App Control jest nieznane; nie jest zainstalowany | [languages](https://ast-grep.github.io/reference/languages.html) |
| CodeQL CLI | „free to use on public repositories”; treści LICENSE nie przeczytano | Semantyczny; C# `--build-mode none` (GA od CLI 2.18.4) | CSV/JSON przez `bqrs decode`; zapytania QL trzeba napisać | Pasuje częściowo; ciężkie | [about CLI](https://docs.github.com/en/code-security/concepts/code-scanning/codeql/about-the-codeql-cli), [changelog 2.18.4](https://codeql.github.com/docs/codeql-overview/codeql-changelog/codeql-cli-2.18.4/) |
| scip-dotnet | Apache-2.0 | Definicje i referencje symboli | `index.scip` (protobuf); graf do złożenia samodzielnie | Pasuje częściowo (tylko surowiec) | [GitHub](https://github.com/sourcegraph/scip-dotnet) |
| CSharpCodeAnalyst | GPL-3.0 | Assembly, przestrzeń nazw, typ, członek | DGML, SVG, PlantUML; tryb headless deklarowany, opcji CLI nie zweryfikowano | Niezweryfikowane | [GitHub](https://github.com/atrefzer/csharpcodeanalyst) |

### 4. Narzędzia z wersją trial lub płatne

| Narzędzie | CLI a graf | Poziom i wejście | Trial i cena | Werdykt | Źródło |
|---|---|---|---|---|---|
| **NDepend 2027.1** | Konsola: na stronie `ndepend-console` wynik w formacie dla maszyn mają przełączniki `/QualityGateCheck` i `/IssueCheck` (`/OutJson`, `/OutSarif`). Na tej stronie nie znaleziono przełącznika eksportu grafu, macierzy ani dowolnego CQLinq. Graf da się wyciągnąć programem na NDepend.API: `ExportQueryResult` do JSON, CSV, XML, HTML lub Excel | Typ, przestrzeń nazw, assembly; zbudowane assembly | 14 dni; według EULA „renewable once” (znalezione przez wyszukiwarkę, strony nie otwierano); cen nie odczytano | **Pasuje przez własny program** | [console](https://www.ndepend.com/docs/ndepend-console), [API](https://www.ndepend.com/docs/ndepend-api-quickstart), [CQLinq](https://www.ndepend.com/docs/cqlinq-features), [Linux](https://www.ndepend.com/docs/Getting-Started-With-NDepend-Linux-macOS) |
| SciTools Understand | `und create`, `und analyze`, `und export -dependencies [opcje] file\|class\|arch csv\|matrix\|cytoscape out db.und` | Plik, klasa, architektura; sam kod źródłowy | Od ok. 100 USD/mies., rozliczane rocznie; darmowe dla kwalifikujących się projektów open source; długości trialu nie podano | Pasuje lub pasuje częściowo | [export](https://docs.scitools.com/und/export.html), [pricing](https://scitools.com/pricing) |
| Lattix Architect | Narzędzia `ldc*` istnieją (tylko w edycji Enterprise); eksportu dla C# nie potwierdzono | Assembly, przestrzeń nazw, klasa (według producenta) | Trial 15 dni u resellera | Niejasne | [docs](https://docs.lattix.com/lattix/additionalTools/AdditionalTools.html) |
| Sonargraph | Niezweryfikowane | C# według wyników wyszukiwania | Trial na prośbę; Explorer darmowy, ale okrojony | Niezweryfikowane | [GitHub](https://github.com/sonargraph/sonar-sonargraph-integration) |
| ReSharper/Rider, VS Enterprise Code Maps, SonarQube Architecture | Diagramy tylko w GUI lub na serwerze; nie znaleziono eksportu z CLI | – | VS Enterprise; SonarQube od edycji Developer | Nie pasuje | [Code Maps](https://learn.microsoft.com/en-us/visualstudio/modeling/map-dependencies-across-your-solutions), [Sonar](https://docs.sonarsource.com/sonarqube-server/architecture-analysis) |

Szczegóły NDepend na tej maszynie:
- Według notatek z poprzedniej konfiguracji Smart App Control blokuje NDepend na Windows (`ndepend/README.md:7-9`). Działa przez `dotnet NDepend.Console.MultiOS.dll` w WSL.
- Raport MultiOS nie ma diagramów (`ndepend/README.md:9`). Potwierdza to strona producenta dla Linux/macOS: „the 4 diagrams are not yet generated”.
- Analiza używa assembly z `_output/net10.0`. Wejście `.sln` nie działało (`ndepend/README.md:37`).
- Analizy z 2026-11-22 nie widziały plików źródłowych. Przyczyną był `PathMap` w `src/Directory.Build.props:87`, przez który ścieżki w PDB były względne:
  - 0 sparsowanych plików;
  - „# Lines of Comments” = 0;
  - 2616 z 2619 problemów bez pliku i linii.

  Poprawka z 2026-11-28 to `-p:PathMap=` w `ndepend/ndepend.sh` (`build`). Po niej:
  - 2361 sparsowanych plików;
  - 1989 linii komentarzy;
  - 3399 z 3411 problemów z plikiem i linią.

  Na graf zależności typów i przestrzeni nazw to nie wpływa, bo NDepend buduje go z assembly.
- NDepend.API jest dostępne w trialu i na MultiOS, według strony API.
- Skrypty uruchomieniowe skopiowano 2026-11-28 z `Sonarr_OLD/ndepend/` do `ndepend/` (README, `Sonarr.ndproj`, `ndepend.sh`, `run-ndepend.ps1`; bez wyników z `NDependOut/`). `./ndepend/run-ndepend.ps1 help` dociera z nowej lokalizacji do NDepend w WSL. W bieżącym repozytorium `_output/net10.0` jest pusty, więc pierwsza analiza wymaga `-Build`.

### 5. Narzędzia tylko na poziomie projektów (nie odpowiadają na pytanie)

- **DependenSee** (MIT, ostatni push 2024-01-09): HTML, XML, JSON, Graphviz. Pokazuje tylko referencje między projektami i do pakietów NuGet ([GitHub](https://github.com/madushans/DependenSee)).
- **dotnet-depends**: drzewo projektów i pakietów w konsoli. Format wyjścia nieudokumentowany ([GitHub](https://github.com/bjorkstromm/depends)).
- **`dotnet list reference`** (w .NET 10 `dotnet reference list`): lista referencji jednego projektu.
- **MSBuild `-graph`**: tryb budowania, bez eksportu grafu.

Mogą się przydać do warstwy 28 plików `.csproj`. Krawędzi wewnątrz `Sonarr.Core.csproj` nie pokazują.

### 6. Narzędzia dla agentów (grafy kodu, MCP) z deklarowanym wsparciem C#

| Narzędzie | Co daje | CLI czy MCP | Werdykt |
|---|---|---|---|
| codebase-memory-mcp 0.12.1 (MIT) | Trwały graf kodu z tree-sitter i LSP. Krawędzie IMPORTS są udokumentowane dla plików infrastruktury; dla C# `using` nie są | Oba, np. `codebase-memory-mcp cli search_graph ...` | Pasuje częściowo; krawędzie dla C# niezweryfikowane ([GitHub](https://github.com/DeusData/codebase-memory-mcp)) |
| Serena 2.1.0 | Wyszukiwanie symboli i referencji przez Roslyn LSP; brak eksportu grafu | Głównie MCP | Pasuje częściowo ([GitHub](https://github.com/oraios/serena)) |
| CodeGraphContext 0.5.7 (MIT) | C# przez scip-dotnet (wymaga restore); typ krawędzi „imports” niezweryfikowany | Oba | Pasuje częściowo ([GitHub](https://github.com/CodeGraphContext/CodeGraphContext)) |
| code-graph-rag (MIT) | C# wspierany; `cgr start` jest interaktywne | Oba | Pasuje częściowo ([GitHub](https://github.com/vitali87/code-graph-rag)) |
| GitNexus | `gitnexus impact <Symbol> --direction upstream` | Oba | Pasuje częściowo; licencja PolyForm Noncommercial ([GitHub](https://github.com/abhigyanpatwari/GitNexus)) |
| Graphify | `graph.json` z krawędziami `imports`; wsparcia C# nie potwierdzono | CLI i MCP | Nieznane dla C# ([GitHub](https://github.com/safishamsi/graphify)) |

### 7. Odrzucone

| Narzędzie | Powód |
|---|---|
| Roslynator CLI | Brak polecenia, które zwraca zależności |
| Doxygen | Graf `#include` dotyczy C/C++, nie `using` |
| NsDepCop | Tylko reguły i diagnostyka, bez grafu |
| ArchUnitNET / NetArchTest | Biblioteki reguł w testach, bez eksportu grafu |
| Joern | Frontend C# o niepotwierdzonej dojrzałości; graf wywołań i AST, a nie importów |
| emerge, multilang-depends, dep-tree | Brak C# na listach języków |
| ArchGuard | Wynik trafia do backendu, bez lokalnego grafu |
| mcdg | Diagram klas, nie graf zależności |

NsDepCop może się przydać później do egzekwowania reguł między przestrzeniami nazw, gdy graf już pokaże, które zależności są niepożądane.

## Odwołania do kodu

- `global.json:3`: SDK przypięty do 10.0.404.
- `src/NzbDrone.Core/Sonarr.Core.csproj:3`: `net10.0`.
- `src/Directory.Build.props:45-50`: `obj` w `_temp/obj/`, wynik projektów Sonarr w `_output/`.
- `src/Sonarr.Api.V5/Sonarr.Api.V5.csproj:5`: `ImplicitUsings`, jedyne wystąpienie w `src/Directory.Build.props` i `src/*/*.csproj`.
- `context/changes/csharp-import-graph-tool/smoke-test/usinggraph.cs:1-3`: dyrektywy `#:package` i `#:property` potrzebne na tej maszynie.
- `context/changes/csharp-import-graph-tool/smoke-test/usinggraph.cs:29-37`: definicja krawędzi wychodzących i przychodzących.
- `context/changes/csharp-import-graph-tool/smoke-test/output-NzbDrone.Core.Download.json`: wynik dla `NzbDrone.Core.Download`.
- `ndepend/README.md:7-9,37`: ograniczenia NDepend na tej maszynie.

## Wnioski architektoniczne

- W sprawdzonym folderze `src/NzbDrone.Core/Download` foldery prawie pokrywają się z przestrzeniami nazw. Wyniki dla pierwszej deklaracji `namespace` w pliku, po usunięciu BOM:
  - 43 pliki deklarują `NzbDrone.Core.Download`;
  - 215 plików deklaruje jego podprzestrzenie, np. `...Clients.Nzbget`;
  - 1 plik deklaruje `NzbDrone.Core.Indexers.Tribler`.

  Zawężenie przez prefiks przestrzeni nazw i zawężenie przez folder dają tu zbiory różniące się o 1 plik. Narzędzie, które pozwala na oba (skrypt, `csdg` z globem), pokaże taki wyjątek.
- Dla agenta najwygodniejszy jest wynik JSON z dwiema listami, wychodzącą i przychodzącą, z liczbami. Agent czyta skondensowany wynik zamiast plików, zgodnie z zasadą z `CLAUDE.md`. Daje to skrypt z sekcji 2 i, według dokumentacji, `csdg json` oraz `type-dep` z `--format json`.
- Narzędzia, które czytają zbudowane assembly (NDepend, TypeDependencies, CSharpCodeAnalyst) albo ładują MSBuild (csdg, CodeGraph), zależą od buildu z `_output/` i `_temp/obj/`. Skrypt składniowy działa bez buildu.

## Kontekst historyczny (z wcześniejszych zmian)

Nie dotyczy. Przed tym badaniem nie było katalogów `context/changes/` ani `context/archive/`. Jedyny wcześniejszy ślad to konfiguracja NDepend z 2026-11-22, przeniesiona z `Sonarr_OLD/ndepend/` do `ndepend/` (licencja ewaluacyjna na 14 dni).

## Powiązane badania

Nie dotyczy. To pierwsze badanie w `context/changes/`. Artefakty w `context/map/WideScan/Terytorium/` opisują historię git, nie strukturę importów.

## Otwarte pytania

- Czy `csdg` działa na `src/Sonarr.sln`? Narzędzie jest zbudowane na `net8.0` (README:26; runtime 8.0.23 jest zainstalowany) i lokalizuje MSBuild przez `MSBuildLocator.RegisterDefaults()` (README:104), a Sonarr przypina SDK 10.0.404. Niezweryfikowane: zgodność z SDK 10, format ścieżki węzła w `--node-filter`, czas na 28 projektach. Do tego dochodzi pytanie, czy podkładka (shim) globalnego narzędzia przejdzie przez Smart App Control. Obejście: narzędzie lokalne przez manifest albo WSL (to wniosek).
- Wersja semantyczna skryptu (typ → typ przez `MSBuildWorkspace`) nie była testowana. Nieznane: czas i to, czy wymaga buildu z WSL, czy z Windows.
- Szczegóły NDepend.API nie są potwierdzone na MultiOS: sygnatura `ExportQueryResult` i to, czy licencja trial obejmuje uruchamianie własnego programu. Licencja wygasa ok. 2026-12-06.
- SciTools Understand: długość trialu i jakość analizy C# są nieznane.
- Zachowanie Smart App Control wobec natywnych plików binarnych (ast-grep, ekstraktory CodeQL, Understand) jest nieznane.
