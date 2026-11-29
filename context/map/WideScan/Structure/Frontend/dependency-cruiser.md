# dependency-cruiser: konfiguracja dla frontendu

Data: 2026-11-28. Lekcja m4l2-2, krok „Konfiguracja narzędzia”. Zakres: tylko `frontend/src`. Backend (C#) nie jest
obsługiwany przez dependency-cruiser, patrz
[`rozpoznanie-konfiguracji-i-narzedzi-grafu-zaleznosci.md`](../rozpoznanie-konfiguracji-i-narzedzi-grafu-zaleznosci.md).

## Instalacja

- `dependency-cruiser@18.9.0` jako devDependency w root (`package.json`, `yarn.lock`). Config jest w `.dependency-cruiser.cjs`.
- Skrypt: `corepack yarn depcruise` = `depcruise frontend/src --config .dependency-cruiser.cjs` (walidacja reguł).
- Gołego `yarn` nie ma w PATH, więc działa przez `corepack yarn`. `npx depcruise ...` też działa.
- **Kod wyjścia = liczba błędów** (teraz 6). Niezerowy kod to wynik walidacji, a nie awaria narzędzia.
- Config jest wczytywany automatycznie, bo dependency-cruiser od wersji 13 sam szuka `.dependency-cruiser.cjs`.
  `--config` w skrypcie jest więc nadmiarowy, ale nieszkodliwy. Komendy poniżej go pomijają.
- Źródło: `doc/cli.md` z repo dependency-cruiser, przeczytany w całości. Tryb `--init oneshot` (bez pytań) nie jest
  w nim opisany, ale działa w 18.9.0.

## Dlaczego config wygląda tak, a nie inaczej

Bazą jest `depcruise --init oneshot`. Zmiany (każda ma komentarz `Sonarr:` w pliku):

| Opcja | Wartość | Powód |
|---|---|---|
| `tsConfig.fileName` | `frontend/tsconfig.json` | `baseUrl: "src"` + `paths: {"*": ["*"]}`: 4751 importów przez aliasy (`Components/...`). Vite buduje te same aliasy, więc config bundlera nie jest potrzebny |
| `enhancedResolveOptions.extensions` | `.ts .tsx .js .jsx .d.ts` | **Pułapka init:** wygenerował `extensions: []`. Pusta lista wyłącza rozszerzenia, a wtedy każdy import bez rozszerzenia (6641/6641) jest nierozwiązany |
| `tsPreCompilationDeps` | `'specify'` | Sonarr prawie nie pisze `import type` (9 krawędzi). Typy importuje zwykłym `import`, który TS usuwa przy kompilacji (873 krawędzie). Dopiero `'specify'` oznacza je typem `pre-compilation-only` |
| reguły cykli | `no-circular-at-runtime` (warn) + `no-circular-type-only` (info) | Zamiast `no-circular`. Pierwsza łapie cykle, w których **każda** krawędź istnieje w runtime. Druga łapie cykle, w których **choć jedna** krawędź to `type-only` lub `pre-compilation-only`. Zbiory są rozłączne (sprawdzone) |
| reguła `SDP` (dodana 2026-11-29) | `to: { moreUnstable: true }`, severity `info` | Zasada stabilnych zależności (R.C. Martin) z `doc/rules-reference.md`. Mierzy dług, a niczego nie blokuje: przy `info` kod wyjścia dalej liczy tylko błędy. Analiza wyniku jest w `dependency-cruiser-pomysly-eksploracji.md` |
| `exclude.path` | `\.css$`, `\.css\.d\.ts$` | ~390 importów CSS modules to liście bez struktury. `*.css.d.ts` generuje `yarn types:css` |
| `not-to-dev-dep.from.path` | `^frontend/src/` | init celował w nieistniejący `src/` |
| `cache` | `strategy: 'content'` | `node_modules/.cache/dependency-cruiser`: 4,1 s na zimno, 1,0 s z cache. Domyślna strategia `metadata` pyta gita, a według `cli.md` uruchomiona ze skryptu `package.json` wolniej sprawdza świeżość cache. `content` patrzy na zawartość plików i nie ma tej kary |
| `reporterOptions.archi.collapsePattern` | `^frontend/src/[^/]+/[^/]+` | Dwa poziomy (np. `Series/Index`), czyli ta sama jednostka „obszaru” co w `artifact-1-territory.md` |

## Weryfikacja (wynik bazowy)

- **994 moduły** (943 własne = dokładnie tyle, ile plików `.ts/.tsx/.js` w `frontend/src`, plus 51 węzłów npm) i
  **6641 zależności**.
- Rozwiązywanie importów:
  - **0** nierozwiązanych;
  - 4751 przez aliasy, każdy rozwiązany do `frontend/src/<alias>/`;
  - 869 względnych;
  - 1021 do npm.
- Aliasy o ogólnych nazwach są poprawne: `Path` 4 i `Language` 50 trafiają do `frontend/src`, a `Shared` nie ma importów.
  Żaden import paczki npm pisanej małymi literami nie koliduje z aliasem. Na Windows wielkość liter się nie liczy, a mimo to `path` nie zmieni się w `Path`.
- Naruszenia (348): 6 błędów, 7 ostrzeżeń, 335 info. Przed dodaniem reguły `SDP` (2026-11-29) było ich 66
  (53 info). To fakty o kodzie, nie artefakty configu:
  - `no-circular-at-runtime` (1): cykl przez `Components/FileBrowser/FileBrowserModal.tsx`. Ta liczba zaniża
    problem: splot runtime ma 9 plików i 11 krawędzi, a reguła zgłasza 1 z nich (patrz
    `cykle-w-aktywnych-obszarach.md`);
  - `no-circular-type-only` (53): cykle widoczne tylko na poziomie typów;
  - `no-orphans` (6), nigdzie nieimportowane (sprawdzone grepem, także w HTML):
    - `Utilities/String/naturalExpansion.ts`
    - `Utilities/State/serverSideCollectionHandlers.js`
    - `Utilities/State/pages.js`
    - `Utilities/getUniqueElementId.ts`
    - `Shared/piwikCheck.js`
    - `Series/useSeasonMonitoredUpdater.ts`
  - `no-non-package-json` (4): bezpośrednie importy zależności przechodnich `@dnd-kit/abstract` i
    `@dnd-kit/collision` (`Settings/Profiles/Quality`) oraz `@floating-ui/react-dom` (`Components/Form/AutoSuggestInput.tsx`);
  - `not-to-dev-dep` (2): `polyfills.js` importuje `core-js`, który jest w devDependencies, a trafia do bundla;
  - `SDP` (282): moduł zależy od mniej stabilnego modułu (260 krawędzi w runtime, 22 typowe). Część to szum:
    barrel files zaniżają Ca swoich członków, a importy npm podbijają Ce.

## Komendy pod kolejne prompty

**Zasada: cykle i metryki licz na pełnym grafie, a filtruj dopiero wynik.** `--include-only` przy cruise usuwa moduły
spoza zakresu, przez co znikają cykle wychodzące poza obszar, a metryki są zaniżone. Przykład: `Series/Index/SeriesIndex.tsx`
ma Ce 43 na pełnym grafie i tylko 15 z `--include-only "^frontend/src/Series/Index"`.

**Pułapki potwierdzone na tym repo:**
- **Flagi CLI zastępują wartości z configu, a nie dopisują się do nich.** `-x "^node_modules"` kasuje `exclude` z configu
  i wtedy wraca 389 importów `.css`. To samo dotyczy `-X` (`doNotFollow`) i `-I` (`includeOnly`).
  Jeśli trzeba wykluczyć coś ad hoc, podaj w regexie także `[.]css$`.
- **`--collapse` z cyfrą liczy poziomy od początku ścieżki, a ta zaczyna się od `frontend/src/`.** `--collapse 2` zwija
  wszystko do `frontend/src/` i zostaje 0 krawędzi. Jednostka obszaru z mapy terytorium (`Series/Index`) to `--collapse 4`.
  Moduły leżące wyżej, np. `Commands/CommandNames.ts`, zostają plikami.
- **`--affected` bez argumentu porównuje z `main`, a tej gałęzi nie ma** (`ERROR: revision 'main' unknown`).
  Trzeba podawać `--affected develop`.
- **`depcruise-fmt -T metrics` z filtrem miesza liczby.** Dla `SeriesIndex.tsx` pokazuje Ce 15 (po filtrze), ale I 98%
  (z pełnego grafu). Metryki czytaj z pełnego raportu przez `Select-String`.
  Naruszenia (cykle) w JSON-ie są policzone na pełnym grafie, więc `depcruise-fmt -T err --include-only ...` filtruje je poprawnie.

```powershell
# jeden cruise do JSON-a (z metrykami), potem dowolnie wiele szybkich raportów przez depcruise-fmt
npx depcruise frontend/src --metrics -T json -f <scratchpad>/cruise.json
npx depcruise-fmt -T err-long --include-only "^frontend/src/(Components/(Page|Form)|Series/(Index|Details)|Settings/Profiles)" <scratchpad>/cruise.json

# metryki stabilności: N, Ca (fan-in), Ce (fan-out), I. -T metrics sam włącza --metrics
npx depcruise frontend/src -T metrics | Select-String "Series/Index"

# wpływ zmiany: moduł + wszystko, co go (pośrednio) importuje
npx depcruise frontend/src -T text --reaches "^frontend/src/Series/useSeries[.]ts$"
npx depcruise frontend/src -T text --affected develop   # pliki zmienione względem develop + ich zależni

# podgraf jednego modułu i sąsiadów, bez Graphviz (--focus-depth 2 = sąsiedzi sąsiadów; --highlight wyróżnia węzły)
npx depcruise frontend/src -T mermaid --focus "^frontend/src/Components/FileBrowser/FileBrowserModal"

# graf obszarów jako tekst (bez Graphviz), ta sama jednostka co w mapie terytorium
npx depcruise frontend/src -T text --collapse 4

# raporty do plików: markdown (pasuje do context/map), err-html, macierz html/csv
npx depcruise frontend/src -T markdown -f <scratchpad>/violations.md

# widok architektury zwinięty do obszarów (DOT; do renderu potrzebny Graphviz, interaktywnie: -T dot-webpage)
npx depcruise frontend/src -T archi
```

Granice warstw sprawdza osobny config `context/map/Scripts/Structure/Frontend/layers.dependency-cruiser.cjs`. Ma te same `options`, ale
własne reguły. Wynik jest w `granice-warstw.md`.

Do rozważenia później, poza zakresem mapy: `--baseline` zapisuje obecne 348 naruszeń do
`.dependency-cruiser-known-violations.json`, a `--ignore-known` pokazuje potem tylko nowe. Przyda się, jeśli
dependency-cruiser trafi do hooka albo CI.

## Niewiadome i ograniczenia

- **Graphviz (`dot`) nie jest zainstalowany.** Jest potrzebny dopiero w kroku „Render wybranego podgrafu”.
  Nie wiadomo, czy Smart App Control przepuści `dot.exe`. Alternatywy bez Graphviz: `-T mermaid`, `-T markdown`,
  `-T err-html`, `-T html`, `-T text --collapse 4`. `-T d2` też wymaga zewnętrznego narzędzia (`d2`).
- Zewnętrzne wejścia nie są widoczne dla grafu. Root `index.html` ładuje `/frontend/src/index.ts`, a `login.html` nie ładuje żadnego skryptu TS/JS.
  `no-orphans` ostrzega tylko przed modułami bez żadnej krawędzi, więc wejścia z krawędziami wychodzącymi nie dają fałszywych alarmów.
- Prompt `.claude/prompts/m4l2-2-structure-dependency-cruiser.md` ma ścieżki z innego projektu (`webapp`, `channels/...`).
  Przed kolejnymi krokami trzeba je zamienić na obszary Sonarr z `artifact-1-territory.md`.
