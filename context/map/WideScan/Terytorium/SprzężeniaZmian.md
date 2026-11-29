# Sprzężenia zmian — które obszary zmieniają się razem

- **Okno:** 2025-11-28 → 2026-11-28; te same 647 commitów i te same obszary co w [NajczęściejZmienianeObszary.md](NajczęściejZmienianeObszary.md)
- **Data analizy:** 2026-11-28
- **Skrypt:** [`context/map/Scripts/Terytorium/coupling.py`](../../Scripts/Terytorium/coupling.py)

## Jak liczone

- **Obszary** to te same katalogi co w rankingu. Testy są doliczone do swoich modułów, więc para „kod + jego testy” nie powstaje.
  Pliki-szum (np. `en.json`, które zmienia się przy prawie każdej zmianie UI) są odcięte.
- **Pominięte commity przekrojowe:** 35 commitów (5%) dotykających więcej niż 10 obszarów naraz, np. redesign v5,
  migracje „Use react-query for …”, „TypedResults for API v5 endpoints” (39 obszarów). Wiązałyby wszystko ze wszystkim.
- **Commity jednoobszarowe:** 352 z pozostałych 612 dotykają jednego obszaru, więc nie tworzą par. Pary powstają z 260 commitów.
- **Razem** = w ilu commitach obie strony zmieniły się jednocześnie.
- **% mniej aktywnego** = razem / liczba commitów mniej aktywnego z dwóch obszarów. Liczę ją w tym samym zbiorze, bez
  commitów przekrojowych, więc liczby obszarów są niższe niż w rankingu.
- **× losowo** to dodatkowa kolumna: ile razy częściej para występuje razem, niż gdyby obszary zmieniały się niezależnie.
  Odróżnia prawdziwe sprzężenie od zbiegu dwóch bardzo aktywnych obszarów.
- **Minimum:** 5 wspólnych commitów.

> **Stan w HEAD (sprawdzone 2026-11-28):** pary 1, 8, 9, 10 i 13 (z Reduxem) są **historyczne**, bo strony Redux już nie ma
> w repo. Pozostałe pary stoją na istniejących plikach. Wszystkie pliki nazwane w tym dokumencie istnieją. Szczegóły:
> [WspólneMianownikiIStanPlików.md](WspólneMianownikiIStanPlików.md).

## Najczęstsze pary

| # | Para | Razem | % mniej aktywnego | Commity A / B | × losowo | Co je łączy |
|---|---|---|---|---|---|---|
| 1 | `Store + App/State (Redux)` + `typings` | 10 | 71% | 33 / 14 | 13 | Migracja Redux → react-query: typy stanu usuwane razem ze store'em (wygasłe w VI 2026) |
| 2 | `App` + `Components/Page` | 9 | 69% | 13 / 32 | 13 | Szkielet aplikacji rozdzielony na dwa foldery: `PageSidebar.tsx` + `AppRoutes.tsx` (nowa strona = trasa + pozycja w menu) |
| 3 | `Series` + `Series/Index` | 9 | 38% | 24 / 30 | 8 | Widok listy seriali + jego magazyn opcji i hook danych (`seriesOptionsStore.ts`, `useSeries.ts`) |
| 4 | `Core/Download` + `Core/MediaFiles` | 9 | 21% | 44 / 43 | 3 | Szew pobranie → import: `CompletedDownloadService` ↔ `DownloadedEpisodesImportService`, `ManualImportService` |
| 5 | `Core/MediaFiles` + `Core/Parser` | 8 | 19% | 43 / 43 | 3 | Import rozpoznaje pliki parserem (m.in. paczki wielosezonowe) |
| 6 | `Api.V3/Config` + `Api.V5/Settings` | 7 | 88% | 8 / 16 | 34 | Te same ustawienia w dwóch wersjach API: `HostConfigController` (v3) ↔ `GeneralSettingsController` (v5) |
| 7 | `Settings/Profiles` + `Settings/Tags` | 7 | 58% | 29 / 12 | 12 | Szczegóły tagu pokazują, gdzie jest używany (`TagDetailsModalContent`) |
| 8 | `Helpers/Hooks` + `Redux` | 7 | 35% | 20 / 33 | 7 | Migracja Redux: hooki przejmują rolę store'u |
| 9 | `Components/Form` + `Redux` | 7 | 21% | 33 / 33 | 4 | Migracja Redux: pola formularzy przepinane ze store'u na react-query |
| 10 | `Redux` + `typings/Settings` | 6 | 100% | 33 / 6 | 19 | Migracja Redux |
| 11 | `Api.V3/Indexers` + `Api.V5/Release` | 6 | 100% | 6 / 9 | 68 | Wysyłanie release'ów do Sonarra z zewnątrz (push) obsługiwane równolegle w v3 i v5 (`ReleaseController`, `ReleasePushController`) |
| 12 | `Settings/DownloadClients` + `Settings/Indexers` | 6 | 55% | 13 / 11 | 26 | Bliźniacze ekrany providerów (`EditDownloadClientModalContent` ↔ `EditIndexerModalContent`) |
| 13 | `Settings/Tags` + `Redux` | 6 | 50% | 12 / 33 | 9 | Migracja Redux |
| 14 | `Core/Download` + `Core/Indexers` | 6 | 38% | 44 / 16 | 5 | Release z indeksera przekazywany do klienta pobierania |
| 15 | `Core/DecisionEngine` + `Core/Parser` | 6 | 33% | 18 / 43 | 5 | Decyzja o pobraniu opiera się na wyniku parsera |

Ścieżki skrócone: `Core/…` = `src/NzbDrone.Core/…`, `Api.V3/…` i `Api.V5/…` = `src/Sonarr.Api.V3/…` i `src/Sonarr.Api.V5/…`,
pozostałe są w `frontend/src/…`.

**Inne silne pary (po % mniej aktywnego, po 5 commitów):** w `Settings` sprzęgają się:
- `CustomFormats` + `ImportLists` (62%),
- `Notifications` + `Tags` (62%),
- `ImportLists` + `Indexers` (45%),
- `ImportLists` + `Tags` (42%),
- `Core/Configuration` + `Api.V5/Settings` (50%).

## Trójki

| # | Trójka | Razem | % najmniej aktywnego |
|---|---|---|---|
| 1 | `Helpers/Hooks` + `Redux` + `typings` | 5 | 36% |
| 2 | `Settings/Tags` + `Redux` + `typings` | 5 | 42% |
| 3 | `Core/DecisionEngine` + `Core/MediaFiles` + `Core/Parser` | 5 | 28% |

Inne trójki nie osiągają 5 wspólnych commitów.

## Co z tego wynika

- **Migracja Redux to 5 z 15 par i 2 z 3 trójek, ale to sprzężenie wygasłe.** Warstwy już nie ma („Goodbye Redux”, 2026-06-20),
  więc te pary nie opisują dzisiejszego kodu.
- **Równoległe API v3 i v5 to najmocniejsze sprzężenie w repo** (88–100%, ×34–68). Każda zmiana ustawień ogólnych i wysyłania
  release'ów w v3 idzie w parze ze zmianą w v5. To koszt utrzymywania dwóch wersji API.
- **Backend ma jeden łańcuch:** `Parser` → `DecisionEngine` → `Download` → `MediaFiles` (pary 4, 5, 14, 15 i trójka 3).
  Sprzężenia są umiarkowane (19–38%, ×3–5), czyli moduły zmieniają się głównie osobno, a razem na styku etapów.
- **Ekrany ustawień providerów** (indeksery, klienci pobierania, listy importu, powiadomienia) zmieniają się razem, bo dzielą
  ten sam wzorzec. `Tags` łączy się z każdym z nich, bo pokazuje użycie tagu we wszystkich.

## Obszary z TOP 3 rankingu

### 1. `frontend/src/Components/Page`: jeden moduł z `frontend/src/App`

- **Przekrojowe:** 18 z 50 commitów (36%), pominięte. Z pozostałych 32 aż 9 (28%) dotyka wyłącznie tego obszaru.
- **Główny partner:** `App`, 9 commitów, czyli **69% wszystkich zmian `App`** (×13). Pliki: menu boczne `PageSidebar.tsx` i trasy
  `AppRoutes.tsx`. Dodanie strony to zawsze trasa i pozycja w menu.
- **Drugi partner:** `Styles/Variables`, 4 commity = 67% jego zmian (breakpointy, przyklejony nagłówek na małych ekranach).
- **Pozostali partnerzy** (`Series/Index`, `Components`, `Series/Details`) mają po 4–6 commitów, ≤20%, i łączą się
  przez kampanie dostępności i mobile.
- **Wniosek:** `App` i `Components/Page` warto traktować jako jeden moduł „szkielet aplikacji”. Zmiany w szkielecie
  nie ciągną za sobą funkcji.

### 2. `frontend/src/Series/Index`: sprzężony z warstwą danych seriali

- **Przekrojowe:** 18 z 48 commitów (38%). Z pozostałych 30 jedna trzecia dotyka tylko listy.
- **Główny partner:** `frontend/src/Series`, 9 commitów = **38% zmian `Series`** (×8). Zmiana widoku listy (kolumny,
  tagi, statystyki) zwykle rusza też `seriesOptionsStore.ts` (opcje widoku) i `useSeries.ts` (dane).
- **Backend:** `Api.V5/Series`, 3 commity = 16%. To funkcje przechodzące przez cały stos: filtry po jakości pliku
  i typie release'u, usuwanie plików dla zaznaczonych seriali.
- **Wniosek:** przy zmianie listy trzeba sprawdzić magazyn opcji i hook danych, a nowe filtry wymagają też API v5.

### 3. `frontend/src/Components/Form`: wspólna biblioteka bez jednego partnera

- **Przekrojowe:** 14 z 47 commitów (30%). To migracje react-query, redesign v5, dostępność i „Convert remaining FormGroup
  usages to FormRow” (16 obszarów naraz).
- **Partnerzy:** najsilniejszy był `Redux` (7 commitów, 21%), ale to zakończona migracja. Dalej są już tylko pojedyncze
  powiązania po 3–4 commity z różnymi ekranami: `Settings/MediaManagement`, `AddSeries`, `Components/Modal`, `Components/Table`, `Settings/Profiles`.
- **Wniosek:** klasyczna biblioteka współdzielona. Nie ma stałego partnera, ale zmiana jej interfejsu rozchodzi się po wielu
  ekranach naraz, dlatego tyle jej commitów jest przekrojowych. Zmiany propsów komponentów formularza trzeba planować jako
  zmiany wielu ekranów.

## Czułość progu

Przy progu 6, 10 i 15 obszarów na commit czołówka się nie zmienia: `App` + `Components/Page`, `Series` + `Series/Index`,
`Redux` + `typings` i `Core/Download` + `Core/MediaFiles`.
- **Próg 15:** dochodzą pary z migracji Redux (`Helpers/Hooks` + `Redux` 10, `Components/Form` + `Redux` 9) oraz
  `Api.V3/Config` + `Api.V5/Settings` (9 commitów, 90%).
- **Próg 6:** `App` + `Components/Page` rośnie do 80%.

## Ograniczenia

- **Wspólny commit to sprzężenie zmian, a nie zależność w kodzie.** Pokazuje, co zmienia się razem, a nie co czego używa.
  Zależności statyczne to osobny pomiar, np. graf importów.
- **Małe liczby.** Najmocniejsze pary mają 6–10 wspólnych commitów, a jedna kampania potrafi sama zbudować parę
  (migracja Redux).
- **Próg przekrojowości jest umowny:** >10 obszarów to około 95. percentyl. Wyniki dla 6 i 15 pokazałem wyżej.
- **Obszar `Components` (pliki leżące bezpośrednio w folderze) jest workiem różnych komponentów,** więc jego pary trudno
  interpretować.
- **Ten sam wkład bywa podzielony na kilka commitów** (PR-y wchodzą przez rebase). Jedna zmiana może więc dać kilka wspólnych
  commitów albo rozłożyć się na commity bez par. Nie da się tego odtworzyć z samej historii.

## Jak odtworzyć

Z katalogu głównego repo (Git Bash):

```bash
python -I context/map/Scripts/Terytorium/hotspots.py --since 2025-11-28 --out /tmp/hotspots.json
python -I context/map/Scripts/Terytorium/coupling.py /tmp/hotspots.json                       # próg 10, min. 5 wspólnych
python -I context/map/Scripts/Terytorium/coupling.py /tmp/hotspots.json --max-areas 6 --min-support 3
```
