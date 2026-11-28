# GitHub Actions workflows

Przegląd workflow w `.github/workflows/`. Kolumna „Status na forku” dotyczy `darmedo/Sonarr` (stan z 2026-11-28).

| Workflow | Status na forku | Pliki | Opis / odpowiedzialność | Uwagi |
| --- | --- | --- | --- | --- |
| **Build** | ⛔ wyłączony | `build_v5.yml`, `../actions/build`, `../actions/test`, `../actions/package`, `../actions/archive`, `../actions/publish-test-artifact` | Główne CI: `prepare` (wersja, framework) → `backend` i `frontend` (build) → `unit_test`, `unit_test_postgres`, `integration_test` → `deploy` (wywołuje `deploy.yml`) → `notify` (Discord). | Trigger: push i PR do `develop` (pomija zmiany samego `openapi.json`, a dla PR również `Localization/Core/**`). `deploy` i `notify` są celowo ograniczone do `Sonarr/Sonarr`, więc na forku są pomijane (patrz komentarze w pliku). Sekret: `DISCORD_WEBHOOK_URL`. |
| **Deploy** | ⛔ wyłączony | `deploy.yml`, `../actions/package` | Pakuje buildy dla wszystkich platform, tworzy GitHub Release z release notes (od poprzedniego release'u danej wersji głównej) i publikuje aktualizację w `services.sonarr.tv`. | Wywoływany tylko z Build (`workflow_call`), na `develop`. Pre-release, gdy gałąź ≠ `main`. Sekret: `SERVICES_API_KEY`. |
| **API Docs** | ⛔ wyłączony | `api_docs.yml`, `docs.sh`, `src/Sonarr.Api.*/**`, `src/Sonarr.Http/**`, `src/**/*.csproj` | Generuje `openapi.json`, commituje go na gałąź `api-docs` (force push) i otwiera PR do `develop`. Przy błędzie wysyła powiadomienie na Discord. | Trigger: poniedziałki o 00:00 UTC, push do `develop` w podanych ścieżkach, ręcznie. Sekrety: `OPENAPI_PAT`, `DISCORD_WEBHOOK_URL`. |
| **Close stale waiting-for-info issues** | ⛔ wyłączony | `close_incomplete_issues.yml` | Zamyka issue z etykietą `waiting-for-info`, które są nieaktywne od 7+ dni, i dodaje komentarz. | Trigger: codziennie o 00:00 UTC, ręcznie. Współpracuje z *Label incomplete issues*. |
| **Close stale draft PRs** | ⛔ wyłączony | `close_stale_draft_prs.yml` | Zamyka drafty PR bez aktywności autora od 90 dni i dodaje komentarz z `@autor`. | Trigger: codziennie o 00:00 UTC, ręcznie. |
| **Lock threads** | ⛔ wyłączony | `lock.yml` | Blokuje issue nieaktywne od 90 dni (powód: `resolved`), bez komentarza. | Trigger: codziennie o 00:00 UTC, ręcznie. Pomija issue z etykietą `one-day-maybe`. |
| **Label incomplete issues** | ✅ aktywny | `label_invalid_issues.yml`, `../ISSUE_TEMPLATE/*` | Sprawdza treść issue względem szablonów: dodaje lub zdejmuje `waiting-for-info` i dodaje `needs-triage` issue utworzonym bez szablonu. Za każdym razem dodaje komentarz z listą braków. | Trigger: issue opened / reopened / edited. |
| **Support Requests** | ✅ aktywny | `support-requests.yml` | Issue oznaczone etykietą `support` dostaje komentarz z linkami do kanałów wsparcia i jest zamykane (`not planned`). | Trigger: issue labeled / unlabeled / reopened. Akcja: `dessant/support-requests`. |
| **Pull Request Labeler** | ✅ aktywny | `labeler.yml`, `../labeler.yml` | Dodaje do PR etykiety obszarów (np. `connection`, `db-migration`, `download-client`) na podstawie zmienionych ścieżek. | Trigger: `pull_request_target`. Reguły są w `.github/labeler.yml`. |
| **Merge Conflict Labeler** | ✅ aktywny | `conflict_labeler.yml` | Oznacza etykietą `merge-conflict` PR-y, które mają konflikty z `develop`. | Trigger: push do `develop`, synchronize PR do `develop`. |
| **No Autopilot** | ⛔ wyłączony | `no_autopilot.yml`, `../PULL_REQUEST_TEMPLATE.md` | Wykrywa PR-y napisane przez AI bez przeglądu człowieka (sprawdza checkboxy szablonu i treść). Takie PR-y oznacza etykietą `autopilot`, komentuje i zamienia w draft. | Trigger: PR opened / reopened / edited / synchronize / ready_for_review. Pomija OWNER/MEMBER, Weblate i PR z etykietą `autopilot: skip`. Sekret: `NO_AUTOPILOT_TOKEN`. |
| **Wrong Base Branch** | ⛔ wyłączony | `wrong_base_branch.yml` | Komentuje PR skierowany na gałąź inną niż domyślna. | Trigger: PR opened. Pomija OWNER/MEMBER. |

## Powiązana konfiguracja (to nie są workflow)

| Plik | Rola |
| --- | --- |
| `../dependabot.yml` | Co tydzień sprawdza aktualizacje devcontainers. |
| `../release.yml` | Kategorie release notes generowanych przez GitHub. Pomija autorów `Weblate` i `SonarrBot`. |
| `../labeler.yml` | Reguły ścieżek → etykiet dla *Pull Request Labeler*. |

## Fork `darmedo/Sonarr`

- Warunki `github.repository == '...'` są ustawione na `darmedo/Sonarr`, z wyjątkiem jobów `deploy` i `notify` w `build_v5.yml`.
- Workflow oznaczone jako wyłączone zostały wyłączone w ustawieniach GitHub Actions (`gh workflow disable`), a nie w plikach. Włączysz je poleceniem `gh workflow enable <nazwa> -R darmedo/Sonarr`.
- Workflow z `schedule` uruchamiają się tylko z gałęzi domyślnej.
