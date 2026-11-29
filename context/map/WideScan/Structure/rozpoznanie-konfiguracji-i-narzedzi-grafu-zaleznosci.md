# Rozpoznanie: menedżery pakietów, skrypty, aliasy ścieżek i narzędzia do grafu zależności

Data: 2026-11-28. Kontekst: przygotowanie do pracy nad strukturą projektu (lekcja m4l2-2).

**Wniosek:** frontend nie ma żadnego narzędzia do grafu zależności. Backend ma tylko lokalne narzędzia
(NDepend, skrypt Roslyn), które nie są jeszcze w commicie. Upstream Sonarr nie ma ani narzędzia do grafu,
ani reguł, które pilnowałyby struktury.

## Menedżery pakietów

Repo ma dwa osobne stacki, a nie monorepo.

| | Frontend (JS/TS) | Backend (C#) |
|---|---|---|
| Menedżer | **Yarn 1.22.22 classic** (`packageManager` i `volta` w `package.json`), Node 24.19.0, `.yarnrc` z `save-exact true` | **NuGet** z jednym źródłem, nuget.org (`src/NuGet.Config`). Nie ma `Directory.Packages.props` ani `dotnet-tools.json` |
| Wersja | TypeScript 5.9.3, Vite 8, React 18 | .NET SDK **10.0.404** (`global.json`), 27 projektów `net10.0` i 1 `net10.0-windows` |
| Rozmiar | 928 plików `.ts/.tsx` i 16 `.js` | `src/Sonarr.sln`: 28 `.csproj`, w tym 15 projektów produkcyjnych |
| Stan | **`node_modules` nie jest zainstalowane**, trzeba najpierw uruchomić `yarn install` | Konfiguracja wspólna dla wszystkich projektów: `src/Directory.Build.props` (warningi traktowane jak błędy, StyleCop, wyjście do `_output/`, `_tests/`, `_temp/`) |

## Skrypty

- **`package.json`**: `build`, `start` i `watch` (Vite), `typecheck` (generuje typy CSS modules przez `tcm`, potem `tsc`),
  `lint`, `lint-fix`, `stylelint`.
- **`scripts/test.sh`** uruchamia `dotnet test` na DLL-kach z `_tests/` z filtrem według platformy i typu testu.
- **`scripts/docs.sh`** generuje `openapi.json` dla API v3 i v5 przez Swashbuckle CLI.
- **`.vscode/tasks.json`** ma trzy zadania: `build dotnet`, `publish`, `watch`.
- Lokalne, nie z upstreamu: `local-build/build.ps1` (obejście Smart App Control),
  `ndepend/run-ndepend.ps1` oraz `context/map/Scripts/Terytorium/*` (analizy historii gita).

## Konfiguracja obszaru roboczego

- **Yarn workspaces nie ma.** Jest jeden `package.json` w katalogu głównym, a frontend leży w `frontend/`
  bez własnego manifestu.
- `.devcontainer/Sonarr.code-workspace` to tylko workspace VS Code z dwoma folderami (root i `frontend`),
  żeby frontend miał osobne ustawienia edytora.
- Root `tsconfig.json` zawiera tylko `extends` do `frontend/tsconfig.json`.

## Aliasy ścieżek (ważne dla grafu)

- `frontend/tsconfig.json:6` ustawia `baseUrl: "src"` i `paths: { "*": ["*"] }`. Każdy katalog najwyższego
  poziomu w `frontend/src` da się więc importować „gołą” nazwą, np. `import … from 'Components/Link/Link'`.
- `vite.config.ts` buduje aliasy dynamicznie (`srcAliases` z `readdirSync(src)`), więc nowy katalog od razu
  staje się aliasem. Teraz jest ich **35**:
  `Activity AddSeries App Calendar Commands Components Content Diag DownloadClient Episode EpisodeFile Filters
  FirstRun Helpers InteractiveImport InteractiveSearch Internationalization Language OAuth Organize Parse Path
  Quality RootFolder Season Series Settings Shared Statistics Styles System Tags Utilities Wanted typings`.
- ESLint używa tej samej listy (`dirs`) tylko do sortowania importów.
- Skala: około **4900 importów przez alias** (najwięcej `Components` 2113, `Utilities` 671, `Helpers` 623,
  `typings` 251) i **1207 importów względnych**.
- Konsekwencja: narzędzie do grafu, które nie przeczyta `frontend/tsconfig.json`, uzna `Components/...`
  za paczki npm i zgubi większość krawędzi.
- Niektóre aliasy mają generyczne nazwy (`Path`, `Language`, `Shared`), więc po skonfigurowaniu trzeba
  sprawdzić, czy dobrze się rozwiązują.

## Czy jest narzędzie do grafu zależności?

| Obszar | Upstream | Lokalnie (staged, bez commita) |
|---|---|---|
| Frontend | **Nie ma.** Nie ma dependency-cruiser, madge, skott, knip ani pliku `.dependency-cruiser.*`. `eslint-plugin-import` jest zainstalowany, ale włączona jest tylko reguła `import/newline-after-import` (`frontend/.eslintrc.cjs:293`). Nie ma `no-cycle` ani reguł granic warstw | Brak |
| Backend | **Nie ma.** Nie ma NsDepCop, NetArchTest ani ArchUnitNET | **NDepend**: trial do ok. 2026-12-06, działa tylko w WSL, konsola nie eksportuje grafu (`ndepend/README.md`). **`usinggraph.cs`** (Roslyn, `context/changes/csharp-import-graph-tool/smoke-test/`): graf plik → przestrzeń nazw z dyrektyw `using`, 3013 plików w 1,9 s, zmiana `csharp-import-graph-tool` ma status `preparing` |

### Graf na poziomie projektów (z `ProjectReference`)

```
Common ← Core ← SignalR ← Http ← Api.V3 / Api.V5 ← Host ← Sonarr / Console
Mono, Windows, Update → tylko Common
```

Warstwy są czyste i bez cykli, ale **niewiele mówią o strukturze**. `Sonarr.Core` to jeden projekt z
**1714 plikami `.cs` w 51 folderach**. Wszystkie strefy ryzyka z `context/map/artifact-1-territory.md`
(Download/TrackedDownloads, Parser, MediaFiles) leżą w jego środku. Problem struktury backendu trzeba więc
badać na poziomie przestrzeni nazw wewnątrz Core, a nie na poziomie projektów.

Uwaga na nazwy: folder `NzbDrone.Core` zawiera projekt `Sonarr.Core.csproj`, którego RootNamespace to
`NzbDrone.Core`. Narzędzie musi mapować te trzy nazwy.

## Co z tego wynika dla lekcji m4l2-2

- Prompt `.claude/prompts/m4l2-2-structure-dependency-cruiser.md` zakłada dependency-cruiser i ma ścieżki
  z innego projektu (`webapp`, `channels/src/...`). Trzeba go przepisać na Sonarr.
- **dependency-cruiser zadziała tylko dla frontendu.** Musi dostać `frontend/tsconfig.json`, inaczej aliasy
  się nie rozwiążą, i potrzebuje zainstalowanych `node_modules`.
- Dla backendu odpowiednikiem będzie skrypt Roslyn albo NDepend, rozszerzony z `using` do grafu
  przestrzeń nazw → przestrzeń nazw w `NzbDrone.Core`.

## Proponowany następny krok

Zacząć od frontendu:

1. `yarn install`.
2. Dodać dependency-cruiser jako devDependency z konfiguracją opartą o `frontend/tsconfig.json`.
3. Pierwszy przebieg na cykle w najaktywniejszych obszarach z `context/map/artifact-1-territory.md`.
