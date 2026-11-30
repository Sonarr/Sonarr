# Skrypty: ludzie (kontrybutorzy)

Skrypty użyte w [`WideScan/Contributors/`](../../WideScan/Contributors/):
[`obszary-do-kontaktu.md`](../../WideScan/Contributors/obszary-do-kontaktu.md) i
[`linia-wsparcia.md`](../../WideScan/Contributors/linia-wsparcia.md). Podsumowanie:
[`artifact-3-contributors.md`](../../artifact-3-contributors.md).

Uruchamiaj je z katalogu głównego repo. Wymagają `git` z gałęzią `upstream/develop` (żeby odciąć commity forka),
Pythona 3 bez dodatkowych paczek i zalogowanego `gh` do pobrania PR-ów.

| Skrypt | Co robi |
|---|---|
| `github_fetch.sh <katalog> [REPO] [SINCE]` | **Tylko odczyt z GitHuba** przez `gh`: PR-y zmergowane z recenzjami i plikami oraz PR-y zamknięte bez merge'a. Pobiera miesiącami, każdy miesiąc ma do 3 prób, a części skleja w `prs_merged.json` i `prs_unmerged.json`. Domyślnie upstream `Sonarr/Sonarr`. |
| `contributors.py --gh <katalog> [--since YYYY-MM-DD] [--ref develop] [--json plik.json]` | Linia wsparcia dla 5 obszarów. Szczegóły poniżej. |

**Co liczy `contributors.py`:**
- **Odcina:** boty, commity z agentem AI jako autorem, masowe zmiany (hashe z `hotspots.py`) i commity forka.
  Commit z człowiekiem jako autorem i agentem jako współautorem zostaje i jest liczony w `agent_coauthored`.
- **Łączy tożsamości** po e-mailu i nazwie, a loginy GitHuba przypisuje do osób.
- **Dla każdej osoby i obszaru:**
  - commity: poprawki, funkcje, inne, z testami;
  - współautorstwo;
  - recenzje cudzych PR-ów, w tym prośby o zmiany;
  - PR-y własne i odrzucone;
  - pierwszą i ostatnią datę;
  - tematy.
- **Dla obszaru:** listę odrzuconych PR-ów z recenzentami i listę commitów (`commit_list` w JSON-ie).
- Adresy e-mail nie trafiają na wyjście.

**Obszary** definiuje `build_areas()`: reguły ścieżek z tematem, opcjonalne włączanie commitów po treści
(`include_msg`) i tagi z tematu commita (`tags`). Lista „migracji wołających kod domeny” jest liczona grepem
na plikach w HEAD (`domain_migrations()`).

## Pułapki

- **Jedno zapytanie o cały rok:** `gh pr list` z polami `reviews` i `files` dla wszystkich PR-ów naraz kończy się
  `502 Bad Gateway` (2 z 3 prób). Pobieranie miesiącami (ok. 50 PR-ów) przechodzi.
- **Pole `commits`:** nie da się go pobrać razem z `reviews` i `files`, bo GraphQL odrzuca zapytanie (limit
  500 000 węzłów).
- **Data:** okno idzie po dacie commita (`%cd`), tak jak w `hotspots.py`. Data autora (`%ad`) daje commity
  sprzed okna, bo rebase zostawia starszą datę.
- **Login → osoba:** łączenie po numerze `#N` w treści commita daje fałszywe głosy (commit odwołuje się do
  cudzego PR-a), dlatego go nie ma. Fallback „dzień merge'a + te same pliki” bierze tylko autorów, którzy nie mają
  jeszcze loginu. Bez tego osoba mergująca (wszystkie PR-y merguje jedna) przejmowała cudze PR-y.
- **Duże PR-y:** PR liczy się do obszaru przy co najmniej 3 plikach obszaru albo co najmniej 20% swoich plików.
  Bez progu PR na 100 plików trafiał do każdego obszaru.
- **Wpisy recenzji:** jeden PR potrafi mieć ponad 100 wpisów recenzji tej samej osoby. Liczy się PR, a nie wpis.
- **Boty na GitHubie:** część kont botów nie ma „bot” w nazwie (np. TurboTheTurtle). Rozpoznaje je pole
  `author.is_bot` z `gh`.
- **Wynik nie jest w pełni deterministyczny:** dane z GitHuba się zmieniają (nowe recenzje, zamknięte PR-y).
  Część z gita jest deterministyczna.

```bash
bash context/map/Scripts/Contributors/github_fetch.sh /tmp/gh-contrib Sonarr/Sonarr 2025-11-28
python -I context/map/Scripts/Contributors/contributors.py --since 2025-11-28 --gh /tmp/gh-contrib --json /tmp/contributors.json
```
