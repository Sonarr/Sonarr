# Granice warstw frontendu

Data: 2026-11-29. Lekcja m4l2-2, krok „granice warstw”. Zakres: `frontend/src`. Wyniki są zinterpretowane w kontekście
aktywności z [`artifact-1-territory.md`](../../../artifact-1-territory.md). Config bazowy dependency-cruisera jest opisany
w [`dependency-cruiser.md`](dependency-cruiser.md), a cykle w [`cykle-w-aktywnych-obszarach.md`](cykle-w-aktywnych-obszarach.md).

Źródła:
- **warstwy:** macierz importów folderów najwyższego poziomu (`Scripts/Structure/Frontend/layers-matrix.cjs` na `npx depcruise frontend/src -T json`).
  Projekt nie dokumentuje swoich warstw, więc model niżej to wniosek z importów;
- **granice:** reguły dependency-cruisera 18.9.0 w `Scripts/Structure/Frontend/layers.dependency-cruiser.cjs`. Używają definicji
  z `Scripts/Structure/Frontend/layerslib.cjs` i `options` z `.dependency-cruiser.cjs`, ale zastępują jego reguły.
  - Składnię sprawdziłem w dokumentacji 18.9.0 przez Context7: grupy `$1`/`$2` z `from.path` w `to.path`/`pathNot`,
    zasady `extends`.
  - `extends` nie jest użyty, bo wciągnąłby reguły bazowe.
  - Przebieg: 994 moduły, 6641 zależności, 509 trafień (156 warn, 353 info);
- **aktywność:** `all_file_commits` z `Scripts/Terytorium/hotspots.py --since 2025-11-28`, czyli te same filtry co rankingi mapy
  terytorium. [N] przy pliku to commity w oknie, „razem” to wspólne commity źródła i celu;
- **odróżnione od złamań granic:**
  - importy samych typów (`type-only`, `pre-compilation-only`; Oxc je usuwa, co potwierdza analiza cykli);
  - importy z katalogów builda;
  - importy rejestrów i konfiguracji zapisanej jako kod.

## Jak powtórzyć

```powershell
npx depcruise frontend/src -T json -f <tmp>/cruise.json
node context/map/Scripts/Structure/Frontend/layers-matrix.cjs <tmp>/cruise.json
npx depcruise frontend/src --config context/map/Scripts/Structure/Frontend/layers.dependency-cruiser.cjs -T json -f <tmp>/layers.json
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out <tmp>/hotspots.json
node context/map/Scripts/Structure/Frontend/layers-report.cjs <tmp>/layers.json <tmp>/hotspots.json
```

## Warstwy widoczne w importach (od dołu)

| Warstwa | Foldery | Dowód |
|---|---|---|
| **Baza** | `typings`, `Utilities`, `Helpers/Props`, `Styles` | `Utilities` importuje 26 folderów, sama ma 4 importy runtime na zewnątrz. `typings` ma 0 importów runtime. |
| **Infrastruktura** | `Helpers/Hooks` (`useApiQuery`, `useApiMutation`, stores), stan w `App` (`appStore`, `queryClient`, `Select/`) | `Helpers` importuje 25 folderów. To brama do API po migracji na react-query. |
| **Domena** | małe moduły danych bez UI: `Quality`, `Language`, `Tags`, `Filters`, `Commands`, `Path`, `DownloadClient`… | W praktyce należą tu też hooki danych w funkcjach: `Series/useSeries.ts` (importowany z 10 funkcji), `Settings/UI/useUiSettings.ts` (7). |
| **UI kit** | `Components` bez szkieletu | 1796 importów runtime do środka. |
| **Funkcje (ekrany)** | `Series`, `Episode`, `Settings`, `Activity`, `Calendar`, `Wanted`… | Importują dużo, a same są importowane mało. |
| **Szkielet** | `index.ts`, `bootstrap.tsx`, `App/App*.tsx`, `AppRoutes`, `Components/Page/{Page,Header,Sidebar}` | Jedyne miejsce, które może składać wszystko. |

## Najważniejsze obserwacje

1. **Dolne warstwy trzymają granice prawie idealnie.**
   - UI kit importuje 0 ekranów i 0 plików szkieletu.
   - Moduły domeny importują 0 plików UI.
   - Baza ma 1 import runtime w górę (`Utilities/selectSettings.ts → Helpers/Hooks/useApiMutation.ts`).

   Folder `Components` jest więc naprawdę wspólny, a to on dostaje najwięcej importów.
2. **Słabą granicą jest funkcja ↔ funkcja: 134 importy runtime komponentów UI innej funkcji.**
   - 94 trafiają do plików w korzeniu funkcji, np. `Episode/EpisodeQuality.tsx` czy `Series/SeriesTitleLink.tsx`.
     To nienazwana, ale spójna warstwa „komponentów domenowych”.
   - 40 sięga do wnętrza ekranu innej funkcji.
   - Wśród 55 krawędzi głębokich lub wychodzących z aktywnych obszarów 33 nigdy nie zmieniły się razem z celem
     w oknie. To są importy, które mogą zaskoczyć.
3. **Najsilniejszy ukryty węzeł to `Activity/Queue/Details/QueueDetailsProvider.tsx`.** Ten provider siedzi we wnętrzu
   ekranu kolejki. Importuje go 15 plików z 4 funkcji, w tym `Series/Index/SeriesIndex.tsx` (12 commitów) i 3 pliki
   `Series/Details`. Z żadnym z nich nie zmienił się w tym samym commicie.
4. **Kod szkieletu leży w folderach niższych warstw.**
   - `Helpers/Hooks/useAppPage.ts` (13 commitów) importuje 11 hooków danych z `Series`, `Settings`, `System`, `Tags`
     i innych.
   - `Components/SignalRListener.tsx` (13 commitów) importuje `Activity/Queue/queueRefresh.ts`.

   Oba pliki są używane tylko przez `Components/Page/Page.tsx`.
5. **Stara ścieżka API przetrwała w globalnym store.** `App/appStore.ts:5` ma
   `import fetchJson from 'Utilities/requestAction'`. Nazwa wygląda jak nowe `Utilities/Fetch/fetchJson`, a to legacy
   `requestAction` oparte na `createAjaxRequest` (jQuery). Tę samą ścieżkę mają `Components/Form/useCaptcha.ts`,
   `OAuth/useOAuth.ts` i `Diag/ConsoleApi.js`.

## Tabela

| Sprawdzana granica | Wynik | Dowód z dependency-cruiser | Dlaczego to ważne przy zmianie | Związek z `artifact-1-territory.md` | Co sprawdzić dalej |
|---|---|---|---|---|---|
| Baza (`Utilities`, `typings`, `Helpers/Props`) nie zależy w runtime od wyższych warstw | **Prawie czysto: 1 import runtime** | `baza-w-gore`: 1, `selectSettings.ts → useApiMutation.ts` (`getValidationFailures`). Ta sama para tworzy cykl typów z analizy cykli. | Bazę można zmieniać i testować bez reszty aplikacji. Jedyny wyjątek wiąże helper ustawień z warstwą API. | Pliki bazy prawie się nie zmieniają (`Helpers/Props/index.js` 0 commitów, `translate.ts` 2), więc są stabilnym fundamentem. | Przenieść `getValidationFailures` do `Utilities/Fetch` albo osobnego pliku i usunąć jedyny wyjątek. |
| Infrastruktura (`Helpers/Hooks`, stan `App`) nie zależy od danych domeny i funkcji ani od UI | **Złamana w 2 plikach** | `infra-do-domeny-i-funkcji`: 12, w tym 11 z `useAppPage.ts` (`useSeries`, `useQualityProfiles`, `useUiSettings`, `useSystemStatus`, `useTags`…) i `useTheme.ts → Settings/UI/useUiSettings.ts`. `infra-do-UI`: 1, `useModalCloseGuard.ts → Components/Modal/ModalContext.ts`. | `useAppPage` to bramka startu aplikacji, ukryta w folderze „ogólnych hooków”. Zmiana sygnatury któregokolwiek z 11 hooków może zablokować ładowanie każdej strony, a w commitach razem z nim zmienia się tylko 0–2 razy. | Mapa daje `Helpers/Hooks` etykietę „wygasające”, a `useAppPage.ts` ma jednak 13 commitów. | Przenieść `useAppPage` do szkieletu (`Components/Page/` albo `App/`), bo używa go tylko `Page.tsx`. Potem `infra-do-domeny-i-funkcji` spadnie do 1. |
| Moduły domeny (`Quality`, `Language`, `Commands`, `Tags`…) nie zależą od UI | **Czysto; 2 zależności od danych `Settings`** | `domena-do-UI`: 0. `domena-do-danych-funkcji` (info): 2, `Language/useLanguages.ts → Settings/MetadataSource/useMetadataSourceSettings.ts` i `DownloadClient/useDownloadClientHostOptions.ts → Settings/DownloadClients/…/useDownloadClients.ts`. | Przewidywalne: dane zależą od danych. Widać przy tym, że hooki `Settings/*/use*.ts` są de facto warstwą domeny, a nie częścią ekranu ustawień. | Zgadza się z notą mapy: „typy przeniesiono do hooków `Settings/*/use*.ts`”. | Czy ustalić, że `Settings/**/use*.ts` to publiczne API danych? Na przykład osobna reguła, która pozwala importować tylko te pliki. |
| UI kit (`Components` bez szkieletu) nie zależy od ekranów ani szkieletu | **Czysto** | `kit-do-UI-funkcji`: 0, `kit-do-szkieletu`: 0. | Wspólne komponenty można zmieniać bez obawy, że pociągną konkretny ekran. Najważniejsza granica w repo jest dotrzymana. | `Components (luzem)` (40 commitów) i `Components/Form` (47) są aktywne, ale nie łamią tej granicy. | Dodać tę regułę na stałe do `.dependency-cruiser.cjs` (severity `error`), żeby tak zostało. |
| UI kit pobiera dane funkcji (komponenty „smart”) | **14 importów, z tego 7 z `Components/Form`** | `kit-do-danych-funkcji` (info): `Components/Form/Select/{QualityProfile,DownloadClient,Indexer,IndexerFlags,ProviderOption}SelectInput.tsx → Settings/**/use*.ts`, `RootFolderSelectInput → RootFolder/useRootFolders.ts`, `Filter/Builder/* → Settings`, `Series`, `RelativeDateCell → useUiSettings`. | To świadomy projekt: domenowe selecty w kicie. Ale `FormInput` (rejestr `componentMap`, 63 importerów) ładuje je wszystkie, więc każdy formularz w runtime zależy od API `Settings`. | Wyjaśnia ryzyko z mapy: `Components/Form` ma „30% zmian przekrojowych”, „zmiana interfejsu rozchodzi się po wielu ekranach”. Pary kit ↔ hook zmieniły się razem najwyżej w 1 commicie. | Czy domenowe selecty mają zostać w `Components/Form/Select`, czy przejść do funkcji? Wtedy rejestr wstrzykiwałby komponent. |
| Funkcja → komponent UI w **korzeniu** innej funkcji | **94 importy: przewidywalny wzorzec** | `funkcja-do-UI-innej-funkcji`: z 134 krawędzi 94 trafia do plików w korzeniu funkcji, np. `Episode/EpisodeFormats`, `EpisodeLanguages`, `EpisodeQuality` (po 9 importów z 5 funkcji), `Series/SeriesTitleLink` (7), `EpisodeFile/EpisodeFileProvider` (8). | Komponenty w korzeniu działają jak publiczne API funkcji. To zrozumiałe, ale nigdzie niezapisane. Zmiana `EpisodeQuality` dotyka 5 funkcji. | `Series/Details` (41 commitów) to najbardziej zależny z aktywnych obszarów: 18 z 146 importów runtime to UI innych funkcji, a `EpisodeRow.tsx` importuje 9 takich komponentów. `Series/Index` (48 commitów) ma 3 takie importy na 364. | Przenieść komponenty domenowe do jawnej warstwy albo dopuścić tylko korzeń w regule `pathNot`. |
| Funkcja → **wnętrze** ekranu innej funkcji | **40 importów: tu są niespodzianki** | Ta sama reguła, cele głębiej niż w korzeniu:<br>- `Activity/Queue/Details/QueueDetailsProvider.tsx` ← 15 (Calendar, Episode, Series, Wanted);<br>- `Activity/Queue/ProtocolLabel.tsx` ← `Settings/Indexers`, `Settings/DownloadClients`, `InteractiveSearch`;<br>- `Settings/Profiles/Quality/QualityProfileName.tsx` ← `Series/Details/SeriesDetails.tsx`, `Episode/Summary`;<br>- `Settings/UI/UISettings.tsx` ← `Calendar/Options` (listy `firstDayOfWeekOptions`…);<br>- `Settings/General/SecuritySettings.tsx` ← `FirstRun` (`authenticationMethodOptions`). | Refaktor wnętrza jednego ekranu (kolejka, ustawienia UI, profile jakości) psuje inne ekrany. W 33 z 55 sprawdzonych krawędzi źródło i cel ani razu nie zmieniły się razem. Listy opcji w plikach ekranów to konfiguracja jako kod, która leży w złym miejscu. | Spina dwa aktywne obszary: `Series/Details` (41) z `Settings/Profiles` (39), przez `QualityProfileName`. `SeriesDetails.tsx` ma 22 commity i 0 wspólnych z celem. `Series/Index` (48) zależy od wnętrza `Activity/Queue`. | Przenieść `QueueDetailsProvider` do warstwy danych kolejki (np. `Activity/Queue/useQueueDetails.ts`), a listy opcji do plików `*Options.ts`. |
| Funkcja → dane innej funkcji (hook, model, store) | **112 importów: oczekiwane** | `funkcja-do-danych-innej-funkcji` (info): `Settings/UI/useUiSettings.ts` ← 23 (7 funkcji), `Series/useSeries.ts` ← 21 (10 funkcji), `Episode/useEpisode.ts` ← 10. | Tak powinna wyglądać współpraca funkcji: przez hooki react-query. Hooki są jednak wąskimi gardłami: zmiana `useSeries` (16 commitów) dotyka 10 funkcji. | Mapa wskazuje `Series/useSeries.ts` i `seriesOptionsStore.ts` jako wzorzec danych po migracji; sprzężenie `Series` + `Series/Index` to 9 wspólnych commitów (38%). | `npx depcruise frontend/src -T text --reaches "^frontend/src/Series/useSeries[.]ts$"`. |
| Szkielet składa funkcje; funkcje nie sięgają do szkieletu | **Szkielet: 15 importów funkcji (zgodnie z projektem); odwrotnie: 2** | Szkielet → funkcje (sekcja 7 raportu, bez `AppRoutes`): 12 z `Components/Page` (np. `PageSidebar.tsx → Activity/Queue/Status/QueueStatus.tsx`, `System/Status/Health/HealthStatus.tsx`; `PageHeaderToolsMenu.tsx → InteractiveImportModal`, `ParseModal`) i 3 z `App`. `funkcja-do-szkieletu`: 2, `QueueStatus.tsx` i `HealthStatus.tsx → Components/Page/Sidebar/PageSidebarStatus.tsx`. | Odwrotny import to mała pętla projektowa: sidebar wstawia badge funkcji, a badge importuje komponent sidebara. Pliki zmieniają się jednak razem (1/1), więc nie zaskakują. | `Components/Page` (nr 1, 50 commitów) nie łamie żadnej granicy. Sprzężenie `App` + `Components/Page` (69%) ma pokrycie w importach: to jeden moduł szkieletu. | Przenieść `PageSidebarStatus` do kitu, bo to zwykły badge. |
| Dostęp do API tylko przez `Helpers/Hooks/useApi*` (react-query) | **5 importów starej ścieżki ajax, 1 fetch z komponentu** | `stara-sciezka-ajax`: `App/appStore.ts` (`import fetchJson from 'Utilities/requestAction'`), `Components/Form/useCaptcha.ts`, `OAuth/useOAuth.ts` ×2, `Diag/ConsoleApi.js`. `fetch-z-komponentu`: `Components/Link/SpinnerErrorButton.tsx → fetchJson` (klasa `ApiError`). | Dwie ścieżki do API oznaczają dwa sposoby obsługi błędów i autoryzacji. Nazwa importu w `appStore` sugeruje nowy `fetchJson`, a to jQuery-ajax. Zmiana w `Utilities/Fetch` nie obejmie tego miejsca. | Migracja Redux → react-query (18% → 9% commitów), „Redux ✝”. `requestAction.js` i `createAjaxRequest.js` mają 0 commitów w oknie. | Czy `useCaptcha`/`useOAuth` można przepisać na `useApiMutation`? Sprawdzić, czy po tym `jquery` (2 importy) zniknie z bundla. |
| *Osobno:* importy samych typów | **127 importów typów przez granice, bez wpływu na runtime** | `baza-w-gore~typy` 49 (`typings → App/ModelBase.ts` 8, `Utilities → Series/Series.ts` 6, `→ Commands/Command.ts` 5), `funkcja-do-danych-innej-funkcji~typy` 60, `kit-do-danych-funkcji~typy` 9 (8 z `SignalRListener.tsx`), `infra~typy` 5, pozostałe 4. | Nie łamią warstw w działającej aplikacji. Pokazują jednak, że modele (`Series.ts`, `Command.ts`) leżą w funkcjach i domenie, a używa ich baza. | — | Przenieść modele używane przez bazę do `typings`. |
| *Osobno:* importy z katalogów builda | **98 krawędzi, 0 problemów** | `do-katalogow-builda` (info): 20 paczek npm rozwiązanych do swoich wejść w `dist/` lub `build/`, głównie `.d.ts` (`@tanstack/react-query` 44, `react-router` 7). W kodzie 0 specyfikatorów z `dist/`, `build/` czy `_output/`. | To rozwiązywanie `package.json` paczek, a nie import zbudowanego kodu projektu. | — | Nic. |
| *Osobno:* rejestry i konfiguracja jako kod | **Duża liczba importów wynika z projektu** | Reguły `~rejestr`: 0 przekroczeń granic. Fan-in:<br>- `Utilities/String/translate.ts` 387 plików z 22 folderów;<br>- `Helpers/Props/index.js` 341 z 18;<br>- `Components/Form/FormInput.tsx` (`componentMap`) 63;<br>- `Commands/CommandNames.ts` 30.<br>Fan-out:<br>- `App/AppRoutes.tsx` (tabela routingu) do 9 folderów;<br>- `Components/Page/Sidebar/PageSidebar.tsx` (tabela nawigacji) do 7.<br>Listy feature flag: w `frontend/src` brak. | Te pliki nie łamią warstw, bo leżą tam, gdzie powinny. Ich zmiana ma jednak szeroki zasięg z definicji. | `translate.ts` to kodowa strona `en.json`, węzła dla 49% obszarów. `PageSidebar.tsx` ma 12 commitów: każda nowa strona dopisuje się tu i w `AppRoutes.tsx` (7). | Wyłączyć te pliki z metryk niestabilności (reguła `SDP`), bo zawyżają fan-in i fan-out. |

## Niewiadome i ograniczenia

- **Model warstw to wniosek z importów i nazw folderów, a nie z dokumentacji projektu.**
- **Podział „dane” / „UI” w funkcjach opiera się na rozszerzeniu pliku** (`.ts`/`.js` i `use*.tsx` to dane).
  `QueueDetailsProvider.tsx` i `EpisodeFileProvider.tsx` to w praktyce providery danych zapisane jako `.tsx`. Liczą się
  jako UI, a w rzeczywistości to ukryta warstwa danych.
- **„Nigdy razem w oknie” nie znaczy, że zależność jest błędna.** Znaczy, że zmiany jednej strony dotąd nie wymagały
  drugiej. Ryzyko zaskoczenia to wniosek, a nie pomiar.
- **Reguły nie trafiły do `.dependency-cruiser.cjs`.** Config bazowy i jego wynik (348 naruszeń) są bez zmian.
  Kandydatki na stałe reguły to `kit-do-UI-funkcji` i `kit-do-szkieletu` (dziś 0 trafień), jako `error`.
