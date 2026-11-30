# Artefakt 2: Struktura (graf zależności)

Wejście do artefaktu 2. Repo ma dwa osobne stosy (frontend TS/JS i backend C#), a narzędzia grafu nie widzą obu
naraz, więc struktura jest badana w dwóch częściach. Każda ma własne podsumowanie, dokumenty dowodowe i skrypty.
Aktywność plików i obszarów w obu częściach pochodzi z [`artifact-1-territory.md`](artifact-1-territory.md).

| Część | Zakres | Narzędzie | Podsumowanie | Dowody | Skrypty | Stan |
|---|---|---|---|---|---|---|
| Frontend | `frontend/src` | dependency-cruiser 18.9.0 | [`artifact-2-structure-frontend.md`](artifact-2-structure-frontend.md) | [`WideScan/Structure/Frontend/`](WideScan/Structure/Frontend/) | [`Scripts/Structure/Frontend/`](Scripts/Structure/Frontend/README.md) | gotowe (2026-11-29) |
| Backend | `src/` (C#) | NDepend 2027.1 + NDepend.API | `artifact-2-structure-backend.md` | [`WideScan/Structure/Backend/`](WideScan/Structure/Backend/README.md) | [`Scripts/Structure/Backend/`](Scripts/Structure/Backend/README.md) | w toku: cykle (2026-11-29), granice warstw i ryzyka testowalności (2026-11-30) gotowe |

Wspólne dla obu części:
[`WideScan/Structure/rozpoznanie-konfiguracji-i-narzedzi-grafu-zaleznosci.md`](WideScan/Structure/rozpoznanie-konfiguracji-i-narzedzi-grafu-zaleznosci.md)
(menedżery pakietów, aliasy ścieżek, graf projektów C#, dlaczego dependency-cruiser tylko dla frontendu).

## Frontend w skrócie

Pełne wnioski, strefy ryzyka i lektura na pierwszy dzień są w
[`artifact-2-structure-frontend.md`](artifact-2-structure-frontend.md). Najważniejsze:

- jedyne cykle runtime to splot 9 plików `Components/Form` ↔ `FileBrowser` ↔ `Table`, a `componentMap` w
  `FormInput.tsx:64` daje TDZ przy innym pierwszym wejściu niż `Page.tsx`;
- dolne warstwy trzymają granice, słabą granicą jest funkcja ↔ funkcja (40 importów do wnętrza cudzego ekranu);
- frontend nie ma testów, a koszt pierwszego testu wyznaczają `window.Sonarr`, store'y zustand i TDZ.

## Styk frontend ↔ backend

Pytania, których żadna część nie rozstrzygnie sama. Są na liście pytań backendu
([`WideScan/Structure/Backend/README.md`](WideScan/Structure/Backend/README.md#pytania-do-sprawdzenia-na-backendzie)):

- **kontrakt SignalR:** 21 rodzajów wiadomości w `SignalRListener.tsx` istnieje po stronie frontendu tylko w typach
  TS (pytanie 5);
- **`NzbDrone.Integration.Test`:** czy da prawdziwą instancję Sonarra dla testów e2e frontendu (pytanie 6).
