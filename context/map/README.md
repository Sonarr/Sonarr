# Mapa projektu Sonarr

Szeroki skan repo w krokach lekcji m4l2: każdy krok kończy się artefaktem (podsumowaniem sesji), a jego szczegóły
i skrypty leżą w osobnych folderach. Kolejne kroki czytają artefakty poprzednich.

| Krok | Artefakt | Zakres | Stan |
|---|---|---|---|
| 1. Terytorium (historia gita) | [`artifact-1-territory.md`](artifact-1-territory.md) | całe repo | gotowe |
| 2. Struktura (graf zależności) | [`artifact-2-structure.md`](artifact-2-structure.md) (wejście) | frontend + backend | w toku |
| ↳ frontend | [`artifact-2-structure-frontend.md`](artifact-2-structure-frontend.md) | `frontend/src` | gotowe |
| ↳ backend | [`artifact-2-structure-backend.md`](artifact-2-structure-backend.md) | `src/` (C#) | gotowe, [plan](WideScan/Structure/Backend/README.md) |
| 3. Ludzie (kontrybutorzy) | [`artifact-3-contributors.md`](artifact-3-contributors.md) | 5 obszarów z artefaktów 1–2 | gotowe |
| Synteza | [`repo-map.md`](repo-map.md) | z artefaktów 1–3 | gotowe (2026-11-30) |

## Układ folderów

```
context/map/
├── README.md                              ten plik
├── artifact-1-territory.md
├── artifact-2-structure.md                wejście do artefaktu 2: obie części, styk front ↔ back
├── artifact-2-structure-frontend.md
├── artifact-2-structure-backend.md
├── artifact-3-contributors.md
├── WideScan/                              dokumenty dowodowe: tabele, metodyka, komendy
│   ├── Terytorium/                        5 dokumentów historii gita
│   ├── Structure/
│   │   ├── rozpoznanie-konfiguracji-i-narzedzi-grafu-zaleznosci.md   wspólne dla obu części
│   │   ├── Frontend/                      5 dokumentów + grafy T4 i T5 (SVG)
│   │   └── Backend/                       README.md = plan, 3 dokumenty + grafy T1 i T3 (SVG)
│   └── Contributors/                      2 dokumenty: obszary do kontaktu, linia wsparcia
└── Scripts/                               skrypty; ścieżka taka sama jak dokumentów w WideScan/
    ├── Terytorium/                        Python + Bash, README.md z komendami
    ├── Contributors/                      Python + Bash (gh tylko odczyt), README.md z komendami
    └── Structure/
        ├── Frontend/                      Node (.cjs/.mjs), README.md z komendami
        └── Backend/                       NDepend.API (C#) + Python, README.md z komendami
```

## Konwencje

- **Artefakt** to podsumowanie sesji w tym katalogu: `artifact-<krok>-<wymiar>[-<część>].md`. Szczegóły są w
  `WideScan/<Wymiar>/[<Część>]/`, a skrypty w `Scripts/<Wymiar>/[<Część>]/`, czyli pod tą samą ścieżką.
- **Część** (`Frontend/`, `Backend/`) jest tylko tam, gdzie narzędzie widzi jeden stos. Terytorium i ludzie
  obejmują całe repo, więc nie mają podziału.
- **Ten sam krok, ta sama nazwa pliku** w `Frontend/` i `Backend/` (`cykle-w-aktywnych-obszarach.md`,
  `granice-warstw.md`, `ryzyka-testowalnosci.md`), żeby obie części dało się porównać obok siebie.
- **Każdy folder skryptów ma `README.md`** z opisem skryptów i komendami. Skrypty uruchamia się z katalogu głównego
  repo, a wyniki pośrednie (`hotspots.json`, `cruise.json`) zapisuje do katalogu tymczasowego, nie do repo.
- `hotspots.json` z [`Scripts/Terytorium/hotspots.py`](Scripts/Terytorium/README.md) to wspólne wejście: aktywność
  plików i obszarów w każdej analizie struktury liczona jest tymi samymi filtrami co w artefakcie 1.

## Narzędzia poza `context/map/`

| Ścieżka | Do czego |
|---|---|
| `.dependency-cruiser.cjs` (root repo) | Config bazowy grafu frontendu (`corepack yarn depcruise`). Configi w `Scripts/Structure/Frontend/` biorą z niego `options`. |
| [`ndepend/`](../../ndepend/README.md) | NDepend dla backendu, uruchamiany przez WSL (Smart App Control). |
| [`local-build/`](../../local-build/README.md) | Build .NET z obejściem Smart App Control (potrzebny NDependowi). |
| [`context/changes/csharp-import-graph-tool/`](../changes/csharp-import-graph-tool/research.md) | Badanie narzędzi do grafu C#, smoke test skryptu Roslyn. |
