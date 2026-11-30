# Obszary do kontaktu z kontrybutorami

Które obszary z artefaktów 1–2 wymagają rozmowy z ludźmi, bo dowody z narzędzi tu się kończą. Kto pracował w
każdym z nich, jest w [`linia-wsparcia.md`](linia-wsparcia.md).

- **Wejście:** [`artifact-1-territory.md`](../../artifact-1-territory.md),
  [`artifact-2-structure-frontend.md`](../../artifact-2-structure-frontend.md),
  [`artifact-2-structure-backend.md`](../../artifact-2-structure-backend.md).
- **Kryterium wyboru:** obszar trafia na listę, gdy spełnia trzy warunki naraz:
  - dowody pokazują ryzyko, ale nie pokazują intencji (dlaczego jest tak, a nie inaczej, i czy tak ma zostać);
  - wiedza leży u 1–2 osób albo u autorów, którzy już nie commitują;
  - artefakty oznaczają go jako niewiadomą.
- **Poza zakresem:** pytania, na które da się odpowiedzieć z kodu (kontrakt SignalR, mappery v3/v5). To nie
  jest temat rozmowy.

## 1. Pętla monitora pobrań i śledzenie pobrań

`src/NzbDrone.Core/Download/TrackedDownloads` + `Download/Pending` oraz `CompletedDownloadService`, `FailedDownloadService`,
`RedownloadFailedDownloadService`, `DownloadProcessingService`.

- **Dowody:**
  - strefa ryzyka #1 w artefaktach 1 i 2-backend;
  - 4 warunki stopu w 4 klasach, rozpięte na 2 komendy i 3 zdarzenia;
  - węzeł pętli (`DownloadMonitoringService`) bez testu;
  - wszystkie 4 otwarte zgłoszenia `Download` dotyczą tego mechanizmu.
- **Czego narzędzia nie pokażą:**
  - powodów odrzucenia PR-ów z poprawkami (artefakt 1 zna tylko etykiety);
  - tego, czy pętle faktycznie się powtarzają w działającej aplikacji (artefakt 2: częstość niemierzona).
- **Pytania:**
  - Który warunek stopu jest zamierzony, a które to łaty: `CompletedDownloadService.cs:352`,
    `DownloadProcessingService.cs:62`, `RedownloadFailedDownloadService.cs:41`?
  - Dlaczego zamknięto PR-y z poprawkami śledzenia (#8865, #8563): zły kierunek czy zły kod?
  - Czy statyczny `_pendingReleases` w `PendingReleaseService` jest celowy?
  - Czy znane są przypadki powtarzanych pobrań albo brakującego ponowienia?

## 2. Kontrakt błędów `IHttpClient`, proxy klientów pobierania, OIDC

`src/NzbDrone.Common/Http`, `src/NzbDrone.Core/Download/Clients`, `src/Sonarr.Http/Authentication`.

- **Dowody:**
  - kontrakt błędów jest niejawny: 15 typów łapie tylko `WebException`, a dyspozytor przepuszcza `HttpRequestException`;
  - dyspozytor i 38 plików klientów mają 0 wspólnych commitów;
  - raz już to pękło: `4c0fe62dda` (2021) → `f946d78153` (2023);
  - kanał zwrotny OIDC ma własny `SocketsHttpHandler` i omija proxy Sonarra oraz Happy Eyeballs.
- **Czego narzędzia nie pokażą:**
  - czy kontrakt jest zamierzony;
  - czy pominięcie proxy przez OIDC to decyzja, czy przeoczenie;
  - jaki wyjątek wychodzi z `ConnectCallback` (`HttpHappyEyeballs.cs:31`, artefakt 2: nie testowano).
- **Pytania:**
  - Czy przepuszczanie `HttpRequestException` jest celowe?
  - Który wyjątek ma oznaczać „klient niedostępny”?
  - Czy OIDC ma pomijać ustawienia proxy Sonarra?
  - Czy testowanie dyspozytora tylko przez `httpbin.servarr.com` to świadoma decyzja?

## 3. Paczki wielosezonowe na styku `Parser` → `Download` → `MediaFiles`

`src/NzbDrone.Core/Parser` (w tym `Parser/Model`), `MediaFiles/EpisodeImport` (w tym `ManualImportService`) i
commity o paczkach wielosezonowych w pozostałych folderach.

- **Dowody:**
  - funkcja z IX–XI 2026 z 2 otwartymi zgłoszeniami z bety (#9354, #9364);
  - świeży cykl `Parser` ↔ `Parser.Model` (`9ad65e1e6b`);
  - `MultiSeasonImportFixture` składa 14 prawdziwych klas, więc jest ukrytym testem integracyjnym;
  - `ManualImportService.cs`: 13 commitów, z tego 10 poprawek, i 3 testy.
- **Czego narzędzia nie pokażą:**
  - docelowego modelu: projekt jest w ruchu, więc intencję zna autor, a nie kod;
  - powodów, dla których odrzucono dwie konkurencyjne implementacje.
- **Pytania:**
  - Czy cykl jest tymczasowy?
  - Jaki jest docelowy model relacji odcinek ↔ plik dla paczek?
  - Czy `MultiSeasonImportFixture` ma być testem integracyjnym?
  - Co blokuje zgłoszenia z bety?

## 4. Migracje bazy wołające kod domeny

`src/NzbDrone.Core/Datastore/Migration`.

- **Dowody:**
  - 7 migracji woła `Parser.Parser`, `LanguageParser`, `VideoFileInfoReader` i podobne klasy, a testy mają 3 z nich;
  - w oknie `163_mediainfo_to_ffmpeg.cs` zmieniono 2 razy z powodu zmian w domenie.
- **Czego narzędzia nie pokażą:**
  - czy to zasada, czy przypadek;
  - ilu użytkowników aktualizuje stare bazy.
- **Pytania:**
  - Czy stare dane mają celowo dostawać nowe reguły parsera, czy migracje powinny mieć zamrożone kopie kodu?
  - Od jakiej wersji bazy wspierana jest aktualizacja?

## 5. Frontend v5: `FormInput`/`componentMap`, szkielet aplikacji, ścieżki do API

`frontend/src/Components/Form`, `Components/FileBrowser`, `Components/Table`, `Components/Page`, `App`,
`Helpers/Hooks/useAppPage.ts`, `Components/SignalRListener.tsx`, `Utilities/requestAction.js`, `Utilities/Fetch`.

- **Dowody:**
  - jedyne cykle runtime w repo;
  - start aplikacji zależy od kolejności importów w `Page.tsx` (TDZ);
  - `appStore` idzie do API przez `requestAction` (jQuery), choć importuje je pod nazwą `fetchJson`;
  - frontend nie ma testów.
- **Czego narzędzia nie pokażą:**
  - czy zależność od kolejności importów jest znana;
  - czy produkcyjny bundle (Rolldown) też ma TDZ (artefakt 2: niewiadoma);
  - czy stara ścieżka jQuery to decyzja.
- **Pytania:**
  - Czy zależność od kolejności importów w `Page.tsx` jest znana i ktoś jej pilnuje?
  - Czy jQuery w `appStore`, `useCaptcha` i `useOAuth` zostało celowo?
  - Czy zapadła decyzja w sprawie runnera testów frontendu?
  - Dlaczego po migracji na React Router v7 aplikacja importuje jednocześnie `react-router` i `react-router-dom`?

## Poza top 5

- **`Api.V3` ↔ `Api.V5`:** zostaje jedno pytanie o strategię (do kiedy utrzymywać v3). Odpowiedź może być w
  roadmapie upstreamu. Ryzyka pęknięcia nie ma, bo między wersjami jest 0 krawędzi.
- **Kontrakt SignalR i mappery zasobów v3/v5:** da się je sprawdzić w kodzie.

## Autorzy sprzed okna

Pierwotny projekt dwóch miejsc ze stref ryzyka mają autorzy bez commitów w oknie. Nie są linią wsparcia, ale
tłumaczą, dlaczego wiedzy o intencji nie ma u nikogo z obecnego zespołu.

| Plik | Autorzy w całej historii | Ostatni commit |
|---|---|---|
| `src/NzbDrone.Common/Http/Dispatchers/ManagedHttpDispatcher.cs` | Taloth Saldono 22, Bogdan 8, Qstick 5 (`4c0fe62dda` „Use modern HttpClient”), Lloyd Sparkes 5 | Taloth Saldono 2022-03, Qstick 2023-07, Lloyd Sparkes 2017-04 |
| `src/NzbDrone.Core/Download/TrackedDownloads/DownloadMonitoringService.cs` | Mark McDowall 9, Taloth Saldono 4, Keivan Beigi 4 | Keivan Beigi 2017-02 |
