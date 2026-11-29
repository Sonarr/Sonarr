# Nacisk pracy kwartał po kwartale — ostatnie 12 miesięcy

- **Okno:** 2025-11-28 → 2026-11-28
- **Dane:** te same 647 commitów i te same obszary co w [NajczęściejZmienianeObszary.md](NajczęściejZmienianeObszary.md); te same filtry szumu, botów i masowych zmian
- **Data commita:** wejście na `develop`; dla kontroli liczone też po dacie napisania commita
- **Data analizy:** 2026-11-28
- **Skrypt:** [`context/map/Scripts/Terytorium/quarters.py`](../../Scripts/Terytorium/quarters.py)

## Jak czytać

- **Kwartały** to cztery równe, 3-miesięczne odcinki liczone od początku okna, a nie kwartały kalendarzowe:
  K1 = 2025-11-28 – 2026-02-27, K2 = 2026-02-28 – 2026-05-27, K3 = 2026-05-28 – 2026-08-27,
  K4 = 2026-08-28 – 2026-11-28. Historia jest dłuższa niż 12 miesięcy, więc podział na miesiące nie był potrzebny.
- **Udział zamiast liczby.** Kwartały mają bardzo różną liczbę commitów (130 / 120 / 86 / 311). Po surowych liczbach
  prawie każdy obszar wyglądałby na rosnący w K4. Dlatego etykiety liczę z **udziału obszaru w commitach kwartału**,
  a w tabelach podaję „liczba (udział)”.
- **Etykiety** (E = średni udział w K1–K2, L = w K3–K4):
  - **wygasający:** udział w K4 ≤ połowa E, a L ≤ 0,6·E;
  - **rosnący:** L ≥ 1,5·E, udział podniesiony już w K3 (≥ 1,2·E) i niespadający w K4;
  - **sezonowy:** jeden kwartał ma co najmniej dwa razy większy udział niż średnia pozostałych;
  - **stały:** wszystko inne. Obszar może mieć skok w liczbach, ale jego udział rośnie razem z całym projektem.
- **Kontrola.** Te same etykiety policzyłem po dacie napisania commita. Gdy wychodzi inaczej, piszę to w uwagach.

## Jak przesuwał się nacisk

| Kwartał | Commity | Główni autorzy | Co dominowało |
|---|---|---|---|
| **K1** (XII–II) | 130 | Mark McDowall 90, Bogdan 26 | **Przebudowa fundamentów:** migracja stanu frontendu z Reduxa na react-query (24 commity, 18%) i budowa API v5 (17, 13%). Sama warstwa Redux to 22% commitów kwartału. |
| **K2** (III–V) | 120 | Mark McDowall 54, Bogdan 44 | **Dalsza przebudowa:** kolejne endpointy API v5 i przejście na `TypedResults` (16, 13%), dalsza migracja Reduxa (11, 9%), nowe filtry listy seriali. |
| **K3** (VI–VIII) | 86 | Bogdan 30, Mark McDowall 28, coopa11y 15 | **Najcichszy kwartał, okres przejściowy.** Migracja kończy się commitem „Goodbye Redux” (2026-06-20). Rusza kampania dostępności (15 commitów, 17%), a backend pobierania i importu dostaje serię poprawek. Redesign v5 powstawał w tym czasie obok: commity Berta Vanhaeke są napisane między 2026-05-23 a 2026-07-27. |
| **K4** (IX–XI) | 311 | Mark McDowall 155, Bogdan 57, Ion Bazan 25, coopa11y 22 | **Wejście v5 do bety: 48% commitów roku**, z czego 225 w samym październiku. Po kolei: 2026-09-25 wchodzi redesign v5 (10 commitów naraz), 2026-10-12 workflowy pod betę v5, potem fala poprawek i dopracowania (124 commity, 40%). Do tego dostępność (23), mobile (18), logowanie i bezpieczeństwo (14: OIDC, blokada po nieudanych logowaniach, liczba iteracji wg zaleceń OWASP) i paczki wielosezonowe (11). W listopadzie (do 28.11) tempo spada do 41 commitów. |

## Kampanie w czasie

Kampanie to rodziny tematów commitów (wyrażenia regularne w `quarters.py`); jeden commit może należeć do kilku.
„Poprawki błędów i dopracowanie” to szeroka rodzina wszystkich `Fix`/`Fixed:` i poprawek wyglądu, a nie jedna kampania.

| Kampania | K1 | K2 | K3 | K4 | Kto i kiedy |
|---|---|---|---|---|---|
| Migracja Redux → react-query | 24 (18%) | 11 (9%) | 5 (6%) | 0 | Prawie wyłącznie Mark McDowall; od XI 2025 do „Goodbye Redux” 2026-06-20 |
| API v5 — nowe endpointy | 17 (13%) | 16 (13%) | 2 (2%) | 1 (0%) | Mark McDowall (endpointy, XI 2025 – V 2026), Bogdan (`TypedResults`, IV–V 2026) |
| Redesign UI v5 | 0 | 0 | 0 | 11 (4%) | Bert Vanhaeke; napisany V–VII 2026, wszedł 2026-09-25 |
| Dostępność (a11y) | 2 (2%) | 2 (2%) | 15 (17%) | 23 (7%) | coopa11y (37 z 42 commitów); I – XI 2026 |
| Mobile / responsywność | 0 | 2 (2%) | 1 (1%) | 18 (6%) | Mark McDowall (19 z 21); IV – X 2026 |
| Logowanie i bezpieczeństwo | 3 (2%) | 1 (1%) | 0 | 14 (5%) | Mark McDowall, Bogdan; OIDC 2026-09-15, potem utwardzanie logowania |
| Paczki wielosezonowe | 0 | 1 (1%) | 2 (2%) | 11 (4%) | Głównie Ion Bazan; IX – XI 2026 |
| Build i zależności | 3 (2%) | 3 (2%) | 1 (1%) | 4 (1%) | Stałe tło |
| Poprawki błędów i dopracowanie | 33 (25%) | 29 (24%) | 37 (43%) | 124 (40%) | Wszyscy; udział rośnie po wejściu redesignu |

## Obszary: kwartały i etykiety

Wiersze 1–10 to roczny TOP 10 modułów. Wiersze 11–14 są spoza rocznej dziesiątki, ale weszły do TOP 5 któregoś kwartału.

| # | Obszar | K1 | K2 | K3 | K4 | Etykieta | Kampania przy skoku / uwagi |
|---|---|---|---|---|---|---|---|
| 1 | `frontend/src/Components/Page` | 10 (8%) | 4 (3%) | 4 (5%) | 32 (10%) | **stały** | Skok w K4 widać w liczbach, ale udział jest niewiele wyższy niż w K1. Za skokiem stoi wejście redesignu v5 (6 commitów: nagłówek, sidebar, kontenery) i dopracowanie pod mobile (przyklejony nagłówek, zwijany sidebar na urządzeniach dotykowych). |
| 2 | `frontend/src/Series/Index` | 12 (9%) | 9 (8%) | 2 (2%) | 25 (8%) | **stały** | Szczyt udziału w K1 to migracja na react-query (5 z 12: „Use react-query for series / commands / UI settings”). W K3 dołek, w K4 redesign i poprawki widoku biblioteki. |
| 3 | `frontend/src/Components/Form` | 7 (5%) | 6 (5%) | 6 (7%) | 28 (9%) | **rosnący** (niepewny) | Wzrost niesie K4: redesign v5 (7 z 28) i poprawki kontrolek (14 z 28: selecty, pola ścieżek, etykiety). Po dacie napisania wychodzi **stały**, ze szczytem w K3, kiedy powstawał redesign. |
| 4 | `src/NzbDrone.Core/Parser` | 13 (10%) | 7 (6%) | 7 (8%) | 18 (6%) | **stały** | Najrówniej rozłożony moduł backendu. W K4 kampania paczek wielosezonowych (7 z 18, głównie Ion Bazan). |
| 5 | `src/NzbDrone.Core/Download` | 6 (5%) | 7 (6%) | 9 (10%) | 22 (7%) | **stały** | Szczyt udziału w K3 to poprawki integracji z klientami (7 z 9, głównie Bogdan: qBittorrent, ponowne pobrania). W K4 nowe opcje Transmission i qBittorrent oraz paczki wielosezonowe. |
| 6 | `frontend/src/Store` + `App/State` (Redux) ✝ | 28 (22%) | 11 (9%) | 4 (5%) | 0 | **wygasający** | **Kampania: migracja Redux → react-query** (24 z 28 commitów K1 to „Use react-query for …”). Zakończona usunięciem całej warstwy („Goodbye Redux”, 2026-06-20). |
| 7 | `src/NzbDrone.Core/MediaFiles` | 9 (7%) | 5 (4%) | 9 (10%) | 20 (6%) | **stały** | Szczyt udziału w K3 to poprawki importu i odczytu media info (6 z 9, głównie Bogdan). W K4 import paczek wielosezonowych. |
| 8 | `frontend/src/Series/Details` | 6 (5%) | 7 (6%) | 3 (3%) | 25 (8%) | **stały** | Skok w K4 (22 commity w październiku): redesign v5 (4) i dopracowanie strony serialu (8 z 25: ikony, etykiety, małe ekrany), m.in. „New: Redesigned episode details”. Udział nie przekracza progu skoku. |
| 9 | `frontend/src/Components` (pliki luzem) | 6 (5%) | 8 (7%) | 7 (8%) | 19 (6%) | **stały** | Szczyt udziału w K3 to **kampania dostępności** (4 z 7: etykiety dla czytników ekranu, nazwane landmarki stron). |
| 10 | `frontend/src/Settings/Profiles` | 6 (5%) | 9 (8%) | 5 (6%) | 19 (6%) | **stały** | Szczyt udziału w K2 to migracja profili na react-query (5 z 9: Delay Profiles, Custom Formats, Import Lists). W K4 poprawki edytora profili jakości. |
| 11 | `frontend/src/Helpers/Hooks` | 12 (9%) | 9 (8%) | 1 (1%) | 10 (3%) | **wygasający** | Ta sama migracja Redux (9 z 12 w K1): hooki takie jak `useAppPage` przejmowały rolę store'u. Po migracji udział spada do 1–3%. |
| 12 | `src/NzbDrone.Core/Datastore` | 11 (8%) | 8 (7%) | 3 (3%) | 12 (4%) | **stały** (na granicy) | W drugiej połowie roku udział spadł o połowę i do progu „wygasający” brakuje bardzo niewiele. Po dacie napisania wychodzi **wygasający**. W K1 m.in. .NET 10 i FluentMigrator 7.2 (3 z 11). |
| 13 | `src/Sonarr.Api.V5/Series` | 5 (4%) | 10 (8%) | 0 | 10 (3%) | **sezonowy** | Skok w K2: nowe funkcje listy seriali (filtry po jakości pliku i typie release'u, kraj pochodzenia — 5 commitów „New:”) oraz przejście API v5 na `TypedResults` (Bogdan). Po dacie napisania wychodzi **wygasający**. |
| 14 | `frontend/src/Settings/DownloadClients` | 3 (2%) | 2 (2%) | 7 (8%) | 8 (3%) | **sezonowy** | Skok w K3, kiedy nałożyły się dwie kampanie: migracja klientów pobierania na react-query (2026-05-30) i etykiety dostępności (coopa11y). Ta sama etykieta po obu datach. |

## Pliki z rocznego TOP 10

Przy 15–25 commitach na plik pojedynczy commit mocno przesuwa udział, więc etykiety plików są słabsze niż etykiety obszarów.

| Plik | K1 | K2 | K3 | K4 | Etykieta | Uwagi |
|---|---|---|---|---|---|---|
| `frontend/src/App/State/SettingsAppState.ts` ✝ | 12 | 10 | 3 | 0 | **wygasający** | Migracja Redux; ostatnia zmiana w VI 2026. |
| `frontend/src/Store/Actions/settingsActions.js` ✝ | 11 | 10 | 3 | 0 | **wygasający** | Jak wyżej. |
| `src/NzbDrone.Core/Parser/Parser.cs` | 6 | 3 | 3 | 11 | **stały** | W K4 paczki wielosezonowe. |
| `frontend/src/Series/Details/SeriesDetails.tsx` | 5 | 3 | 2 | 12 | **stały** | W K4 redesign i październikowe poprawki. |
| `frontend/src/App/State/AppState.ts` ✝ | 15 | 0 | 2 | 0 | **wygasający** | Zmieniany prawie wyłącznie w XI–XII 2025 („Clean up AppState”), usunięty w VI 2026. |
| `frontend/src/Styles/Themes/themes.css` | 0 | 0 | 0 | 17 | **sezonowy** (koniec okna) | Powstał z redesignem v5 (2026-09-25, 8 commitów). Potem jedna fala dopracowania jasnego motywu, kontrastu i trybu dla daltonistów (9 commitów, 10–20.10). Po dacie napisania też sezonowy. |
| `frontend/src/Activity/Queue/QueueRow.tsx` | 5 | 4 | 1 | 6 | **stały** | — |
| `frontend/src/Series/Index/Table/SeriesIndexRow.tsx` | 3 | 5 | 0 | 8 | **sezonowy** (słaby) | Po dacie napisania wychodzi stały. |
| `frontend/src/Series/useSeries.ts` | 2 | 5 | 2 | 7 | **sezonowy** | Dwie fale: IV–V i X 2026. |
| `frontend/src/Store/Actions/index.js` ✝ | 13 | 0 | 2 | 0 | **wygasający** | Jak `AppState.ts`. |
| `src/Sonarr.Api.V5/Series/SeriesController.cs` | 3 | 4 | 0 | 8 | **sezonowy** (słaby) | Po dacie napisania wychodzi stały. |

## Wnioski

- **Nacisk przesunął się z fundamentów na produkt.** W K1–K2 przebudowywano warstwy pod spodem (stan frontendu,
  API v5), niemal w całości rękami jednego maintainera. K3 to cisza i przejście: koniec migracji, start dostępności,
  redesign powstający poza `develop`. K4 to wejście v5 do bety: redesign i fala dopracowań widocznych dla użytkownika.
- **Rdzeń backendu jest stały.** Parser, Download i MediaFiles mają podobny udział przez cały rok. Ich skoki w liczbach
  idą za ogólnym tempem projektu. Jedyna własna kampania backendu to paczki wielosezonowe w K4.
- **Wygasają rzeczy zakończone:** warstwa Redux z powiązanymi hookami oraz budowa API v5 (endpointy dodawano do V 2026).
- **Prawdziwie sezonowe są mniejsze obszary,** w których widać pojedynczą falę związaną z konkretną kampanią
  (`Sonarr.Api.V5/Series` w K2, `Settings/DownloadClients` w K3, `themes.css` w K4).

## Niewiadome i ograniczenia

- **K4 kończy się razem z oknem.** Skoku w ostatnim kwartale nie da się jeszcze odróżnić od początku trwałego wzrostu.
  Spadek w listopadzie (41 commitów) sugeruje, że październik był falą, ale to tylko 4 tygodnie danych.
- **Dwie daty dają różny obraz.** Data wejścia przenosi redesign v5 do K4, choć był pisany w K2–K3. Po dacie napisania
  14 commitów sprzed okna trafia do K1, a etykiety zmieniają się dla `Components/Form`, `Datastore`,
  `Sonarr.Api.V5/Series` i dwóch plików (opisane wyżej).
- **Małe liczby.** W K3 jest 86 commitów, więc jeden commit przesuwa udział o ponad 1 punkt procentowy.
  Wartości bliskie progów (`L/E`, `szczyt/reszta`) są w wyjściu skryptu.
- **Kampanie rozpoznaję po tematach commitów.** Commity o ogólnych tytułach (np. „Improve labels”) mogą trafić do złej
  rodziny albo do żadnej. Kampanię dostępności przypisuję też po autorze (coopa11y).

## Jak odtworzyć

Z katalogu głównego repo (Git Bash):

```bash
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out /tmp/hotspots.json
python -I context/map/Scripts/Terytorium/quarters.py /tmp/hotspots.json                 # data wejścia na develop
python -I context/map/Scripts/Terytorium/quarters.py /tmp/hotspots.json --by author     # kontrola: data napisania
```

Nazwy kampanii i uwagi w tabelach dopisałem ręcznie na podstawie przykładowych tematów, które wypisuje skrypt.
