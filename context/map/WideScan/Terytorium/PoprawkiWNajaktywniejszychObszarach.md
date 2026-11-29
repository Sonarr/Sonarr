# Ważne czy psujące się? Poprawki w 5 najaktywniejszych obszarach

- **Okno:** 2025-11-28 → 2026-11-28; te same 647 commitów co w [NajczęściejZmienianeObszary.md](NajczęściejZmienianeObszary.md)
- **GitHub:** upstream `Sonarr/Sonarr`, odczyt przez `gh` 2026-11-28, wyłącznie operacje odczytu:
  - 88 PR-ów zamkniętych bez merge'a,
  - 543 zmergowane PR-y ludzi (bez kont botów),
  - 78 otwartych zgłoszeń.
- **Skrypty:** [`github_fetch.sh`](../../Scripts/Terytorium/github_fetch.sh) (pobranie), [`fixes.py`](../../Scripts/Terytorium/fixes.py) (analiza)

**Punkt odniesienia:** w całym projekcie poprawki to **27%** commitów (176 z 647), a 14% PR-ów ludzi zamyka się bez merge'a.

## Werdykt

| # | Obszar | Commity | Poprawki | Reverty | Otwarte błędy | Odrzucone PR-y* | Werdykt |
|---|---|---|---|---|---|---|---|
| 1 | `frontend/src/Components/Page` | 50 | 3 (6%) | 0 | 0 | 1 | **Ważny, nie psuje się.** Zmiany to rozwój (redesign, mobile, dostępność). Żadna z 3 poprawek nie dotyczyła głównie tego obszaru. |
| 2 | `frontend/src/Series/Index` | 48 | 12 (25%) | 0 | 0 | 0 | **Ważny, dopracowywany po redesignie.** 9 z 12 poprawek przyszło w 5 tygodniach po wejściu redesignu v5, 7 dotyczy wyglądu. |
| 3 | `frontend/src/Components/Form` | 47 | 11 (23%) | 0 | 0 | 0 | **Ważny, dopracowywany po redesignie.** 8 z 11 poprawek to dwa tygodnie po wejściu „v5 UI Foundation”. Tylko 2 to błędy widoczne dla użytkownika. |
| 4 | `src/NzbDrone.Core/Parser` | 45 | 19 (42%) | 0 | 5 | 5 | **Ważny; poprawki to jego normalny tryb pracy.** Prawie wszystkie dotyczą nowych formatów nazw release'ów, a moduł jest gęsto pokryty testami. Świeże ognisko: paczki wielosezonowe. |
| 5 | `src/NzbDrone.Core/Download` | 44 | 16 (36%) | 0 | 4 | 5 | **Ważny, a w jednej części psujący się: rdzeń śledzenia pobrań** (`Pending`, `TrackedDownloads`). Tam powtarzają się poprawki tych samych plików i tam celują wszystkie otwarte zgłoszenia. |

\* PR-y zamknięte bez merge'a, dla których ten obszar był **głównym** obszarem PR-a (najwięcej plików).

## Liczby z commitów

| Obszar | Poprawki | `Fixed:` (dla użytkownika) | `Fix` (wewnętrzne) | Po świeżej zmianie | Wygląd UI | Z numerem zgłoszenia | Obszar główny poprawki |
|---|---|---|---|---|---|---|---|
| `Components/Page` | 3 (6%) | 1 | 2 | 0 | 1 | 0 | 0 |
| `Series/Index` | 12 (25%) | 6 | 6 | 6 | 7 | 1 | 7 |
| `Components/Form` | 11 (23%) | 2 | 9 | 6 | 5 | 2 | 10 |
| `Parser` | 19 (42%) | 16 | 3 | 6 | 1 | 7 | 18 |
| `Download` | 16 (36%) | 12 | 4 | 5 | 0 | 4 | 14 |

- **Poprawka** to commit z „fix / fixed / fixes / fixing / hotfix / bugfix” w temacie.
- **`Fixed:`** to prefiks poprawek widocznych dla użytkownika. Aplikacja pokazuje w opisie aktualizacji osobne listy
  „New” i „Fixed” (`src/NzbDrone.Core/Update/UpdateChanges.cs`). Jak te listy powstają z commitów, w repo nie widać.
- **`Fix`** to pozostałe poprawki: zwykle wewnętrzne, często kodu, który nie trafił jeszcze do wydania.
- **Po świeżej zmianie:** poprawka pliku, który inny, niepoprawkowy commit zmienił w ciągu 21 dni (stabilizacja nowej
  zmiany). To zbieżność w czasie, a nie dowód przyczyny. W plikach zmienianych co kilka dni, jak `Parser.cs`, to słaby sygnał.
- **Obszar główny poprawki:** w ilu poprawkach ten obszar miał najwięcej plików. Poprawka z innego obszaru, która przy okazji
  ruszyła ten, nie powinna obciążać jego oceny.

## Reverty

- **0 revertów i 0 hotfixów w oknie.** W całej historii repo są 62 reverty, ostatni z 2025-06-10. Projekt więc cofa zmiany,
  ale w ostatnich 12 miesiącach tego nie robił.
- **Zasada przypisania.** Zasadę „jeden duży revert → obszar, którego dotyczył” wbudowałem w `fixes.py`: revert idzie do
  głównego obszaru cofanego commita. W tym oknie nie miała zastosowania. Tę samą zasadę zastosowałem natomiast do dużych PR-ów
  (np. 100-plikowych refaktorów), gdzie problem był realny.
- **Niewiadoma.** Zmiany wchodzą przez rebase, więc zmiana wycofana jeszcze przed wejściem na `develop` (np. przez nadpisanie
  gałęzi PR-a) nie zostawia śladu w historii.

## Co mówią tematy poprawek

### `frontend/src/Components/Page`: nie ma czego naprawiać

Są tylko 3 poprawki i każda przyszła przy okazji innego obszaru:
- przewijanie strony na małych ekranach,
- strefa czasowa w `moment`,
- skróty klawiszowe w selectach.

Cała aktywność obszaru to rozwój.

### `frontend/src/Series/Index`: dopracowanie wyglądu po redesignie

**9 z 12 poprawek** przyszło między 2.10 a 2.11, czyli zaraz po wejściu „v5 Series Index” (2026-09-25).

- **Wygląd (7):** plakaty na urządzeniach dotykowych, odstępy akcji, kolory legendy niezgodne z paskami postępu,
  wzory trybu dla daltonistów, styl wyboru plakatu.
- **Drobna logika:** średni rozmiar pliku, statystyki w stopce, spinner przy zbiorczym usuwaniu, usuwanie tagów w edycji zbiorczej.

Żaden plik nie był poprawiany 3 razy. To typowe dopracowanie UI metodą prób i błędów, a nie psujący się obszar.

### `frontend/src/Components/Form`: dopracowanie nowych kontrolek

**8 z 11 poprawek** przyszło w dwóch tygodniach po wejściu „v5 UI Foundation” (2–16.10):
- podwójna ramka pola ścieżki,
- ukryty checkbox wychodzący poza kontener,
- zawijanie przycisków na mobile,
- nachodzenie długich ścieżek w selectach,
- pola liczbowe z jednostką.

9 z 11 to wewnętrzne `Fix`. Widoczne dla użytkownika są tylko dwa błędy: zmiana jednego rozmiaru w profilu jakości zmieniała
inne (#9127) oraz paginacja tabel (#9307). Potem obszar się uspokaja.

### `src/NzbDrone.Core/Parser`: dużo poprawek z natury, jedno świeże ognisko

**16 z 19 poprawek to `Fixed:`**, a 7 ma numer zgłoszenia. Prawie wszystkie dotyczą formatów nazw, które przyniósł świat:
- 1440p, WEB 2160p, jakość z WEB-ów,
- wiele języków napisów,
- grupy release'ów („N-Z-B”, „Celdra”, grupa wzięta z tytułu odcinka),
- data przed 4-cyfrowym numerem absolutnym,
- paczki anime,
- kultury z „i” bez kropki.

To normalny tryb pracy parsera: dane wejściowe ciągle się zmieniają. Zmiany idą z testami (42 z 45 commitów obszaru
zmienia testy). `Parser.cs` poprawiano 9 razy, ale to plik zmieniany niemal co tydzień.

**Ognisko:** obsługa paczek wielosezonowych, wprowadzana od IX 2026. Wprost dotyczy jej jedna poprawka („Parsing anime partial
and multi-season packs with a subgroup prefix”, 2026-10-04) i 2 z 5 otwartych zgłoszeń z ostatnich dni, oba z bety v5:
- #9354: import ręczny paczki wielosezonowej przypisuje wszystkie odcinki do jednego;
- #9364: „(Seasons 1-4 + Extras)” rozpoznane jako S01E04.

### `src/NzbDrone.Core/Download`: dwie różne historie

Poprawki według podfolderów: `Clients` 8, `Pending` 3, `TrackedDownloads` 3, pliki bezpośrednio w `Download` 3.

- **Integracje z klientami (8):** qBittorrent ×3, rqbit, Freebox, IPv6, NZBGet (token w komunikacie), Flood. To zwykła praca
  przy zewnętrznych API. Dwie z nich naprawiają jednak świeżą własną zmianę: logowanie do qBittorrenta 5.2 tego samego dnia
  co „New: API key support for qBittorrent” i basic auth tydzień po „Reuse authentication cookies for qBittorrent calls”.
- **Rdzeń śledzenia pobrań:**
  - kolejka oczekujących release'ów: wczytywanie przy RSS sync, odświeżanie po usunięciu, usuwanie przez API v3;
  - śledzenie pobrań: ponowne pobranie już zaimportowanego torrenta, oznaczanie jako nieudane, powiadomienie o imporcie
    z niewłaściwym serialem.

  `PendingReleaseService.cs` i `TrackedDownloadService.cs` (z testem) poprawiano po 3 razy. **To jedyne miejsce, gdzie poprawki
  wracają do tych samych plików z błędami logiki, a nie wyglądu czy zewnętrznych API.**

## GitHub

### PR-y zamknięte bez merge'a

| Obszar | Zmergowane | Zamknięte bez merge'a | Odsetek odrzuconych | Gdy to główny obszar PR-a | z etykietą `autopilot` |
|---|---|---|---|---|---|
| `Components/Page` | 42 | 3 | 7% | 1 | 0 |
| `Series/Index` | 42 | 1 | 2% | 0 | 0 |
| `Components/Form` | 39 | 5 | 11% | 0 | 1 |
| `Parser` | 41 | 8 | 16% | 5 | 0 |
| `Download` | 46 | 15 | 25% | 5 | 3 |

Surowy odsetek odrzuceń zawyżają duże PR-y przekrojowe, liczone w każdym obszarze, który ruszyły. Przykłady:
„Use structured log message templates throughout” i „A bit of async” mają po 100 plików, a PR o dostępności ma 67 plików.
Dlatego liczy się kolumna „gdy to główny obszar PR-a”:

- **`Components/Page`:** jeden PR maintainera, „Fixed: Blank page when selecting search suggestion on mobile” (#8924,
  zamknięty 2026-10-09). Powodu zamknięcia nie ma w danych.
- **`Parser`:** trzy zewnętrzne próby obsługi paczek wielosezonowych (#8667 i #8668 tego samego autora, #8508), zamknięte
  w V–VIII. Obsługę zbudował potem zespół w IX–XI; czy to powód zamknięcia, z danych nie wynika. Do tego fallback przez LLM
  OpenAI do dopasowywania seriali (#8307) i „Parse spaced season and episode file names” (#8877).
- **`Download`:** dwa duże PR-y przekrojowe (#8514 logowanie strukturalne; #8449 encje HTML w tytułach) i trzy małe poprawki.
  Dwie z tych poprawek celują w śledzenie pobrań: #8563 „Reuse healthy queued and paused tracked downloads” i #8865
  „Fix TrackedDownloadAlreadyImported matching an unrelated download's import history”, ta druga z etykietą `autopilot`
  (podejrzenie PR-a pisanego przez AI). Trzecia to #8016, ukośniki w ścieżkach z Transmission.

### Otwarte zgłoszenia błędów

Za zgłoszenie błędu uznałem otwarte zgłoszenie z etykietą `bug` lub `suboptimal` albo z `needs-triage` i formularzem błędu.
Prośby o funkcje z etykietą `needs-triage` pominąłem. Takich zgłoszeń jest **19 z 78 otwartych**, z czego 13 powstało w oknie,
prawie wszystkie w XI 2026 (beta v5).

| Obszar | Otwarte błędy | Zgłoszenia |
|---|---|---|
| `Parser` | 5 | #9354 (v5: import paczki wielosezonowej), #9364 (paczka „Seasons 1-4” jako S01E04), #9359 (tytuł z liczbą podobną do roku), #9366 (tytuły alternatywne rozdzielone „ \| ”), #1125 (2016: 1- i 3-cyfrowe numery anime) |
| `Download` | 4 | #9283 (torrent hybrydowy nie trafia na blocklistę po zmianie hasha), #9303 (import wisi w `importPending` tygodniami), #9320 (release odrzucony przez klienta pobierany ponownie przy każdym wyszukiwaniu), #9355 (v5: błędny NZB oznacza wszystkich klientów usenet jako niedostępnych) |
| `Components/Page`, `Series/Index`, `Components/Form` | 0 | Żadnego zgłoszenia błędu. Najbliżej jest #9306 (przycisk Wstecz resetuje stronę tabel w Queue/History), ale to inny obszar. |

Wszystkie 4 zgłoszenia `Download` dotyczą tego samego mechanizmu co powtarzające się poprawki: śledzenia pobrań, blocklisty
i ponawiania pobrań.

## Wnioski

- **Ważne i stabilne:** `Components/Page`, `Series/Index` i `Components/Form`. Ich duża aktywność to rozwój (redesign v5,
  mobile, dostępność). Poprawek jest tyle co średnio albo mniej, to głównie wygląd tuż po redesignie i nie ma zgłoszeń błędów.
- **Ważny, poprawkowy z natury:** `Parser`. Najwyższy udział poprawek (42%) wynika z ciągle nowych nazw release'ów, a nie
  z regresji. Moduł jest dobrze otestowany. Warto obserwować paczki wielosezonowe: nowa funkcja z otwartymi zgłoszeniami z bety.
- **Jedyny kandydat na „psujący się”, i to wąski:** `Download/TrackedDownloads` + `Download/Pending` (razem z blocklistą
  i ponawianiem pobrań). Zgadzają się tu trzy niezależne źródła: poprawki wracające do tych samych plików, wszystkie otwarte
  zgłoszenia obszaru i odrzucone PR-y z poprawkami. Integracje z klientami to zwykła praca przy zewnętrznych API.
  To dobry kandydat na pogłębione `/10x-research`.

## Ograniczenia

- **Rozpoznawanie poprawek po temacie.** Sprawdziłem osobno poprawki opisane bez słowa „fix” („Don't…”, „Avoid…”,
  „Prevent…”, „Ensure…”): 1–3 na obszar, w większości to nie poprawki (np. „Avoid mutation for react-query data”,
  „Resolve episodes accross multi-season packs”). Udziały się więc nie zmieniają.
- **Limit plików w PR-ach.** `gh` zwraca najwyżej 100 plików na PR. Ten limit osiągają 4 odrzucone i 6 zmergowanych PR-ów,
  więc ich przypisanie do obszarów może być niepełne.
- **Powód zamknięcia PR-a nie jest w danych,** znam tylko etykiety.
- **Zgłoszenia przypisałem po etykietach i słowach w tytule**, a potem sprawdziłem ręcznie po treści. Zgłoszenie bez etykiety
  obszaru i bez typowych słów może wypaść.
- **Mało otwartych zgłoszeń to słaby sygnał.** Projekt automatycznie zamyka niekompletne i nieprawidłowe zgłoszenia
  (workflowy `close_incomplete_issues`, `label_invalid_issues`), więc otwartych jest mało i pokazują głównie ostatnie tygodnie.
  Zamkniętych zgłoszeń błędów z okna nie analizowałem.
- **Dane GitHuba są z upstreamu `Sonarr/Sonarr`,** nie z forka.

## Jak odtworzyć

Z katalogu głównego repo (Git Bash):

```bash
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out /tmp/hotspots.json
bash context/map/Scripts/Terytorium/github_fetch.sh /tmp/gh Sonarr/Sonarr 2025-11-28      # tylko odczyt z GitHuba
python -I context/map/Scripts/Terytorium/fixes.py /tmp/hotspots.json --gh /tmp/gh         # bez --gh: same commity
```
