# Mapa projektu: Sonarr

Synteza artefaktów [1: teren](artifact-1-territory.md), [2: struktura frontendu](artifact-2-structure-frontend.md),
[2: struktura backendu](artifact-2-structure-backend.md) i [3: ludzie](artifact-3-contributors.md).
Okno: **2025-11-28 → 2026-11-28** na `develop`, stan na 2026-11-30. Tabele, metodyka i komendy są w artefaktach,
a tutaj jest tylko to, czego potrzeba do decyzji. Kolejność: gdzie żyje system → jak jest powiązany → kogo zapytać.

## 1. TL;DR

Sonarr automatycznie wyszukuje, pobiera i porządkuje odcinki seriali. Składa się z backendu w C# (.NET 10, `src/`)
i frontendu w React/TS (`frontend/src`), połączonych przez REST w dwóch równoległych wersjach (v3 i v5) oraz przez
SignalR. Sercem produktu jest łańcuch `Parser → DecisionEngine → Download → MediaFiles` (rozpoznaj release →
zdecyduj → pobierz → zaimportuj), który przez cały rok dostawał stały dopływ zmian. Najwięcej pracy w roku poszło
jednak we frontend v5: migrację Redux → react-query i redesign UI. Sam październik 2026 to 225 z 647 commitów.
Najbardziej boli śledzenie pobrań i automatyczne ponawianie. Poprawki wracają tam do tych samych plików, wszystkie
otwarte zgłoszenia `Download` dotyczą tego mechanizmu, a węzeł wszystkich pętli wywołań nie ma testu. Wiedzę trzyma
para opiekunów (Mark McDowall, Bogdan: 77% commitów ludzi), która dzieli się tematami, plus kilku wąskich ekspertów.

```mermaid
flowchart TB
  subgraph FE["frontend/src · React + TS · graf: dependency-cruiser"]
    direction TB
    SHELL["Szkielet<br/>App, Components/Page"]
    SCREENS["Ekrany<br/>Series, Activity, Settings, …"]
    KIT["UI kit<br/>Components/Form, Table, Modal, …<br/>⚠ strefa 6"]
    DATA["Domena i dane<br/>hooki react-query, store'y zustand"]
    SHELL --> SCREENS --> KIT --> DATA
  end
  subgraph BE["src/ · C# .NET 10 · graf: NDepend"]
    direction TB
    HOST["Host<br/>NzbDrone.Host, NzbDrone.Console"]
    WEB["Web<br/>Sonarr.Api.V3 + Sonarr.Api.V5 (równolegle)<br/>Sonarr.Http, NzbDrone.SignalR"]
    PLUG["Wtyczki<br/>Download/Clients, Indexers, Notifications<br/>⚠ strefa 3"]
    DOMAIN["Domena · NzbDrone.Core<br/>Parser → DecisionEngine → Download → MediaFiles, Tv<br/>⚠ strefy 1, 2, 4"]
    INFRA["Infrastruktura Core<br/>Datastore + Migration, Messaging, Configuration<br/>⚠ strefa 5"]
    COMMON["NzbDrone.Common<br/>Http, Disk<br/>⚠ strefa 3"]
    HOST --> WEB --> DOMAIN
    PLUG --> DOMAIN
    DOMAIN --> INFRA --> COMMON
  end
  DATA -. "REST + SignalR<br/>żaden graf tego nie obejmuje: unknown" .-> WEB
  classDef hot fill:#fde2e1,stroke:#c0392b,color:#000
  class KIT,PLUG,DOMAIN,INFRA,COMMON hot
```

Strzałka znaczy „zależy od”. Model warstw jest wywnioskowany z grafów, bo projekt go nie dokumentuje i nie pilnuje.
Numery stref odsyłają do [sekcji 4](#4-strefy-ryzyka).

## 2. Teren

### Duża odpowiedzialność i peryferia

- **Rdzeń: duża odpowiedzialność i stała praca.** Łańcuch w `src/NzbDrone.Core`: `Parser` (45 commitów),
  `Download` (44), `MediaFiles` (43). Udział jest równy we wszystkich kwartałach. Obok leży `Tv` (23 commity), wąski
  w aktywności, ale zależy od niego 31 obszarów.
- **Frontend v5: największa aktywność.** `Components/Page` (50), `Series/Index` (48), `Components/Form` (47),
  `Series/Details` (41). Poza `Components/Form` to praca nad wyglądem i funkcjami, a nie gaszenie pożarów
  (`Components/Page` ma 6% poprawek).
- **Peryferia, czyli kod lokalny, zmieniany przez wielu jednorazowych autorów:** 17 klientów pobierania w
  `Download/Clients/*` (rdzeń `Download` nie zna żadnego z nich), pliki luzem w `Components` (mediana domknięcia:
  1 plik), tłumaczenia na 44 języki (bot Weblate), CI i automatyzacja zgłoszeń.

### Moduły głębokie i płytkie

Moduł głęboki ma mały interfejs i dużo zachowania pod spodem. Płytki moduł wystawia wnętrze, a inni używają go wprost.

| Głębokie (granica się trzyma) | Płytkie lub przeciekające (wnętrze jest kontraktem) |
|---|---|
| `Common/Http` za `IHttpClient`: 19 obszarów, 0 użyć wnętrza poza 2 portami i enumem. Kontrakt błędów jest jednak dziurawy (strefa 3). | `Download/TrackedDownloads`: publiczny de facto, czyta go 8 obszarów, w tym `QueueController` w obu API. |
| `Tv` za `ISeriesService`/`IEpisodeService`: 102 krawędzie z 18 obszarów, 0 do klas serwisów. | `Parser/Model`: nie wynik parsera, tylko model całego łańcucha (19 obszarów, 544 krawędzie). |
| `Download/Pending` za `IPendingReleaseService` (wyjątek: SQL housekeeperów). | `MediaFiles/EpisodeImport`: jego wnętrze jest częścią kontraktu `Download` → `MediaFiles`. |
| UI kit frontendu: 0 importów ekranów i szkieletu. | `Components/Form/FormInput.tsx`: rejestr kontrolek, 63 importujących, 245 zależnych pośrednio. |
| Rdzeń `Download`: 0 zależności od konkretnych klientów. | Wnętrza ekranów frontendu: 40 importów do środka cudzego ekranu (np. `QueueDetailsProvider.tsx`). |

### Gdzie katalogi nie odpowiadają realnej aktywności

- **`App` i `Components/Page` to jeden moduł w dwóch folderach.** Mają 69% wspólnych commitów, a graf to potwierdza.
- **Kod szkieletu leży w folderach niższych warstw.** `Helpers/Hooks/useAppPage.ts` to bramka startu aplikacji
  z 11 hookami danych, a odpowiada za 11 z 12 złamań granicy warstw. `Components/SignalRListener.tsx` leży w UI kicie.
- **Ukryty węzeł we wnętrzu ekranu.** `Activity/Queue/Details/QueueDetailsProvider.tsx` ma 15 importujących z 4
  funkcji i nie zmienił się razem z żadnym z nich.
- **W folderze `Parser/` są dwie warstwy:** czyste parsowanie tekstu i dopasowanie do bazy (`ParsingService` →
  `Tv`). Wynik parsera zależy też od pomocników spoza folderu (`MediaFiles.FileExtensions`, `Organizer`).
- **`Api.V3` i `Api.V5` to osobne projekty, ale jedna jednostka zmiany** (88–100% wspólnych commitów, sekcja 3).
- **Migracje leżą w infrastrukturze, ale wołają kod domeny.** Housekeepery w `Housekeeping/` piszą SQL na
  tabelach innych obszarów.
- **Najczęściej zmieniany obszar roku już nie istnieje.** Redux (`Store`, `App/State`) usunięto, a typy z `typings/`
  przeniesiono do hooków `Settings/*/use*.ts`. Historia urywa się w starym miejscu.
- **Foldery nazywają się `NzbDrone.*`, a assembly `Sonarr.*`** (np. `src/NzbDrone.Core/Sonarr.Core.csproj`).
  Raporty NDepend używają nazw assembly.

### Aktywność w czasie

| Kwartał okna | Commity | Nacisk |
|---|---|---|
| K1 (≈ XII–II) | 130 | migracja Redux → react-query (18% udziału), API v5 |
| K2 (≈ III–V) | 120 | wygaszanie Reduxa (9%), API v5 (13%, głównie `Api.V5/Series`) |
| K3 (≈ VI–VIII) | 86 | dostępność (17%), koniec migracji, ekrany klientów pobierania |
| K4 (≈ IX–XI) | 311 | redesign v5 (wszedł 2026-09-25), poprawki (40%), mobile, OIDC i bezpieczeństwo logowania, paczki wielosezonowe |

Rdzeń backendu ma stały udział przez wszystkie kwartały. Skoku w K4 nie da się jeszcze odróżnić od trendu. Według daty
napisania commitów (a nie wejścia na `develop`) redesign wypada w K2–K3.

## 3. Realne powiązania

**Skąd to wiem:** **git** oznacza wspólne commity w oknie. **Graf** oznacza importy (dependency-cruiser, frontend)
albo typy i wywołania metod (NDepend, backend). **Brak grafu** oznacza obszar, którego żadne narzędzie nie objęło.
To jest `unknown`, a nie „brak powiązań”.
**Rodzaj zmiany:** **ręczna** (ktoś edytuje obie strony), **regeneracja** (drugą stronę dogenerowuje narzędzie albo
bot, więc jest tania), **ukryta** (druga strona zmienia zachowanie, choć nikt jej nie edytuje).

```mermaid
flowchart LR
  PARSER["Parser + Parser.Model"]
  DEC["DecisionEngine"]
  DL["Download<br/>monitor, TrackedDownloads, Pending"]
  MF["MediaFiles<br/>import"]
  TV["Tv"]
  MIG["Datastore/Migration"]
  HK["Housekeepers"]
  HTTP["Common/Http<br/>dyspozytor"]
  CL["Download/Clients"]
  V3["Api.V3"]
  V5["Api.V5"]
  FE["frontend/src"]
  PARSER ==>|"git + graf"| DEC
  DEC ==>|"git + graf"| DL
  DL ==>|"git 21% · graf: 40 krawędzi"| MF
  MF ==>|"graf: 65 krawędzi"| DL
  MF -->|"graf: pętla przez Tv"| TV
  MIG -->|"graf + git"| PARSER
  HK -.->|"SQL w stringach: poza grafem"| DL
  CL -->|"tylko graf · git: 0 wspólnych"| HTTP
  V3 -.->|"git 88–100% · graf: 0 krawędzi"| V5
  V3 -->|"graf"| DL
  V5 -->|"graf"| DL
  FE -.->|"brak grafu: unknown"| V5
```

### Co naprawdę zmienia się razem

| Powiązanie | Git | Graf | Rodzaj zmiany | Skąd wiem |
|---|---|---|---|---|
| Pobranie ↔ import (`Download` ↔ `MediaFiles`) | 9 wspólnych, 21% | jedyna para aktywnych obszarów bez kierunku (40 / 65 krawędzi), pętla wywołań przez 5 serwisów | ręczna | git + graf |
| Łańcuch `Parser` → `DecisionEngine` → `Download` → `MediaFiles` | trójka z `Parser` i `MediaFiles`: 5 commitów | `Parser.Model` niesie dane przez cały łańcuch | ręczna | git + graf |
| Szkielet `App` + `Components/Page` | 9, 69% | jeden moduł | ręczna | git + graf |
| `Components/Form` → ekrany | bez stałego partnera, 30% commitów przekrojowych | `FormInput.tsx` jako rejestr, splot runtime z `FileBrowser` i `Table` | ręczna | git + graf |
| Lista seriali ↔ dane (`Series/useSeries.ts`, `seriesOptionsStore.ts`) | `Series` + `Series/Index`: 9, 38% | `useSeries.ts` to węzeł dla 10 funkcji | ręczna | git + graf |
| **`Api.V3` ↔ `Api.V5`** (ustawienia ogólne, push release'ów) | 88–100% | **0 krawędzi** między wersjami; obie używają 84 z 90 typów Core | **ręczna, podwójna.** `openapi.json` obu wersji dogenerowuje bot | git. Graf pokazuje tylko, że łączy je kontrakt Core, a nie wspólny kod |
| Migracje → bieżący kod domeny | migracja 163 poprawiana 2 razy przez zmiany w domenie | 7 migracji woła `Parser`, `VideoFileInfoReader`, `FileExtensions` i inne | ukryta: edytujesz domenę, a zmienia się wynik migracji | graf + git |
| Dyspozytor HTTP → klienci pobierania | **0 wspólnych** (5 commitów dyspozytora, 19 klientów) | 18 typów `Download` polega na wyjątkach, które przechodzą przez fasadę | ukryta | tylko graf; jedna historyczna regresja (2021 → 2023) |
| Wnętrza ekranów ↔ inne funkcje (`QueueDetailsProvider.tsx`, `QualityProfileName.tsx` → `SeriesDetails.tsx`) | 33 z 55 par nigdy razem | 40 importów do wnętrza cudzego ekranu | ukryta | tylko graf |
| Housekeepery → `PendingReleases` i inne tabele | — | **poza grafem:** SQL w stringach, NDepend widzi tylko „używa Dappera” | ukryta | `grep` po nazwach tabel; zależności przez kolumny (`SqlBuilder`) to unknown |
| **Frontend ↔ backend** (REST v5, 21 rodzajów wiadomości SignalR) | ślad pośredni: `Series/Index` ↔ filtry API v5 | **brak grafu:** żadne narzędzie nie widzi obu stosów naraz, kontrakt SignalR istnieje tylko w typach TS | ręczna: w `package.json` nie ma generatora typów z `openapi.json` | **unknown** |
| `en.json` ↔ 49% obszarów | 103 commity | `translate.ts` ma fan-in 387, ale klucze to stringi, a nie importy | ręczna, ok. 2 linie na zmianę; 44 pozostałe języki synchronizuje bot | git |
| `Parser.cs` ↔ `ParserTests/` | testy doliczone do modułu | — | ręczna, ale to wzorzec pracy: nowy format nazwy to nowy przypadek testowy | git |

### Cykle

- **Frontend: jedyny cykl runtime w repo to splot 9 plików** `Components/Form` ↔ `FileBrowser` ↔ `Table`.
  `componentMap` w `FormInput.tsx:64` buduje się przy ładowaniu modułu. Aplikacja działa, bo wchodzi do splotu przez
  `Page.tsx`. Inne pierwsze wejście (także w teście) daje `ReferenceError` (TDZ). dependency-cruiser oznacza jako
  runtime tylko 1 z 11 krawędzi splotu [graf + odtworzenie w Node].
- **Backend: 0 cykli assembly.** Jest 5 pętli wywołań: wszystkie w `Download` zamykają się w
  `DownloadMonitoringService`, a pętla `MediaFiles` ↔ `Tv` ma hamulec w `SeriesEditedService` bez testu. Do tego
  3 pętle typów i świeży cykl `Parser` ↔ `Parser.Model` z paczek wielosezonowych [graf metod NDepend]. DI i rozsyłanie
  zdarzeń są modelowane, a nie odczytane z konfiguracji, więc pętle przez zdarzenia generyczne są niewidoczne.

### Warstwy

- **Frontend:** baza → infrastruktura → domena → UI kit → ekrany → szkielet. Dolne warstwy trzymają granice prawie
  idealnie. Słabą granicą jest funkcja ↔ funkcja (134 importy, z czego 40 do wnętrza).
- **Backend:** `Common` → infrastruktura Core → domena → wtyczki → web → host. Twarde granice trzymają: assembly,
  fasada HTTP, rdzeń bez konkretnych klientów, `Tv` przez interfejsy. Złamane są dwie: wyjątki transportowe przez
  fasadę (34 typy) i infrastruktura → domena (50 krawędzi, głównie migracje).
- Żadna z tych granic nie jest pilnowana w buildzie. Kandydatki na reguły z 0 trafień leżą w artefaktach 2.

## 4. Strefy ryzyka

Każda strefa ma co najmniej dwa niezależne sygnały. Jeśli kilka sygnałów ma jedną przyczynę, przyczyna jest liczona
raz, w jednej strefie.

**1. Śledzenie pobrań i automatyczne ponawianie** (co uznać za nieudane pobranie, blocklista, kolejka oczekujących)
- **Gdzie:** `src/NzbDrone.Core/Download/TrackedDownloads/DownloadMonitoringService.cs`,
  `src/NzbDrone.Core/Download/TrackedDownloads/TrackedDownloadService.cs`,
  `src/NzbDrone.Core/Download/CompletedDownloadService.cs`, `src/NzbDrone.Core/Download/FailedDownloadService.cs`,
  `src/NzbDrone.Core/Download/RedownloadFailedDownloadService.cs`, `src/NzbDrone.Core/Download/DownloadProcessingService.cs`,
  `src/NzbDrone.Core/Download/Pending/PendingReleaseService.cs`
- **Dlaczego:** 4 warunki stopu pętli leżą w 4 klasach, a węzeł wszystkich pętli nie ma testu, więc zła zmiana daje
  powtarzane pobrania albo brak ponowienia.
- **Sygnały:**
  - git: poprawki wracają do tych samych plików;
  - GitHub: wszystkie 4 otwarte zgłoszenia `Download`, poprawki #8865 i #8563 odrzucone bez recenzji;
  - graf: 5 z 5 pętli wywołań idzie przez monitor, `TrackedDownload` czyta 8 obszarów;
  - testy: 0 z 10 kroków przez magistralę w teście, statyczny stan `_pendingReleases`;
  - poza grafem: SQL housekeepera na `PendingReleases`.

**2. Import pobranych odcinków do biblioteki, zwłaszcza import ręczny**
- **Gdzie:** `src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs`,
  `src/NzbDrone.Core/MediaFiles/EpisodeImport/ImportApprovedEpisodes.cs`,
  `src/NzbDrone.Core/MediaFiles/DownloadedEpisodesImportService.cs`
- **Dlaczego:** pobieranie i import zależą od siebie w obie strony, a `ManualImportService` skupia poprawki przy
  znikomych testach.
- **Sygnały:**
  - git: `ManualImportService` ma 13 commitów, z czego 10 to poprawki; `Download` + `MediaFiles` mają 9 wspólnych commitów;
  - graf: para bez kierunku, 15 zależności, I/O z pominięciem `IDiskProvider` (`:90`);
  - testy: 3 testy.
- Pętla import → `EpisodeImportedEvent` → monitor łączy tę strefę ze strefą 1, więc zmiany w obu oceniaj razem.

**3. Połączenia z klientami pobierania (SABnzbd, qBittorrent i 15 innych) i logowanie OIDC**
- **Gdzie:** `src/NzbDrone.Common/Http/Dispatchers/ManagedHttpDispatcher.cs`,
  `src/NzbDrone.Common/Http/HappyEyeballs/HttpHappyEyeballs.cs`, warstwa `*Proxy.cs` w
  `src/NzbDrone.Core/Download/Clients/` (np. `src/NzbDrone.Core/Download/Clients/Sabnzbd/SabnzbdProxy.cs`),
  `src/NzbDrone.Core/Download/TorrentClientBase.cs`. OIDC: `src/Sonarr.Http/Authentication/AuthenticationBuilderExtensions.cs`
- **Dlaczego:** od tego, który wyjątek łapie dany klient, zależy, czy brak połączenia oznaczy go jako niedostępnego.
  Ten kontrakt nie jest nigdzie zapisany ani przetestowany.
- **Sygnały:**
  - graf: 18 typów łapie wyjątki .NET przechodzące przez fasadę, a 15 łapie tylko `WebException`;
  - git: 0 wspólnych commitów dyspozytora i klientów, regresja `4c0fe62dda` → `f946d78153`; połowa poprawek
    `Download` to integracje z klientami;
  - testy: 19 z 20 klas proxy bez testu adaptera, dyspozytor testowany tylko przez internet;
  - OIDC: kanał zwrotny ma własny `SocketsHttpHandler` i omija proxy oraz Happy Eyeballs (graf). To świeża kampania K4
    (git).

**4. Paczki wielosezonowe** (rozpoznanie i import release'u z kilkoma sezonami)
- **Gdzie:** `src/NzbDrone.Core/Parser/Parser.cs`, `src/NzbDrone.Core/Parser/Model/`,
  `src/NzbDrone.Core/MediaFiles/EpisodeImport/`, `src/NzbDrone.Core/Datastore/Migration/237_pending_releases_season_numbers.cs`,
  test `src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs`
- **Dlaczego:** świeża funkcja (IX–XI 2026) przecina cały łańcuch i ma otwarte błędy z bety v5.
- **Sygnały:**
  - GitHub: #9354 i #9364; odrzucone konkurencyjne implementacje (#8667/#8668, #8508);
  - graf: nowy cykl `Parser` ↔ `Parser.Model` (`9ad65e1e6b`), pętla typów `Episode` ↔ `EpisodeFile`;
  - testy: fixture składa 14 prawdziwych klas, czyli jest ukrytym testem integracyjnym;
  - ludzie: wiedza głównie u jednej osoby spoza rdzenia.

**5. Aktualizacja starej instalacji (migracje bazy)**
- **Gdzie:** `src/NzbDrone.Core/Datastore/Migration/`, np. `src/NzbDrone.Core/Datastore/Migration/163_mediainfo_to_ffmpeg.cs`
  i `src/NzbDrone.Core/Datastore/Migration/204_add_release_hash.cs`
- **Dlaczego:** stare migracje wołają bieżący kod domeny, więc zmiana parsera albo czytnika mediów po cichu zmienia
  wynik aktualizacji starej bazy.
- **Sygnały:**
  - graf: 7 migracji woła kod domeny;
  - git: migracja 163 poprawiana 2 razy w oknie przez zmiany w domenie, a parser zmienia się ciągle (45 commitów);
  - testy: 3 z 7 migracji;
  - ludzie: 2 recenzje na 12 PR-ów z migracjami.

**6. Formularze i ustawienia w UI oraz start aplikacji**
- **Gdzie:** `frontend/src/Components/Form/FormInput.tsx` (`componentMap`, `:64`), `frontend/src/Components/Form/PathInput.tsx`,
  `frontend/src/Components/Form/PathInputInternal.tsx`, `frontend/src/Components/FileBrowser/FileBrowserModalContent.tsx`,
  `frontend/src/Components/Table/TableOptions/TableOptionsModal.tsx`, `frontend/src/Components/Page/Page.tsx`
- **Dlaczego:** każdy formularz przechodzi przez jeden rejestr kontrolek, który jest uwikłany w jedyny cykl runtime.
  Bezpieczny start zależy od kolejności importów, a żaden test tego nie złapie.
- **Sygnały:**
  - git: 47 commitów, trend rosnący, 23% poprawek, 30% commitów przekrojowych;
  - graf: splot 9 plików, TDZ odtworzony w Node, 245 zależnych pośrednio;
  - testy: frontend nie ma testów ani runnera;
  - ludzie: zmiany dostępności w `Form` i `Table`, 20 z 37 PR-ów bez recenzji.

**Nie weszły, bo miały jeden rodzaj sygnału:**
- `Api.V3` ↔ `Api.V5`: realny podwójny koszt (sekcja 3), ale bez poprawek i zgłoszeń, więc to koszt, a nie awaria;
- `Tv` z hamulcem pętli bez testu: tylko sygnały strukturalne;
- wnętrza ekranów frontendu i dwie ścieżki do API (`requestAction` i jQuery obok `Utilities/Fetch`): tylko graf.

### Wygląda groźnie, ale nie jest

- **Redux: najczęściej zmieniany obszar roku** (43 commity, 4 z 10 najczęściej zmienianych plików, 5 z 15 par
  sprzężeń). Już nie istnieje, więc ranking pokazuje przeszłość. Została po nim tylko stara ścieżka jQuery w
  `App/appStore.ts`, `useCaptcha` i `useOAuth`. To dług, a nie ognisko.
- **`en.json` zmienia się razem z 49% obszarów.** Przyczyna jest jedna: każdy nowy tekst UI to klucz w `en.json`,
  dopisywany ręcznie (ok. 2 linie). 44 pozostałe języki synchronizuje bot Weblate. To workflow, a nie sprzężenie kodu.
  Artefakt 1 wymieniał go jako strefę ryzyka, ale ryzyko konfliktów to wniosek, a nie pomiar.
- **Regeneracja i pliki generowane.** `openapi.json` (v3 i v5) zmienia się razem z API, bo commituje go bot
  (`.github/workflows/api_docs.yml` + `scripts/docs.sh`; 32 z 33 commitów w oknie). `yarn.lock` jest generowany,
  `*.css.d.ts` zniknęły z przejściem na Vite, a masowa zmiana nazw CSS objęła 772 pliki. Artefaktów builda (`_output`,
  `dist`, `bin`, `obj`) w repo nie ma (`git ls-files`), więc żaden ranking nie jest nimi zawyżony.
- **Szkielet: 50 commitów i 69% wspólnych zmian `App` + `Page`.** To jeden moduł z 6% poprawek, który nie łamie
  granic: jest aktywny, ale nie splątany. Jego jedyne realne ryzyko, kolejność importów w `Page.tsx`, jest liczone
  raz, w strefie 6.
- **Fala poprawek UI w K4 (40%, `themes.css` 17 commitów).** To dopracowanie wyglądu po redesignie metodą prób
  i błędów, bez ani jednego zgłoszenia błędu w obszarach UI. Wygląd jest tu konfiguracją zapisaną jako kod.
- **Parser: 42% poprawek przy średniej 27%.** To normalny tryb pracy: z sieci ciągle przychodzą nowe formaty nazw,
  a każdy dostaje przypadek w `ParserTests` (1788 atrybutów). Parser nie ma pętli typów ani wywołań. Jego ryzyko
  leży na zewnątrz i jest liczone w strefach 4 i 5.
- **Hurtowe cykle i dług z narzędzi.** ND1401 widzi jeden cykl 90 przestrzeni nazw, ale na poziomie metod zostaje
  5 pętli. 40 z 53 frontendowych cykli „tylko z typów” wynika z jednej krawędzi `import type`. Część z 282 krawędzi
  `SDP` to efekt barrel files i rejestrów.
- **Ogromny fan-in rejestrów** (`translate.ts` 387, `Helpers/Props/index.js` 341, `AppRoutes.tsx`, `PageSidebar.tsx`)
  wynika z konfiguracji zapisanej jako kod i tak ma działać. `componentMap` jest wyjątkiem z powodu splotu i TDZ.
- **17 klientów pobierania z rozproszonym autorstwem** (4,3 efektywnych autorów). Jednorazowi autorzy to natura
  wtyczek, a kod jest lokalny. Ryzyko leży w kontrakcie pod nimi i jest liczone w strefie 3.
- **CI i automatyzacja repo** (ok. 40 commitów w `.github/` i `scripts/`). To podbicia .NET i akcji oraz triage
  zgłoszeń, w tym seria ok. 6 poprawek wykrywania „autopilota” w VI–VII 2026, robionych metodą prób i błędów.
  Produktu to nie dotyczy, a rankingi to odfiltrowały.
- **Wiedza w parze opiekunów (77% commitów).** To norma dla zespołu tej wielkości, a opiekunowie dzielą się tematami.

## 5. Kogo zapytać

Dopasowanie pochodzi z commitów, recenzji i PR-ów w oknie. Pokazuje to, kto ma wiedzę, a nie kto jest dostępny.
Pytania to szkic z [artefaktu 3](artifact-3-contributors.md#kogo-o-co-zapytać). Zgłoszenie albo komentarz na GitHubie
redaguje i wysyła człowiek ([`AGENTS.md`](../../AGENTS.md)).

| Strefa | Pierwszy kontakt | Drugi kontakt | Najważniejsze pytanie |
|---|---|---|---|
| 1. Śledzenie pobrań | Mark McDowall: warunki stopu, „nieudane pobranie”, Manual Interaction | Bogdan: `Pending`, stan kolejki | Które warunki stopu są zamierzone, a które to łaty? Dlaczego zamknięto #8865 i #8563? |
| 2. Import | Bogdan: import ręczny | Ion Bazan: import paczek, `MultiSeasonImportFixture` | Skąd 10 poprawek przy 3 testach? Czy `directoryInfo.Exists` w `:90` jest celowe? |
| 3. Klienci i sieć | Bogdan: fasada, dyspozytor, qBittorrent | Mark McDowall: OIDC i logowanie | Który wyjątek ma oznaczać „klient niedostępny”? Czy OIDC ma omijać proxy? Autor Happy Eyeballs (Ivan Trubach) nie jest aktywny od 296 dni, zastępuje go Bogdan |
| 4. Paczki wielosezonowe | Ion Bazan: paczki, `Parser.Model` | Mark McDowall: parser i kierunek projektu | Czy cykl `Parser` ↔ `Parser.Model` jest tymczasowy? Przed rozmową przeczytaj PR-y #8668 i #8508 |
| 5. Migracje | Bogdan: framework, migracja 163 | Mark McDowall: zmiana diakrytyków, która zmieniła starą migrację | Bieżący parser czy zamrożone kopie? Od której wersji bazy wspierana jest aktualizacja? |
| 6. Formularze i start UI | Mark McDowall: 67% commitów frontendu, architektura v5 | coopa11y: dostępność kontrolek i tabel | Czy zależność od kolejności importów w `Page.tsx` jest znana? Które zachowania `Form` i `Table` to kontrakt dostępności? |

Wiedza o redesignie jest częściowo u Berta Vanhaeke, który nie jest aktywny od 58 dni. Recenzje obojga opiekunów
częściowo to łagodzą.

## 6. Pierwszy dzień

Od szkieletu i przepływu danych do stref ryzyka. Przy każdym pliku jest powód, dla którego warto go przeczytać.

1. `frontend/src/App/AppRoutes.tsx` i `frontend/src/Components/Page/Page.tsx`: mapa ekranów produktu i szkielet.
   `Page.tsx` wyznacza też bezpieczną kolejność ładowania (strefa 6).
2. `frontend/src/Series/useSeries.ts` i `frontend/src/Components/SignalRListener.tsx`: wzorzec danych po migracji
   (react-query + store opcji) i jedyne miejsce, w którym widać, co backend wypycha do UI (21 rodzajów wiadomości).
3. `frontend/src/Components/Form/FormInput.tsx` (`:64`): rejestr wszystkich kontrolek, źródło splotu i TDZ. Przeczytaj,
   zanim dodasz kontrolkę albo przestawisz importy.
4. `src/Sonarr.Api.V5/Settings/GeneralSettingsController.cs` obok `src/Sonarr.Api.V3/Config/HostConfigController.cs`:
   jak wygląda zmiana w dwóch API naraz.
5. `src/NzbDrone.Core/Parser/Parser.cs`, `src/NzbDrone.Core/Parser/Model/RemoteEpisode.cs` i
   `src/NzbDrone.Core.Test/ParserTests/`: początek łańcucha, model niesiony przez 19 obszarów i wzorzec pracy z testami.
6. `src/NzbDrone.Core/Download/TrackedDownloads/DownloadMonitoringService.cs`, potem
   `src/NzbDrone.Core/Download/CompletedDownloadService.cs` (`:352`) i
   `src/NzbDrone.Core/Download/Pending/PendingReleaseService.cs`: węzeł pętli, warunek stopu i stan statyczny (strefa 1).
7. `src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs` (`:90`) i
   `src/NzbDrone.Core/MediaFiles/EpisodeImport/ImportApprovedEpisodes.cs`, a do nich
   `src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs`: styk pobranie → import (strefy 2 i 4).
8. `src/NzbDrone.Common/Http/Dispatchers/ManagedHttpDispatcher.cs` (`:124`, `:135`) obok
   `src/NzbDrone.Core/Download/Clients/Sabnzbd/SabnzbdProxy.cs`: niejawny kontrakt błędów (strefa 3).

Dłuższe listy na każdy stos są w artefaktach 2 ([frontend](artifact-2-structure-frontend.md#lektura-na-pierwszy-dzień-frontend),
[backend](artifact-2-structure-backend.md#lektura-na-pierwszy-dzień-backend)).

## 7. Ograniczenia

**To mapa aktywności i struktury w oknie jednego roku, a nie ocena jakości ani ważności biznesowej.**

- **Okno:** 2025-11-28 → 2026-11-28 na `develop`, według daty commita. Starsza historia (od 2010, 12 245 commitów) nie
  jest ważona. Moduły stabilne od lat mogą być krytyczne i niewidoczne w rankingach. Dyspozytor HTTP i monitor pobrań
  mają autorów, którzy nie commitują od 2017–2023.
- **Metoda:** liczone są commity ludzi po odfiltrowaniu botów, masowych zmian i plików-szumu. Liczy się commity,
  a nie linie, co zaniża objętość redesignu. Wspólny commit oznacza sprzężenie zmian, a nie zależność w kodzie.
  Krytyczność stref to wniosek z tego, czym jest produkt, a nie dane z produkcji.
- **Graf frontendu:** statyczne importy. Nie obejmuje CSS modules, dynamicznych importów ani Web Workera
  (`SeriesSearchInput.tsx`). Kolejność ładowania pochodzi z symulacji. Nie sprawdzono, jak zachowa się produkcyjny
  bundle.
- **Graf backendu:** NDepend na zbudowanych assembly, bez projektów testowych, z commita `6043407` (dla `src/` równy
  HEAD na 2026-11-30). DI i rozsyłanie zdarzeń są modelowane, a nie odczytane. ND1403/ND1404 dają 0, bo nie widzą
  `System.Data.Common`, więc to 0 znaczy „reguła ślepa”, a nie „czysto”.
- **Bez grafu, czyli `unknown`, a nie „brak powiązań”:** styk frontend ↔ backend (REST i SignalR), SQL w stringach,
  klucze tłumaczeń, CSS i motywy, skrypty i CI, konfiguracja DryIoc, różnice SQLite ↔ Postgres.
- **Testy:** „ma test” znaczy, że istnieje fixture z danym subjectem, a nie że gałęzie są pokryte. Nie mierzono, czy
  pętle powtarzają się w działaniu. Kod na to pozwala, a mapa pokazuje warunki, które je zamykają.
- **Ludzie:** commity i recenzje nie mówią nic o dostępności. Komentarze w dyskusjach i kanały poza GitHubem są
  niewidoczne, a dopasowanie loginu do osoby to heurystyka. Dane z GitHuba zmieniają się w czasie.
- **Udział AI:** 0 śladów agenta to dolna granica, bo projekt usuwa atrybucję.
- **Mapa nie mówi nic o:** bezpieczeństwie (poza obejściem proxy przez OIDC), wydajności, priorytetach produktowych,
  różnicach mapperów v3 i v5 ani pełnym kontrakcie SignalR. To pytania do `/10x-research`, przy czym kontrakt SignalR
  jest pierwszy w kolejce.
