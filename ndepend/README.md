# NDepend

Static analysis of the Sonarr backend with NDepend 2027.1 (`Sonarr.ndproj`).

## Why WSL

On this machine, Windows Smart App Control blocks NDepend's unsigned DLLs (`0x800711C7`),
so `NDepend.Console.exe` cannot start. Analysis therefore runs in WSL (Ubuntu) through
`dotnet NDepend.Console.MultiOS.dll`. The MultiOS report has no diagrams (graph/matrix images);
everything else (rules, debt, quality gates, metrics, trends) is available.

## One-time setup (WSL Ubuntu)

- .NET SDK 10.0.404 in `~/.dotnet` (`dotnet-install.sh --version 10.0.404 --install-dir ~/.dotnet`)
- `libicu` (`sudo apt install libicu78`)
- Evaluation licence: `./ndepend/run-ndepend.ps1 regeval` (14 days, needs internet)

## Usage (from Windows, repo root)

```powershell
./ndepend/run-ndepend.ps1 -Build -Open   # build in WSL (Debug, PDBs, no PathMap), analyze, open report
./ndepend/run-ndepend.ps1                # analyze existing build
./ndepend/run-ndepend.ps1 gate           # quality gates -> NDependOut/QualityGateCheck.json + .sarif
./ndepend/run-ndepend.ps1 issues         # all issues  -> NDependOut/IssueCheck.json + .sarif
./ndepend/run-ndepend.ps1 create         # regenerate Sonarr.ndproj from _output/net10.0/Sonarr*.dll
```

Inside WSL the same commands are available as `bash ndepend/ndepend.sh <command>`.

Exit codes: `0` OK, `2` quality gate failed or issues found (`gate`, `issues`), `1` error,
or a failed quality gate for a plain `analyze`.

## Notes

- `build` passes `-p:PathMap=`. `src/Directory.Build.props` maps source paths in the PDBs to `./...`,
  and with those relative paths NDepend finds no source files: comment metrics are 0 and issues have
  no file/line. Without `PathMap` the PDBs reference `/mnt/f/...`, so analyze only assemblies built
  by `build` **in WSL**. `analyze`, `gate` and `issues` warn when `_output/net10.0` doesn't come from
  that build (marker `_output/net10.0/.ndepend-wsl-build`, commit of HEAD at build time).
  After a WSL build, rebuild from Windows before running Sonarr locally.
- No code coverage is imported. The coverage quality gates are then skipped, but
  `QualityGateCheck.json` still reports them as `"status": "Pass"` with `"value": null`.
  Read `value: null` as "not evaluated". Rules that need coverage are skipped as well
  (see `NDependOut/InfoWarnings.xml`).
- `Sonarr.Update` (built to `_output/Sonarr.Update/`), `ServiceInstall` and `ServiceUninstall`
  are not part of the analysis.
- Inputs are the application assemblies in `_output/net10.0` (tests excluded). The `.sln` input
  doesn't work, because `Directory.Build.props` redirects `OutputPath` to `_output/`.
- Results go to `ndepend/NDependOut/` (git-ignored). Each run is kept in `NDependOut/<yyyy_MM>/...`
  and serves as the baseline for "new issues since baseline". The baseline is the kept run closest
  to 30 days ago, so during the first 30 days it is the oldest run, not a fixed release or branch.
  Delete `NDependOut/` to start a new baseline.
- Override the NDepend install location with `-NDependDir` (PowerShell) or `NDEPEND_DIR` (bash).
