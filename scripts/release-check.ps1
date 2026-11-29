#Requires -Version 7.0

[CmdletBinding()]
param(
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$Solution = "SessionPaws.sln",
    [string]$Branch = "main",
    [string]$Remote = "origin",
    [string]$VersionTag,
    [switch]$SkipRemote,
    [switch]$SkipBuild,
    [switch]$SkipTests,
    [switch]$AllowDirty,
    [switch]$Release,
    [string]$CandidateSha
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$script:repoRoot = [System.IO.Path]::GetFullPath($RepositoryRoot)
$script:failures = 0

function Write-Result {
    param(
        [ValidateSet("PASS", "FAIL", "WARN", "SKIP")]
        [string]$Status,
        [string]$Message
    )

    Write-Output ("[{0}] {1}" -f $Status, $Message)
    if ($Status -eq "FAIL") {
        $script:failures++
    }
}

function Invoke-Git {
    param(
        [Parameter(Mandatory)]
        [string[]]$Arguments,
        [switch]$AllowFailure
    )

    $output = & git -C $script:repoRoot @Arguments 2>&1
    $exitCode = $LASTEXITCODE
    $lines = @($output | ForEach-Object { "$_" })

    if ($exitCode -ne 0 -and -not $AllowFailure) {
        throw "git $($Arguments -join ' ') failed: $($lines -join ' ')"
    }

    [pscustomobject]@{
        ExitCode = $exitCode
        Lines = $lines
        Text = $lines -join [Environment]::NewLine
    }
}

function Get-SolutionProjects {
    param([string]$SolutionPath)

    $solutionText = Get-Content -LiteralPath $SolutionPath -Raw
    $projectMatches = [regex]::Matches(
        $solutionText,
        'Project\("[^"]+"\)\s*=\s*"[^"]+",\s*"([^"]+\.csproj)"',
        [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)

    @($projectMatches | ForEach-Object {
        $_.Groups[1].Value.Replace("\", "/")
    } | Sort-Object -Unique)
}

function Get-ApplicationVersion {
    param([string[]]$ProjectPaths)

    $appProject = $ProjectPaths |
        Where-Object { [System.IO.Path]::GetFileName($_) -eq "SessionPaws.App.csproj" } |
        Select-Object -First 1
    if (-not $appProject) {
        return $null
    }

    $projectPath = Join-Path $script:repoRoot $appProject
    if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) {
        return $null
    }

    [xml]$projectXml = Get-Content -LiteralPath $projectPath -Raw
    $version = @($projectXml.Project.PropertyGroup |
        ForEach-Object { $_.Version } |
        Where-Object { $_ }) |
        Select-Object -First 1

    if ($version) {
        return "$version".Trim()
    }

    $null
}

function Resolve-Dotnet {
    $portableDotnet = Join-Path $script:repoRoot "..\..\work\dotnet\dotnet.exe"
    if (Test-Path -LiteralPath $portableDotnet -PathType Leaf) {
        return (Resolve-Path -LiteralPath $portableDotnet).Path
    }

    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $command) {
        return $null
    }

    $command.Source
}

function Invoke-DotnetStep {
    param(
        [Parameter(Mandatory)]
        [string]$Label,
        [Parameter(Mandatory)]
        [string[]]$Arguments
    )

    if (-not $script:dotnet) {
        Write-Result FAIL "$Label cannot run because no .NET SDK was found."
        return $false
    }

    Push-Location $script:repoRoot
    try {
        $nativeOutput = & $script:dotnet @Arguments 2>&1
        $exitCode = $LASTEXITCODE
        $nativeOutput | ForEach-Object { [Console]::WriteLine("$_") }
    }
    finally {
        Pop-Location
    }

    if ($exitCode -ne 0) {
        Write-Result FAIL "$Label failed with exit code $exitCode."
        return $false
    }

    Write-Result PASS "$Label completed."
    $true
}

Write-Output "SessionPaws release preflight"
Write-Output "Repository: $script:repoRoot"

if ($Release -and ($SkipRemote -or $SkipBuild -or $SkipTests -or $AllowDirty)) {
    Write-Result FAIL "-Release cannot be combined with a skip switch or -AllowDirty."
    Write-Output "Release preflight failed with $script:failures blocking issue(s)."
    exit 1
}
if ($Release) {
    $overridden = @(@(
        "Branch",
        "Remote",
        "Solution",
        "RepositoryRoot"
    ) | Where-Object { $PSBoundParameters.ContainsKey($_) })
    if ($overridden.Count -gt 0) {
        Write-Result FAIL "-Release cannot override: $($overridden -join ', ')."
    }
    if ($CandidateSha -notmatch '^[0-9a-fA-F]{40}$') {
        Write-Result FAIL "-Release requires -CandidateSha with a full 40-character SHA."
    }
    if ($script:failures -gt 0) {
        Write-Output "Release preflight failed with $script:failures blocking issue(s)."
        exit 1
    }
}

$insideWorkTree = Invoke-Git -Arguments @(
    "rev-parse",
    "--is-inside-work-tree"
) -AllowFailure
if ($insideWorkTree.ExitCode -ne 0 -or $insideWorkTree.Text.Trim() -ne "true") {
    Write-Result FAIL "Repository root is not a Git worktree."
    Write-Output "Release preflight failed with $script:failures blocking issue(s)."
    exit 1
}

$status = Invoke-Git -Arguments @(
    "status",
    "--porcelain=v1",
    "--untracked-files=all"
)
if ([string]::IsNullOrWhiteSpace($status.Text)) {
    Write-Result PASS "Workspace is clean."
}
elseif ($AllowDirty) {
    Write-Result WARN "Workspace has uncommitted changes; ignored because -AllowDirty was supplied."
}
else {
    Write-Result FAIL "Workspace has staged, unstaged, or untracked changes."
    $status.Lines | ForEach-Object { Write-Output "       $_" }
}

$solutionPath = Join-Path $script:repoRoot $Solution
if (-not (Test-Path -LiteralPath $solutionPath -PathType Leaf)) {
    Write-Result FAIL "Solution file was not found: $Solution"
    Write-Output "Release preflight failed with $script:failures blocking issue(s)."
    exit 1
}

$currentBranch = Invoke-Git -Arguments @(
    "symbolic-ref",
    "--quiet",
    "--short",
    "HEAD"
) -AllowFailure
if ($currentBranch.ExitCode -ne 0) {
    Write-Result FAIL "HEAD is detached; expected branch '$Branch'."
}
elseif ($currentBranch.Text.Trim() -cne $Branch) {
    Write-Result FAIL "Current branch is '$($currentBranch.Text.Trim())'; expected '$Branch'."
}
else {
    Write-Result PASS "Current branch is '$Branch'."
}

$head = Invoke-Git -Arguments @("rev-parse", "HEAD")
$headCommit = $head.Text.Trim()
if ($Release -and $headCommit -ne $CandidateSha.ToLowerInvariant()) {
    Write-Result FAIL "HEAD '$headCommit' does not equal candidate SHA '$CandidateSha'."
}
elseif ($Release) {
    Write-Result PASS "HEAD equals the recorded candidate SHA."
}

if ($SkipRemote) {
    Write-Result SKIP "Remote branch synchronization was skipped."
}
else {
    $remoteCheck = Invoke-Git -Arguments @(
        "ls-remote",
        "--exit-code",
        $Remote,
        "refs/heads/$Branch"
    ) -AllowFailure
    if ($remoteCheck.ExitCode -ne 0) {
        Write-Result FAIL "Could not read '$Remote/$Branch' from the remote."
    }
    else {
        $remoteCommit = @($remoteCheck.Lines |
            Where-Object { $_ -match "\s+refs/heads/$([regex]::Escape($Branch))$" } |
            ForEach-Object { ($_ -split "\s+")[0] } |
            Select-Object -First 1)
        if ($remoteCommit.Count -ne 1) {
            Write-Result FAIL "Remote branch '$Remote/$Branch' was not found."
        }
        elseif ($remoteCommit[0] -ne $headCommit) {
            Write-Result FAIL "Local HEAD does not match '$Remote/$Branch'."
        }
        else {
            Write-Result PASS "Local HEAD matches '$Remote/$Branch'."
        }
    }
}

$identityName = Invoke-Git -Arguments @("config", "--get", "user.name") -AllowFailure
$identityEmail = Invoke-Git -Arguments @("config", "--get", "user.email") -AllowFailure
$name = if ($identityName.ExitCode -eq 0) { $identityName.Text.Trim() } else { "" }
$email = if ($identityEmail.ExitCode -eq 0) { $identityEmail.Text.Trim() } else { "" }
$privacyEmail = $email -match '^[^@\s+]+(\+[^@\s]+)?@users\.noreply\.github\.com$'
$headEmails = Invoke-Git -Arguments @("log", "-1", "--format=%ae%n%ce")
$headEmailRegex =
    '^(?:[^@\s+]+(\+[^@\s]+)?@users\.noreply\.github\.com|noreply@github\.com)$'
$unsafeHeadEmails = @($headEmails.Lines | Where-Object {
    [string]::IsNullOrWhiteSpace($_) -or $_ -notmatch $headEmailRegex
})

if ([string]::IsNullOrWhiteSpace($name)) {
    Write-Result FAIL "Git user.name is not configured."
}
elseif (-not $privacyEmail) {
    Write-Result FAIL "Git user.email must use a GitHub noreply address."
}
elseif ($unsafeHeadEmails.Count -gt 0) {
    Write-Result FAIL "HEAD commit author and committer must use GitHub noreply addresses."
}
else {
    Write-Result PASS "Configured identity and HEAD commit metadata use GitHub noreply addresses."
}

$projectPaths = @(Get-SolutionProjects -SolutionPath $solutionPath)
if ($projectPaths.Count -eq 0) {
    Write-Result FAIL "No .csproj entries were found in $Solution."
}
else {
    $untrackedProjects = [System.Collections.Generic.List[string]]::new()
    $missingProjects = [System.Collections.Generic.List[string]]::new()
    foreach ($projectPath in $projectPaths) {
        $absoluteProjectPath = Join-Path $script:repoRoot $projectPath
        if (-not (Test-Path -LiteralPath $absoluteProjectPath -PathType Leaf)) {
            $missingProjects.Add($projectPath)
            continue
        }

        $tracked = Invoke-Git -Arguments @(
            "ls-files",
            "--error-unmatch",
            "--",
            $projectPath
        ) -AllowFailure
        if ($tracked.ExitCode -ne 0) {
            $untrackedProjects.Add($projectPath)
        }
    }

    if ($missingProjects.Count -gt 0) {
        Write-Result FAIL "Solution references missing project(s): $($missingProjects -join ', ')"
    }
    if ($untrackedProjects.Count -gt 0) {
        Write-Result FAIL "Solution project(s) are not tracked by Git: $($untrackedProjects -join ', ')"
    }
    if ($missingProjects.Count -eq 0 -and $untrackedProjects.Count -eq 0) {
        Write-Result PASS "All $($projectPaths.Count) solution projects exist and are tracked by Git."
    }
}

$ignoredCandidates = @(
    "src/SessionPaws.App/bin/release-check.probe",
    "src/SessionPaws.App/obj/release-check.probe",
    "artifacts/release-check.probe",
    "work/release-check.log",
    "release-check.log"
)
$notIgnored = [System.Collections.Generic.List[string]]::new()
foreach ($candidate in $ignoredCandidates) {
    $ignoreCheck = Invoke-Git -Arguments @(
        "check-ignore",
        "--no-index",
        "--quiet",
        "--",
        $candidate
    ) -AllowFailure
    if ($ignoreCheck.ExitCode -ne 0) {
        $notIgnored.Add($candidate)
    }
}

$trackedFiles = Invoke-Git -Arguments @("ls-files")
$trackedBuildOutputs = @($trackedFiles.Lines | Where-Object {
    $_ -match '(^|/)(bin|obj)/' -or
    $_ -match '^artifacts/' -or
    $_ -match '\.log$'
})

if ($notIgnored.Count -gt 0) {
    Write-Result FAIL "Required build/log paths are not ignored: $($notIgnored -join ', ')"
}
if ($trackedBuildOutputs.Count -gt 0) {
    Write-Result FAIL "Tracked build or log output was found: $($trackedBuildOutputs -join ', ')"
}
if ($notIgnored.Count -eq 0 -and $trackedBuildOutputs.Count -eq 0) {
    Write-Result PASS "bin, obj, artifacts, and log outputs are ignored and untracked."
}

$applicationVersion = Get-ApplicationVersion -ProjectPaths $projectPaths
if ($Release -and [string]::IsNullOrWhiteSpace($VersionTag)) {
    Write-Result FAIL "-Release requires an explicit -VersionTag."
}
if ([string]::IsNullOrWhiteSpace($VersionTag)) {
    if ([string]::IsNullOrWhiteSpace($applicationVersion)) {
        Write-Result FAIL "VersionTag was not supplied and SessionPaws.App.csproj has no Version property."
    }
    else {
        $VersionTag = "v$applicationVersion"
    }
}

if (-not [string]::IsNullOrWhiteSpace($VersionTag)) {
    if ($VersionTag -notmatch '^v\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$') {
        Write-Result FAIL "Version tag '$VersionTag' is not a v-prefixed semantic version."
    }
    else {
        if ([string]::IsNullOrWhiteSpace($applicationVersion)) {
            Write-Result FAIL "SessionPaws.App.csproj has no Version property."
        }
        elseif ($VersionTag.Substring(1) -cne $applicationVersion) {
            Write-Result FAIL "Version tag '$VersionTag' does not match SessionPaws.App.csproj version '$applicationVersion'."
        }
        else {
            Write-Result PASS "Version tag matches SessionPaws.App.csproj version '$applicationVersion'."
        }

        $localTag = Invoke-Git -Arguments @(
            "rev-parse",
            "--verify",
            "--quiet",
            "refs/tags/$VersionTag^{commit}"
        ) -AllowFailure
        $localTagTarget = if ($localTag.ExitCode -eq 0) { $localTag.Text.Trim() } else { $null }

        $remoteTagTargets = @()
        $remoteTagQuerySucceeded = $true
        if (-not $SkipRemote) {
            $remoteTags = Invoke-Git -Arguments @(
                "ls-remote",
                "--exit-code",
                $Remote,
                "refs/tags/$VersionTag",
                "refs/tags/$VersionTag^{}"
            ) -AllowFailure
            if ($remoteTags.ExitCode -eq 0) {
                $tagRows = @($remoteTags.Lines | ForEach-Object {
                    $parts = $_ -split "\s+", 2
                    if ($parts.Count -eq 2) {
                        [pscustomobject]@{
                            Hash = $parts[0]
                            Ref = $parts[1]
                        }
                    }
                })
                $peeledTag = $tagRows |
                    Where-Object { $_.Ref -eq "refs/tags/$VersionTag^{}" } |
                    Select-Object -First 1
                $directTag = $tagRows |
                    Where-Object { $_.Ref -eq "refs/tags/$VersionTag" } |
                    Select-Object -First 1
                if ($peeledTag) {
                    $remoteTagTargets += $peeledTag.Hash
                }
                elseif ($directTag) {
                    $remoteTagTargets += $directTag.Hash
                }
            }
            elseif ($remoteTags.ExitCode -ne 2) {
                $remoteTagQuerySucceeded = $false
                Write-Result FAIL "Could not query remote tag '$VersionTag'; absence was not proven."
            }
        }

        if ($localTagTarget -and $localTagTarget -ne $headCommit) {
            Write-Result FAIL "Local tag '$VersionTag' points to $localTagTarget instead of HEAD $headCommit."
        }
        elseif ($localTagTarget) {
            Write-Result PASS "Local tag '$VersionTag' targets HEAD."
        }

        foreach ($remoteTagTarget in $remoteTagTargets) {
            if ($remoteTagTarget -ne $headCommit) {
                Write-Result FAIL "Remote tag '$VersionTag' points to $remoteTagTarget instead of HEAD $headCommit."
            }
            else {
                Write-Result PASS "Remote tag '$VersionTag' targets HEAD."
            }
        }

        if (-not $localTagTarget -and $remoteTagTargets.Count -eq 0 -and $remoteTagQuerySucceeded) {
            Write-Result PASS "Release tag '$VersionTag' is not created; its prospective target is HEAD."
        }
    }
}

$script:dotnet = Resolve-Dotnet
if (-not $SkipBuild -or -not $SkipTests) {
    $artifactsRoot = Join-Path $script:repoRoot "artifacts"
    $portableWorkRoot = [System.IO.Path]::GetFullPath(
        (Join-Path $script:repoRoot "..\..\work"))
    $portableCliHome = Join-Path $portableWorkRoot "dotnet-home"
    $portableNuGetPackages = Join-Path $portableWorkRoot "nuget-packages"

    $env:DOTNET_CLI_HOME = if (Test-Path -LiteralPath $portableCliHome -PathType Container) {
        $portableCliHome
    }
    else {
        Join-Path $artifactsRoot "dotnet-home"
    }
    $env:NUGET_PACKAGES = if (Test-Path -LiteralPath $portableNuGetPackages -PathType Container) {
        $portableNuGetPackages
    }
    else {
        Join-Path $artifactsRoot "nuget-packages"
    }
    $env:APPDATA = Join-Path $artifactsRoot "restore-appdata"
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
    $env:DOTNET_NOLOGO = "1"
    $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = "false"
    New-Item -ItemType Directory -Path $env:DOTNET_CLI_HOME, $env:NUGET_PACKAGES, $env:APPDATA `
        -Force |
        Out-Null

    $globalJsonPath = Join-Path $script:repoRoot "global.json"
    $workflowPath = Join-Path $script:repoRoot ".github\workflows\build.yml"
    $pinnedSdk = if (Test-Path -LiteralPath $globalJsonPath) {
        (Get-Content -LiteralPath $globalJsonPath -Raw | ConvertFrom-Json).sdk.version
    }
    else {
        $null
    }
    $workflowSdkMatch = if (Test-Path -LiteralPath $workflowPath) {
        [regex]::Match(
            (Get-Content -LiteralPath $workflowPath -Raw),
            'dotnet-version:\s*["'']?([0-9]+\.[0-9]+\.[0-9]+)')
    }
    else {
        $null
    }
    $workflowSdk = if ($workflowSdkMatch -and $workflowSdkMatch.Success) {
        $workflowSdkMatch.Groups[1].Value
    }
    else {
        $null
    }
    if (-not $pinnedSdk -or -not $workflowSdk) {
        Write-Result FAIL "Could not read the pinned .NET SDK from global.json and the CI workflow."
    }
    elseif ($pinnedSdk -ne $workflowSdk) {
        Write-Result FAIL "global.json SDK '$pinnedSdk' does not match CI SDK '$workflowSdk'."
    }
    else {
        Push-Location $script:repoRoot
        try {
            $actualSdkOutput = & $script:dotnet --version 2>&1
            $actualSdkExitCode = $LASTEXITCODE
        }
        finally {
            Pop-Location
        }
        $actualSdk = ($actualSdkOutput | Select-Object -First 1).ToString().Trim()
        if ($actualSdkExitCode -ne 0 -or $actualSdk -ne $pinnedSdk) {
            Write-Result FAIL "Active .NET SDK '$actualSdk' does not match pinned '$pinnedSdk'."
        }
        else {
            Write-Result PASS "Active .NET SDK matches global.json and CI."
        }
    }
}

if (-not $SkipBuild) {
    $restoreOk = Invoke-DotnetStep -Label "Restore" -Arguments @(
        "restore",
        $Solution,
        "--configfile",
        "NuGet.Config"
    )
    if ($restoreOk) {
        $buildOk = Invoke-DotnetStep -Label "Build" -Arguments @(
            "build",
            $Solution,
            "--no-restore"
        )
    }
    else {
        $buildOk = $false
    }
}
else {
    Write-Result SKIP "Build was skipped."
    $buildOk = $false
}

if (-not $SkipTests) {
    if (-not $SkipBuild -and -not $buildOk) {
        Write-Result SKIP "Tests were skipped because restore or build failed."
    }
    else {
        $testArguments = @("test", $Solution)
        if ($buildOk) {
            $testArguments += @("--no-build", "--no-restore")
        }
        Invoke-DotnetStep -Label "Tests" -Arguments $testArguments | Out-Null
    }
}
else {
    Write-Result SKIP "Tests were skipped."
}

$finalHead = (Invoke-Git -Arguments @("rev-parse", "HEAD")).Text.Trim()
if ($finalHead -ne $headCommit) {
    Write-Result FAIL "HEAD changed during release preflight."
}
else {
    Write-Result PASS "HEAD remained unchanged throughout release preflight."
}

$finalStatus = Invoke-Git -Arguments @(
    "status",
    "--porcelain=v1",
    "--untracked-files=all"
)
if (-not [string]::IsNullOrWhiteSpace($finalStatus.Text)) {
    if ($Release) {
        Write-Result FAIL "Workspace became dirty during strict release preflight."
    }
    elseif (-not $AllowDirty) {
        Write-Result FAIL "Workspace became dirty during release preflight."
    }
}
else {
    Write-Result PASS "Workspace remained clean after verification."
}

if ($Release) {
    $leaseScript = Join-Path $script:repoRoot "scripts\worktree-lease.ps1"
    if (-not (Test-Path -LiteralPath $leaseScript -PathType Leaf)) {
        Write-Result FAIL "Release mode cannot verify the worktree lease script."
    }
    else {
        $leaseOutput = & $leaseScript -Action Status -RepositoryRoot $script:repoRoot 2>&1
        if (($leaseOutput -join "`n") -notmatch '^UNCLAIMED\s') {
            Write-Result FAIL "A worktree lease is still active or expired."
        }
        else {
            Write-Result PASS "Worktree lease is released."
        }
    }
}

if ($script:failures -gt 0) {
    Write-Output "Release preflight failed with $script:failures blocking issue(s)."
    exit 1
}

if ($Release) {
    Write-Output "LOCAL STRICT PASS $headCommit"
    Write-Output "LOCAL GATES ONLY: remote CI, package provenance, clean-folder execution, evidence validation, upload, and download verification are separate gates."
}
else {
    Write-Output "Release preflight passed."
}
exit 0
