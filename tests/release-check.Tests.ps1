#Requires -Version 7.0

param(
    [switch]$VerifyExitContract
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$releaseCheck = Join-Path $repoRoot "scripts\release-check.ps1"
$powerShell = Join-Path $PSHOME "pwsh.exe"

if ($VerifyExitContract) {
    $global:LASTEXITCODE = 1
    Write-Output "Release preflight test suite exit contract verified."
    exit 0
}

$testBase = [System.IO.Path]::GetFullPath((Join-Path $repoRoot "work\rct"))
$suiteId = [guid]::NewGuid().ToString("N").Substring(0, 8)
$suiteRoot = Join-Path $testBase $suiteId
$testsRun = 0
New-Item -ItemType Directory -Path $suiteRoot -Force | Out-Null

function Invoke-Git {
    param(
        [Parameter(Mandatory)]
        [string]$Fixture,
        [Parameter(Mandatory)]
        [string[]]$Arguments
    )

    $output = & git -C $Fixture @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "git $($Arguments -join ' ') failed: $($output -join ' ')"
    }

    $output
}

function New-Fixture {
    $fixture = Join-Path $suiteRoot ("f" + [guid]::NewGuid().ToString("N").Substring(0, 8))

    New-Item -ItemType Directory -Path (Join-Path $fixture "src\SessionPaws.App") -Force |
        Out-Null
    Set-Content -LiteralPath (Join-Path $fixture "SessionPaws.sln") -Encoding utf8 -Value @'
Microsoft Visual Studio Solution File, Format Version 12.00
# Visual Studio Version 17
Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "SessionPaws.App", "src\SessionPaws.App\SessionPaws.App.csproj", "{76648DC2-3459-4357-8B59-8236E506E705}"
EndProject
Global
EndGlobal
'@
    Set-Content -LiteralPath (Join-Path $fixture "src\SessionPaws.App\SessionPaws.App.csproj") `
        -Encoding utf8 `
        -Value '<Project><PropertyGroup><Version>1.2.3</Version></PropertyGroup></Project>'
    Set-Content -LiteralPath (Join-Path $fixture ".gitignore") -Encoding utf8 -Value @'
bin/
obj/
artifacts/
*.log
'@
    Set-Content -LiteralPath (Join-Path $fixture "README.md") -Encoding utf8 -Value "fixture"

    Invoke-Git $fixture @("init", "-q", "-b", "main") | Out-Null
    Invoke-Git $fixture @("config", "user.name", "Release Check Tests") | Out-Null
    Invoke-Git $fixture @("config", "user.email", "release-check@users.noreply.github.com") | Out-Null
    Invoke-Git $fixture @("add", ".") | Out-Null
    Invoke-Git $fixture @("commit", "-q", "-m", "fixture") | Out-Null
    $fixture
}

function Invoke-Preflight {
    param(
        [Parameter(Mandatory)]
        [string]$Fixture,
        [string[]]$AdditionalArguments = @(),
        [string]$VersionTag = "v1.2.3"
    )

    $arguments = @(
        "-NoProfile",
        "-File",
        $releaseCheck,
        "-RepositoryRoot",
        $Fixture,
        "-SkipBuild",
        "-SkipTests",
        "-VersionTag",
        $VersionTag
    )
    $arguments += $AdditionalArguments

    $output = & $powerShell @arguments 2>&1
    [pscustomobject]@{
        ExitCode = $LASTEXITCODE
        Output = @($output | ForEach-Object { "$_" })
    }
}

function Assert-True {
    param(
        [Parameter(Mandatory)]
        [bool]$Condition,
        [Parameter(Mandatory)]
        [string]$Name
    )

    $script:testsRun++
    if (-not $Condition) {
        throw "Assertion failed: $Name"
    }

    Write-Output "[PASS] $Name"
}

function Invoke-SuiteExitContract {
    param(
        [Parameter(Mandatory)]
        [string]$SuiteFile
    )

    $suitePath = Join-Path $repoRoot "tests\$SuiteFile"
    $escapedPath = $suitePath.Replace("'", "''")
    $command = "& '$escapedPath' -VerifyExitContract; " +
        "if ((Test-Path -LiteralPath variable:\LASTEXITCODE)) { exit `$LASTEXITCODE }"
    $output = & $powerShell -NoProfile -Command $command 2>&1
    [pscustomobject]@{
        ExitCode = $LASTEXITCODE
        Output = @($output | ForEach-Object { "$_" })
    }
}

function Remove-TestDirectory {
    param(
        [Parameter(Mandatory)]
        [string]$Path
    )

    $fullPath = [System.IO.Path]::GetFullPath($Path)
    $allowedRoot = [System.IO.Path]::GetFullPath($testBase)
    if (-not $allowedRoot.EndsWith([System.IO.Path]::DirectorySeparatorChar)) {
        $allowedRoot += [System.IO.Path]::DirectorySeparatorChar
    }
    if (-not $fullPath.StartsWith($allowedRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to remove fixture outside the temporary directory: $fullPath"
    }
    if (-not (Test-Path -LiteralPath $fullPath -PathType Container)) {
        return
    }

    Get-ChildItem -LiteralPath $fullPath -Force -Recurse |
        Sort-Object FullName -Descending |
        ForEach-Object {
            $_.Attributes = $_.Attributes -band (-bnot [System.IO.FileAttributes]::ReadOnly)
        }
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        try {
            [System.IO.Directory]::Delete($fullPath, $true)
            return
        }
        catch {
            if ($attempt -eq 19) {
                throw
            }
            Start-Sleep -Milliseconds 100
        }
    }
}

try {
    foreach ($suiteFile in @(
        "release-check.Tests.ps1",
        "worktree-lease.Tests.ps1",
        "guidance-check.Tests.ps1"
    )) {
        $exitContract = Invoke-SuiteExitContract -SuiteFile $suiteFile
        Assert-True ($exitContract.ExitCode -eq 0) `
            "$suiteFile exits successfully after an expected native-command failure"
    }

    $result = Invoke-Preflight -Fixture (New-Fixture) -AdditionalArguments @("-SkipRemote")
    Assert-True ($result.ExitCode -eq 0) "clean fixture passes"
    Assert-True (($result.Output -join "`n") -match "All 1 solution projects") `
        "solution projects are audited"

    $result = Invoke-Preflight -Fixture (New-Fixture) `
        -AdditionalArguments @("-SkipRemote", "-Release")
    Assert-True ($result.ExitCode -ne 0) "strict release mode rejects weakening switches"

    $strictOutput = & $powerShell -NoProfile -File $releaseCheck -Release 2>&1
    Assert-True ($LASTEXITCODE -ne 0) "strict release mode requires a candidate SHA"
    Assert-True (($strictOutput -join "`n") -match "requires -CandidateSha") `
        "missing candidate SHA reports the reason"

    $strictOutput = & $powerShell -NoProfile -File $releaseCheck -Release `
        -CandidateSha ("a" * 40) -Branch "feature" 2>&1
    Assert-True ($LASTEXITCODE -ne 0) "strict release mode rejects branch overrides"

    $result = Invoke-Preflight -Fixture (New-Fixture) `
        -AdditionalArguments @("-SkipRemote") `
        -VersionTag "v1.2.4"
    Assert-True ($result.ExitCode -ne 0) "tag version mismatch is rejected"
    Assert-True (($result.Output -join "`n") -match "does not match SessionPaws.App.csproj") `
        "tag mismatch reports the reason"

    $fixture = New-Fixture
    Set-Content -LiteralPath (Join-Path $fixture "dirty.txt") -Value "dirty"
    $result = Invoke-Preflight -Fixture $fixture -AdditionalArguments @("-SkipRemote")
    Assert-True ($result.ExitCode -ne 0) "dirty workspace is rejected"
    Assert-True (($result.Output -join "`n") -match "\[FAIL\] Workspace") `
        "dirty workspace reports the reason"

    $fixture = New-Fixture
    Invoke-Git $fixture @("switch", "-q", "-c", "feature") | Out-Null
    $result = Invoke-Preflight -Fixture $fixture -AdditionalArguments @("-SkipRemote")
    Assert-True ($result.ExitCode -ne 0) "wrong branch is rejected"

    $fixture = New-Fixture
    Invoke-Git $fixture @("config", "user.email", "person@example.com")
    $result = Invoke-Preflight -Fixture $fixture -AdditionalArguments @("-SkipRemote")
    Assert-True ($result.ExitCode -ne 0) "non-noreply Git email is rejected"

    $fixture = New-Fixture
    Invoke-Git $fixture @("config", "user.email", "person@example.com") | Out-Null
    Invoke-Git $fixture @("commit", "--allow-empty", "-q", "-m", "private email commit") |
        Out-Null
    Invoke-Git $fixture @("config", "user.email", "release-check@users.noreply.github.com") |
        Out-Null
    $result = Invoke-Preflight -Fixture $fixture -AdditionalArguments @("-SkipRemote")
    Assert-True ($result.ExitCode -ne 0) "non-noreply HEAD commit email is rejected"

    $fixture = New-Fixture
    $previousCommitterName = $env:GIT_COMMITTER_NAME
    $previousCommitterEmail = $env:GIT_COMMITTER_EMAIL
    try {
        $env:GIT_COMMITTER_NAME = "GitHub"
        $env:GIT_COMMITTER_EMAIL = "noreply@github.com"
        Invoke-Git $fixture @(
            "commit", "--allow-empty", "-q", "-m", "merge-style commit") |
            Out-Null
    }
    finally {
        $env:GIT_COMMITTER_NAME = $previousCommitterName
        $env:GIT_COMMITTER_EMAIL = $previousCommitterEmail
    }
    $result = Invoke-Preflight -Fixture $fixture -AdditionalArguments @("-SkipRemote")
    Assert-True `
        -Condition ($result.ExitCode -eq 0) `
        -Name "GitHub web-flow noreply committer is accepted on merge commits"

    $fixture = New-Fixture
    Set-Content -LiteralPath (Join-Path $fixture "src\SessionPaws.App\Untracked.csproj") `
        -Encoding utf8 `
        -Value '<Project />'
    $solutionPath = Join-Path $fixture "SessionPaws.sln"
    $solutionText = Get-Content -LiteralPath $solutionPath -Raw
    $solutionText = $solutionText.Replace(
        "EndProject",
        'Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Untracked", "src\SessionPaws.App\Untracked.csproj", "{AAAAAAAA-AAAA-AAAA-AAAA-AAAAAAAAAAAA}"' +
            [Environment]::NewLine +
            "EndProject" +
            [Environment]::NewLine +
            "EndProject")
    Set-Content -LiteralPath $solutionPath -Encoding utf8 -Value $solutionText
    $result = Invoke-Preflight -Fixture $fixture `
        -AdditionalArguments @("-SkipRemote", "-AllowDirty")
    Assert-True ($result.ExitCode -ne 0) "untracked solution project is rejected"
    Assert-True (($result.Output -join "`n") -match "not tracked by Git") `
        "untracked solution project reports the reason"

    $fixture = New-Fixture
    $trackedOutput = Join-Path $fixture "src\SessionPaws.App\bin\release-check.dll"
    New-Item -ItemType Directory -Path (Split-Path -Parent $trackedOutput) -Force |
        Out-Null
    Set-Content -LiteralPath $trackedOutput -Value "tracked output"
    Invoke-Git $fixture @("add", "-f", "src/SessionPaws.App/bin/release-check.dll") |
        Out-Null
    Invoke-Git $fixture @("commit", "-q", "-m", "track build output") | Out-Null
    $result = Invoke-Preflight -Fixture $fixture -AdditionalArguments @("-SkipRemote")
    Assert-True ($result.ExitCode -ne 0) "tracked build output is rejected"
    Assert-True (($result.Output -join "`n") -match "Tracked build or log output") `
        "tracked build output reports the reason"

    $fixture = New-Fixture
    Set-Content -LiteralPath (Join-Path $fixture ".gitignore") -Encoding utf8 -Value @'
bin/
obj/
*.log
'@
    Invoke-Git $fixture @("add", ".gitignore") | Out-Null
    Invoke-Git $fixture @("commit", "-q", "-m", "remove artifacts ignore") | Out-Null
    $result = Invoke-Preflight -Fixture $fixture -AdditionalArguments @("-SkipRemote")
    Assert-True ($result.ExitCode -ne 0) "missing artifacts ignore rule is rejected"
    Assert-True (($result.Output -join "`n") -match "artifacts/release-check") `
        "missing ignore rule reports the affected path"

    $fixture = New-Fixture
    Invoke-Git $fixture @("tag", "v1.2.3") | Out-Null
    Set-Content -LiteralPath (Join-Path $fixture "README.md") -Value "new release target"
    Invoke-Git $fixture @("add", "README.md") | Out-Null
    Invoke-Git $fixture @("commit", "-q", "-m", "new target") | Out-Null
    $result = Invoke-Preflight -Fixture $fixture -AdditionalArguments @("-SkipRemote")
    Assert-True ($result.ExitCode -ne 0) "existing tag targeting another commit is rejected"
    Assert-True (($result.Output -join "`n") -match "points to .* instead of HEAD") `
        "wrong tag target reports the reason"

    $fixture = New-Fixture
    $remote = Join-Path $suiteRoot ("r" + [guid]::NewGuid().ToString("N").Substring(0, 8) + ".git")
    Invoke-Git $suiteRoot @("init", "-q", "--bare", $remote) | Out-Null
    Invoke-Git $fixture @("remote", "add", "origin", $remote) | Out-Null
    Invoke-Git $fixture @("push", "-q", "-u", "origin", "main") | Out-Null
    $result = Invoke-Preflight -Fixture $fixture
    Assert-True ($result.ExitCode -eq 0) "matching local and remote branch passes"

    Set-Content -LiteralPath (Join-Path $fixture "README.md") -Value "local only"
    Invoke-Git $fixture @("add", "README.md") | Out-Null
    Invoke-Git $fixture @("commit", "-q", "-m", "local only") | Out-Null
    $result = Invoke-Preflight -Fixture $fixture
    Assert-True ($result.ExitCode -ne 0) "local commit ahead of remote is rejected"
    Assert-True (($result.Output -join "`n") -match "Local HEAD does not match") `
        "remote mismatch reports the reason"

    $packageScript = Get-Content -Raw -LiteralPath (
        Join-Path $repoRoot "scripts\package.ps1")
    Assert-True (
        $packageScript -match
            '\$stagingPublishRoot = Join-Path \$stagingRoot "SessionPaws-\$Version-win-x64"') `
        "package staging root uses the canonical versioned directory"
    $appVersion = [regex]::Match(
        $packageScript,
        '\[string\]\$Version = "([^"]+)"').Groups[1].Value
    $projectVersion = [regex]::Match(
        (Get-Content -Raw -LiteralPath (
            Join-Path $repoRoot "src\SessionPaws.App\SessionPaws.App.csproj")),
        '<Version>([^<]+)</Version>').Groups[1].Value
    Assert-True (
        -not [string]::IsNullOrWhiteSpace($appVersion) -and
        $appVersion -eq $projectVersion) `
        "package default version matches SessionPaws.App.csproj"

    Write-Output "Release preflight tests passed: $testsRun assertions."
}
finally {
    Remove-TestDirectory -Path $suiteRoot
}

exit 0
