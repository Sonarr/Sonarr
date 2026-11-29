# Artefakt 1: Terytorium — historia gita

Podsumowanie sesji szerokiego skanu historii repozytorium Sonarr (fork z `upstream` = `Sonarr/Sonarr`).
Szczegóły, tabele i metodyka są w dokumentach z [`WideScan/Terytorium/`](WideScan/Terytorium/), a skrypty
w [`Scripts/Terytorium/`](Scripts/Terytorium/README.md).

- **Data:** 2026-11-28
- **Okno:** 2025-11-28 → 2026-11-28 (data commita na `develop`). Historia sięga 2010-09-22 (12 245 commitów),
  więc okno 12 miesięcy jest pełne.
- **Źródła:**
  - historia gita (`develop` zawiera wszystko z lokalnej kopii `upstream/develop`);
  - GitHub upstreamu przez `gh`, **tylko odczyt**: PR-y i zgłoszenia.

## Zakres danych

| Krok | Commity |
|---|---|
| Commity w oknie (bez merge'y) | 845 |
| − boty: Weblate 67, „Automated API Docs update” 32, dependabot 1 | −100 |
| − masowe zmiany mechaniczne: zmiana nazw CSS na `.module.css` (772 pliki), składnia zmiennych PostCSS, lint | −3 |
| = commity ludzi | 742 |
| − commity dotykające wyłącznie plików-szumu | −95 |
| **= commity w rankingach** | **647** |

- **Szum (odcięty na poziomie plików):** pliki generowane (`*.css.d.ts`, `openapi.json`), configi, tłumaczenia
  (`Localization/Core/*.json`), CI i `scripts/`, `yarn.lock`, grafiki, dokumentacja.
- **Ścieżki:** 356 starych ścieżek przypisano do obecnych nazw, np. `.js→.tsx`, `.css→.module.css`, przeniesienia folderów.
- **Obszar:**
  - frontend: dwa poziomy pod `frontend/src` (np. `Series/Index`);
  - backend: jeden poziom pod projektem (np. `NzbDrone.Core/Parser`);
  - testy doliczone do modułu, który testują;
  - `Store` + `App/State` połączone w jeden obszar „Redux”.
- **Udział agentów AI:** 0 z 742 commitów ma ślad agenta (trailer, stopka, autor). To dolna granica, nie fakt: projekt ma
  workflow `No Autopilot` i zasadę usuwania atrybucji AI z `AGENTS.md`, więc rzeczywisty udział jest **niewiadomą**.

## Najważniejsze wnioski

1. **Rok zdominował frontend v5:** migracja Redux → react-query (K1–K2), redesign UI (wszedł 2026-09-25) i fala
   dopracowań przed betą v5 (październik: 225 z 647 commitów).
2. **Najaktywniejsze obszary:**
   - szkielet aplikacji (`Components/Page`),
   - lista seriali (`Series/Index`),
   - kontrolki formularzy (`Components/Form`),
   - parser nazw release'ów,
   - pobieranie (`Download`).
3. **Rdzeń backendu (Parser, Download, MediaFiles) ma stały udział przez cały rok** i tworzy jeden łańcuch zmian:
   `Parser` → `DecisionEngine` → `Download` → `MediaFiles`.
4. **Jedyne miejsce, które „ciągle się psuje”, jest wąskie:** śledzenie pobrań (`Download/TrackedDownloads` + `Download/Pending`).
   Zgadzają się tu trzy źródła: poprawki wracające do tych samych plików, wszystkie 4 otwarte zgłoszenia `Download`
   i odrzucone PR-y z poprawkami.
5. **Parser ma najwięcej poprawek (42% wobec średnio 27%), ale to jego normalny tryb pracy:** ciągle przychodzą nowe formaty
   nazw, a moduł jest gęsto pokryty testami. Świeże ognisko to paczki wielosezonowe z otwartymi zgłoszeniami z bety v5.
6. **Najmocniejsze aktualne sprzężenie to równoległe API v3 i v5** (88–100% wspólnych zmian): ustawienia ogólne i wysyłanie
   release'ów do Sonarra z zewnątrz (push) trzeba zmieniać w obu wersjach.
7. **`en.json` to jedyny wspólny mianownik całego repo:** zmienia się razem z 49% obszarów. Edytowany ręcznie,
   po 2 linie na zmianę.
8. **Warstwa Redux była najczęściej zmienianym obszarem i głównym węzłem kodu, ale już nie istnieje.**
   - 4 z 10 najczęściej zmienianych plików są usunięte.
   - 5 z 15 par sprzężeń jest historycznych.
   - Typy z `frontend/src/typings` przeniesiono do hooków `frontend/src/Settings/*/use*.ts`.

## Dokumenty

### [NajczęściejZmienianeObszary.md](WideScan/Terytorium/NajczęściejZmienianeObszary.md): TOP 10 obszarów i plików

- **Moduły:**
  - `Components/Page` 50,
  - `Series/Index` 48,
  - `Components/Form` 47,
  - `Core/Parser` 45,
  - `Core/Download` 44,
  - `Core/MediaFiles` 43,
  - Redux ✝ 43,
  - `Series/Details` 41,
  - `Components` (pliki luzem) 40,
  - `Settings/Profiles` 39.
- **Pliki:**
  - `SettingsAppState.ts` ✝ 25,
  - `settingsActions.js` ✝ 24,
  - `Parser.cs` 23,
  - `SeriesDetails.tsx` 22,
  - `AppState.ts` ✝ 17,
  - `themes.css` 17,
  - `QueueRow.tsx`, `useSeries.ts` i `SeriesIndexRow.tsx` po 16,
  - `Store/Actions/index.js` ✝ i `Api.V5/Series/SeriesController.cs` po 15.
- **Szum:** `en.json` byłby plikiem #1 (103 commity), ale to efekt uboczny zmian UI. Odfiltrowany i opisany osobno.

### [NaciskPracyKwartalnie.md](WideScan/Terytorium/NaciskPracyKwartalnie.md): jak przesuwał się nacisk

- **Kwartały okna:** K1 130, K2 120, K3 86, K4 311 commitów. Etykiety liczę z udziału obszaru w kwartale, nie z liczby commitów.
- **Kampanie:**
  - K1–K2: migracja Redux (18% → 9%) i API v5 (13%);
  - K3: dostępność (17%) i koniec migracji;
  - K4: redesign v5, poprawki (40%), mobile, OIDC i bezpieczeństwo logowania, paczki wielosezonowe.
- **Etykiety:**
  - wygasające: Redux, `Helpers/Hooks`;
  - rosnący (niepewny): `Components/Form`;
  - sezonowe: `Api.V5/Series` (K2), `Settings/DownloadClients` (K3), `themes.css` (K4);
  - pozostałe stałe, `Datastore` na granicy progu.
- **Zastrzeżenia:**
  - po dacie napisania commitów redesign wypada w K2–K3, co zmienia 3 etykiety;
  - skoku w K4 nie da się jeszcze odróżnić od trendu.

### [PoprawkiWNajaktywniejszychObszarach.md](WideScan/Terytorium/PoprawkiWNajaktywniejszychObszarach.md): ważne czy psujące się

- **Udział poprawek:**
  - `Page` 6%,
  - `Series/Index` 25%,
  - `Form` 23%,
  - `Parser` 42%,
  - `Download` 36%,
  - średnio w projekcie 27%.
- **Reverty i hotfixy:** 0 w oknie. W całej historii 62 reverty, ostatni z 2025-06-10.
- **Charakter poprawek:**
  - UI: dopracowanie wyglądu tuż po redesignie (metodą prób i błędów), bez zgłoszeń błędów;
  - Parser: nowe formaty nazw z sieci;
  - Download: połowa to integracje z klientami (zewnętrzne API), druga połowa to rdzeń śledzenia pobrań.
- **GitHub:**
  - 14% PR-ów ludzi zamyka się bez merge'a; duże PR-y przekrojowe przypisano do ich głównego obszaru;
  - 19 otwartych zgłoszeń błędów: Parser 5, Download 4, obszary UI 0.

### [SprzężeniaZmian.md](WideScan/Terytorium/SprzężeniaZmian.md): które obszary zmieniają się razem

- **Pominięte:** 35 commitów przekrojowych (>10 obszarów).
- **Pary (wspólne commity / % mniej aktywnego obszaru):**
  - `App` + `Components/Page` 9 / 69%,
  - `Series` + `Series/Index` 9 / 38%,
  - `Core/Download` + `Core/MediaFiles` 9 / 21%,
  - `Api.V3/Config` + `Api.V5/Settings` 7 / 88%,
  - `Api.V3/Indexers` + `Api.V5/Release` 6 / 100%,
  - ekrany ustawień providerów (`Settings/DownloadClients` + `Settings/Indexers` 6 / 55%).
- **Trójka backendu:** `DecisionEngine` + `MediaFiles` + `Parser` (5 commitów).
- **TOP 3 rankingu:**
  - `Components/Page` i `App` to jeden moduł „szkielet”;
  - `Series/Index` jest sprzężony z warstwą danych seriali (`seriesOptionsStore.ts`, `useSeries.ts`) i przez filtry z API v5;
  - `Components/Form` to biblioteka współdzielona bez stałego partnera, ale z 30% zmian przekrojowych.

### [WspólneMianownikiIStanPlików.md](WideScan/Terytorium/WspólneMianownikiIStanPlików.md): węzły i aktualność plików

- **`en.json`:** 124 obszary-partnerzy (49%), 103 commity ludzi, 0 botów. Pozostałe 44 języki zmienia Weblate.
- **Pozostałe pliki wspólne:**
  - `openapi.json`: w pełni automatyczny (workflow `api_docs.yml` + `scripts/docs.sh`, bot);
  - `yarn.lock`: generowany, commitowany przez ludzi;
  - `package.json`: ręczny;
  - `*.css.d.ts`: zniknęły z przejściem na Vite.
- **Stan w HEAD:**
  - pary z Reduxem są historyczne;
  - `CertificateValidator.cs` z v3 i v5 połączono w `src/Sonarr.Http/Validation/` (2026-07-17);
  - pozostałe pary i wszystkie pliki nazwane w analizach istnieją.

## Strefy ryzyka

| Strefa | Dlaczego | Źródła dowodów |
|---|---|---|
| `src/NzbDrone.Core/Download/TrackedDownloads` + `Download/Pending` (blocklista, ponawianie pobrań) | Poprawki logiki wracają do tych samych plików (`PendingReleaseService.cs`, `TrackedDownloadService.cs` po 3 razy). Wszystkie otwarte zgłoszenia `Download` dotyczą tego mechanizmu. Odrzucone PR-y z poprawkami celują w ten sam kod. | commity, zgłoszenia, PR-y |
| Paczki wielosezonowe (`Parser`, `MediaFiles`, `Download`) | Nowa funkcja z IX–XI 2026; 2 otwarte zgłoszenia z bety v5 (#9354, #9364). | commity, zgłoszenia |
| Równoległe API `Sonarr.Api.V3` ↔ `Sonarr.Api.V5` | 88–100% wspólnych zmian w ustawieniach i wysyłaniu release'ów (push), czyli podwójny koszt każdej zmiany. | sprzężenia |
| `en.json` | Jeden ręcznie edytowany plik dla połowy repo. Ryzyko konfliktów i nieużywanych kluczy to wniosek, nie pomiar. | węzły |
| `Components/Form` | Zmiana interfejsu rozchodzi się po wielu ekranach naraz (30% commitów przekrojowych). | sprzężenia |

## Lektura na pierwszy dzień

1. `src/NzbDrone.Core/Parser/Parser.cs` i `ParserTests`: najczęściej zmieniany żyjący plik i wzorzec pracy z testami.
2. `src/NzbDrone.Core/Download/CompletedDownloadService.cs`, `TrackedDownloads/TrackedDownloadService.cs`,
   `Pending/PendingReleaseService.cs`: strefa ryzyka #1.
3. `src/NzbDrone.Core/MediaFiles/DownloadedEpisodesImportService.cs` i `EpisodeImport/Manual/ManualImportService.cs`:
   styk pobranie → import.
4. `frontend/src/App/AppRoutes.tsx` + `frontend/src/Components/Page/Sidebar/PageSidebar.tsx`: szkielet aplikacji.
5. `frontend/src/Series/useSeries.ts` + `seriesOptionsStore.ts` + `Series/Index/`: wzorzec danych po migracji (react-query + store opcji).
6. `src/Sonarr.Api.V3/Config/HostConfigController.cs` ↔ `src/Sonarr.Api.V5/Settings/GeneralSettingsController.cs`:
   przykład duplikacji v3/v5.

## Niewiadome

- **Rzeczywisty udział AI:** atrybucja jest usuwana zgodnie z zasadami projektu.
- **Zmiany wycofane przed wejściem na `develop`:** wchodzenie przez rebase i nadpisywanie gałęzi nie zostawia śladu.
- **Przeniesienia fragmentów kodu do większych plików** (np. typów do hooków): historia urywa się na starym miejscu.
- **Powody zamknięcia PR-ów:** znane są tylko etykiety. Zamkniętych zgłoszeń błędów nie analizowano.
- **K4 kończy się z oknem:** nie wiadomo, czy październik był falą, czy początkiem trendu.
- **Wspólny commit to sprzężenie zmian, a nie zależność w kodzie.** Zależności statyczne nie były mierzone.

## Skrypty

Wszystkie w [`Scripts/Terytorium/`](Scripts/Terytorium/README.md), uruchamiane z katalogu głównego repo. Wynik jest deterministyczny.

| Skrypt | Do czego |
|---|---|
| `maplib.py` | Wspólne reguły szumu i ścieżka → obszar |
| `explore.sh` | Rozpoznanie: boty, ślady AI, kandydaci na masowe zmiany, zmiany nazw |
| `hotspots.py` | Główna analiza, zapisuje JSON z danymi dla pozostałych skryptów |
| `report.py`, `query.py` | Rankingi TOP N i szczegóły obszaru |
| `quarters.py` | Kwartały, etykiety trendu, kampanie |
| `github_fetch.sh`, `fixes.py` | Dane z GitHuba (tylko odczyt) i analiza poprawek |
| `coupling.py` | Sprzężenia par i trójek, sprawdzenie plików w HEAD (`--check-head`) |
| `hubs.py` | Wspólne mianowniki i kto je zmienia |

```bash
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out /tmp/hotspots.json
python -I context/map/Scripts/Terytorium/report.py /tmp/hotspots.json
python -I context/map/Scripts/Terytorium/quarters.py /tmp/hotspots.json
bash context/map/Scripts/Terytorium/github_fetch.sh /tmp/gh Sonarr/Sonarr 2025-11-28
python -I context/map/Scripts/Terytorium/fixes.py /tmp/hotspots.json --gh /tmp/gh
python -I context/map/Scripts/Terytorium/coupling.py /tmp/hotspots.json --check-head
python -I context/map/Scripts/Terytorium/hubs.py /tmp/hotspots.json --inspect 10
```

## Następne kroki

- **Struktura (graf zależności):** sprawdzić, czy sprzężenia zmian mają pokrycie w importach. Dotyczy to zwłaszcza
  `Download` ↔ `MediaFiles`, v3 ↔ v5 i `Components/Form` ↔ ekrany.
- **Ludzie:** koncentracja autorstwa jest wysoka (Mark McDowall 355, Bogdan 215 z 845 commitów w oknie; migracja Redux to
  42 z 43 commitów jednej osoby). Warto to sprawdzić pod kątem wiedzy skupionej w jednej osobie.
- **`/10x-research`:** zbadać mechanizm śledzenia pobrań, kolejki oczekujących, blocklisty i ponawiania pobrań (strefa ryzyka #1).
