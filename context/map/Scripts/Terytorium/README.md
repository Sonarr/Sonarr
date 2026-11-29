# Skrypty: terytorium (historia gita)

Skrypty użyte do analiz w [`WideScan/Terytorium/`](../../WideScan/Terytorium/):
[`NajczęściejZmienianeObszary.md`](../../WideScan/Terytorium/NajczęściejZmienianeObszary.md),
[`NaciskPracyKwartalnie.md`](../../WideScan/Terytorium/NaciskPracyKwartalnie.md),
[`PoprawkiWNajaktywniejszychObszarach.md`](../../WideScan/Terytorium/PoprawkiWNajaktywniejszychObszarach.md),
[`SprzężeniaZmian.md`](../../WideScan/Terytorium/SprzężeniaZmian.md) i
[`WspólneMianownikiIStanPlików.md`](../../WideScan/Terytorium/WspólneMianownikiIStanPlików.md).
Podsumowanie: [`artifact-1-territory.md`](../../artifact-1-territory.md).

Uruchamiaj je z katalogu głównego repo. Wymagają `git`, Pythona 3 i Git Bash, a `github_fetch.sh` dodatkowo
zalogowanego `gh`.

`hotspots.json` z `hotspots.py` jest też wejściem dla analiz struktury (aktywność plików i obszarów), np.
[`Scripts/Structure/Frontend/`](../Structure/Frontend/README.md).

| Skrypt | Co robi |
|---|---|
| `maplib.py` | Wspólne reguły: pliki-szum (`NOISE_RULES`), ścieżka → obszar (`area_key`, testy doliczane do modułu, foldery z `MERGE_GROUPS` łączone w jeden obszar), przepinanie starych ścieżek (`resolve`). Importują go `hotspots.py` i `fixes.py`, dzięki czemu commity i pliki z PR-ów trafiają do obszarów według tych samych reguł. |
| `explore.sh [SINCE]` | Rozpoznanie przed analizą: zakres historii, autorzy, boty, ślady agentów AI w trailerach, największe commity, kandydaci na masowe zmiany mechaniczne i zmiany nazw folderów. Na tej podstawie ustawia się `BOT_AUTHORS` i `MASS_COMMITS` w `hotspots.py`. |
| `hotspots.py [--repo .] [--since YYYY-MM-DD] [--out plik.json]` | Główna analiza. Odrzuca boty i masowe zmiany, filtruje szum, przypisuje stare ścieżki do obecnych nazw, liczy commity na plik i obszar, oznacza commity AI, reverty i odwołania do zgłoszeń. Zapisuje JSON. Domyślnie `--since` to dziś minus 365 dni. Wynik jest deterministyczny: remisy sortowane alfabetycznie. |
| `report.py <plik.json> [--top 10]` | Podsumowanie filtrów i tabele Markdown TOP N modułów i plików. |
| `query.py <plik.json> "Etykieta=prefiks1,prefiks2" ...` | Szczegóły wybranego obszaru: autorzy, rozkład miesięczny, najczęściej zmieniane pliki, ostatnie tematy commitów. Na tej podstawie powstały opisy funkcji produktu. |
| `quarters.py <plik.json> [--by commit\|author]` | Obszary rozbite na kwartały liczone od początku okna (albo miesiące, gdy okno jest krótsze niż 9 miesięcy). Etykieta trendu (stały, rosnący, wygasający, sezonowy) liczona z udziału w okresie; kampanie wg rodzin tematów (`CAMPAIGNS`). `--by author` liczy po dacie napisania commita. |
| `github_fetch.sh <katalog> [REPO] [SINCE]` | **Tylko odczyt z GitHuba** przez `gh`: PR-y zamknięte bez merge'a, PR-y zmergowane (z listą plików) i otwarte zgłoszenia. Domyślnie upstream `Sonarr/Sonarr`. Niczego nie tworzy ani nie zmienia. |
| `fixes.py <plik.json> [--top 5] [--gh <katalog>]` | Udział poprawek (`Fixed:` vs `Fix`) i revertów w TOP N obszarach, tagi do czytania tematów (świeża zmiana, wygląd UI, numer zgłoszenia, obszar poboczny), poprawki według podfolderów, pliki poprawiane co najmniej 3 razy. Revert i duży PR przypisuje do głównego obszaru (najwięcej plików). Z `--gh`: odrzucone i zmergowane PR-y oraz otwarte zgłoszenia błędów przypisane do obszarów. |
| `coupling.py <plik.json> [--max-areas 10] [--min-support 5] [--focus 3]` | Sprzężenia zmian: pary i trójki obszarów zmieniane w tych samych commitach. Pomija commity przekrojowe (więcej niż `--max-areas` obszarów). Dla pary podaje liczbę wspólnych commitów, % commitów mniej aktywnego obszaru i „× losowo” (ile razy częściej niż przy niezależnych obszarach). Wypisuje partnerów N pierwszych obszarów rankingu z przykładowymi commitami i sprawdza czułość na inne progi (`--sensitivity 6,15`). Z `--check-head` sprawdza, czy pliki za parami nadal są w HEAD, a dla usuniętych podaje commit usuwający i pliki o tej samej nazwie (możliwe przeniesienie). |
| `hubs.py <plik.json> [--inspect 8]` | Wspólne mianowniki: pojedyncze pliki (także szum: tłumaczenia, configi, lockfile'y, generowane) zmieniane razem z wieloma obszarami. Dla N pierwszych sprawdza w gicie, kto je zmienia (ludzie czy boty), medianę zmienionych linii i ślady generatora (nagłówek pliku, odwołania w skryptach budowania i CI). Korzysta z `noise_file_commits` z JSON-a. |

```bash
bash context/map/Scripts/Terytorium/explore.sh 2025-11-28
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out /tmp/hotspots.json
python -I context/map/Scripts/Terytorium/report.py /tmp/hotspots.json
python -I context/map/Scripts/Terytorium/query.py /tmp/hotspots.json "Download=src/NzbDrone.Core/Download,src/NzbDrone.Core.Test/Download"
python -I context/map/Scripts/Terytorium/quarters.py /tmp/hotspots.json
python -I context/map/Scripts/Terytorium/quarters.py /tmp/hotspots.json --by author
bash context/map/Scripts/Terytorium/github_fetch.sh /tmp/gh Sonarr/Sonarr 2025-11-28
python -I context/map/Scripts/Terytorium/fixes.py /tmp/hotspots.json --gh /tmp/gh
python -I context/map/Scripts/Terytorium/coupling.py /tmp/hotspots.json --check-head
python -I context/map/Scripts/Terytorium/hubs.py /tmp/hotspots.json --inspect 10
```

Uwagi:

- `MASS_COMMITS` w `hotspots.py` to lista sprawdzona ręcznie dla okna 2025-11-28 → 2026-11-28. Przy innym oknie
  trzeba ją ustalić na nowo na podstawie sekcji „kandydaci na masowe zmiany” z `explore.sh`.
- `ISSUE_HINTS` w `fixes.py` (etykiety i słowa w tytule, po których zgłoszenia trafiają do obszarów) są ustawione
  dla 5 obszarów z tego okna. Przy innym TOP trzeba je dopisać.
