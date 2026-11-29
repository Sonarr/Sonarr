# Najczęściej zmieniane obszary — ostatnie 12 miesięcy

- **Okno:** 2025-11-28 → 2026-11-28 (data commita na `develop`, bez merge'y)
- **Źródło:** historia gita (`develop` forka, zsynchronizowana z `upstream/develop`)
- **Data analizy:** 2026-11-28
- **Miara:** liczba commitów, które dotknęły obszaru lub pliku (nie liczba zmienionych linii)
- **Skrypty:** [`context/map/Scripts/Terytorium/`](../../Scripts/Terytorium/README.md)
- **Zobacz też:** [NaciskPracyKwartalnie.md](NaciskPracyKwartalnie.md) — te same dane rozbite na kwartały, z etykietami trendu i kampaniami;
  [PoprawkiWNajaktywniejszychObszarach.md](PoprawkiWNajaktywniejszychObszarach.md) — udział poprawek i revertów w TOP 5, z PR-ami i zgłoszeniami z GitHuba;
  [SprzężeniaZmian.md](SprzężeniaZmian.md) — pary i trójki obszarów zmieniane w tych samych commitach;
  [WspólneMianownikiIStanPlików.md](WspólneMianownikiIStanPlików.md) — pliki zmieniane z wieloma obszarami (`en.json`) i które pliki z analiz już nie istnieją

## Zakres

Historia repo sięga 2010-09-22 (12 245 commitów), więc okno 12 miesięcy jest pełne. W oknie jest
845 commitów bez merge'y (merge'y były 3). Po odrzuceniu botów i masowych zmian mechanicznych
zostały **742** commity; 95 z nich dotyka wyłącznie plików-szumu, więc rankingi buduje **647** commitów.

**Najważniejsze:** w tym roku dominuje frontend v5. Składają się na to trzy rzeczy: redesign UI,
migracja z Redux na react-query i fala poprawek dostępności. Sam październik 2026 to 241 z 742 commitów
(okolice bety v5). Z backendu w dziesiątce są tylko trzy moduły: parser, pobieranie i import plików.

## a) TOP 10 modułów

Na wyższym poziomie wynik był zbyt ogólny (`frontend/src` 364, `src/NzbDrone.Core` 237,
`src/NzbDrone.Core.Test` 134, `src/Sonarr.Api.V5` 105), więc zszedłem niżej:

- **frontend:** dwa poziomy pod `frontend/src` (np. `Series/Index`);
- **backend:** jeden poziom pod projektem (np. `NzbDrone.Core/Parser`);
- **testy** z `src/*.Test/` doliczam do modułu, który testują (np. `ParserTests` → `Parser`).

Znak ✝ oznacza obszar, którego już nie ma na HEAD.

| # | Obszar | Commity | Autorzy | Za co odpowiada |
|---|---|---|---|---|
| 1 | `frontend/src/Components/Page` | 50 | 10 | Szkielet aplikacji: nagłówek z globalną wyszukiwarką seriali, boczne menu nawigacji i układ stron. |
| 2 | `frontend/src/Series/Index` | 48 | 9 | Biblioteka: lista wszystkich seriali jako plakaty, przegląd lub tabela, z edycją zbiorczą i statystykami. |
| 3 | `frontend/src/Components/Form` | 47 | 7 | Wspólne kontrolki formularzy (pola, selecty, OAuth, walidacja), na których stoją wszystkie ustawienia i okna modalne. |
| 4 | `src/NzbDrone.Core/Parser` + `ParserTests` | 45 | 11 | Rozpoznaje nazwy release'ów (tytuł, sezon/odcinek, jakość, grupa, paczki wielosezonowe) i dopasowuje je do odcinków. 42 z 45 commitów zmienia też testy. |
| 5 | `src/NzbDrone.Core/Download` + testy | 44 | 12 | Integracje z klientami pobierania (qBittorrent, SABnzbd, Flood…) i śledzenie pobrań: kolejka, release'y oczekujące, obsługa zakończonych. 21 commitów zmienia też testy. |
| 6 | `src/NzbDrone.Core/MediaFiles` + testy | 43 | 11 | Import pobranych plików do biblioteki (ręczny i automatyczny) oraz odczyt informacji o pliku (media info) przez FFprobe. 22 commity zmieniają też testy. |
| 7 | `frontend/src/Store` + `frontend/src/App/State` ✝ | 43 | 2 | Dawny globalny stan frontendu w Reduxie. Rozbierany kawałek po kawałku na hooki react-query, usunięty commitem „Goodbye Redux” (2026-06-20); zostało 1 ze 121 plików. |
| 8 | `frontend/src/Series/Details` | 41 | 10 | Strona pojedynczego serialu: sezony, lista odcinków, linki zewnętrzne i akcje na odcinkach. |
| 9 | `frontend/src/Components` (pliki leżące bezpośrednio w folderze) | 40 | 6 | Drobne wspólne komponenty UI (etykiety, paski postępu, przełącznik monitorowania) oraz `SignalRListener`, który odświeża widoki na żywo po zdarzeniach z serwera. |
| 10 | `frontend/src/Settings/Profiles` | 39 | 8 | Profile jakości, release'ów i opóźnień: decydują, co i w jakiej jakości Sonarr pobiera. |

Tuż za dziesiątką: `frontend/src/Activity/Queue` (34) i `src/NzbDrone.Core/Datastore` (34).

Wiersz 7 łączy dwa foldery, bo to jedna warstwa, wygaszona w jednej migracji: autorem 42 z 43 commitów
jest jedna osoba, a dane przeszły do hooków react-query w folderach funkcji (np. `Series/useSeries.ts`).

## b) TOP 10 plików

| # | Plik | Commity | Autorzy | Za co odpowiada |
|---|---|---|---|---|
| 1 | `frontend/src/App/State/SettingsAppState.ts` ✝ | 25 | 1 | Typy stanu Redux dla ekranów ustawień; każda migracja na react-query wycinała z niego kawałek. |
| 2 | `frontend/src/Store/Actions/settingsActions.js` ✝ | 24 | 1 | Akcje i reducery Redux dla ustawień (indeksery, klienci pobierania, profile). |
| 3 | `src/NzbDrone.Core/Parser/Parser.cs` | 23 | 8 | Główne regexy parsera nazw release'ów; od nich zależy, czy pobranie trafi do właściwego odcinka. |
| 4 | `frontend/src/Series/Details/SeriesDetails.tsx` | 22 | 7 | Główny komponent strony serialu. |
| 5 | `frontend/src/App/State/AppState.ts` ✝ | 17 | 1 | Główny typ stanu Redux całej aplikacji. |
| 6 | `frontend/src/Styles/Themes/themes.css` | 17 | 3 | Paleta jasnego i ciemnego motywu v5, od której zależy wygląd całej aplikacji. Zastąpił `dark.js` i `light.js`, ale te nie miały w tym okresie innej aktywności. |
| 7 | `frontend/src/Activity/Queue/QueueRow.tsx` | 16 | 7 | Wiersz kolejki pobierań: status, postęp, akcje usuń i importuj. |
| 8 | `frontend/src/Series/useSeries.ts` | 16 | 5 | Hook react-query do pobierania i aktualizacji danych seriali; przejął część zadań Reduxa. |
| 9 | `frontend/src/Series/Index/Table/SeriesIndexRow.tsx` | 16 | 7 | Wiersz serialu w tabelarycznym widoku biblioteki. |
| 10 (ex aequo) | `frontend/src/Store/Actions/index.js` ✝ | 15 | 1 | Rejestr akcji Redux. |
| 10 (ex aequo) | `src/Sonarr.Api.V5/Series/SeriesController.cs` | 15 | 4 | Endpoint seriali w nowym API v5 (odczyt, edycja, monitorowanie). |

Jeśli pominąć usunięte pliki, do dziesiątki wchodzą jeszcze `frontend/src/Helpers/Hooks/useAppPage.ts`,
`frontend/src/Components/SignalRListener.tsx`, `frontend/src/Series/Index/Posters/SeriesIndexPoster.tsx`
i `src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs` (po 13 commitów).

## Udział agentów AI

**0 z 742 commitów (0%).** Żaden nie ma trailera `Co-authored-by` z agentem, stopki „Generated with…”
ani agenta jako autora.

To dolna granica, a nie fakt. Projekt ma workflow `.github/workflows/no_autopilot.yml`, który oznacza
PR-y podejrzane o AI, a `AGENTS.md` każe usuwać atrybucję AI przed wysłaniem. Pomoc AI nie zostawiłaby
więc śladu w historii, dlatego rzeczywisty udział jest **niewiadomą**.

## Co odfiltrowano

**Commity (103):**

- **Boty (100):** Weblate (67 commitów z tłumaczeniami), „Automated API Docs update” od autora `Sonarr` (32), dependabot (1).
- **Masowe zmiany mechaniczne (3):**
  - `dc984cf175` Rename CSS modules to .module.css — 772 pliki, zmiana nazw i ścieżek importu;
  - `b2413c1e09` Replace PostCSS variables with custom properties — 87 plików, prawie wszędzie po 4 linie lub mniej;
  - `fe7d8e1218` Enforce new lines around multi-line blocks — lint, 27 plików.
- **Duże features zostały,** np. `v5 Settings` (284 pliki), `v5 UI Foundation` (118), `Use react-query for series` (91)
  i `Replace webpack with Vite` (360). W tym ostatnim 338 plików to wygenerowane `*.css.d.ts`, odcięte filtrem plików.

**Pliki-szum (zmiany plików w zachowanych commitach):**

| Kategoria | Zmiany | Przykłady |
|---|---|---|
| wygenerowane | 511 | `*.css.d.ts`, `openapi.json` |
| configi | 249 | `*.csproj`, `package.json`, `tsconfig*.json`, `global.json`, `*.config.ts`, YAML |
| tłumaczenia | 130 | `src/NzbDrone.Core/Localization/Core/*.json` |
| CI i narzędzia | 95 | `.github/`, `scripts/docs.sh` |
| lockfile'y | 20 | `yarn.lock` |
| grafiki i fonty | 13 | `*.png`, `*.svg` |
| dokumentacja | 5 | `CONTRIBUTING.md`, `AGENTS.md` |
| fixtures testów | 1 | `src/*.Test/Files/` |

- **Plik `en.json`** (103 commity) byłby na pierwszym miejscu, ale zmienia się przy prawie każdej zmianie UI,
  więc nie jest osobnym obszarem.
- **7 commitów forka** (workflowy, `.gitignore`) odpadło w całości jako CI/config.

**Zmiany nazw i przenosiny:** 356 starych ścieżek przypisano do obecnych. 339 par znaleziono po regule
„ten sam folder + ten sam rdzeń nazwy”, np. `Foo.js→Foo.tsx` czy `Foo.css→Foo.module.css`. Pozostałe to
przenosiny wykryte przez git, np. `frontend/src/Store/…→frontend/src/Helpers/…`,
`frontend/src/Store/Selectors→frontend/src/Utilities` i `frontend/src/FirstRun→frontend/src/Components/Form`.
W commicie zmieniającym nazwy CSS git sparował identyczne pliki z różnych folderów
(np. `Settings/Indexers/…/Manage` → `Settings/CustomFormats/…/Manage`). Reguła folderu i rdzenia nazwy ma
pierwszeństwo, więc te błędne pary nie trafiły do wyników.

## Niewiadome i ograniczenia

- Liczę commity, a nie rozmiar zmian: zmiana jednej linii waży tyle, co zmiana na 500 linii.
- Liczy się data wejścia na `develop`. Część commitów powstała wcześniej, najstarsze daty autora są z 2025-02.
- Masową zmianę wykrywałem heurystyką (co najmniej 15 plików, w ≥80% z nich zmiana ≤4 linii) i przejrzałem
  wyniki ręcznie. Commity „Update icon sizes”, „Avoid mutation for react-query data” i
  „New: Option to skip free space check when grabbing” uznałem za realną pracę.
- Granularność jest różna: frontend liczę o poziom głębiej niż backend, bo jego pierwszy poziom to sekcje
  aplikacji (Series, Settings), a backendu — moduły domenowe (Parser, Download).
- Udział AI jest nieznany (patrz wyżej).

## Jak odtworzyć

Z katalogu głównego repo (Git Bash):

```bash
bash context/map/Scripts/Terytorium/explore.sh 2025-11-28                     # rozpoznanie: boty, AI, kandydaci na masowe zmiany
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out /tmp/hotspots.json
python -I context/map/Scripts/Terytorium/report.py /tmp/hotspots.json          # tabele liczbowe a) i b)
python -I context/map/Scripts/Terytorium/query.py /tmp/hotspots.json "Parser=src/NzbDrone.Core/Parser,src/NzbDrone.Core.Test/ParserTests"
```

Opisy funkcji produktu w tabelach dopisałem ręcznie na podstawie tematów commitów (`query.py`)
i nazw plików. Skrypty dają tylko liczby.
