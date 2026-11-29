#Requires -Version 7.0

param(
    [switch]$VerifyExitContract
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$guidanceCheck = Join-Path $repoRoot "scripts\guidance-check.ps1"
$powerShell = Join-Path $PSHOME "pwsh.exe"

if ($VerifyExitContract) {
    $global:LASTEXITCODE = 1
    Write-Output "Guidance check test suite exit contract verified."
    exit 0
}

$testBase = [System.IO.Path]::GetFullPath((Join-Path $repoRoot "work\gct"))
$suiteRoot = Join-Path $testBase ([guid]::NewGuid().ToString("N").Substring(0, 8))
$fixture = Join-Path $suiteRoot "repository"
$testsRun = 0
New-Item -ItemType Directory -Path $fixture -Force | Out-Null

function Set-FixtureFile {
    param([string]$RelativePath, [string]$Content)

    $path = Join-Path $fixture $RelativePath
    New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
    Set-Content -LiteralPath $path -Encoding utf8 -Value $Content
}

function Invoke-Check {
    param(
        [string]$Repository = $fixture,
        [switch]$RequireReleasedLease
    )

    $arguments = @("-NoProfile", "-File", $guidanceCheck, "-RepositoryRoot", $Repository)
    if ($RequireReleasedLease) {
        $arguments += "-RequireReleasedLease"
    }
    $output = & $powerShell @arguments 2>&1
    [pscustomobject]@{
        ExitCode = $LASTEXITCODE
        Output = @($output | ForEach-Object { "$_" })
    }
}

function Assert-True {
    param([bool]$Condition, [string]$Name)

    $script:testsRun++
    if (-not $Condition) {
        throw "Assertion failed: $Name"
    }
    Write-Output "[PASS] $Name"
}

try {
    Set-FixtureFile "AGENTS.md" "# Rules`n`nRead docs/ai/agent-guidance.md."
    Set-FixtureFile "docs/ai/agent-guidance.md" @'
# Rules

## Authority and source of truth
## Evidence and assumption discipline
## Worktree ownership
## Authorization and side effects
## Privacy boundaries
## Release gates
'@
    Set-FixtureFile "CLAUDE.md" "# Claude`n`nRead docs/ai/agent-guidance.md."
    Set-FixtureFile ".cursor/rules/project-collaboration.mdc" "# Cursor`n`nRead docs/ai/agent-guidance.md."
    Set-FixtureFile "docs/ai/agent-guidance-review.md" @'
# Review

## Project goal
## Development task requirements
## Release gates
## Review questions
'@
    Set-FixtureFile "docs/project-state.md" "# State"
    Set-FixtureFile "README.md" "# Readme"
    Set-FixtureFile "scripts/release-check.ps1" "# placeholder"
    Set-FixtureFile "docs/privacy-allowlist.md" "# Privacy allowlist"
    Set-FixtureFile "work/collab/task-recovery-template.md" "# Task recovery"
    Set-FixtureFile "work/collab/release-evidence-template.md" "# Release evidence"
    New-Item -ItemType Directory -Path (Join-Path $fixture "scripts") -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $repoRoot "scripts\worktree-lease.ps1") `
        -Destination (Join-Path $fixture "scripts\worktree-lease.ps1")

    & git -C $fixture init -q -b main
    if ($LASTEXITCODE -ne 0) { throw "Could not initialize guidance test repository." }
    & git -C $fixture config user.name "Guidance Tests"
    & git -C $fixture config user.email "guidance@users.noreply.github.com"
    & git -C $fixture add .
    & git -C $fixture commit -q -m "fixture"
    if ($LASTEXITCODE -ne 0) { throw "Could not commit guidance test fixture." }

    $result = Invoke-Check
    Assert-True ($result.ExitCode -eq 0) "valid guidance passes"

    Set-FixtureFile "README.md" "# Readme`n[missing](missing.md)"
    $result = Invoke-Check
    Assert-True ($result.ExitCode -ne 0) "broken relative link is rejected"
    Set-FixtureFile "README.md" "# Readme"

    Set-FixtureFile "docs/project-state.md" ("C:" + "\Users\Example\private")
    $result = Invoke-Check
    Assert-True ($result.ExitCode -ne 0) "private absolute path is rejected"
    Set-FixtureFile "docs/project-state.md" "# State"

    Set-FixtureFile "docs/project-state.md" ('api_key = "' + ('Ab' * 12) + '"')
    $result = Invoke-Check
    Assert-True ($result.ExitCode -ne 0) "credential-like assignment is rejected"
    Set-FixtureFile "docs/project-state.md" "# State"

    $leaseScript = Join-Path $fixture "scripts\worktree-lease.ps1"
    & $powerShell -NoProfile -File $leaseScript `
        -Action Acquire -RepositoryRoot $fixture `
        -TaskId "guidance-active" -Owner "Codex" -Scope "guidance test" `
        -AllowedPath "README.md"
    if ($LASTEXITCODE -ne 0) { throw "Could not acquire guidance test lease." }
    $result = Invoke-Check -RequireReleasedLease
    Assert-True ($result.ExitCode -ne 0) "active lease is rejected"
    & $powerShell -NoProfile -File $leaseScript `
        -Action Release -RepositoryRoot $fixture `
        -TaskId "guidance-active" -Owner "Codex"
    if ($LASTEXITCODE -ne 0) { throw "Could not release guidance test lease." }

    Set-FixtureFile "docs/ai/agent-guidance.md" "# Rules`n`n## Authority and source of truth"
    $result = Invoke-Check
    Assert-True ($result.ExitCode -ne 0) "missing required section is rejected"

    Set-FixtureFile "docs/ai/agent-guidance.md" @'
# Rules

## Authority and source of truth
## Evidence and assumption discipline
## Worktree ownership
## Authorization and side effects
## Privacy boundaries
## Release gates
Keep Phase 0 limited
'@
    $result = Invoke-Check
    Assert-True ($result.ExitCode -ne 0) "stale guidance is rejected"

    Set-FixtureFile "docs/ai/agent-guidance.md" @'
# Rules

## Authority and source of truth
## Evidence and assumption discipline
## Worktree ownership
## Authorization and side effects
## Privacy boundaries
## Release gates
'@
    Set-FixtureFile "legacy-whitespace.txt" "historical line   "
    & git -C $fixture add .
    & git -C $fixture commit -q -m "legacy whitespace"
    if ($LASTEXITCODE -ne 0) { throw "Could not commit shallow-clone fixture history." }
    Set-FixtureFile "README.md" "# Readme`n`nshallow checkout tip"
    & git -C $fixture add README.md
    & git -C $fixture commit -q -m "shallow checkout tip"
    if ($LASTEXITCODE -ne 0) { throw "Could not commit shallow-clone fixture tip." }

    $shallowFixture = Join-Path $suiteRoot "shallow"
    & git clone -q --depth 1 --no-local $fixture $shallowFixture
    if ($LASTEXITCODE -ne 0) { throw "Could not create shallow guidance fixture." }
    & git -C $shallowFixture rev-parse --verify --quiet "HEAD^" 2>$null
    Assert-True ($LASTEXITCODE -ne 0) "shallow fixture has no parent commit"
    $result = Invoke-Check -Repository $shallowFixture -RequireReleasedLease
    Assert-True ($result.ExitCode -eq 0) `
        "shallow checkout does not treat unavailable history as a new root commit"

    Write-Output "Guidance check tests passed: $testsRun assertions."
}
finally {
    $fullSuite = [System.IO.Path]::GetFullPath($suiteRoot)
    $allowedRoot = [System.IO.Path]::GetFullPath($testBase)
    if (-not $allowedRoot.EndsWith([System.IO.Path]::DirectorySeparatorChar)) {
        $allowedRoot += [System.IO.Path]::DirectorySeparatorChar
    }
    if (-not $fullSuite.StartsWith($allowedRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Unsafe guidance test cleanup path: $fullSuite"
    }
    if (Test-Path -LiteralPath $fullSuite) {
        Get-ChildItem -LiteralPath $fullSuite -Force -Recurse |
            ForEach-Object {
                $_.Attributes = $_.Attributes -band (-bnot [System.IO.FileAttributes]::ReadOnly)
            }
        [System.IO.Directory]::Delete($fullSuite, $true)
    }
}

exit 0
