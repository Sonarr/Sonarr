# Cykle zależności w aktywnych obszarach frontendu

Data: 2026-11-29. Lekcja m4l2-2, krok „cykle w obszarach aktywnych”. Zakres: `frontend/src`, a w raporcie tylko cykle
dotykające 5 obszarów z [`artifact-1-territory.md`](../../../artifact-1-territory.md): `Components/Form`, `Components/Page`,
`Components` (pliki luzem), `Series/Index`, `Series/Details`. Config i komendy bazowe dependency-cruisera są
w [`dependency-cruiser.md`](dependency-cruiser.md).

Źródła:
- jeden przebieg `npx depcruise frontend/src -T json` (dependency-cruiser 18.9.0, 994 moduły, 6641 zależności) na
  pełnym grafie, filtrowany dopiero na wyniku;
- skrypty `context/map/Scripts/Structure/Frontend/cycles*.cjs|mjs` (opis w [`Scripts/Structure/Frontend/README.md`](../../../Scripts/Structure/Frontend/README.md)):
  - SCC (silnie spójne składowe) i pętle elementarne,
  - test transformerem Vite 8.3.4 (`transformWithOxc`, API sprawdzone w dokumentacji Vite 8.3 przez Context7),
  - symulacja kolejności ładowania modułów ES,
  - odtworzenie błędu TDZ w Node;
- aktywność plików: `hotspots.json` z `Scripts/Terytorium/hotspots.py --since 2025-11-28`, czyli te same filtry co w mapie
  terytorium. Przebieg z 2026-11-29 ma 848/745 commitów zamiast 845/742, bo doszły 3 lokalne commity w `context/`.
  Żaden z nich nie dotyka `frontend/src`.

Rozróżnienie runtime i typów:
- **krawędź typu** to import, który znika z JS: `import type` albo zwykły `import` samych typów, oznaczony przez
  `tsPreCompilationDeps: 'specify'` jako `pre-compilation-only`;
- **krawędź runtime** to import, który zostaje w JS;
- **najmniejsza realna pętla** to najkrótszy cykl przez daną krawędź. Pętla dwóch plików, którą importy typów
  rozdmuchują do 10 węzłów, to nadal pętla dwóch plików.

## Jak powtórzyć

```powershell
npx depcruise frontend/src -T json -f <tmp>/cruise.json
node context/map/Scripts/Structure/Frontend/cycles.cjs <tmp>/cruise.json                 # SCC, pętle, raportowanie, obszary
node context/map/Scripts/Structure/Frontend/cycles-type-erasure.mjs <tmp>/cruise.json    # kod wyjścia = liczba niezgodności (dziś 0)
node context/map/Scripts/Structure/Frontend/cycles-load-order.cjs <tmp>/cruise.json      # domyślnie FormInput.tsx + PathInput/RootFolderSelectInput
node context/map/Scripts/Structure/Frontend/cycles-tdz-repro.cjs
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out <tmp>/hotspots.json
node context/map/Scripts/Structure/Frontend/cycles-git.cjs <tmp>/hotspots.json "R1=Components/Form/PathInputInternal.tsx,..."
```

## Najważniejsze obserwacje

1. **Wszystkie cykle runtime to jeden splot 9 plików na styku `Components/Form`, `Components/FileBrowser` i
   `Components/Table`.** Ma 3 pętle elementarne:
   - **R1 (3 pliki):** `PathInputInternal → FileBrowserModal → FileBrowserModalContent → PathInputInternal`;
   - **R2 (7 plików):** `FormInput → RootFolderSelectInput → FileBrowserModal → FileBrowserModalContent → Table →
     TableOptionsModalWrapper → TableOptionsModal → FormInput`;
   - **wariant R2 (8 plików):** ta sama trasa, ale przez `PathInput → PathInputInternal`.
2. **Splot jest kruchy przy ładowaniu.** `FormInput.tsx:64` buduje `componentMap` na poziomie modułu i czyta w nim
   `PathInput` oraz `RootFolderSelectInput`. Dziś aplikacja ładuje się bezpiecznie: pierwszym plikiem splotu jest
   `FormInput`, do którego prowadzi łańcuch `bootstrap → App → Components/Page/Page.tsx →
   FirstRun/AuthenticationRequiredModal → AuthenticationRequiredModalContent`. Jeśli pierwszy załaduje się `PathInput`
   (bezpośrednio importuje go `InteractiveImport/Folder/InteractiveImportSelectFolderModalContent.tsx`) albo
   `RootFolderSelectInput`, natywny ESM (serwer `vite` w trybie dev) rzuci
   `ReferenceError: Cannot access 'PathInput' before initialization`. To wynik symulacji, potwierdzony minimalnym
   przykładem w Node. W repo nie ma testów frontendu, które by to wychwyciły.
3. **dependency-cruiser zaniża splot.** Z 11 krawędzi runtime w splocie:
   - 1 jest zgłoszona jako `no-circular-at-runtime` (warn),
   - 6 jako `no-circular-type-only` (info),
   - 4 nie są zgłoszone wcale.

   Narzędzie pokazuje jedną ścieżkę na krawędź i nie musi to być najkrótsza ani czysto runtime. Dla
   `Table → TableOptionsModalWrapper` pokazało 11 węzłów z importem typu, choć istnieje 7-węzłowa pętla czysto runtime.
4. **Cykle „tylko z typów” naprawdę znikają w buildzie, a 40 z 53 to jedna pętla dwóch plików.**
   - Oxc usunął wszystkie 14 krawędzi typów leżących w SCC.
   - Wszystkie 11 krawędzi runtime zostało w kodzie, co jest próbą kontrolną (0 niezgodności).
   - Rdzeń to `FormInputGroupContext.tsx:3 import type { ValidationMessage } from './FormInput'`. Po usunięciu tej
     krawędzi 51-plikowa składowa rozpada się na pary i zostaje splot runtime z dołączonym
     `RootFolderSelectInputSelectedValue` (10 plików).
5. **`Series/Index`, `Series/Details` i pliki luzem w `Components` nie są w żadnym cyklu. Nie ma też cykli przez
   katalogi builda.** Oba obszary `Series` są jednak klientami splotu:
   - `Series/Index` ma 9 importów runtime do jego plików, w tym 7× `FormInput`;
   - `Series/Details` ma 1 import (`Table`).

## Tabela

| Obszar | Co znalazłeś | Dowód z dependency-cruiser | Dlaczego to ważne przy zmianie | Związek z `artifact-1-territory.md` | Co sprawdzić dalej |
|---|---|---|---|---|---|
| `Components/Form` + `FileBrowser`: **runtime R1** | Najmniejsza pętla runtime, 3 pliki: `PathInputInternal → FileBrowserModal → FileBrowserModalContent → PathInputInternal`. Pole ścieżki otwiera przeglądarkę plików, a przeglądarka ma w środku to samo pole. | `no-circular-at-runtime` (warn, jedyne naruszenie tej reguły): `FileBrowserModal.tsx → FileBrowserModalContent.tsx`. Pozostałe dwie krawędzie (`PathInputInternal.tsx:13`, `FileBrowserModalContent.tsx:2`) nie są zgłoszone. Oxc: oba importy zostają w JS. | Te dwa elementy trzymają się nawzajem. Nie da się zmienić, przetestować ani użyć jednego bez drugiego. Przeniesienie pliku albo wydzielenie przeglądarki plików oznacza ruszanie obu naraz. | `Components/Form`: 47 commitów, 7 autorów, „rosnący (niepewny)”. Pliki R1: 6 commitów w oknie, 1 zmieniający dwa pliki naraz. | Czy `FileBrowserModalContent` może dostać pole ścieżki przez props lub slot zamiast importu? Czy `React.lazy` dla `FileBrowserModal` rozetnie pętlę przy ładowaniu? |
| `Components/Form` + `Components/Table`: **runtime R2** | Pętla 7 plików (wariant przez `PathInput` ma 8). Ogólny komponent `Table` przez `TableOptionsModal` importuje w runtime `FormInput`, czyli całą bibliotekę kontrolek. Ta przez `RootFolderSelectInput` i `FileBrowser` wraca do `Table`. | 4 z 7 krawędzi zgłoszone tylko jako `no-circular-type-only` (info), np. `Table.tsx → TableOptionsModalWrapper.tsx` z 11-węzłową ścieżką przez typ. `TableOptionsModalWrapper → TableOptionsModal` i `TableOptionsModal → FormInput` nie są zgłoszone. Pętlę widać dopiero w SCC tylko na krawędziach runtime (`cycles.cjs`). | `FormInput` ma 62 importy runtime spoza splotu, a `Table` 23. Zmiana w którymkolwiek z 9 plików może się rozejść po tabelach i formularzach całej aplikacji. Nie da się wydzielić `Table` ani `Form` do osobnego chunka czy pakietu. Raport „info” sugeruje „to tylko typy”, a tak nie jest. | To mechanizm stojący za ryzykiem z mapy: „zmiana interfejsu rozchodzi się po wielu ekranach naraz” (30% commitów przekrojowych). Pliki splotu: 20 commitów w oknie, `FormInput` i `TableOptionsModal` po 7. | Czy `TableOptionsModal` potrzebuje całego `FormInput`, czy wystarczą mu konkretne kontrolki, np. `CheckInput`? Ta jedna krawędź rozcina R2 i jego wariant. |
| `Components/Form`: **kolejność ładowania (TDZ)** | `FormInput.tsx:64` (`componentMap`) przy ładowaniu modułu czyta `PathInput` (`PathInput.tsx:44 export default PathInput`) i `RootFolderSelectInput`. Wejście do splotu przez 7 plików jest bezpieczne. Wejście przez `PathInput` albo `RootFolderSelectInput` kończy się błędem. | Symulacja na grafie z dependency-cruisera (`cycles-load-order.cjs`: importy runtime w kolejności ze źródła, od `index.ts` → `bootstrap.tsx`). W aplikacji pierwszy jest `FormInput` (przez `Components/Page/Page.tsx` → `FirstRun/AuthenticationRequiredModalContent.tsx`), problemu brak. `cycles-tdz-repro.cjs` daje `ReferenceError: Cannot access 'PathInput' before initialization`. | Dziś działa dzięki kolejności importów w szkielecie aplikacji. Zmiana kolejności w `Page.tsx`, przeniesienie modala pierwszego uruchomienia albo leniwe ładowanie ekranu może zepsuć start aplikacji w miejscu niezwiązanym ze zmianą. Brak testów frontendu: w `package.json` nie ma skryptu `test`, a w `frontend/src` nie ma `*.test`/`*.spec`. | Bezpieczeństwo splotu z `Components/Form` (obszar „rosnący”: każda nowa kontrolka trafia do `componentMap`) zależy od `Components/Page`, najczęściej zmienianego obszaru (50 commitów). `Page.tsx`: 6 commitów w oknie. | Czy produkcyjny bundle (Rolldown) też jest podatny? Trzeba zrobić `vite build` i obejrzeć, jak wyemitowany jest `componentMap`. Rozważyć budowanie mapy leniwie, w funkcji, a nie na poziomie modułu. |
| `Components/Form`: **tylko typy (rdzeń)** | Pętla 2 plików: `FormInputGroupContext.tsx:3 import type { ValidationMessage } from './FormInput'`. `FormInput` importuje wszystkie kontrolki, a te importują `FormInputGroupContext`, więc ten jeden import daje 51-plikową składową. | `no-circular-type-only` (info): 40 z 53 naruszeń ma w ścieżce tę krawędź. Z niej wynika też pętla `Utilities/Series/monitorNewItemsOptions.ts`. Oxc: import usunięty. | W runtime nic się nie dzieje. Problemem jest szum: raport pokazuje 48 naruszeń w `Components/Form`, a realne pętle runtime giną w nim jako „info”. | Wyjaśnia, dlaczego `Components/Form` wygląda na bardziej splątany, niż jest. `FormInput` i `FormInputGroupContext` zmieniły się razem w 3 z 7 commitów. | Tania poprawka: przenieść `ValidationMessage` do osobnego pliku z typami i powtórzyć `depcruise`. Liczba `no-circular-type-only` powinna spaść o około 40. |
| `Components/Form`: **tylko typy (pary)** | Pary 2-plikowe, w których dziecko importuje typ z pliku rodzica: `HintedSelectInputSelectedValue → EnhancedSelectInput`, `RootFolderSelectInputSelectedValue → RootFolderSelectInput`, `SeriesTypeSelectInputSelectedValue → SeriesTypeSelectInput`, `PathInputInternal → PathInput` (`PathInputProps`), `TagInputTag → TagInput` i `TagInputInput → TagInput` (`TagBase`). Trójka `TagInput`/`TagInputTag`/`TagInputInput` składa się z tych par. | `no-circular-type-only`, krawędzie `pre-compilation-only`/`type-only`, np. `TagInputTag.tsx:8 import { TagBase } from './TagInput'`. Oxc: wszystkie usunięte. | Brak ryzyka w runtime. Przeszkadzają tylko przy przenoszeniu albo zmianie nazw plików, bo typ mieszka u rodzica, a używa go dziecko. | Pary są mało aktywne i prawie nie zmieniają się razem: od 0 do 8 commitów na parę, wspólnie najwyżej 1. Najwięcej ma para `EnhancedSelectInput` (7) + `HintedSelectInputSelectedValue` (1). | Czy zespół chce konwencji „typy propsów w `*.types.ts`”? To decyzja o stylu, a nie bug. |
| `Components/Page` | Pętla 2 plików, tylko typy: `SeriesSearchResult.tsx:6 import { SuggestedSeries } from './SeriesSearchInput'`. Żaden plik `Page` nie jest w splocie runtime. Przez `Page.tsx` prowadzi jednak łańcuch, który decyduje o bezpiecznej kolejności ładowania splotu. | `no-circular-type-only`: `SeriesSearchInput.tsx → SeriesSearchResult.tsx`. Oxc: import usunięty. | Niskie ryzyko od samego cyklu. To jednak najgorętszy plik ze wszystkich pętli, więc typ `SuggestedSeries` warto wynieść, zanim ktoś zacznie przenosić wyszukiwarkę. | `Components/Page`: 50 commitów (nr 1), „nagłówek z globalną wyszukiwarką seriali”. `SeriesSearchInput`: 12 commitów. Cykl nie wyjaśnia sprzężenia `App` + `Components/Page` (69%). | Czy sprzężenie `App` + `Page` wynika z importów, czy tylko ze wspólnych commitów? Sprawdzić przez `npx depcruise frontend/src -T text --collapse 4`. |
| `Components` (pliki luzem) | Brak cykli. 22 pliki, żaden nie należy do SCC i żaden nie importuje plików splotu. | Żadna z 5 SCC na pełnym grafie ani SCC runtime nie zawiera pliku `Components/*.tsx`. | Pod kątem cykli zmiany są tu lokalne. Ryzyko leży raczej w fan-in (liczbie importujących). | 40 commitów (TOP 10). Aktywność wynika ze zmian, nie ze splątania. | Ca (fan-in) plików luzem: `npx depcruise frontend/src -T metrics`. |
| `Series/Index` | Brak cykli. Jest klientem splotu: 7× `FormInput`, 1× `TableOptionsModal`, 1× `TableOptionsModalWrapper` (runtime). | Brak naruszeń `no-circular-*` z plikami `Series/Index` (sekcja 6 `cycles.cjs`). | Zmiana w `Series/Index` nie zahaczy o cykl. Zmiana w splocie, np. rozcięcie R2 w `TableOptionsModal`, dotknie modali opcji listy seriali. | 48 commitów (nr 2), sprzężenie z warstwą danych seriali (`useSeries`, `seriesOptionsStore`). | `npx depcruise frontend/src -T text --reaches "^frontend/src/Components/Form/FormInput[.]tsx$"` pokaże, które pliki `Series/Index` zależą od huba. |
| `Series/Details` | Brak cykli. 12 plików, 1 import runtime do splotu (`Table.tsx`). | Brak naruszeń `no-circular-*` (sekcja 6 `cycles.cjs`). | Najmniej narażony z aktywnych obszarów. Pośrednio zależy od splotu tylko przez tabelę. | 41 commitów (TOP 10). | Skąd ta aktywność? Sprawdzić, czy zmiany idą w `Episode`/`Season` (`-T text --collapse 4`). |
| Katalogi builda (`dist`, `build`) | 0 cykli. 20 modułów rozwiązuje się do `node_modules/**/dist` albo `build`, poza `node_modules` nie ma żadnego. `_output/UI` nie jest analizowany. | `doNotFollow: ['node_modules']`, `exclude: ['[.]css$','[.]css[.]d[.]ts$']`. Graf cykli obejmuje tylko pliki z `frontend/src`. | Nie ma czego naprawiać. Te krawędzie nie mogą tworzyć pętli w kodzie Sonarr. | Zasada z mapy: wykluczać kod generowany i szum. | Nic, dopóki do `frontend/src` nie trafi kod generowany. |

## Niewiadome i ograniczenia

- **Produkcyjny bundle:** nie sprawdzono, czy Rolldown przy scope hoistingu zamienia `export default PathInput` na
  odwołanie do wyniesionej deklaracji funkcji, co usunęłoby TDZ w produkcji. W repo nie ma zbudowanego `_output/UI`,
  a `vite build` zapisuje do repo. W trybie dev (natywny ESM) błąd jest pewny przy innym pierwszym wejściu.
- **Symulacja kolejności ładowania to model, a nie wykonanie aplikacji.** Kolejność deklaracji brana jest regexem ze
  źródła (pozycję ma 4757 z 4757 importów runtime). Dynamicznych importów w `frontend/src` są 3 i nie są śledzone poza
  `index.ts → bootstrap.tsx`. Kod czytany przy ładowaniu (`componentMap`) znaleziono ręcznie, a nie automatycznie.
  Inne pliki splotu mogą mieć podobne miejsca.
- **Algorytm raportowania cykli w dependency-cruiser:** opisane jest tylko to, co zaobserwowano (1 z 11 krawędzi
  splotu jako runtime). Nie sprawdzono w dokumentacji, dlaczego reguła z `viaOnly` tak się zachowuje.
- **Pułapka przy pisaniu skryptów** (dotyczy narzędzia, a nie repo): heredoc w Git Bash wywołanym przez agenta
  zamienił `\\` na `\` i zepsuł regex pozycji importów. Pierwsza symulacja dała przez to kolejność alfabetyczną
  i wskazała inny łańcuch (`Components/Filter/Builder/FilterBuilderModalContent.tsx`). Skrypty w `Scripts/Structure/Frontend/` są
  zapisane bezpośrednio do pliku i sprawdzają pozycje.
