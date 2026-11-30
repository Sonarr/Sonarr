# Artefakt 3: Ludzie — kto wie co i o co go zapytać

Podsumowanie sesji o kontrybutorach repozytorium Sonarr. Szczegóły, tabele i metodyka są w dokumentach z
[`WideScan/Contributors/`](WideScan/Contributors/), a skrypty w
[`Scripts/Contributors/`](Scripts/Contributors/README.md).

- **Wejście:** strefy ryzyka i niewiadome z [`artifact-1-territory.md`](artifact-1-territory.md),
  [`artifact-2-structure-frontend.md`](artifact-2-structure-frontend.md) i
  [`artifact-2-structure-backend.md`](artifact-2-structure-backend.md).
- **Data:** 2026-11-30
- **Okno:** 2025-11-28 → 2026-11-22 (data commita na `develop`, ostatni commit w oknie), to samo co w artefakcie 1.
- **Źródła:**
  - historia gita: autorzy i współautorzy (`Co-authored-by`) commitów w 5 obszarach;
  - GitHub upstreamu przez `gh`, **tylko odczyt**: 644 zmergowane PR-y z recenzjami i plikami, 88 PR-ów zamkniętych
    bez merge'a.

## Zakres danych

| Krok | Commity |
|---|---|
| Commity w oknie na `develop` (bez merge'y) | 853 |
| − boty: Weblate 67, „Automated API Docs update” 32, dependabot 1 | −100 |
| − commity forka (lokalna praca nad mapą) | −15 |
| − masowe zmiany mechaniczne (te same co w artefakcie 1) | −3 |
| − agent AI jako autor | 0 |
| **= commity ludzi** | **735** |
| w obszarach 1–5 (commit może być w kilku) | 20 / 48 / 66 / 27 / 135 |

- **Agenci:** 0 commitów z agentem jako współautorem. Takie commity zostałyby, bo zmianę prowadzi człowiek.
  Projekt usuwa atrybucję AI (`AGENTS.md`, workflow `No Autopilot`), więc 0 to dolna granica, jak w artefakcie 1.
- **Tożsamości:** połączone po wspólnym e-mailu: Stevie Robinson = StevieTV, Kushie = kushiemoon-dev, coopa11y
  (2 adresy). Loginy GitHuba przypisane do nazw. Na wyjściu są same nazwy, bez adresów.
- **GitHub:** pominięte konta-boty (SonarrBot, ServarrAdmin, TurboTheTurtle) i bot-recenzent Copilota.
- **Recenzja** to formalne review innej osoby niż autor PR-a, liczone raz na PR.

## Najważniejsze wnioski

1. **Rdzeń zespołu to 2 osoby.**
   - Mark McDowall: 352 commity, 101 recenzji, merguje 644 z 644 PR-ów.
   - Bogdan: 215 commitów, 84 recenzje.
   - Razem mają 77% commitów ludzi. Kolejne osoby mają 37 commitów i mniej. Skupienie wiedzy u tej pary to norma
     dla zespołu tej wielkości, a nie ryzyko.
2. **Para dzieli się tematami, a nie je dubluje.** W każdym z 5 obszarów pierwszy kontakt to jedna z tych osób.
   - Mark McDowall: reguły domeny pobierania, parser, OIDC i logowanie, architektura frontendu v5.
   - Bogdan: stos HTTP i klienci pobierania, import ręczny, kolejka oczekujących, framework migracji, recenzje
     frontendu.
3. **Wzajemne recenzje w parze są rzadkie.** PR-y z recenzją drugiej osoby: Mark McDowall 30 z 205,
   Bogdan 27 ze 179. Zastępca zna cudzy temat z kodu, a nie z recenzji, więc pytanie o intencję trzeba kierować
   do właściwej osoby.
4. **Kontrybutorów spoza pary recenzuje zwykle dwoje opiekunów.** Ion Bazan ma recenzję w 17 z 19 PR-ów, Bert
   Vanhaeke w 11 z 11. Wiedza o paczkach wielosezonowych i redesignie jest więc częściowo także u opiekunów.
   Wyjątek to coopa11y: 20 z 37 PR-ów bez recenzji.
5. **Wiedza poza parą (wąscy eksperci):**
   - Ion Bazan: cała linia paczek wielosezonowych (parser, `Parser.Model`, śledzenie, import, migracja 237), aktywność trwa;
   - coopa11y: dostępność kontrolek i tabel, aktywność trwa;
   - Bert Vanhaeke: redesign v5 i React Router v7, bez aktywności od 58 dni;
   - Ivan Trubach: Happy Eyeballs w dyspozytorze HTTP, bez aktywności od 296 dni.
6. **Migracje wchodzą bez recenzji:** 12 PR-ów, 2 recenzje. Zasada „stare migracje wołają bieżący kod domeny” nie
   ma opiekuna w recenzjach.
7. **Powody odrzucenia PR-ów zna tylko osoba mergująca.**
   - W strefie ryzyka #1 dwie poprawki śledzenia pobrań (#8865, #8563) zamknięto bez recenzji człowieka.
   - W paczkach wielosezonowych odrzucono dwie konkurencyjne implementacje (#8667/#8668, #8508), z recenzją
     Mark McDowall. Dyskusja w nich to pisemny zapis decyzji projektowej.
8. **Obszary różnią się rozproszeniem wiedzy** (efektywna liczba autorów):
   - frontend v5: 2,1;
   - migracje: 2,9;
   - pętla monitora: 3,2;
   - paczki: 3,3;
   - HTTP i klienci: 4,3, bo każdy z 17 klientów pobierania ma własnych, jednorazowych autorów.

## Zespół

| Osoba | Commity w oknie | Recenzje cudzych PR-ów | Rola |
|---|---|---|---|
| Mark McDowall | 352 | 101 | opiekun; merguje wszystkie PR-y |
| Bogdan | 215 | 84 | opiekun |
| coopa11y | 37 | 0 | dostępność frontendu |
| Ion Bazan | 25 | 7 | kampania K4: paczki wielosezonowe, OIDC, wydajność |
| Stevie Robinson | 21 | 8 | poza badanymi obszarami (1 commit) |
| Bert Vanhaeke | 11 | 1 | redesign v5 (11 PR-ów, V–IX 2026) |

## Obszary × ludzie

| Obszar (commity, efektywnie autorów) | Pierwszy kontakt | Wsparcie | Wąscy eksperci i jednorazowi | Sygnał |
|---|---|---|---|---|
| 1. Pętla monitora i śledzenie pobrań (20; 3,2) | Mark McDowall: warunki stopu, „nieudane pobranie”, Manual Interaction. Bogdan: `Pending`, stan kolejki | Ion Bazan: paczki w śledzeniu, usunięcie `SeasonNumber` | realzombee (koniec śledzenia po usunięciu z klienta) | Wiedza podzielona tematami. Odrzucone poprawki bez recenzji |
| 2. Kontrakt błędów HTTP, klienci, OIDC (48; 4,3) | Bogdan: fasada, dyspozytor, qBittorrent. Mark McDowall: OIDC i logowanie | Ion Bazan: OIDC logout, SABnzbd | Ivan Trubach (Happy Eyeballs) i 12 jednorazowych autorów klientów | Obie strony niejawnego kontraktu zmienia w oknie tylko Bogdan |
| 3. Paczki wielosezonowe (66; 3,3) | Ion Bazan: paczki, `Parser.Model`. Mark McDowall: parser i kierunek projektu. Bogdan: `ManualImportService` | — | nazwy paczek anime: Nilo Silva, Elfshot, Jonza; obsidianwings | Konkurencyjne implementacje odrzucone; zapis decyzji w PR-ach |
| 4. Migracje z kodem domeny (27; 2,9) | Bogdan: framework, migracja 163 | Mark McDowall: zmiana diakrytyków, która zmieniła starą migrację | Ion Bazan: migracja 237 | 2 recenzje na 12 PR-ów |
| 5. Frontend v5 (135; 2,1) | Mark McDowall: 67% commitów, wszystkie 12 miesięcy | Bogdan: 17 recenzji, najwięcej w obszarze | coopa11y (a11y), Bert Vanhaeke (redesign, Router v7), Ion Bazan (`fuse.worker.ts`) | Normalne skupienie. Wiedza o redesignie u osoby bez aktywności od 58 dni |

## Kogo o co zapytać

Pytania ze stref ryzyka i niewiadomych artefaktów 1–2. Każde pytanie trafia do osoby, której aktywność najlepiej
pasuje do tematu.

- **Mark McDowall**
  - Który warunek stopu pętli monitora jest zamierzony, a które to łaty: `CompletedDownloadService.cs:352`,
    `DownloadProcessingService.cs:62`, `RedownloadFailedDownloadService.cs:41`?
  - Dlaczego zamknięto #8865 i #8563 (poprawki śledzenia) oraz #8668 i #8508 (paczki)?
  - Czy kanał zwrotny OIDC (`AuthenticationBuilderExtensions.cs:209`) ma pomijać proxy Sonarra i Happy Eyeballs?
  - Czy zmiana wyniku starych migracji przez spójne usuwanie diakrytyków (2026-03-01) była zamierzona?
  - Czy zależność od kolejności importów w `Page.tsx` (TDZ w `componentMap`) jest znana?
  - Czy `appStore` → `requestAction` (jQuery) zostało celowo?
  - Czy zapadła decyzja w sprawie runnera testów frontendu?
- **Bogdan**
  - Czy statyczny `_pendingReleases` w `PendingReleaseService` jest celowy?
  - Czy SQL housekeeperów na `PendingReleases` jest znany jako zależność?
  - Czy przepuszczanie `HttpRequestException` przez `ManagedHttpDispatcher` jest celowe?
  - Który wyjątek ma oznaczać „klient niedostępny”?
  - Czy testowanie dyspozytora tylko przez `httpbin.servarr.com` to świadoma decyzja?
  - `ManualImportService`: skąd 10 poprawek przy 3 testach?
  - Czy `directoryInfo.Exists` zamiast `IDiskProvider` (`:90`) jest celowe?
  - Zasada migracji: czy mają używać bieżącego parsera, czy zamrożonych kopii? Od jakiej wersji bazy wspierana jest
    aktualizacja?
- **Ion Bazan**
  - Czy cykl `Parser` ↔ `Parser.Model` (`9ad65e1e6b`) jest tymczasowy?
  - Jaki jest docelowy model relacji odcinek ↔ plik dla paczek?
  - Czy `MultiSeasonImportFixture` ma być testem integracyjnym?
  - Co blokuje zgłoszenia z bety #9354 i #9364?
  - Jak paczki zmieniły `TrackedDownload` i `PendingRelease` (migracja 237)?
- **coopa11y**
  - Które zachowania `Components/Form` i `Components/Table` (etykiety, obsługa klawiaturą, komunikaty walidacji) są
    kontraktem dostępności, który musi przetrwać refaktor `componentMap` i rozcięcie splotu?
- **Bert Vanhaeke**
  - Dlaczego po migracji na React Router v7 frontend importuje jednocześnie `react-router` i `react-router-dom`?
  - Które komponenty redesignu są wspólnym kitem, a które należą do ekranów? Artefakt 2: 40 importów do wnętrza
    cudzego ekranu.
- **Ivan Trubach** (zastępstwo: Bogdan)
  - Jaki wyjątek wychodzi z `ConnectCallback` w `HttpHappyEyeballs.cs:31` przy odmowie połączenia i błędzie DNS?

## Dokumenty

### [obszary-do-kontaktu.md](WideScan/Contributors/obszary-do-kontaktu.md): top 5 obszarów do rozmowy

- **Kryterium:** ryzyko bez widocznej intencji, wiedza u 1–2 osób albo u osób bez commitów od lat, niewiadoma w
  artefaktach.
- **5 obszarów:** pętla monitora pobrań, kontrakt błędów HTTP z klientami i OIDC, paczki wielosezonowe, migracje
  wołające kod domeny, frontend v5. Każdy z dowodami, tym, czego narzędzia nie pokażą, i pytaniami.
- **Poza top 5:** `Api.V3` ↔ `Api.V5` (pytanie o strategię), kontrakt SignalR i mappery (do sprawdzenia w kodzie).
- **Autorzy sprzed okna:** dyspozytor HTTP (Taloth Saldono, Qstick) i monitor pobrań (Keivan Beigi) bez commitów od
  2017–2023.

### [linia-wsparcia.md](WideScan/Contributors/linia-wsparcia.md): kto pracował w każdym obszarze

- **Metodyka:** filtry, łączenie tożsamości, login → osoba w trzech krokach, reguły ścieżek i tematów, próg PR-ów
  przekrojowych, definicja recenzji i efektywnej liczby autorów.
- **Zespół i macierz „kto kogo recenzuje”.**
- **Dla każdego obszaru:**
  - tabela osób: commity, poprawki, funkcje i inne, testy, recenzje, ostatnia aktywność, tematy;
  - opis aktywności w grupach tematycznych;
  - jednorazowi autorzy;
  - odrzucone PR-y z recenzentami;
  - wniosek.

## Strefy ryzyka

Ryzyka dotyczące ludzi, a nie kodu. Skupienie wiedzy w parze opiekunów nie jest tu ryzykiem.

| Strefa | Dlaczego | Źródła dowodów |
|---|---|---|
| Wiedza o redesignie v5 u jednej osoby spoza rdzenia (Bert Vanhaeke) | 9 PR-ów w badanym obszarze, bez aktywności od 58 dni, frontend bez testów. Recenzje obojga opiekunów częściowo to łagodzą | commity, PR-y, recenzje |
| Happy Eyeballs (Ivan Trubach) | Cały pierwotny kod mechanizmu (2026-01), 296 dni bez aktywności. Późniejsza zmiana tylko jedna (Bogdan, 2026-05). Zachowanie wyjątku z `ConnectCallback` to niewiadoma artefaktu 2 | commity |
| Migracje bez recenzji | 2 recenzje na 12 PR-ów, a zmiany domeny zmieniają wynik starych migracji | PR-y, artefakt 2 |
| Słabe wzajemne recenzje w parze | 85% własnych PR-ów opiekunów bez drugiej osoby. Zastępca nie zna intencji z recenzji | PR-y |
| Odrzucone poprawki strefy ryzyka #1 bez recenzji | #8865 i #8563 zamknięte bez recenzji człowieka. Powód zna tylko osoba mergująca | PR-y |
| Dostępność przeważnie bez recenzji | coopa11y: 20 z 37 PR-ów bez recenzji. Zmiany dotykają `Components/Form` i `Table`, czyli splotu runtime z artefaktu 2 | PR-y, artefakt 2 |

## Lektura przed kontaktem

1. Dyskusje w PR-ach #8668 i #8508 (konkurencyjne paczki wielosezonowe) oraz #8865 i #8563 (poprawki śledzenia),
   czytane przez `gh pr view` bez zapisu.
2. Commity serii paczek (Ion Bazan, 2026-09-10 → 2026-11-16), od `9ad65e1e6b` „Display every season of multi-season
   packs” i `8f8226786b` „Remove legacy SeasonNumber from parsed episode info”.
3. Commity OIDC i bezpieczeństwa logowania (Mark McDowall, 2026-08-25 → 2026-10-24) przed pytaniem o kanał zwrotny.
4. [`linia-wsparcia.md`](WideScan/Contributors/linia-wsparcia.md), sekcja obszaru, którego dotyczy pytanie.

## Niewiadome

- **Gotowość do pomocy:** commity i recenzje pokazują wiedzę, a nie dostępność ani chęć do rozmowy.
- **Komentarze w dyskusjach PR-ów i zgłoszeń nie są liczone**, tylko formalne recenzje. Opiekunowie mergują
  przeważnie bez review, więc rzeczywista wymiana wiedzy może być większa.
- **Kanały poza GitHubem** (np. czat społeczności) są niewidoczne.
- **Powody zamknięcia odrzuconych PR-ów:** znane są metadane, a nie treść dyskusji.
- **Rzeczywisty udział AI:** atrybucja jest usuwana zgodnie z zasadami projektu.
- **Login → osoba to heurystyka** (tytuł PR-a, nazwa, dzień merge'a z plikami). Autorzy odrzuconych PR-ów bez
  commitów w oknie są znani tylko z loginu.
- **Udział liczony jest w commitach, a nie w liniach.** PR-y redesignu (do 100 plików) to po jednym commicie, więc
  udział w commitach zaniża objętość redesignu (Bert Vanhaeke).
- **Tematy pochodzą z reguł ścieżek i słów kluczowych** w temacie commita (np. `#dostępność`), a nie z odczytu diffów.
- **Wynik z GitHuba nie jest deterministyczny:** recenzje i zamknięcia PR-ów zmieniają się z czasem.

## Skrypty

Wszystkie w [`Scripts/Contributors/`](Scripts/Contributors/README.md), uruchamiane z katalogu głównego repo. Część z
gita jest deterministyczna.

| Skrypt | Do czego |
|---|---|
| `github_fetch.sh` | PR-y zmergowane z recenzjami i plikami oraz PR-y odrzucone (tylko odczyt) |
| `contributors.py` | Filtry, tożsamości, login → osoba, osoby × obszary × tematy, recenzje, odrzucone PR-y, JSON |

```powershell
bash context/map/Scripts/Contributors/github_fetch.sh $env:TEMP/gh-contrib Sonarr/Sonarr 2025-11-28
python -I context/map/Scripts/Contributors/contributors.py --since 2025-11-28 --gh $env:TEMP/gh-contrib --json $env:TEMP/contributors.json
```

## Następne kroki

- **Synteza `repo-map.md`** z artefaktów 1–3: strefy ryzyka z kodu połączone z liniami wsparcia z tego artefaktu.
- **Kontakt:** pytania z sekcji „Kogo o co zapytać” to szkic. Zgłoszenie albo komentarz na GitHubie redaguje i
  wysyła człowiek, zgodnie z [`AGENTS.md`](../../AGENTS.md). Agent tego nie robi.
- **Domknięcie artefaktu 2:** kontrakt SignalR najpierw w kodzie. Jeśli kod nie wystarczy, adresat pytania to
  Mark McDowall (12 commitów w `SignalRListener.tsx` w oknie).
