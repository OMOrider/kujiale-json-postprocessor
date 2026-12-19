[CmdletBinding()]
param(
    [string]$Dotnet = 'dotnet',
    [string]$PrivateSample = '',
    [string]$ArchivedReference = '',
    [string]$V15Sample = '',
    [string]$V15Reference = '',
    [switch]$SkipTests,
    [switch]$RequireClean,
    [switch]$RequireRelease
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = (Resolve-Path (Join-Path $scriptDir '..')).Path
Set-Location -LiteralPath $repo

$script:failed = 0
$script:warned = 0
function Write-Pass([string]$Message) { Write-Host "[PASS] $Message" }
function Write-Fail([string]$Message) { Write-Host "[FAIL] $Message"; $script:failed++ }
function Write-Warn([string]$Message) { Write-Host "[WARN] $Message"; $script:warned++ }
function Write-Info([string]$Message) { Write-Host "[INFO] $Message" }
function Write-Section([string]$Message) { Write-Host ''; Write-Host "== $Message ==" }

Write-Host 'Handoff readiness check for 酷家乐JSON后处理'
Write-Info "repo: $repo"

Write-Section 'Baseline'
$baselinePath = Join-Path $repo 'handoff-baseline.json'
if (-not (Test-Path -LiteralPath $baselinePath -PathType Leaf)) {
    Write-Fail 'handoff-baseline.json is missing'
    exit 1
}
try {
    $baseline = Get-Content -Raw -Encoding UTF8 -LiteralPath $baselinePath | ConvertFrom-Json
} catch {
    Write-Fail "handoff-baseline.json cannot be parsed: $($_.Exception.Message)"
    exit 1
}
Write-Info "product=$($baseline.product) version=$($baseline.version)"
Write-Info "verified code commit: $($baseline.verifiedCodeCommit)"

foreach ($rel in $baseline.requiredFiles) {
    if (Test-Path -LiteralPath (Join-Path $repo $rel) -PathType Leaf) {
        Write-Pass "required file: $rel"
    } else {
        Write-Fail "missing required file: $rel"
    }
}

$appCsproj = Join-Path $repo 'src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj'
if (Test-Path -LiteralPath $appCsproj) {
    $xml = Get-Content -Raw -Encoding UTF8 -LiteralPath $appCsproj
    $m = [regex]::Match($xml, '<Version>\s*([^<]+)\s*</Version>')
    if ($m.Success -and $m.Groups[1].Value.Trim() -eq [string]$baseline.version) {
        Write-Pass "App csproj Version = $($baseline.version)"
    } else {
        Write-Fail "App csproj Version is not baseline $($baseline.version)"
    }
    $fv = [regex]::Match($xml, '<FileVersion>\s*([^<]+)\s*</FileVersion>')
    if ($fv.Success -and $fv.Groups[1].Value.Trim() -eq [string]$baseline.release.fileVersion) {
        Write-Pass "App csproj FileVersion = $($baseline.release.fileVersion)"
    } else {
        Write-Fail "App csproj FileVersion is not baseline $($baseline.release.fileVersion)"
    }
}

Write-Section 'Git'
$gitCmd = Get-Command git -ErrorAction SilentlyContinue
if ($null -eq $gitCmd) {
    Write-Warn 'git not found on PATH; repository history could not be checked'
} else {
    & git -C $repo rev-parse --is-inside-work-tree *> $null
    if ($LASTEXITCODE -ne 0) {
        Write-Fail "not a git work tree: $repo"
    } else {
        $head = (& git -C $repo rev-parse HEAD 2>$null | Out-String).Trim()
        Write-Info "HEAD: $head"
        Write-Info ("last commit: " + ((& git -C $repo log -1 --format=%h%x20%s 2>$null | Out-String).Trim()))
        $origin = (& git -C $repo remote get-url origin 2>$null | Out-String).Trim()
        if ($origin) { Write-Info "origin: $origin" }
        & git -C $repo cat-file -e "$($baseline.verifiedCodeCommit)^{commit}" 2>$null
        if ($LASTEXITCODE -eq 0) {
            Write-Pass 'baseline commit exists in local history'
        } else {
            Write-Warn 'baseline commit is not present in local git history (shallow clone or rewritten history?)'
        }
        $statusLines = @(& git -C $repo status --porcelain)
        if ($statusLines.Count -eq 0) {
            Write-Pass 'working tree is clean'
        } elseif ($RequireClean) {
            Write-Fail ("working tree is not clean: " + ($statusLines -join '; '))
        } else {
            Write-Warn ("working tree has local changes: " + ($statusLines -join '; '))
        }
    }
}

Write-Section 'Local Markdown links'
$linkErrors = @()
Get-ChildItem -LiteralPath $repo -Recurse -File -Filter *.md |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|\.git)\\' } |
    ForEach-Object {
        $text = Get-Content -Raw -Encoding UTF8 -LiteralPath $_.FullName
        foreach ($link in [regex]::Matches($text, '\[[^\]]+\]\(([^)]+)\)')) {
            $target = $link.Groups[1].Value.Trim()
            if ($target -match '^(https?://|mailto:|#)') { continue }
            $pathPart = $target.Split('#')[0]
            if ([string]::IsNullOrWhiteSpace($pathPart)) { continue }
            $full = Join-Path $_.DirectoryName $pathPart
            if (-not (Test-Path -LiteralPath $full)) {
                $linkErrors += "$($_.Name) -> $target"
            }
        }
    }
if ($linkErrors.Count -eq 0) {
    Write-Pass 'all relative Markdown links resolve'
} else {
    Write-Fail ("broken local Markdown links: " + ($linkErrors -join ' | '))
}

Write-Section 'Release artifact (git-ignored)'
$releasePath = Join-Path $repo $baseline.release.relativePath
if (Test-Path -LiteralPath $releasePath -PathType Leaf) {
    $fi = Get-Item -LiteralPath $releasePath
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $releasePath).Hash.ToLowerInvariant()
    if (($fi.Length -eq [int64]$baseline.release.bytes) -and ($hash -eq [string]$baseline.release.sha256)) {
        Write-Pass "release exe matches baseline: $($baseline.release.bytes) bytes, SHA256 $hash"
    } else {
        Write-Fail "release exe differs from baseline: actual $($fi.Length) bytes / $hash"
    }
    if ($fi.VersionInfo.FileVersion -eq [string]$baseline.release.fileVersion) {
        Write-Pass "release exe FileVersion = $($fi.VersionInfo.FileVersion)"
    } else {
        Write-Fail "release exe FileVersion mismatch (actual $($fi.VersionInfo.FileVersion))"
    }
} elseif ($RequireRelease) {
    Write-Fail 'release exe is missing (required via -RequireRelease)'
} else {
    Write-Warn 'release exe not present (git-ignored; normal for a fresh clone unless supplied separately)'
}

Write-Section 'Private baseline files (optional hashes only)'
function Test-HashBaseline([string]$Path, [int64]$Bytes, [string]$Sha256, [string]$Label) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        Write-Fail "$Label missing at supplied path"
        return
    }
    $fi = Get-Item -LiteralPath $Path
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash.ToLowerInvariant()
    if (($fi.Length -eq $Bytes) -and ($actual -eq $Sha256)) {
        Write-Pass "$Label matches baseline hash"
    } else {
        Write-Fail "$Label differs from baseline hash (actual $($fi.Length) bytes / $actual); compare only an exact archived snapshot, not a moving live file"
    }
}
if ($V15Sample -or $V15Reference) {
    if (-not ($V15Sample -and $V15Reference)) {
        Write-Fail '-V15Sample and -V15Reference must be passed together'
    } else {
        $b = $baseline.privateBaselines.v15NewFormat
        Test-HashBaseline $V15Sample ([int64]$b.inputBytes) ([string]$b.inputSha256) 'v1.5 new-format input'
        Test-HashBaseline $V15Reference ([int64]$b.referenceOutputBytes) ([string]$b.referenceOutputSha256) 'v1.5 new-format reference output'
    }
} else {
    Write-Info 'v1.5 private baseline hash check skipped (optional -V15Sample/-V15Reference)'
}
if ($PrivateSample -or $ArchivedReference) {
    if (-not ($PrivateSample -and $ArchivedReference)) {
        Write-Fail '-PrivateSample and -ArchivedReference must be passed together'
    } elseif (-not $SkipTests) {
        $b = $baseline.privateBaselines.v11LegacyGolden
        Test-HashBaseline $PrivateSample ([int64]$b.inputBytes) ([string]$b.inputSha256) 'v1.1 legacy input'
        $v10 = $baseline.privateBaselines.v10ArchivedReference
        Test-HashBaseline $ArchivedReference ([int64]$v10.referenceOutputBytes) ([string]$v10.referenceOutputSha256) 'v1.0 archived reference'
    }
}

Write-Section 'Automated tests'
if ($SkipTests) {
    Write-Info 'tests skipped by -SkipTests'
} else {
    $dotnetFound = (Test-Path -LiteralPath $Dotnet -PathType Leaf) -or ($null -ne (Get-Command $Dotnet -ErrorAction SilentlyContinue))
    if (-not $dotnetFound) {
        Write-Fail "dotnet not found: $Dotnet (pass -Dotnet with the full SDK executable path)"
    } else {
        $verOut = (& $Dotnet --version 2>&1 | Out-String).Trim()
        $verExit = $LASTEXITCODE
        Write-Info "dotnet --version: $verOut"
        if ($verExit -ne 0) {
            Write-Fail "dotnet SDK preflight failed with exit code $verExit (pass -Dotnet with an SDK executable, not a runtime-only path)"
        } else {
        $testProj = Join-Path $repo 'tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj'
        $publicOutput = & $Dotnet run --project $testProj -c Release 2>&1
        $publicExit = $LASTEXITCODE
        $publicText = ($publicOutput | Out-String)
        $publicText.TrimEnd() | Write-Host
        if ($publicExit -ne 0) { Write-Fail "public tests exited $publicExit" }
        $match = [regex]::Match($publicText, 'RESULT:\s*passed=(\d+)\s+failed=(\d+)\s+skipped=(\d+)')
        if (-not $match.Success) {
            Write-Fail 'public test RESULT line not found'
        } else {
            $exp = $baseline.tests.publicSuite
            if (([int]$match.Groups[1].Value -eq [int]$exp.passed) -and ([int]$match.Groups[2].Value -eq [int]$exp.failed) -and ([int]$match.Groups[3].Value -eq [int]$exp.skipped)) {
                Write-Pass "public suite matches baseline: passed=$($exp.passed) failed=$($exp.failed) skipped=$($exp.skipped)"
            } else {
                Write-Fail "public suite differs from baseline: got $($match.Groups[1].Value)/$($match.Groups[2].Value)/$($match.Groups[3].Value)"
            }
        }

        if ($PrivateSample -and $ArchivedReference) {
            $privateOutput = & $Dotnet run --no-build --project $testProj -c Release -- $PrivateSample $ArchivedReference 2>&1
            $privateExit = $LASTEXITCODE
            $privateText = ($privateOutput | Out-String)
            $privateText.TrimEnd() | Write-Host
            if ($privateExit -ne 0) { Write-Fail "private full suite exited $privateExit" }
            $pm = [regex]::Match($privateText, 'RESULT:\s*passed=(\d+)\s+failed=(\d+)\s+skipped=(\d+)')
            if (-not $pm.Success) {
                Write-Fail 'private full RESULT line not found'
            } else {
                $exp = $baseline.tests.privateFullSuite
                if (([int]$pm.Groups[1].Value -eq [int]$exp.passed) -and ([int]$pm.Groups[2].Value -eq [int]$exp.failed) -and ([int]$pm.Groups[3].Value -eq [int]$exp.skipped)) {
                    Write-Pass "private full suite matches baseline: passed=$($exp.passed) failed=$($exp.failed) skipped=$($exp.skipped)"
                } else {
                    Write-Fail "private full suite differs from baseline: got $($pm.Groups[1].Value)/$($pm.Groups[2].Value)/$($pm.Groups[3].Value)"
                }
            }
        } else {
            Write-Info 'private full suite skipped (optional: -PrivateSample path -ArchivedReference path)'
        }
        }
    }
}

Write-Section 'Summary'
if ($script:failed -eq 0) {
    Write-Host "HANDOFF CHECK PASS (warnings=$($script:warned))"
    exit 0
} else {
    Write-Host "HANDOFF CHECK FAIL (failures=$($script:failed), warnings=$($script:warned))"
    exit 1
}
