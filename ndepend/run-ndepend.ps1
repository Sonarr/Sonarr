<#
.SYNOPSIS
  Runs NDepend for Sonarr from Windows through WSL (see ndepend/README.md).
.EXAMPLE
  ./ndepend/run-ndepend.ps1 -Build -Open      # build in WSL, analyze, open the HTML report
  ./ndepend/run-ndepend.ps1 gate              # quality gates -> NDependOut/QualityGateCheck.json/.sarif
#>
param(
    [ValidateSet('analyze', 'gate', 'issues', 'build', 'create', 'regeval', 'help')]
    [string]$Command = 'analyze',
    [switch]$Build,
    [switch]$Open,
    [string]$Distro = 'Ubuntu',
    [string]$NDependDir = 'F:\DevCode\10x\NDepend_2027.1.2.9818'
)

function ConvertTo-WslPath([string]$Path) {
    $full = [IO.Path]::GetFullPath($Path)
    '/mnt/' + $full.Substring(0, 1).ToLower() + $full.Substring(2).Replace('\', '/')
}

$script = ConvertTo-WslPath (Join-Path $PSScriptRoot 'ndepend.sh')
$env:NDEPEND_DIR = ConvertTo-WslPath $NDependDir

function Invoke-NDependSh([string]$Cmd) {
    wsl -d $Distro -- env "NDEPEND_DIR=$($env:NDEPEND_DIR)" bash $script $Cmd | Out-Host
    return $LASTEXITCODE
}

$started = Get-Date

if ($Build -and $Command -ne 'build') {
    $code = Invoke-NDependSh 'build'
    if ($code -ne 0) { exit $code }
}

$code = Invoke-NDependSh $Command

# Exit codes: 0 = OK, 2 = quality gate failed / issues found (gate, issues), 1 = error or failed gate (analyze)
$report = Join-Path $PSScriptRoot 'NDependOut\NDependReport.html'
if ($Open) {
    # Only 'analyze' writes the HTML report; don't open one left over from an earlier run.
    if ((Test-Path $report) -and (Get-Item $report).LastWriteTime -ge $started) { Start-Process $report }
    else { Write-Warning "This run produced no new HTML report ($report)" }
}
exit $code
