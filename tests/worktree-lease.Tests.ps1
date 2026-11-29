#Requires -Version 7.0

param(
    [switch]$VerifyExitContract
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$leaseScript = Join-Path $repoRoot "scripts\worktree-lease.ps1"
$powerShell = Join-Path $PSHOME "pwsh.exe"

if ($VerifyExitContract) {
    $global:LASTEXITCODE = 1
    Write-Output "Worktree lease test suite exit contract verified."
    exit 0
}

$testBase = [System.IO.Path]::GetFullPath((Join-Path $repoRoot "work\wlt"))
$suiteRoot = Join-Path $testBase ([guid]::NewGuid().ToString("N").Substring(0, 8))
$testsRun = 0
New-Item -ItemType Directory -Path $suiteRoot -Force | Out-Null

function New-Fixture {
    $fixture = Join-Path $suiteRoot ("r" + [guid]::NewGuid().ToString("N").Substring(0, 8))
    New-Item -ItemType Directory -Path (Join-Path $fixture "src") -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $fixture "README.md") -Value "fixture"
    Set-Content -LiteralPath (Join-Path $fixture "src\public.txt") -Value "public"
    & git -C $fixture init -q -b main
    if ($LASTEXITCODE -ne 0) { throw "Could not initialize lease fixture." }
    & git -C $fixture config user.name "Lease Tests"
    & git -C $fixture config user.email "lease@users.noreply.github.com"
    & git -C $fixture add .
    & git -C $fixture commit -q -m "fixture"
    if ($LASTEXITCODE -ne 0) { throw "Could not commit lease fixture." }

    $fixtureRoot = (Resolve-Path -LiteralPath $fixture).Path.Replace("\", "/")
    $actualRoot = (& git -C $fixture rev-parse --show-toplevel).Trim().Replace("\", "/")
    if ($actualRoot -ne $fixtureRoot) {
        throw "Lease test fixture did not initialize as an isolated Git worktree."
    }

    $fixture
}

function Invoke-Lease {
    param(
        [Parameter(Mandatory)][string]$Fixture,
        [Parameter(Mandatory)][string[]]$Arguments
    )

    $output = & $powerShell -NoProfile -File $leaseScript `
        -RepositoryRoot $Fixture @Arguments 2>&1
    [pscustomobject]@{
        ExitCode = $LASTEXITCODE
        Output = @($output | ForEach-Object { "$_" })
    }
}

function Assert-True {
    param([bool]$Condition, [string]$Name, [string]$Detail = "")

    $script:testsRun++
    if (-not $Condition) {
        throw "Assertion failed: $Name`n$Detail"
    }
    Write-Output "[PASS] $Name"
}

function Get-LeaseFile {
    param([string]$Fixture)

    Get-ChildItem -LiteralPath (Join-Path $Fixture ".git\sessionpaws-leases") `
        -Filter "*.lock" -File -ErrorAction SilentlyContinue |
        Select-Object -First 1
}

try {
    $fixture = New-Fixture
    Set-Content -LiteralPath (Join-Path $fixture "preexisting.txt") -Value "user work"
    $result = Invoke-Lease -Fixture $fixture -Arguments @("-Action", "Status")
    Assert-True ($result.ExitCode -eq 0 -and ($result.Output -join "`n") -match "UNCLAIMED") `
        "status reports an unclaimed worktree"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "task-a",
        "-Owner", "Codex",
        "-Scope", "lease test",
        "-AllowedPath", "README.md,src/allowed.txt")
    Assert-True ($result.ExitCode -eq 0) "comma-separated allowed paths are accepted"

    $result = Invoke-Lease -Fixture $fixture -Arguments @("-Action", "Status")
    Assert-True ($result.ExitCode -eq 0 -and ($result.Output -join "`n") -match "ACTIVE task-a Codex") `
        "status handles an active lease without takeover data"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "task-b",
        "-Owner", "Claude",
        "-Scope", "conflict",
        "-AllowedPath", "src/*")
    Assert-True ($result.ExitCode -ne 0) "second acquisition is rejected"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Release",
        "-TaskId", "task-a",
        "-Owner", "Claude")
    Assert-True ($result.ExitCode -ne 0) "release with the wrong owner is rejected"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Release",
        "-TaskId", "task-a",
        "-Owner", "Codex",
        "-AllowedPath", "*")
    Assert-True ($result.ExitCode -ne 0) "release cannot override the recorded allowlist"

    Set-Content -LiteralPath (Join-Path $fixture "README.md") -Value "allowed change"
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Release",
        "-TaskId", "task-a",
        "-Owner", "Codex")
    Assert-True ($result.ExitCode -eq 0) "unchanged pre-existing dirt does not block release" `
        ($result.Output -join "`n")

    Set-Content -LiteralPath (Join-Path $fixture "src\allowed.txt") -Value "allowed addition"
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "task-c",
        "-Owner", "Codex",
        "-Scope", "multi-path test",
        "-AllowedPath", "README.md,src/allowed.txt")
    Assert-True ($result.ExitCode -eq 0) "multi-path lease can be reacquired"
    Set-Content -LiteralPath (Join-Path $fixture "README.md") -Value "second allowed change"
    Set-Content -LiteralPath (Join-Path $fixture "src\allowed.txt") -Value "second allowed addition"
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Release",
        "-TaskId", "task-c",
        "-Owner", "Codex")
    Assert-True ($result.ExitCode -eq 0) "multiple recorded allowed paths are enforced"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "amend-task",
        "-Owner", "Codex",
        "-Scope", "amend test",
        "-AllowedPath", "README.md")
    Assert-True ($result.ExitCode -eq 0) "amend fixture lease acquisition succeeds"
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Amend",
        "-TaskId", "amend-task",
        "-Owner", "Codex",
        "-AllowedPath", "src/amended.txt",
        "-AmendReason", "approved scope expansion")
    Assert-True ($result.ExitCode -eq 0) "lease amendment succeeds with a reason"
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Amend",
        "-TaskId", "amend-task",
        "-Owner", "Codex",
        "-AllowedPath", "src/second-amended.txt",
        "-AmendReason", "second approved scope expansion")
    Assert-True ($result.ExitCode -eq 0) "a second lease amendment succeeds with a reason" `
        ($result.Output -join "`n")
    Set-Content -LiteralPath (Join-Path $fixture "src\amended.txt") -Value "amended"
    Set-Content -LiteralPath (Join-Path $fixture "src\second-amended.txt") `
        -Value "second amended"
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Release",
        "-TaskId", "amend-task",
        "-Owner", "Codex")
    Assert-True ($result.ExitCode -eq 0) "paths from both amendments are accepted at release"

    $fixture = New-Fixture
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "rename-task",
        "-Owner", "Codex",
        "-Scope", "rename test",
        "-AllowedPath", "README.md")
    Assert-True ($result.ExitCode -eq 0) "rename fixture lease acquisition succeeds"
    & git -C $fixture mv "src/public.txt" "src/renamed.txt"
    if ($LASTEXITCODE -ne 0) { throw "Could not rename lease fixture file." }
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Release",
        "-TaskId", "rename-task",
        "-Owner", "Codex")
    Assert-True ($result.ExitCode -ne 0) "rename source and target outside scope are rejected"

    $fixture = New-Fixture
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "unsafe",
        "-Owner", "Codex",
        "-Scope", "unsafe test",
        "-AllowedPath", "*")
    Assert-True ($result.ExitCode -ne 0) "wildcard-only allowed path is rejected"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "unsafe",
        "-Owner", "Codex",
        "-Scope", "unsafe test",
        "-AllowedPath", "..\outside.txt")
    Assert-True ($result.ExitCode -ne 0) "parent traversal allowed path is rejected"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "unsafe",
        "-Owner", "Codex",
        "-Scope", "unsafe test",
        "-AllowedPath", (Join-Path $fixture "src"))
    Assert-True ($result.ExitCode -ne 0) "absolute allowed path is rejected"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "expired-task",
        "-Owner", "Codex",
        "-Scope", "expiry test",
        "-AllowedPath", "README.md")
    Assert-True ($result.ExitCode -eq 0) "expiry fixture lease acquisition succeeds"
    $leaseFile = Get-LeaseFile -Fixture $fixture
    if (-not $leaseFile) { throw "Lease file was not created." }
    $lease = Get-Content -LiteralPath $leaseFile.FullName -Raw | ConvertFrom-Json
    $lease.expiresAtUtc = [DateTimeOffset]::UtcNow.AddMinutes(-1).ToString("O")
    $lease | ConvertTo-Json -Depth 10 |
        Set-Content -LiteralPath $leaseFile.FullName -Encoding utf8

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "takeover-task",
        "-Owner", "Claude",
        "-Scope", "takeover",
        "-AllowedPath", "README.md",
        "-ForceExpired")
    Assert-True ($result.ExitCode -ne 0) "expired takeover requires recovery evidence"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "takeover-task",
        "-Owner", "Claude",
        "-Scope", "takeover",
        "-AllowedPath", "README.md",
        "-ForceExpired",
        "-RecoveryReason", "previous task confirmed stopped",
        "-PreviousOwnerConfirmedStopped")
    Assert-True ($result.ExitCode -eq 0) "documented expired takeover succeeds"
    $archives = @(Get-ChildItem -LiteralPath (Join-Path $fixture ".git\sessionpaws-leases\archive") `
        -Filter "recovery-*.json" -File)
    Assert-True ($archives.Count -eq 1) "expired takeover writes a recovery archive"

    $leaseFile = Get-LeaseFile -Fixture $fixture
    $lease = Get-Content -LiteralPath $leaseFile.FullName -Raw | ConvertFrom-Json
    $lease.expiresAtUtc = [DateTimeOffset]::UtcNow.AddMinutes(-1).ToString("O")
    $lease | ConvertTo-Json -Depth 10 |
        Set-Content -LiteralPath $leaseFile.FullName -Encoding utf8
    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Acquire",
        "-TaskId", "takeover-task",
        "-Owner", "Claude",
        "-Scope", "same-task renewal",
        "-AllowedPath", "README.md",
        "-ForceExpired",
        "-RecoveryReason", "same task continued after lease expiry")
    Assert-True ($result.ExitCode -eq 0) "same task can reacquire after expiry with a reason"

    $result = Invoke-Lease -Fixture $fixture -Arguments @(
        "-Action", "Release",
        "-TaskId", "takeover-task",
        "-Owner", "Claude")
    Assert-True ($result.ExitCode -eq 0) "takeover lease can be released"

    $result = Invoke-Lease -Fixture $fixture -Arguments @("-Action", "Status")
    Assert-True (($result.Output -join "`n") -match "UNCLAIMED") `
        "status reports the released worktree"

    Write-Output "Worktree lease tests passed: $testsRun assertions."
}
finally {
    $fullSuite = [System.IO.Path]::GetFullPath($suiteRoot)
    $allowedRoot = [System.IO.Path]::GetFullPath($testBase)
    if (-not $allowedRoot.EndsWith([System.IO.Path]::DirectorySeparatorChar)) {
        $allowedRoot += [System.IO.Path]::DirectorySeparatorChar
    }
    if (-not $fullSuite.StartsWith($allowedRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Unsafe test cleanup path: $fullSuite"
    }
    if (Test-Path -LiteralPath $fullSuite) {
        Get-ChildItem -LiteralPath $fullSuite -Force -Recurse |
            ForEach-Object {
                $_.Attributes = $_.Attributes -band (-bnot [System.IO.FileAttributes]::ReadOnly)
            }
        for ($attempt = 0; $attempt -lt 20; $attempt++) {
            try {
                [System.IO.Directory]::Delete($fullSuite, $true)
                break
            }
            catch {
                if ($attempt -eq 19) { throw }
                Start-Sleep -Milliseconds 100
            }
        }
    }
}

exit 0
