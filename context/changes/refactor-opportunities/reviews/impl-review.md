<!-- IMPL-REVIEW-REPORT -->
# Implementation Review: Refaktoryzacja K6 i K11 — kontrakt `/api/v5/parse` i predykat kompletności pobrania

- **Plan**: context/changes/refactor-opportunities/plan.md
- **Scope**: Full plan
- **Reviewed phases**: 1, 2, 3, 4, 5
- **Date**: 2026-12-07
- **Verdict**: APPROVED
- **Findings**: 0 critical, 1 warning, 2 observations

Phases 2 and 5 were reviewed in full (code and automated criteria). Their remaining manual items (2.5, 2.6, 5.6) can only be checked after a push, so they are counted as pending, not as gaps.

## Verdicts

| Dimension | Verdict |
|-----------|---------|
| Plan Adherence | PASS |
| Scope Discipline | PASS |
| Safety & Quality | WARNING |
| Architecture | PASS |
| Pattern Consistency | PASS |
| Success Criteria | PASS |

## Evidence

- **Diff 9a5d849d96^..2822c2951c**: touches only the 9 `src` files from "Changes Required" plus `plan.md`. Every planned file is in the diff, and nothing outside the plan was changed.
- **Plan drift (every phase MATCH)**:
  - The predicate is the removed inline expression from `CompletedDownloadService`, character for character.
  - In `ManualImportService`, the second `Imported` filter selects the same results as the first.
  - Every "NOT doing" boundary holds: no frontend change, no edit to `openapi.json`, no nested DTOs, no K11 behaviour change.
- **Automated criteria, re-run 2026-12-07**:
  - Debug build: OK.
  - v5 API tests: 6/6.
  - git and grep criteria 1.3, 2.3, 2.4, 3.4, 4.3, 4.4, 5.4, 5.5: empty, as expected.
  - Release build: OK.
  - WSL `ManualImportCompletionFixture`: 6. Filter 4.2: 40 (= 33 + 7). Filter 5.2: 43 (= 31 + 5 + 7). MediaFiles|Download slice: Total 1248 (= 1236 + 5 + 7), 0 failed.
- **Subagent claim refuted**: a subagent said `nullable: true` would disappear from the DTO's collections in OpenAPI. The existing v5 `ParsedEpisodeInfoResource` also declares `= []` and has `nullable: true` in `openapi.json`, so only `readOnly` changes, as the plan predicts.

## Findings

### F1 — The JSON snapshot leaves ~7 of the 28 fields unchecked

- **Severity**: ⚠️ WARNING
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Safety & Quality
- **Location**: src/NzbDrone.Api.Test/v5/Parse/ParseControllerFixture.cs:157-185
- **Detail**:
  - The plan names `ParseControllerFixture` as the only guard that the JSON stays identical.
  - Both titles (S01-S03 and S01E05) leave several fields null or default:
    - `airDate` and `dailyPart` are null, so they are not serialized at all;
    - `absoluteEpisodeNumbers` and `specialAbsoluteEpisodeNumbers` are `[]`;
    - `isDaily`, `isAbsoluteNumbering` and `special` are `false`.
  - A swapped assignment in the mapper (e.g. `AbsoluteEpisodeNumbers = model.SpecialAbsoluteEpisodeNumbers`) or a dropped `AirDate` would therefore pass the test.
  - I read `ParsedTitleInfoResource.cs:47-76`: today all 28 assignments are correct 1:1. The gap is only in the guard against future regressions.
- **Fix A ⭐ Recommended**: Add a pure mapper test that gives every one of the 28 fields a distinct non-default value and asserts the DTO equals the source, field by field (`BeEquivalentTo`). Model it on `v3/Parse/ParsedEpisodeInfoResourceFixture.cs`.
  - Strength: Covers all 28 fields regardless of what the parser returns for a given title, and catches swaps between fields of the same type.
  - Tradeoff: It does not check JSON order. The existing snapshot still does that for the fields it covers.
  - Confidence: HIGH — the v3 precedent works the same way; the mapper is a pure function.
  - Blind spot: Computed properties (`IsDaily`, `ReleaseType`…) have to be set through source fields, not directly. Some combinations may be hard to build.
- **Fix B**: Add a daily title and an anime title with absolute numbering to `ParseControllerFixture`, with literals captured from the current code.
  - Strength: Keeps a single kind of guard: the JSON text through the controller.
  - Tradeoff: The new literals are captured after phase 2, so they pin the current state, not the pre-refactor one. `specialAbsoluteEpisodeNumbers` and `special` likely stay empty.
  - Confidence: MED — depends on what the parser returns for the chosen titles.
  - Blind spot: Haven't checked which titles fill the special fields.
- **Decision**: FIXED via Fix A
  - Variant: instead of one object with distinct values (impossible for 7 bools), the new `src/NzbDrone.Api.Test/v5/Parse/ParsedTitleInfoResourceFixture.cs` changes one field per case on a default `ParsedEpisodeInfo`, then compares the whole DTO with the model by member name (`BeEquivalentTo`). It covers 24 cases plus the default model and the null model.
  - The computed `IsPossibleSceneSeasonSpecial` and the `SeasonPack` value of `ReleaseType` are set through their source fields.
  - Result: v5 in WSL 32/32. A Windows run fails because SAC blocks the newly built `Sonarr.Api.Test.dll`.
  - Mutation check: I temporarily swapped IsSeasonExtra↔IsSeasonTitle and ReleaseGroup↔ReleaseHash, removed AirDate and wired IsDaily to FullSeason, then restored the file from git. Exactly the expected cases failed (7 new + 2 snapshots).

### F2 — The plan's `wsl dotnet test` commands fail as written

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Success Criteria
- **Location**: context/changes/refactor-opportunities/plan.md:145, :290-292, :354, :392-393
- **Detail**:
  - `wsl dotnet …` returns `/bin/bash: line 1: dotnet: command not found`, both from PowerShell and from Git Bash.
  - dotnet is installed as `~/.dotnet/dotnet`, which is not on the PATH of WSL's non-interactive shell.
  - The results recorded in the commits reproduce only with the full path: `wsl -e bash -c '$HOME/.dotnet/dotnet test …'`.
- **Fix**: In "Critical Implementation Details" (plan.md:145), replace `wsl dotnet test` with `wsl -e bash -c '$HOME/.dotnet/dotnet test <dll> --filter "…"'`, or add dotnet to PATH in WSL (`~/.profile` is not enough for `wsl -e`; it has to be `/etc/environment` or a symlink in `/usr/local/bin`).
- **Decision**: FIXED
  - In plan.md, all 6 occurrences of `wsl dotnet test` became `wsl -e /home/dariu/.dotnet/dotnet test`. This needs no nested quoting of `--filter "…"`, unlike `bash -c '…'`.
  - I added a note on the reason in Critical Implementation Details.
  - Verified from PowerShell: 13/13.

### F3 — Manual items 2.5, 2.6 and 5.6 assume a push to `develop`

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Success Criteria
- **Location**: context/changes/refactor-opportunities/plan.md:250-251, :399, :475-476, :516
- **Detail**:
  - The work now lives on `refactor/refactor-opportunities` (pushed; `origin` = 2822c2951c).
  - `build_v5.yml:3-13` runs only on push to `develop` or a PR to `develop`.
  - `api_docs.yml:3-16` runs on push to `develop` (changes under `src/Sonarr.Api.*/**`), on `workflow_dispatch` and on a weekly cron.
  - Pushing the branch alone therefore triggers neither 2.6/5.6 nor the bot PR for 2.5.
  - Note: local `develop` is 3 commits ahead of `origin/develop`.
- **Fix**: Reword 2.5, 2.6 and 5.6: CI `build_v5` green on a PR `refactor/refactor-opportunities → develop`; check the API Docs bot PR after merging into `develop`.
- **Decision**: FIXED
  - I reworded plan.md:63, :251-252, :400 and :425-426: CI `build_v5` on a PR `refactor/refactor-opportunities` → `develop`, and the API Docs bot PR after the merge into `develop`, with the reason (the workflow triggers).
  - The Progress step titles (2.5, 2.6, 5.6) are unchanged, per the Progress rule.

## Triage summary

- Fixed: F1 (Fix A, variant: one field per case), F2, F3 (3)
- Skipped / Accepted / Rule: none
