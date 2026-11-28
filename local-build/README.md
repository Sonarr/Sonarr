# Local build

`dotnet build` for Sonarr on a Windows machine with Smart App Control (SAC) turned on.

## Why

SAC blocks the unsigned Roslyn analyzer that ships in the Sentry NuGet package, so a plain build fails:

```
CSC : error CS8034: Unable to load Analyzer assembly ...\.nuget\packages\sentry\5.16.3\analyzers\dotnet\cs\Sentry.SourceGenerators.dll
... An Application Control policy has blocked this file. (0x800711C7)
```

`-p:SentryDisableSourceGenerator=true` does not help, because the generator reads that switch itself and
still has to load first.

## Usage (from the repo root, PowerShell)

```powershell
./local-build/build.ps1                                          # src/Sonarr.sln
./local-build/build.ps1 -c Release                               # extra dotnet build options
./local-build/build.ps1 --no-restore --no-incremental            # options without a target -> whole solution
./local-build/build.ps1 src/NzbDrone.Common/Sonarr.Common.csproj  # a single project
```

Every argument goes on to `dotnet build`. Output lands where a normal build puts it: `_output/net10.0/`
and `_tests/net10.0/`. The script exits with the `dotnet build` exit code.

### Tests

`dotnet test` builds first and hits the same error. Build with the script, then run tests with `--no-build`:

```powershell
./local-build/build.ps1
dotnet test src/NzbDrone.Common.Test/Sonarr.Common.Test.csproj --no-build
dotnet test src/NzbDrone.Common.Test/Sonarr.Common.Test.csproj --no-build --filter "Name=should_fetch_once"
```

**Known SAC failure:** SAC also blocks the locally built `Sonarr.Api.V3.dll` itself (Code Integrity event 3077,
both the `_tests/` and the `_output/` copy; `Sonarr.Core.dll`, `Sonarr.Http.dll` and the rest load fine).
Any code that loads it fails with `FileLoadException ... An Application Control policy has blocked this file`.
In `Sonarr.Common.Test` that is `ServiceFactoryFixture.event_handlers_should_be_unique`. Without it, the project
passes (763 passed, 20 skipped, as of 2026-11-28):

```powershell
dotnet test src/NzbDrone.Common.Test/Sonarr.Common.Test.csproj --no-build `
  --filter "FullyQualifiedName!=NzbDrone.Common.Test.ServiceFactoryFixture.event_handlers_should_be_unique"
```

That test is not broken. It needs a machine without SAC (WSL, CI). Sonarr loads the same assembly list
at startup, so expect the app run from `_output/net10.0` on this machine to hit the same block.

Other commands that build (`dotnet publish`, `dotnet test` without `--no-build`) need the same two properties
the script passes: `-p:CustomAfterMicrosoftCommonTargets=<repo>/local-build/skip-sac-blocked-analyzers.targets`,
and `-p:SolutionDir=<repo>/src/` when the target is a single project.

## How it works

- `skip-sac-blocked-analyzers.targets` runs before `CoreCompile` and removes the `Sentry.SourceGenerators`
  analyzer from compilation. It matches by file name, so it keeps working after a Sentry version bump.
  `build.ps1` hands it to MSBuild via `CustomAfterMicrosoftCommonTargets`, so no file under `src/` changes.
- When you build a single `.csproj`, the script also passes `-p:SolutionDir=<repo>/src/`.
  `src/Directory.Build.props` loads `$(SolutionDir)stylecop.json`. `SolutionDir` is empty outside a solution
  build, so StyleCop would fall back to its defaults and fail with hundreds of SA1200 errors.

## Notes

- The Sentry generator only emits build metadata (`BuildVariableInitializer`) for the Sentry SDK.
  No Sonarr code uses its output, but builds made this way lack that metadata. Use them for local
  development, not for release artifacts.
- Builds in WSL (for example `./ndepend/run-ndepend.ps1 -Build`) are not affected by SAC and don't need this.
