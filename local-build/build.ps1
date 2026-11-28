<#
.SYNOPSIS
  Runs `dotnet build` for Sonarr on a machine with Smart App Control enabled.
.DESCRIPTION
  SAC blocks the unsigned Sentry.SourceGenerators analyzer, so a plain `dotnet build` fails with CS8034.
  This wrapper adds skip-sac-blocked-analyzers.targets, which drops that analyzer from compilation.
  Builds src/Sonarr.sln unless a .sln/.csproj is given; every argument is passed on to `dotnet build`.
.EXAMPLE
  ./local-build/build.ps1                                       # whole solution
  ./local-build/build.ps1 -c Release                            # extra dotnet build options
  ./local-build/build.ps1 src/NzbDrone.Core/Sonarr.Core.csproj  # a single project
#>
$targets = Join-Path $PSScriptRoot 'skip-sac-blocked-analyzers.targets'
$src = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\src'))
$buildArgs = @($args)
$hasSolution = $buildArgs | Where-Object { "$_" -match '\.(sln|slnx)$' }
$hasProject = $buildArgs | Where-Object { "$_" -match '\.(csproj|proj)$' }

if (-not $hasSolution -and -not $hasProject) {
    $buildArgs = @(Join-Path $src 'Sonarr.sln') + $buildArgs
}
elseif ($hasProject -and -not $hasSolution) {
    # src/Directory.Build.props loads $(SolutionDir)stylecop.json. Outside a solution build SolutionDir is
    # empty, StyleCop falls back to its defaults and fails with SA1200, so point it at src/ explicitly.
    $buildArgs += "-p:SolutionDir=$src/"
}

dotnet build @buildArgs "-p:CustomAfterMicrosoftCommonTargets=$targets"
exit $LASTEXITCODE
