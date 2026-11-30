# Linia wsparcia: kto pracował w obszarach do kontaktu

Kluczowi kontrybutorzy 5 obszarów z [`obszary-do-kontaktu.md`](obszary-do-kontaktu.md) w oknie mapy, z
aktywnościami pogrupowanymi tematycznie. Skrypt: [`Scripts/Contributors/contributors.py`](../../Scripts/Contributors/README.md).

- **Okno:** 2025-11-28 → 2026-11-22. Okno liczone jest po dacie commita na `develop`, tak jak w artefakcie 1. Data
  autora bywa starsza przy rebase.
- **Źródła:**
  - historia gita: autorzy i współautorzy (`Co-authored-by`);
  - GitHub `Sonarr/Sonarr` przez `gh`, tylko odczyt: 644 zmergowane PR-y z recenzjami i plikami, 88 zamkniętych
    bez merge'a.

## Metodyka

### Filtry

| Krok | Commity |
|---|---|
| Commity w oknie na `develop` (bez merge'y) | 853 |
| − boty: Weblate 67, „Automated API Docs update” (autor `Sonarr`) 32, dependabot 1 | −100 |
| − commity tylko z forka (`upstream/develop..develop`, lokalna praca nad mapą) | −15 |
| − masowe zmiany mechaniczne (te same 3 hashe co w `hotspots.py`) | −3 |
| − agent AI jako autor (Claude, Codex, Copilot, Cursor, Devin-AI, Gemini…) | 0 |
| **= commity ludzi** | **735** |

- **Agent jako współautor:** 0 commitów. Takie commity zostałyby w wyniku, bo zmianę prowadzi człowiek.
- **Devin Buhl** to człowiek (`Signed-off-by`), a nie agent Devin. Wzorzec agentów łapie
  `devin-ai`, a nie imię.
- **Pliki-szum** wycięte przed dopasowaniem obszaru: `*.css.d.ts`, tłumaczenia, lockfile'y.
- **GitHub:** pominięte konta oznaczone przez GitHuba jako boty (SonarrBot, ServarrAdmin, TurboTheTurtle) i
  recenzent `copilot-pull-request-reviewer`.

### Tożsamości

- **Osoba** to składowa grafu „e-mail ↔ nazwa” (union-find). Połączone:
  - Stevie Robinson i StevieTV (wspólny e-mail);
  - Kushie i kushiemoon-dev (wspólny e-mail);
  - coopa11y (2 adresy).
- **Login GitHuba → osoba** przypisany w trzech krokach:
  1. tytuł PR-a równy tematowi commita;
  2. login równy nazwie autora;
  3. commity z dnia merge'a (±1 dzień) z tymi samymi plikami, ale tylko autorów, którzy nie mają jeszcze loginu.
     Bez tego zastrzeżenia osoba mergująca przejmowała cudze PR-y.
- **Przykład:** 11 PR-ów redesignu v5 to Bert Vanhaeke (krok 3). Osoby bez commitów w oknie są oznaczone jako
  „tylko GitHub”.
- Adresy e-mail nie trafiają na wyjście.

### Obszar, temat, recenzja

- **Commit w obszarze:** dotyka pliku pasującego do reguły obszaru, testy liczą się razem z kodem. Pierwsza
  pasująca reguła daje temat pliku. Temat commita to zbiór tematów jego plików. W obszarze 3 dochodzą commity
  z „season pack” lub „multi-season” w temacie albo treści, jeśli dotykają `src/`.
- **Tagi z tematu commita** (tylko obszar 5): `#dostępność`, `#mobile`, `#wygląd`, `#migracja-TS/react-query`.
- **Rodzaj commita:** `Fixed:`/`Fix` to poprawka, `New:` to funkcja, reszta to „inne”, czyli refaktor, wydajność albo
  commity bez prefiksu.
- **PR w obszarze:** co najmniej 3 pliki obszaru albo co najmniej 20% plików PR-a. Dzięki temu PR na 100 plików nie
  trafia do każdego obszaru.
- **Recenzja:** formalne review na GitHubie od innej osoby niż autor PR-a, liczone raz na PR. Komentarzy w dyskusji
  nie liczę.
- **Efektywna liczba autorów** to 1 / Σ(udział²) liczony na commitach. 1 oznacza jedną osobę, a N oznacza N osób
  z równym udziałem.

| Obszar | Ścieżki (kod + testy) | Tematy |
|---|---|---|
| 1. Pętla monitora i śledzenie pobrań | `Core/Download/TrackedDownloads/`, `Download/Pending/`, `CompletedDownloadService*`, `FailedDownloadService*`, `RedownloadFailedDownloadService*`, `DownloadProcessingService*`, housekeepery `*PendingRelease*` | śledzenie i monitor, kolejka oczekujących, zakończone pobranie → import, nieudane pobranie i ponawianie |
| 2. Kontrakt HTTP, klienci, OIDC | `Common/Http/` (`Dispatchers/` osobno), `Core/Download/Clients/<klient>/` + `DownloadClientTests/<klient>Tests/`, `TorrentClientBase`, `UsenetClientBase`, `DownloadClientBase`, `Sonarr.Http/Authentication/` | dyspozytor, fasada `IHttpClient`, klient X, klasy bazowe, uwierzytelnianie i OIDC |
| 3. Paczki wielosezonowe | `MediaFiles/EpisodeImport/` (`Manual/`, `Specifications/`, `Aggregation/`), `DownloadedEpisodesImportService`, `Parser/` + `ParserTests/` | import ręczny, specyfikacje, agregacja, potok importu, `Parser.Model`, `ParsingService`, język i jakość, parsowanie nazw, paczki wielosezonowe |
| 4. Migracje z kodem domeny | `Datastore/Migration/` | framework migracji, migracje wołające kod domeny, nowe migracje schematu |
| 5. Frontend v5 | `Components/Form/`, `Components/FileBrowser/`, `Components/Table/`, `Components/SignalRListener`, `App/appStore`, `Utilities/requestAction`, `createAjaxRequest`, `Utilities/Fetch/`, `Store/` + `App/State/`, `Components/Page/`, `App/`, `Helpers/Hooks/useAppPage` | kontrolki formularzy, FileBrowser i Table, SignalR, ścieżki do API, wygaszanie Redux, szkielet |

- **Migracje wołające kod domeny** to 10 plików z grepa po treści w HEAD: 053, 109, 110, 163, 166, 195, 198, 203,
  204 i 237. Szukane nazwy: `Parser.Parser`, `LanguageParser`, `QualityParser`, `VideoFileInfoReader`,
  `FileExtensions`, `SeriesTitleNormalizer`.
- Grep szuka w tekście, a nie w grafie wywołań, więc lista jest szersza niż 7 migracji z artefaktu 2-backend.

## Zespół

| Osoba | Commity w oknie | Recenzje cudzych PR-ów | Uwagi |
|---|---|---|---|
| Mark McDowall | 352 | 101 | merguje wszystkie 644 PR-y |
| Bogdan | 215 | 84 | |
| coopa11y | 37 | 0 | |
| Ion Bazan | 25 | 7 | |
| Stevie Robinson | 21 | 8 | w 5 obszarach tylko 1 commit |
| Bert Vanhaeke | 11 | 1 | 11 PR-ów redesignu v5 (maj–wrzesień 2026), na `develop` od 2026-09-25 |

Mark McDowall i Bogdan mają razem 567 z 735 commitów (77%) i 185 recenzji. Pozostałe osoby mają poniżej 10
commitów. Przy rdzeniu dwóch osób skupienie wiedzy u nich to norma.

### Kto kogo recenzuje

| Autor PR-ów | PR-y | Z recenzją innej osoby | Recenzenci (liczba PR-ów) |
|---|---|---|---|
| Mark McDowall | 205 | 30 | Bogdan 28, Stevie Robinson 2, Ion Bazan 1, Bert Vanhaeke 1 |
| Bogdan | 179 | 27 | Mark McDowall 20, Ion Bazan 6, Stevie Robinson 2, inni 1 |
| coopa11y | 37 | 17 | Mark McDowall 12, Bogdan 5, Stevie Robinson 1 |
| Stevie Robinson | 21 | 6 | Mark McDowall 3, Bogdan 3, inni 1 |
| Ion Bazan | 19 | 17 | Bogdan 12, Mark McDowall 11 |
| Bert Vanhaeke | 11 | 11 | Mark McDowall 11, Bogdan 7, Stevie Robinson 2 |

- **Opiekunowie mergują własne PR-y przeważnie bez recenzji drugiej osoby** (85% PR-ów obojga). Wzajemna znajomość
  tematów pochodzi więc z kodu, a nie z recenzji.
- **Kontrybutorzy spoza pary są recenzowani przez oboje.** Wyjątek to coopa11y: 20 z 37 PR-ów bez recenzji.

## 1. Pętla monitora pobrań i śledzenie pobrań

20 commitów, 20 PR-ów, 7 recenzji, 4 autorów (efektywnie 3,2).

| Osoba | Commity (udział) | Poprawki / funkcje / inne | Z testami | Recenzje | Ostatnio | Tematy (commity) |
|---|---|---|---|---|---|---|
| Mark McDowall | 8 (40%) | 3 / 3 / 2 | 4 | 5 | 2026-11-16 | zakończone pobranie → import 6, śledzenie i monitor 2, nieudane i ponawianie 1 |
| Bogdan | 6 (30%) | 5 / 0 / 1 | 2 | 2 | 2026-11-16 | kolejka oczekujących 3, śledzenie i monitor 2, nieudane i ponawianie 1 |
| Ion Bazan | 5 (25%) | 0 / 0 / 5 | 3 | 0 | 2026-11-02 | śledzenie i monitor 3, kolejka oczekujących 2, zakończone → import 1, nieudane 1 |
| realzombee | 1 | 0 / 0 / 1 | 0 | – | 2026-04-20 | przetwarzanie (koniec śledzenia po usunięciu z klienta) |

- **Mark McDowall: kiedy pobranie jest gotowe, wymaga interwencji albo jest nieudane.**
  - Zdarzenie Manual Interaction dla niebezpiecznych rozszerzeń i logowanie tego stanu.
  - Odrzucanie torrentów, w których qBittorrent pominął pliki.
  - Ponowny import po ponownym pobraniu torrenta.
  - „Mark as Failed” dla zdarzeń bez grab.
  - Wyłączenie automatycznego importu paczek wielosezonowych (2026-03-01).
  - Odrzucanie release'ów pasujących do wielu seriali.
- **Bogdan: poprawki kolejki oczekujących i stanu śledzenia.**
  - Usuwanie z kolejki przez API v3, odświeżanie po usunięciu, wczytywanie przy RSS sync.
  - Elementy już zaimportowane, odświeżanie kolejki po zmianie klientów, oznaczanie jako nieudane.
- **Ion Bazan: paczki wielosezonowe w śledzeniu (X–XI 2026).**
  - Rozwiązywanie odcinków w paczkach, import paczek, usunięcie `SeasonNumber` z modelu.
  - Wyszukiwanie przez lookupy zamiast zagnieżdżonych pętli, sprzątanie pobrań usuniętych z klienta.

**Odrzucone PR-y:**

| # | Autor | Temat | Pliki obszaru / PR-a | Zamknięty | Recenzje |
|---|---|---|---|---|---|
| 8865 | wharris623 (tylko GitHub) | Fix TrackedDownloadAlreadyImported matching an unrelated download's import | 2 / 2 | 2026-08-08 | brak |
| 8563 | mjc (tylko GitHub) | Reuse healthy queued and paused tracked downloads | 2 / 2 | 2026-08-07 | tylko bot Copilota |
| 8514 | esp0 (tylko GitHub) | Use structured log message templates throughout | 6 / 100 | 2026-04-08 | brak |
| 8292 | TypNull | A bit of async | 11 / 100 | 2026-01-02 | Bogdan |

**Wniosek:**
- Wiedza jest podzielona tematami między trzy aktywne osoby, a nie skupiona w jednej.
- Dwie wąskie poprawki śledzenia (#8865, #8563) zamknięto bez recenzji człowieka. To te odrzucone PR-y, które
  artefakt 1 łączy ze strefą ryzyka #1. Powód zna osoba mergująca, czyli Mark McDowall.

## 2. Kontrakt błędów `IHttpClient`, proxy klientów pobierania, OIDC

48 commitów, 45 PR-ów, 24 recenzje, 16 autorów (efektywnie 4,3). To najbardziej rozproszony obszar.

| Osoba | Commity (udział) | Poprawki / funkcje / inne | Z testami | Recenzje (prośby o zmiany) | Ostatnio | Tematy (commity) |
|---|---|---|---|---|---|---|
| Bogdan | 19 (40%) | 9 / 2 / 8 | 5 | 11 (5) | 2026-11-16 | fasada `IHttpClient` 8, qBittorrent 5, dyspozytor 3, OIDC 2, Hadouken 2, Flood, Freebox, Transmission, klasy bazowe |
| Mark McDowall | 12 (25%) | 2 / 6 / 4 | 2 | 10 (4) | 2026-10-31 | uwierzytelnianie i OIDC 8, qBittorrent 3; po 2 w 13 klientach z dwóch commitów przekrojowych |
| Ion Bazan | 3 (6%) | 0 / 1 / 2 | 0 | 1 | 2026-11-22 | OIDC 1, Sabnzbd 1, fasada 1 |
| Ivan Trubach | 2 (4%) | 0 / 0 / 2 | 1 | – | 2026-01-30 | fasada 2, dyspozytor 1 |

- **Bogdan: stos HTTP i qBittorrent.**
  - Fasada i dyspozytor: `CancellationToken` w metodach async, zwalnianie `HttpRequestMessage`, Happy Eyeballs
    bez DNS dla adresów IP, Basic Auth z nie-ASCII, leniwa deserializacja JSON, parsowanie URL-i zależne od locale,
    .NET 10.
  - qBittorrent: klucz API, logowanie w wersji 5.2, ponowne użycie ciasteczek, Basic Auth, brak fałszywego
    oznaczania jako nieudane.
  - Flood, Freebox.
  - To jedyna osoba, która w oknie zmienia i dyspozytor, i klientów, czyli obie strony niejawnego kontraktu.
- **Mark McDowall: logowanie i przekrojowe zmiany klientów.**
  - OIDC (2026-09-15), Remember Me, blokada po nieudanych logowaniach, Forms domyślnie, Trusted Networks,
    porównania w stałym czasie.
  - Przekrojowo: adresy IPv6 dla wszystkich klientów, ustawienia zaawansowane, `PooledConnectionLifetime` w
    dyspozytorze, odrzucane rozszerzenia.
- **Ion Bazan:** OIDC back-channel logout, odpowiedzi SABnzbd w jednym przebiegu, deserializacja z bajtów.
- **Ivan Trubach:** wprowadzenie Happy Eyeballs (`src/NzbDrone.Common/Http/HappyEyeballs/`, 2026-01-26) i
  ograniczenie szumu w jego logach. To cały pierwotny kod tego mechanizmu. Później zmieniał go tylko Bogdan
  (2026-05-10: pominięcie DNS dla adresów IP, wywołania async). Bez aktywności od 296 dni.
- **Jednorazowi autorzy klientów i logowania** (po 1 commicie):
  - qBittorrent: acalebratliff, David Newhall II;
  - Transmission: Brian Hartvigsen;
  - Deluge: Alex;
  - rqbit: Marcel;
  - NZBGet: Ellis Nieuwpoort;
  - odrzucane rozszerzenia: Adrian;
  - OIDC: Michel Pauwels;
  - certyfikaty: Tamer Wahba;
  - logowanie z localhost: BrandenXia;
  - testy rqbit: Touchstone64;
  - Aria2: realzombee.

  To użytkownicy konkretnych klientów, którzy znają rzeczywiste zachowanie ich API.

**Odrzucone PR-y:** #8016 (JackDanger, ukośniki w ścieżkach z Transmission, recenzja rumplin), #8514 (esp0, logi
strukturalne, 25 ze 100 plików), dwa PR-y o async (#8572, #8577, autor: Bogdan, bez recenzji).

**Wniosek:**
- Pierwszy kontakt dla kontraktu błędów to Bogdan, a dla OIDC Mark McDowall.
- Pytanie o wyjątki z Happy Eyeballs ma adresata spoza rdzenia (Ivan Trubach), a zastępstwo to Bogdan.

## 3. Paczki wielosezonowe na styku `Parser` → `Download` → `MediaFiles`

66 commitów, 70 PR-ów, 25 recenzji, 14 autorów (efektywnie 3,3).

| Osoba | Commity (udział) | Poprawki / funkcje / inne | Z testami | Recenzje | Ostatnio | Tematy (commity) |
|---|---|---|---|---|---|---|
| Mark McDowall | 32 (48%) | 14 / 13 / 5 | 30 | 14, w tym 3 odrzuconych PR-ów | 2026-11-16 | parsowanie nazw 19, import ręczny 4, `ParsingService` 4, język i jakość 4, potok importu 3, paczki 2 |
| Bogdan | 16 (24%) | 11 / 2 / 3 | 5 | 9, w tym 2 odrzuconych | 2026-11-22 | import ręczny 6, agregacja 3, potok importu 3, parsowanie 2, paczki 1 |
| Ion Bazan | 7 (11%) | 0 / 0 / 7 | 7 | 1 | 2026-11-16 | paczki 6, parsowanie 6, `Parser.Model` 5, specyfikacje importu 4, `ParsingService` 3 |

- **Mark McDowall: parser i kierunek projektu paczek.**
  - Nowe formaty nazw, dopasowanie do bazy, języki i jakość. Prawie każdy commit z testem (30 z 32).
  - Decyzja „nie importować automatycznie paczek wielosezonowych” (2026-03-01).
  - Recenzent obu konkurencyjnych implementacji paczek (#8668, #8508) i 11 z 19 PR-ów autorstwa Ion Bazan.
- **Bogdan: import ręczny (`ManualImportService`).**
  - Mapowanie serialu po względnym folderze, pomijanie nieprawidłowych języków, niezdefiniowany sezon, jakość i
    języki przy wielu sezonach, wolne ładowanie przy brakującym folderze, import tylko ukończonych pobrań.
  - Wyszukiwanie paczek w HDB.
  - Recenzent 12 z 19 PR-ów autorstwa Ion Bazan.
- **Ion Bazan: cała linia paczek wielosezonowych (IX–XI 2026), każdy commit z testem.**
  - Pełny zakres sezonów w parserze, typ release'u Multi-Season Pack, wszystkie sezony w UI.
  - Rozwiązywanie odcinków w paczkach, import paczek, folder sezonu dla zagnieżdżonego anime.
  - Usunięcie `SeasonNumber` z `Parser.Model`.
- **Jednorazowi:**
  - nazwy paczek anime: Nilo Silva, Elfshot, Jonza;
  - pobieranie paczek przed emisją wszystkich odcinków: obsidianwings;
  - formaty nazw i języki: Roman Hlushchak, Marco Hillger, menes97, patrickmcbean;
  - import: ecatuogno1, felizk, Adrian.

  To ludzie, którzy znają realne nazwy release'ów, czyli testerzy przypadków brzegowych.

**Odrzucone PR-y (11):**

| # | Autor | Temat | Pliki obszaru / PR-a | Zamknięty | Recenzje |
|---|---|---|---|---|---|
| 8668 | VerleneDodds (tylko GitHub) | New: Experimental multi-season release support (opt-in) | 23 / 34 | 2026-08-28 | Mark McDowall, gavincrawford, pumalife |
| 8667 | VerleneDodds (tylko GitHub) | ten sam temat, pierwsza wersja | 23 / 34 | 2026-05-29 | brak |
| 8508 | Nikamura (tylko GitHub) | feat: add multi-season pack auto-import support | 10 / 10 | 2026-08-07 | Mark McDowall |
| 8711 | hartmanfrost (tylko GitHub) | Fixed: Grab matching full season pack during anime episode search | 2 / 2 | 2026-06-11 | brak |
| 8474 | adonis-singh (tylko GitHub) | Skip per-episode anime search when season pack found | 1 / 1 | 2026-03-16 | brak |
| 8648 | dbebawy (tylko GitHub) | Fixed: ManualImport NRE when TrackedDownload.ImportItem is null | 1 / 1 | 2026-08-23 | Bogdan |
| 8877 | yspreen (tylko GitHub) | Fixed: Parse spaced season and episode file names | 2 / 2 | 2026-08-14 | brak |
| 8445, 8444 | felizk | Blokowanie i oznaczanie jako nieudane po ocenie custom format przy imporcie | 2 / 2 | 2026-03-01 | brak |
| 8379 | wolfen351 (tylko GitHub) | Add Afrikaans as a supported language | 1 / 2 | 2026-08-07 | Bogdan, Mark McDowall |
| 8307 | sydrvxd (tylko GitHub) | Add LLM-based fallback for series matching via OpenAI | 10 / 15 | 2025-12-30 | brak |

**Wniosek:**
- O paczkach pierwszy kontakt to Ion Bazan, o parserze Mark McDowall, a o imporcie ręcznym Bogdan.
- Dyskusje w #8668 i #8508 to pisemny zapis, dlaczego wygrał obecny projekt paczek. Warto je przeczytać przed
  kontaktem.

## 4. Migracje bazy wołające kod domeny

27 commitów, 12 PR-ów, ale tylko 2 recenzje. 6 autorów (efektywnie 2,9).

| Osoba | Commity (udział) | Poprawki / funkcje / inne | Z testami | Recenzje | Ostatnio | Tematy (commity) |
|---|---|---|---|---|---|---|
| Bogdan | 12 (44%) | 0 / 3 / 9 | 4 | 0 | 2026-11-16 | nowe migracje schematu 10, framework migracji 4, migracje z kodem domeny 2 |
| Mark McDowall | 10 (37%) | 2 / 4 / 4 | 3 | 1 | 2026-11-02 | nowe migracje schematu 8, framework 1, migracje z kodem domeny 1 |
| Ion Bazan | 2 (7%) | 0 / 1 / 1 | 1 | 1 | 2026-11-22 | nowe migracje 1, migracje z kodem domeny 1 |

- **Bogdan: framework migracji i migracja 163 (mediainfo).**
  - Framework: FluentMigrator 7.2, minimalny Postgres 15, ograniczenia unikalności w SQLite, zmieniony generator
    id w PostgreSQL.
  - Migracja 163: przebudowa w partie i po jednym pliku z powodu braku pamięci, FFMpegCore 6.0.
- **Mark McDowall: nowe migracje schematu przy funkcjach** (oryginalny kraj, sortowanie po jakości, slug serialu,
  kolejność odcinków).
  - Zmiana domeny, która zmieniła wynik starej migracji: spójne usuwanie diakrytyków w tytułach (2026-03-01).
  - Ukrycie hasła Postgresa w logach migracji.
- **Ion Bazan:** `237_pending_releases_season_numbers` (usunięcie `SeasonNumber`, woła kod domeny) i migracja OIDC
  logout.
- **Jednorazowi:** Kushie, Steel City Phantom, obsidianwings (migracje jako część funkcji).

**Odrzucone PR-y:** #8217 (mivek, dane uwierzytelniające w logowanym connection stringu), #8514 (esp0, logi
strukturalne). Oba bez recenzji.

**Wniosek:**
- Migracje wchodzą praktycznie bez recenzji.
- Pytanie o zasadę „bieżący kod domeny w starych migracjach” dotyczy obu opiekunów naraz.
- Konkretny przypadek (diakrytyki) zna Mark McDowall, a migrację 163 Bogdan.

## 5. Frontend v5: `FormInput`/`componentMap`, szkielet aplikacji, ścieżki do API

135 commitów, 88 PR-ów, 38 recenzji, 13 autorów (efektywnie 2,1).

| Osoba | Commity (udział) | Poprawki / funkcje / inne | Recenzje (prośby o zmiany) | Ostatnio | Tematy (commity) |
|---|---|---|---|---|---|
| Mark McDowall | 90 (67%), aktywność w każdym z 12 miesięcy | 10 / 5 / 75 | 18 (5) | 2026-11-02 | wygaszanie Redux 42, `#migracja-TS/react-query` 41, szkielet 37, kontrolki formularzy 28, SignalR 12, FileBrowser i Table 9, `#mobile` 7, ścieżki do API 7 |
| coopa11y | 13 (10%) | 0 / 0 / 13 | 0 | 2026-11-22 | `#dostępność` 9, szkielet 5, kontrolki formularzy 5, FileBrowser i Table 4 |
| Bogdan | 11 (8%) | 3 / 1 / 7 | 17 (4) | 2026-11-16 | szkielet 6, kontrolki formularzy 5, FileBrowser i Table 2, react-query 1, SignalR 1 |
| Bert Vanhaeke | 10 (7%), 9 PR-ów | 0 / 0 / 10 | 1 | 2026-09-25 | szkielet 7, kontrolki formularzy 6, FileBrowser i Table 6, Redux 1 |
| Ion Bazan | 3 (2%) | 1 / 0 / 2 | 0 | 2026-10-16 | szkielet 3, `#dostępność` 1, kontrolki formularzy 1 |
| Stevie Robinson | 1 | 0 / 0 / 1 | 2 (1) | 2026-10-24 | rozmiary ikon |

- **Mark McDowall: architektura frontendu v5.**
  - Migracja z Redux na react-query i zustand, czyli cała warstwa danych i stanu.
  - Szkielet: `Page`, `App`, `useAppPage`, `SignalRListener` i ścieżki do API, w tym `appStore`.
  - Większość kontrolek formularzy.
  - To jedyna osoba z pełnym obrazem kolejności importów, `componentMap` i starej ścieżki jQuery. Przy zespole
    dwóch osób to norma.
- **Bogdan: drugi opiekun frontendu**, z największą liczbą recenzji w obszarze.
  - Paginacja tabel, pola liczbowe z jednostką, sugestie wyszukiwania, strefa czasowa w `moment`.
  - Bez mutacji danych react-query, nowe seriale w stanie SignalR, aktualizacje zależności.
- **coopa11y: dostępność.**
  - Komunikaty walidacji dla czytników ekranu, etykiety formularzy i nagłówki modali, aktywacja klawiaturą.
  - Skip link, landmarki stron, opisy obrazów, sortowalne listy, nazwy kontrolek z samą ikoną.
  - Aktywność trwa (ostatni commit 2026-11-22).
- **Bert Vanhaeke: redesign v5.**
  - Fundament UI, kontenery, toolbar i sidebar, strony seriali, kalendarz, aktywność i Wanted, ustawienia,
    Library Import.
  - dnd-kit zamiast react-dnd, React Router v5 → v7.
  - PR-y z V–IX 2026 weszły na `develop` 2026-09-25. Od tego dnia do końca okna minęło 58 dni bez aktywności.
- **Ion Bazan:** skróty klawiaturowe i podpowiadanie w selectach, wydajność `fuse.worker.ts` (worker poza grafem
  z artefaktu 2-frontend).
- **Jednorazowi:**
  - strona statystyk: Devin Buhl;
  - przewijanie na małych ekranach: Thibault HERVÉ;
  - czytniki ekranu: matalvernaz;
  - fokus: Mike Lonergan;
  - kolumny tabel: Yashizzle, Jagadam Dinesh Reddy;
  - restart: TypNull.

**Odrzucone PR-y:** #8494 (matalvernaz, dostępność dla czytników ekranu, 8 z 66 plików), #7520 (jsloane, szablony
powiadomień), #8924 (Bogdan, poprawka pustej strony na mobile). Wszystkie bez recenzji.

**Wniosek:**
- Efektywnie 2,1 autora i 67% u jednej osoby to normalne skupienie przy dwóch opiekunach. Bogdan jest realnym
  zastępstwem przez recenzje.
- Ryzykiem jest wiedza o redesignie u osoby spoza rdzenia bez aktywności od 58 dni oraz dostępność, którą
  przeważnie wnosi się bez recenzji.
