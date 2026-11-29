#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet("Status", "Acquire", "Release", "Renew", "Amend")]
    [string]$Action = "Status",
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$TaskId,
    [string]$Owner,
    [string]$Scope,
    [string[]]$AllowedPath = @(),
    [ValidateRange(1, 168)]
    [int]$DurationHours = 4,
    [switch]$ForceExpired,
    [string]$RecoveryReason,
    [switch]$PreviousOwnerConfirmedStopped,
    [string]$AmendReason
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepositoryRoot = [System.IO.Path]::GetFullPath($RepositoryRoot)
$utf8 = [System.Text.UTF8Encoding]::new($false)

function Invoke-GitText {
    param(
        [Parameter(Mandatory)][string[]]$Arguments,
        [switch]$AllowFailure
    )

    $output = & git -C $RepositoryRoot @Arguments 2>&1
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

function Invoke-GitNul {
    param([Parameter(Mandatory)][string[]]$Arguments)

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = "git"
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.StandardOutputEncoding = $utf8
    $startInfo.StandardErrorEncoding = $utf8
    $startInfo.ArgumentList.Add("-C")
    $startInfo.ArgumentList.Add($RepositoryRoot)
    foreach ($argument in $Arguments) {
        $startInfo.ArgumentList.Add($argument)
    }

    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $stdout = $process.StandardOutput.ReadToEnd()
        $stderr = $process.StandardError.ReadToEnd()
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) {
            throw "git $($Arguments -join ' ') failed: $($stderr.Trim())"
        }

        @($stdout -split "`0" | Where-Object { $_ })
    }
    finally {
        $process.Dispose()
    }
}

function Get-PathHash {
    param([Parameter(Mandatory)][string]$RelativePath)

    $fullPath = Join-Path $RepositoryRoot $RelativePath
    if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) {
        return "deleted"
    }

    $result = Invoke-GitText -Arguments @("hash-object", "--", $RelativePath)
    $result.Lines[0].Trim()
}

function Get-DirtyState {
    $trackedOutput = @(Invoke-GitNul -Arguments @(
        "diff",
        "--name-only",
        "-z",
        "--no-renames",
        "HEAD",
        "--"
    ))
    $untrackedOutput = @(Invoke-GitNul -Arguments @(
        "ls-files",
        "-z",
        "--others",
        "--exclude-standard"
    ))

    $paths = @($trackedOutput) + @($untrackedOutput) |
        Sort-Object -Unique

    @($paths | ForEach-Object {
        [pscustomobject]@{
            path = $_
            hash = Get-PathHash -RelativePath $_
        }
    })
}

function Get-TaskChangedPaths {
    param([Parameter(Mandatory)][object]$Lease)

    $trackedOutput = @(Invoke-GitNul -Arguments @(
        "diff",
        "--name-only",
        "-z",
        "--no-renames",
        $Lease.baseCommitSha,
        "--"
    ))
    $untrackedOutput = @(Invoke-GitNul -Arguments @(
        "ls-files",
        "-z",
        "--others",
        "--exclude-standard"
    ))
    $paths = @($trackedOutput) + @($untrackedOutput) |
        Sort-Object -Unique

    $baseline = if ($Lease.PSObject.Properties.Name -contains "baselineDirty") {
        @($Lease.baselineDirty)
    }
    else {
        @()
    }
    @($paths | Where-Object {
        $path = $_
        $currentHash = Get-PathHash -RelativePath $path
        $baselineEntry = $baseline |
            Where-Object { $_.path -ceq $path } |
            Select-Object -First 1
        -not $baselineEntry -or $baselineEntry.hash -cne $currentHash
    })
}

function Read-Lease {
    param([string]$Path)

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return $null
    }

    Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
}

function Write-Lease {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][object]$Lease,
        [switch]$CreateOnly
    )

    $json = $Lease | ConvertTo-Json -Depth 10
    if ($CreateOnly) {
        $stream = $null
        try {
            $stream = [System.IO.File]::Open(
                $Path,
                [System.IO.FileMode]::CreateNew,
                [System.IO.FileAccess]::Write,
                [System.IO.FileShare]::None)
            $bytes = $utf8.GetBytes($json)
            $stream.Write($bytes, 0, $bytes.Length)
            $stream.Flush($true)
        }
        finally {
            if ($stream) {
                $stream.Dispose()
            }
        }
        return
    }

    $temporaryPath = "$Path.$([guid]::NewGuid().ToString('N')).tmp"
    [System.IO.File]::WriteAllText($temporaryPath, $json, $utf8)
    try {
        [System.IO.File]::Move($temporaryPath, $Path, $true)
    }
    finally {
        if (Test-Path -LiteralPath $temporaryPath) {
            Remove-Item -LiteralPath $temporaryPath -Force
        }
    }
}

function Test-LeaseExpired {
    param([object]$Lease)

    [DateTimeOffset]::Parse($Lease.expiresAtUtc) -le [DateTimeOffset]::UtcNow
}

function Assert-LeaseIdentity {
    param(
        [Parameter(Mandatory)][object]$Lease,
        [Parameter(Mandatory)][string]$ExpectedTaskId,
        [Parameter(Mandatory)][string]$ExpectedOwner
    )

    if ($Lease.taskId -cne $ExpectedTaskId -or $Lease.owner -cne $ExpectedOwner) {
        throw "Lease belongs to task '$($Lease.taskId)' and owner '$($Lease.owner)'."
    }
}

function Normalize-AllowedPaths {
    param([string[]]$Paths)

    @($Paths |
        ForEach-Object { $_ -split "," } |
        ForEach-Object { $_.Trim().Replace("\", "/") } |
        Where-Object { $_ } |
        Sort-Object -Unique)
}

function Assert-SafeAllowedPaths {
    param([string[]]$Paths)

    if ($Paths.Count -eq 0) {
        throw "Acquire requires at least one -AllowedPath."
    }
    foreach ($path in $Paths) {
        if ($path -match '^[*?.\\/]+$' -or
            $path -match '(^|/)\.\.(/|$)' -or
            [System.IO.Path]::IsPathRooted($path)) {
            throw "Invalid allowed path: $path"
        }
    }
}

function Get-BranchName {
    $branch = Invoke-GitText -Arguments @(
        "symbolic-ref",
        "--quiet",
        "--short",
        "HEAD"
    ) -AllowFailure
    if ($branch.ExitCode -eq 0 -and $branch.Text.Trim()) {
        return $branch.Text.Trim()
    }

    "(detached)"
}

function New-ArchiveRecord {
    param(
        [string]$ArchiveRoot,
        [string]$Kind,
        [object]$Lease,
        [hashtable]$Details = @{}
    )

    $archive = [ordered]@{
        schemaVersion = 1
        kind = $Kind
        archivedAtUtc = [DateTimeOffset]::UtcNow.ToString("O")
        lease = $Lease
        details = $Details
    }
    $archivePath = Join-Path $ArchiveRoot (
        "$Kind-$($Lease.worktreeHash)-$([DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssfffZ'))-" +
        "$([guid]::NewGuid().ToString('N').Substring(0, 8)).json")
    Write-Lease -Path $archivePath -Lease $archive -CreateOnly
    $archivePath
}

$insideWorkTree = Invoke-GitText -Arguments @("rev-parse", "--is-inside-work-tree")
if ($insideWorkTree.Text.Trim() -ne "true") {
    throw "RepositoryRoot is not a Git worktree."
}

$worktreeLines = (Invoke-GitText -Arguments @("rev-parse", "--show-toplevel")).Lines
$worktreePath = [System.IO.Path]::GetFullPath($worktreeLines[0])
$commonDirectoryValue = (Invoke-GitText -Arguments @("rev-parse", "--git-common-dir")).Lines[0]
$commonDirectory = if ([System.IO.Path]::IsPathRooted($commonDirectoryValue)) {
    [System.IO.Path]::GetFullPath($commonDirectoryValue)
}
else {
    [System.IO.Path]::GetFullPath((Join-Path $RepositoryRoot $commonDirectoryValue))
}

$normalizedWorktree = $worktreePath.ToUpperInvariant()
$sha = [System.Security.Cryptography.SHA256]::Create()
try {
    $worktreeHash = [Convert]::ToHexString(
        $sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($normalizedWorktree)))
}
finally {
    $sha.Dispose()
}
$worktreeHash = $worktreeHash.Substring(0, 16).ToLowerInvariant()

$leaseRoot = Join-Path $commonDirectory "sessionpaws-leases"
$archiveRoot = Join-Path $leaseRoot "archive"
$leasePath = Join-Path $leaseRoot "$worktreeHash.lock"

$mutex = [System.Threading.Mutex]::new(
    $false,
    "Global\SessionPaws.WorktreeLease.$worktreeHash")
$mutexAcquired = $false
try {
    try {
        $mutexAcquired = $mutex.WaitOne([TimeSpan]::FromSeconds(5))
    }
    catch [System.Threading.AbandonedMutexException] {
        $mutexAcquired = $true
    }

    if (-not $mutexAcquired) {
        throw "Timed out waiting for the worktree lease lock."
    }

    switch ($Action) {
        "Status" {
            $lease = Read-Lease -Path $leasePath
            if (-not $lease) {
                Write-Output "UNCLAIMED $worktreePath"
                break
            }

            $state = if (Test-LeaseExpired -Lease $lease) { "EXPIRED" } else { "ACTIVE" }
            Write-Output "$state $($lease.taskId) $($lease.owner) $($lease.expiresAtUtc)"
            Write-Output "Branch: $($lease.branch)"
            Write-Output "BaseCommitSha: $($lease.baseCommitSha)"
            Write-Output "Scope: $($lease.scope)"
            Write-Output "AllowedPaths: $($lease.allowedPaths -join ', ')"
            Write-Output "StartedAtUtc: $($lease.startedAtUtc)"
            if (($lease.PSObject.Properties.Name -contains "takeover") -and
                $null -ne $lease.takeover) {
                Write-Output "TakeoverReason: $($lease.takeover.reason)"
                Write-Output "RecoveryArchive: $($lease.takeover.archivePath)"
            }
        }

        "Acquire" {
            if ([string]::IsNullOrWhiteSpace($TaskId)) {
                throw "-TaskId is required when -Action Acquire is used."
            }
            if ([string]::IsNullOrWhiteSpace($Owner)) {
                throw "-Owner is required when -Action Acquire is used."
            }
            if ([string]::IsNullOrWhiteSpace($Scope)) {
                throw "-Scope is required when -Action Acquire is used."
            }

            $patterns = @(Normalize-AllowedPaths -Paths $AllowedPath)
            $patterns += "work/collab/**"
            $patterns = @($patterns | Sort-Object -Unique)
            Assert-SafeAllowedPaths -Paths $patterns

            New-Item -ItemType Directory -Path $leaseRoot, $archiveRoot -Force | Out-Null
            $existing = Read-Lease -Path $leasePath
            $takeover = $null
            if ($existing) {
                if (-not (Test-LeaseExpired -Lease $existing)) {
                    throw "Worktree is already claimed by task '$($existing.taskId)' until $($existing.expiresAtUtc)."
                }
                if (-not $ForceExpired) {
                    throw "The lease is expired. Review Git state and use -ForceExpired with recovery evidence."
                }
                $sameTaskAndOwner =
                    $existing.taskId -ceq $TaskId -and
                    $existing.owner -ceq $Owner
                if ([string]::IsNullOrWhiteSpace($RecoveryReason)) {
                    throw "-RecoveryReason is required with -ForceExpired."
                }
                if (-not $sameTaskAndOwner -and -not $PreviousOwnerConfirmedStopped) {
                    throw "-PreviousOwnerConfirmedStopped is required with -ForceExpired."
                }

                $changedPaths = @(Get-TaskChangedPaths -Lease $existing)
                $archivePath = New-ArchiveRecord `
                    -ArchiveRoot $archiveRoot `
                    -Kind "recovery" `
                    -Lease $existing `
                    -Details @{
                        reason = $RecoveryReason
                        previousOwnerConfirmedStopped = [bool](
                            $sameTaskAndOwner -or $PreviousOwnerConfirmedStopped)
                        sameTaskAndOwner = $sameTaskAndOwner
                        changedPaths = $changedPaths
                    }
                Remove-Item -LiteralPath $leasePath -Force
                $takeover = [ordered]@{
                    previousTaskId = $existing.taskId
                    previousOwner = $existing.owner
                    previousExpiresAtUtc = $existing.expiresAtUtc
                    reason = $RecoveryReason
                    previousOwnerConfirmedStopped = [bool](
                        $sameTaskAndOwner -or $PreviousOwnerConfirmedStopped)
                    sameTaskAndOwner = $sameTaskAndOwner
                    changedPaths = $changedPaths
                    archivePath = $archivePath
                }
            }

            $now = [DateTimeOffset]::UtcNow
            $lease = [ordered]@{
                schemaVersion = 2
                taskId = $TaskId
                owner = $Owner
                worktreePath = $worktreePath
                worktreeHash = $worktreeHash
                branch = Get-BranchName
                baseCommitSha = (Invoke-GitText -Arguments @("rev-parse", "HEAD")).Lines[0]
                scope = $Scope
                allowedPaths = $patterns
                baselineDirty = @(Get-DirtyState)
                startedAtUtc = $now.ToString("O")
                expiresAtUtc = $now.AddHours($DurationHours).ToString("O")
                takeover = $takeover
            }
            Write-Lease -Path $leasePath -Lease $lease -CreateOnly
            Write-Output "LEASE ACQUIRED $TaskId $worktreePath"
        }

        "Renew" {
            if ([string]::IsNullOrWhiteSpace($TaskId) -or
                [string]::IsNullOrWhiteSpace($Owner)) {
                throw "-TaskId and -Owner are required when -Action Renew is used."
            }
            $lease = Read-Lease -Path $leasePath
            if (-not $lease) {
                throw "No active worktree lease exists."
            }
            Assert-LeaseIdentity -Lease $lease -ExpectedTaskId $TaskId -ExpectedOwner $Owner
            if (Test-LeaseExpired -Lease $lease) {
                throw "The lease has expired; use recovery with evidence instead of Renew."
            }
            $lease.expiresAtUtc = [DateTimeOffset]::UtcNow.AddHours($DurationHours).ToString("O")
            Write-Lease -Path $leasePath -Lease $lease
            Write-Output "LEASE RENEWED $TaskId $($lease.expiresAtUtc)"
        }

        "Amend" {
            if ([string]::IsNullOrWhiteSpace($TaskId) -or
                [string]::IsNullOrWhiteSpace($Owner)) {
                throw "-TaskId and -Owner are required when -Action Amend is used."
            }
            if ([string]::IsNullOrWhiteSpace($AmendReason)) {
                throw "-AmendReason is required when -Action Amend is used."
            }
            $lease = Read-Lease -Path $leasePath
            if (-not $lease) {
                throw "No active worktree lease exists."
            }
            Assert-LeaseIdentity -Lease $lease -ExpectedTaskId $TaskId -ExpectedOwner $Owner
            if (Test-LeaseExpired -Lease $lease) {
                throw "The lease has expired; amend is not permitted."
            }

            $additionalPaths = @(Normalize-AllowedPaths -Paths $AllowedPath)
            Assert-SafeAllowedPaths -Paths $additionalPaths
            $updatedPaths = @($lease.allowedPaths)
            $updatedPaths += @($additionalPaths)
            $updatedPaths = @($updatedPaths | Sort-Object -Unique)
            $amendments = @()
            if ($lease.PSObject.Properties.Name -contains "amendments") {
                $amendments = @($lease.amendments)
            }
            $amendments += [pscustomobject]@{
                amendedAtUtc = [DateTimeOffset]::UtcNow.ToString("O")
                reason = $AmendReason
                addedPaths = $additionalPaths
            }
            $lease.allowedPaths = $updatedPaths
            if ($lease.PSObject.Properties.Name -contains "amendments") {
                $lease.amendments = $amendments
            }
            else {
                $lease | Add-Member -NotePropertyName "amendments" -NotePropertyValue $amendments
            }
            Write-Lease -Path $leasePath -Lease $lease
            Write-Output "LEASE AMENDED $TaskId $($additionalPaths -join ', ')"
        }

        "Release" {
            if ($PSBoundParameters.ContainsKey("AllowedPath")) {
                throw "-AllowedPath is only valid with -Action Acquire."
            }
            if ([string]::IsNullOrWhiteSpace($TaskId) -or
                [string]::IsNullOrWhiteSpace($Owner)) {
                throw "-TaskId and -Owner are required when -Action Release is used."
            }
            $lease = Read-Lease -Path $leasePath
            if (-not $lease) {
                throw "No active worktree lease exists."
            }
            Assert-LeaseIdentity -Lease $lease -ExpectedTaskId $TaskId -ExpectedOwner $Owner

            $patterns = @($lease.allowedPaths)
            if ($patterns.Count -eq 0) {
                throw "Lease contains no allowed paths."
            }
            $wildcards = @($patterns | ForEach-Object {
                [System.Management.Automation.WildcardPattern]::new(
                    $_,
                    [System.Management.Automation.WildcardOptions]::IgnoreCase)
            })
            $outsideScope = @((Get-TaskChangedPaths -Lease $lease) | Where-Object {
                $path = $_
                -not ($wildcards | Where-Object { $_.IsMatch($path) } | Select-Object -First 1)
            })
            if ($outsideScope.Count -gt 0) {
                throw "Changed paths are outside the lease scope: $($outsideScope -join ', ')"
            }

            New-Item -ItemType Directory -Path $archiveRoot -Force | Out-Null
            $archivePath = New-ArchiveRecord `
                -ArchiveRoot $archiveRoot `
                -Kind "released" `
                -Lease $lease `
                -Details @{}
            Remove-Item -LiteralPath $leasePath -Force
            Write-Output "LEASE RELEASED $TaskId $worktreePath"
            Write-Output "Recovery record: $archivePath"
        }
    }
}
finally {
    if ($mutexAcquired) {
        $mutex.ReleaseMutex()
    }
    $mutex.Dispose()
}
