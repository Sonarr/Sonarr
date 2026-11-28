# dependency-cruiser: pomysły na eksplorację kodu legacy

Data: 2026-11-28. Zakres: tylko `frontend/src`, bo backendu w C# dependency-cruiser nie widzi. Config i komendy bazowe są
opisane w `dependency-cruiser.md` w tym folderze.

Źródła:
- dokumentacja dependency-cruiser 18.9.0 przez Context7 (`doc/cli.md`, `doc/rules-reference.md`, `doc/options-reference.md`);
- liczby: jeden przebieg `npx depcruise frontend/src --metrics -T json` na obecnym configu i skrypt `node` na wynikowym JSON-ie.

Cel: znaleźć istotne obszary, te najbardziej wrażliwe na zmiany, oraz potencjalny dług technologiczny.

## Top 3 pomysły

### 1. Mapa wrażliwości na zmiany, czyli co się zepsuje, gdy coś ruszę

Moduł, od którego zależy wiele innych (fan-in, Ca), jest najbardziej wrażliwy na zmiany. Moduł z indeksem
niestabilności I bliskim 0 jest „stabilny”, czyli każda jego zmiana dotyka wielu innych modułów.
I = Ce / (Ca + Ce).

```powershell
npx depcruise frontend/src --metrics -T json -f <scratchpad>/cruise.json   # jeden przebieg, dalej depcruise-fmt
npx depcruise frontend/src -T metrics | Select-String "Components/Modal"
npx depcruise frontend/src -T text --reaches "^frontend/src/Helpers/Props/index[.]js$"   # zasięg zmiany
npx depcruise frontend/src -T text --affected develop                                     # zasięg Twojego diffu
```

Moduły z największym fan-in:

| Ca | Ce | Moduł |
|---:|---:|---|
| 387 | 0 | `Utilities/String/translate.ts` |
| 341 | 12 | `Helpers/Props/index.js` |
| 115 | 0 | `typings/inputs.ts` |
| 113 | 5 | `Components/Icon.tsx` |
| 103 | 7 | `Components/Link/Button.tsx` |
| 83–86 | 1–12 | `Components/Modal/{Modal,ModalBody,ModalContent,ModalHeader,ModalFooter}.tsx` |
| 64 | 37 | `Components/Form/FormInput.tsx` |

Foldery (dwa poziomy, ta sama jednostka co w mapie terytorium):

| Ca | Ce | I | N | Folder |
|---:|---:|---:|---:|---|
| 447 | 34 | 0,07 | 9 | `Components/Modal` |
| 428 | 8 | 0,02 | 19 | `Helpers/Props` |
| 402 | 2 | 0,00 | 8 | `Utilities/String` |
| 373 | 213 | 0,36 | 53 | `Components/Form` |
| 256 | 35 | 0,12 | 7 | `Components/Link` |
| 198 | 103 | 0,34 | 25 | `Components/Table` |
| 192 | 75 | 0,28 | 22 | `Helpers/Hooks` |
| 177 | 153 | 0,46 | 32 | `Components/Page` |

Wnioski:
- `Components/Form` i `Components/Page` dużo przyjmują i dużo wysyłają. Ryzyko jest tam największe, bo zmiany
  przychodzą do nich z obu stron.
- Największą wartość daje zestawienie Ca z historią zmian z gita (artefakt terytorium). Plik z dużym Ca i częstymi
  zmianami to prawdziwy hotspot.

### 2. Dług architektoniczny jako reguły w `forbidden`

Reguły do dopisania w `.dependency-cruiser.cjs`, które same wskazują dług:

| Reguła | Co łapie | Stan w Sonarr |
|---|---|---|
| `to: { moreUnstable: true }` (zasada stabilnych zależności, SDP, R.C. Martin) | moduł stabilny zależy od mniej stabilnego | 282 krawędzie (reguła `SDP` jest w configu od 2026-11-29, wynik niżej) |
| `no-circular-at-runtime` / `no-circular-type-only` | cykle zależności | 1 cykl w runtime (`Components/FileBrowser/FileBrowserModal.tsx`) i 53 typowe (już w configu) |
| `module: { path: "^frontend/src/Components/", numberOfDependentsLessThan: 2 }` | „współdzielone” komponenty, których prawie nikt nie używa | do sprawdzenia |
| `no-orphans` | martwy kod | 6 plików (już w configu) |
| `to: { path: ..., reachable: true }` | zakazane zależności pośrednie (A dochodzi do B przez kolejne moduły) | np. komponenty UI nie powinny dochodzić do warstwy API |

Przykład reguły SDP (z `doc/rules-reference.md`):

```javascript
{
  name: 'SDP',
  severity: 'info',
  comment: "This module violates the 'stable dependencies' principle; it depends on a module that is likely " +
    'to be more prone to changes than it is itself. Consider refactoring.',
  from: {},
  to: { moreUnstable: true }
}
```

Uwagi z dokumentacji:
- Reguły na liczbie zależnych (`numberOfDependentsLessThan`) działają tylko w `forbidden`.
- W `from` i `to` takiej reguły działają tylko `path` i `pathNot`. Grupy w regexie (`$1`) nie są obsługiwane.

#### Wynik reguły `SDP` (2026-11-29)

Reguła jest w `.dependency-cruiser.cjs` z `severity: 'info'`, więc kod wyjścia `npx depcruise frontend/src` dalej
wynosi 6 (liczba błędów). Wszystkie naruszenia: 6 błędów, 7 ostrzeżeń, 335 info (wcześniej 53).

- **282 krawędzie.** 260 z nich istnieje w runtime, 22 to importy typów (`type-only` / `pre-compilation-only`).
- **186 krawędzi leży w jednym obszarze** (dwa poziomy), 96 przechodzi między obszarami. Te między obszarami są
  rozproszone: żadna para obszarów nie ma więcej niż 2.
- **Koncentracja w `Components/Form`:** 42 krawędzie wychodzą z tego obszaru, z czego 26 z samego `FormInput.tsx`
  (Ca 64, I 0,37). To rozdzielacz: `componentMap: Record<InputType, ElementType>` importuje każdy typ pola,
  np. `CaptchaInput.tsx` (I 0,92). Dodanie nowego typu pola zawsze zmienia ten stabilny moduł.
- **Najbardziej stabilne moduły łamiące SDP:** `Helpers/Props/index.js` (Ca 341) → `icons.ts`, `filterBuilderTypes.ts`;
  `Components/Modal/{Modal,ModalBody,ModalHeader,ModalContent}.tsx` (Ca 83–86) → `ModalError.tsx`, `ErrorBoundary.tsx`,
  `ModalContext.ts`, `Scroller.tsx`, `IconButton.tsx`.
- **Najczęstsze cele:** `Settings/useProviderSettings.ts` (9), `App/State/AppSectionState.ts` (4),
  `Utilities/Filter/clientSideFilterAndSort.ts` (4).

Szum w tej liczbie:
- **Barrel files zaniżają Ca swoich członków.** `Helpers/Props/icons.ts` ma Ca 1, bo wszyscy importują go przez
  `Helpers/Props/index.js`. Reguła widzi stabilny barrel zależny od „niestabilnego” członka, choć realnie od
  `icons.ts` zależy 341 modułów.
- **Importy npm podbijają Ce.** Paczki npm nie są śledzone, a liczą się do Ce. Po przeliczeniu I tylko z krawędzi
  wewnątrz `frontend/src` zostaje 252 z 282 naruszeń.

```powershell
npx depcruise frontend/src -T err-long | Select-String "info SDP"   # pełna lista, jedna krawędź na linię
npx depcruise-fmt -T err-long --include-only "^frontend/src/Components/Form" <scratchpad>/cruise.json
```

### 3. Wyspy legacy i rejestr długu w czasie

- **JS w świecie TS:** z 943 własnych modułów zostało tylko 16 plików JS/JSX, ale TS importuje je przez 347 krawędzi.
  Prawie wszystkie idą przez `Helpers/Props/index.js` (Ca 341), więc jedna migracja tego pliku zamyka większość tematu.
  Pozostałe pliki JS mają Ca ≤ 3 (`Utilities/requestAction.js`, `Utilities/createAjaxRequest.js`, `Utilities/State/*`).
- **Stare biblioteki:** liczba modułów importujących daną paczkę npm:

  | Modułów | Paczka |
  |---:|---|
  | 713 | `react` |
  | 83 | `classnames` |
  | 44 | `@tanstack/react-query` |
  | 38 | `moment-timezone` |
  | 25 | `lodash` |
  | 23 | `zustand` |
  | 7 | `react-router` |
  | 7 | `react-router-dom` |

  `react-router` i `react-router-dom` naraz wyglądają na pozostałość po migracji, ale tego nie sprawdzałem.
  Reguła `to: { path: "^moment" }` z `severity: 'info'` zamienia taką bibliotekę w listę miejsc do migracji.
- **Pomiar w czasie:** `--baseline` zapisuje obecne naruszenia do `.dependency-cruiser-known-violations.json`,
  a `--ignore-known` pokazuje potem tylko nowe. Dzięki temu dług staje się liczbą, która może tylko maleć.

## Jakie raporty można generować (`-T <typ>`)

| Cel | Typy | Czy potrzebny Graphviz |
|---|---|---|
| Lista naruszeń / CI | `err`, `err-long`, `teamcity` (kod wyjścia = liczba błędów) | nie |
| Raport do czytania lub do dokumentacji | `err-html` (podsumowanie, reguły według liczby naruszeń), `markdown` | nie |
| Metryki | `metrics` (N, Ca, Ce, I; `reporterOptions.metrics.orderBy` sortuje np. według `afferentCouplings`) | nie |
| Arkusz / macierz | `csv`, `html` (macierz zależności) | nie |
| Dane do dalszej obróbki | `json`, a z niego `depcruise-fmt` dowolny inny format bez ponownej analizy | nie |
| Grafy tekstowe | `text`, `mermaid` (dobrze działa z `--focus` / `--reaches`) | nie |
| Grafy wizualne | `dot` (moduły), `archi` (zwinięty do obszarów, `collapsePattern`), `ddot` (foldery), `flat` | **tak** |
| Inne | `d2` (wymaga narzędzia `d2`), `anon` (zanonimizowany graf do udostępnienia), `baseline` | — |

Graphviz nie jest zainstalowany, więc na start bez niego zostają `metrics`, `err-html`, `markdown`, `mermaid`
i `text --collapse 4`.

Pułapka potwierdzona na tym repo: metryki i cykle licz na pełnym grafie, a dopiero potem filtruj wynik. Przy
`--include-only` Ca i Ce wychodzą zaniżone, np. `Series/Index/SeriesIndex.tsx` ma Ce 43 na pełnym grafie i tylko 15
po filtrze.

## Niewiadome

- Nie wiadomo, ile z 282 krawędzi SDP to realny dług, a ile efekt barrel files i rozdzielaczy w rodzaju
  `FormInput.tsx`. Same liczby tego nie rozstrzygną, potrzebny jest przegląd ręczny.
- Wynik reguły `numberOfDependentsLessThan` dla `Components/` nie był jeszcze sprawdzany.
- Nie sprawdzano, czy `react-router` i `react-router-dom` naraz to celowy wybór, czy pozostałość po migracji.
- Nazwy i działanie reporterów `html` (macierz), `ddot`, `flat` i `anon` pochodzą z notatek i z wiedzy treningowej,
  nie z dokumentacji przeczytanej w tej sesji.
