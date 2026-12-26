#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Before,
    [Parameter(Mandatory = $true)][string]$After,
    [string]$Dotnet = 'dotnet'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-SampleFailure([string]$Code) {
    [Console]::Error.WriteLine("MATERIAL SAMPLE FAIL: $Code")
    exit 1
}

if (-not (Test-Path -LiteralPath $Before -PathType Leaf)) { Write-SampleFailure 'before-sample-not-found' }
if (-not (Test-Path -LiteralPath $After -PathType Leaf)) { Write-SampleFailure 'after-sample-not-found' }
$beforePath = (Resolve-Path -LiteralPath $Before).ProviderPath
$afterPath = (Resolve-Path -LiteralPath $After).ProviderPath
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj'
if (-not (Test-Path -LiteralPath $project -PathType Leaf)) { Write-SampleFailure 'test-project-not-found' }

$dotnetArgs = @('run', '--project', $project, '-c', 'Release', '--', '--material-sample', $beforePath, $afterPath)
$previousPreference = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
try {
    $lines = @(& $Dotnet @dotnetArgs 2>&1 | ForEach-Object { $_.ToString() })
    $exitCode = $LASTEXITCODE
}
catch {
    Write-SampleFailure 'verifier-launch-failed'
}
finally {
    $ErrorActionPreference = $previousPreference
}

$expected = 'MATERIAL SAMPLE PASS: groups=7 strings=21'
$passed = $exitCode -eq 0 -and @($lines | Where-Object { $_ -ceq $expected }).Count -eq 1
if ($passed) {
    Write-Output $expected
    exit 0
}

$failureLine = $lines | Where-Object { $_ -match '^MATERIAL SAMPLE FAIL: [A-Za-z0-9-]+$' } | Select-Object -First 1
if ($null -ne $failureLine) {
    [Console]::Error.WriteLine($failureLine)
    exit 1
}
Write-SampleFailure "verifier-exit-$exitCode"
