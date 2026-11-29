#Requires -Version 7.0

[CmdletBinding()]
param(
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$RequireReleasedLease
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepositoryRoot = [System.IO.Path]::GetFullPath($RepositoryRoot)
$failures = [System.Collections.Generic.List[string]]::new()

function Add-Failure {
    param([string]$Message)
    $failures.Add($Message)
}

function Test-RequiredFile {
    param(
        [string]$RelativePath,
        [string[]]$RequiredText
    )

    $path = Join-Path $RepositoryRoot $RelativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        Add-Failure "Missing required file: $RelativePath"
        return
    }

    $content = Get-Content -LiteralPath $path -Raw
    foreach ($text in $RequiredText) {
        if (-not $content.Contains($text)) {
            Add-Failure "$RelativePath is missing required text: $text"
        }
    }
}

function Test-RelativeLinks {
    param([string]$RelativePath)

    $path = Join-Path $RepositoryRoot $RelativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        return
    }

    $base = Split-Path -Parent $path
    $content = Get-Content -LiteralPath $path -Raw
    foreach ($match in [regex]::Matches($content, '\[[^\]]+\]\(([^)]+)\)')) {
        $target = $match.Groups[1].Value
        if ($target -match '^(https?:|mailto:|#)') {
            continue
        }

        $pathPart = ($target -split '#', 2)[0]
        $resolved = [System.IO.Path]::GetFullPath((Join-Path $base $pathPart))
        if (-not (Test-Path -LiteralPath $resolved)) {
            Add-Failure "$RelativePath has a broken relative link: $target"
        }
    }
}

Test-RequiredFile "AGENTS.md" @("docs/ai/agent-guidance.md")
Test-RequiredFile "docs/ai/agent-guidance.md" @(
    "Authority and source of truth",
    "Evidence and assumption discipline",
    "Worktree ownership",
    "Authorization and side effects",
    "Privacy boundaries",
    "Release gates"
)
Test-RequiredFile "CLAUDE.md" @("docs/ai/agent-guidance.md")
Test-RequiredFile ".cursor/rules/project-collaboration.mdc" @("docs/ai/agent-guidance.md")
Test-RequiredFile "docs/ai/agent-guidance-review.md" @(
    "Project goal",
    "Development task requirements",
    "Release gates",
    "Review questions"
)
foreach ($relativePath in @(
    "scripts/release-check.ps1",
    "scripts/worktree-lease.ps1",
    "docs/ai/agent-guidance.md",
    "docs/ai/agent-guidance-review.md",
    "docs/privacy-allowlist.md",
    "work/collab/task-recovery-template.md",
    "work/collab/release-evidence-template.md"
)) {
    if (-not (Test-Path -LiteralPath (Join-Path $RepositoryRoot $relativePath) -PathType Leaf)) {
        Add-Failure "Missing required guidance dependency: $relativePath"
    }
}

foreach ($relativePath in @(
    "README.md",
    "docs/project-state.md",
    "docs/ai/agent-guidance.md",
    "docs/ai/agent-guidance-review.md",
    "CLAUDE.md",
    "AGENTS.md"
)) {
    Test-RelativeLinks $relativePath
}

$stalePatterns = @(
    "Keep Phase 0 limited",
    'claude-feedback.md',
    "Codex writes code"
)
foreach ($relativePath in @(
    "AGENTS.md",
    "docs/ai/agent-guidance.md",
    "CLAUDE.md",
    ".cursor/rules/project-collaboration.mdc"
)) {
    $path = Join-Path $RepositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        continue
    }
    $content = Get-Content -LiteralPath $path -Raw
    foreach ($pattern in $stalePatterns) {
        if ($content.Contains($pattern)) {
            Add-Failure "$relativePath contains stale guidance: $pattern"
        }
    }
}

$privatePathPattern = '(?i)(?:[A-Z]:[\\/]+Users[\\/]+[^\\/\s]+|/(?:Users|home)/[^/\s]+|file:///[A-Z]:/[U]sers/)'
$textPatterns = @("*.md", "*.ps1", "*.yml", "*.yaml", "*.mdc", "*.json", "*.cs", "*.xaml", "*.csproj", "*.props", "*.txt", "*.cmd")
$trackedTextFiles = @(& git -C $RepositoryRoot ls-files -co --exclude-standard -- @textPatterns |
    Sort-Object -Unique)
if ($LASTEXITCODE -ne 0) {
    Add-Failure "Could not list tracked text files for privacy checks."
}
$secretPatterns = [ordered]@{
    "private key" = "-----BEGIN (?:RSA |EC |OPENSSH )?" + "PRIVATE KEY-----"
    "OpenAI-style key" = "\b" + "sk-" + "[A-Za-z0-9_-]{20,}\b"
    "GitHub token" = "\b" + "(?:gh[pousr]_" + "[A-Za-z0-9]{30,}|github_pat_" + "[A-Za-z0-9_]{20,})\b"
    "AWS access key" = "\b" + "AKIA" + "[0-9A-Z]{16}\b"
    "Slack token" = "\b" + "xox[baprs]-" + "[A-Za-z0-9-]{20,}\b"
    "Google API key" = "\b" + "AIza" + "[0-9A-Za-z_-]{35}\b"
    "Bearer token" = "\bBearer\s+" + "[A-Za-z0-9._-]{20,}"
    "credential assignment" = '(?i)\b(?:api[_-]?key|secret|password|access[_-]?token|auth[_-]?token)\b\s*[:=]\s*["''][^"'']{12,}["'']'
}
foreach ($relativePath in $trackedTextFiles) {
    $path = Join-Path $RepositoryRoot $relativePath
    if (Test-Path -LiteralPath $path -PathType Leaf) {
        $item = Get-Item -LiteralPath $path
        if ($item.Length -gt 2MB) {
            continue
        }
        $content = Get-Content -LiteralPath $path -Raw
        if ($content -match $privatePathPattern) {
            Add-Failure "$relativePath contains a local absolute user path."
        }
        if ($relativePath -cne "scripts/guidance-check.ps1") {
            $lineNumber = 0
            foreach ($line in $content -split "`r?`n") {
                $lineNumber++
                foreach ($pattern in $secretPatterns.GetEnumerator()) {
                    if ($line -match $pattern.Value) {
                        Add-Failure "$relativePath contains possible $($pattern.Key) at line $lineNumber."
                    }
                }
            }
        }
    }
}

foreach ($arguments in @(
    @("diff", "--check"),
    @("diff", "--cached", "--check")
)) {
    $diffCheck = & git -C $RepositoryRoot @arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        Add-Failure "git $($arguments -join ' ') failed: $($diffCheck -join ' ')"
    }
}

$shallowOutput = & git -C $RepositoryRoot rev-parse --is-shallow-repository 2>&1
if ($LASTEXITCODE -ne 0) {
    Add-Failure "Could not determine whether the repository is shallow."
}
elseif (($shallowOutput -join "").Trim() -ne "true") {
    $headCheck = & git -C $RepositoryRoot show --check --format= HEAD 2>&1
    if ($LASTEXITCODE -ne 0) {
        Add-Failure "git show --check --format= HEAD failed: $($headCheck -join ' ')"
    }
}
else {
    Write-Output "[SKIP] HEAD whitespace check requires parent history; repository is shallow."
}

$adapterFiles = @(
    "CLAUDE.md",
    ".cursor/rules/project-collaboration.mdc"
)
foreach ($relativePath in $adapterFiles) {
    $path = Join-Path $RepositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        continue
    }
    $content = Get-Content -LiteralPath $path -Raw
    if ($content.Length -gt 2500) {
        Add-Failure "$relativePath exceeds the adapter size budget."
    }
    if ($content -match '(?i)\bPhase [0-9]\b|SHA-256|git (?:push|tag|reset)|force-push') {
        Add-Failure "$relativePath restates policy or phase state owned by canonical guidance."
    }
}

$canonicalGuidance = Get-Content -LiteralPath (
    Join-Path $RepositoryRoot "docs/ai/agent-guidance.md") -Raw
if ($canonicalGuidance -match '\b[0-9a-fA-F]{40}\b|\bv\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?\b|\b\d+ (?:C# )?tests\b') {
    Add-Failure "Canonical agent guidance contains transient state."
}

if ($RequireReleasedLease) {
    $leaseScript = Join-Path $RepositoryRoot "scripts\worktree-lease.ps1"
    if (-not (Test-Path -LiteralPath $leaseScript -PathType Leaf)) {
        Add-Failure "Missing worktree lease script."
    }
    else {
        $childPowerShell = Join-Path $PSHOME "pwsh.exe"
        $leaseOutput = & $childPowerShell -NoProfile -File $leaseScript `
            -Action Status -RepositoryRoot $RepositoryRoot 2>&1
        if ($LASTEXITCODE -ne 0) {
            Add-Failure "Could not query the worktree lease."
        }
        elseif (($leaseOutput -join "`n") -notmatch '^UNCLAIMED\s') {
            Add-Failure "The worktree lease is not released."
        }
    }
}

if ($failures.Count -gt 0) {
    $failures | ForEach-Object { Write-Output "[FAIL] $_" }
    Write-Output "Guidance check failed with $($failures.Count) issue(s)."
    exit 1
}

Write-Output "GUIDANCE CHECK PASS"
exit 0
