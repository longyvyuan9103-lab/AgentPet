#Requires -Version 7.5

param(
    [string]$Date = (Get-Date -Format "yyyy-MM-dd"),
    [ValidateSet("All", "Codex", "Claude")]
    [string]$Agent = "All",
    [string]$CodexRoot = (Join-Path $HOME ".codex\sessions"),
    [string]$ClaudeRoot = (Join-Path $HOME ".claude\projects")
)

$ErrorActionPreference = "Stop"
$targetDate = [datetime]::ParseExact(
    $Date,
    "yyyy-MM-dd",
    [Globalization.CultureInfo]::InvariantCulture)

function Resolve-EventDate {
    param(
        [object]$Timestamp,
        [datetime]$Fallback
    )

    if ($Timestamp) {
        $parsed = [DateTimeOffset]::MinValue
        if ([DateTimeOffset]::TryParse(
                [string]$Timestamp,
                [Globalization.CultureInfo]::InvariantCulture,
                [Globalization.DateTimeStyles]::AssumeUniversal,
                [ref]$parsed)) {
            return $parsed.LocalDateTime.Date
        }
    }

    return $Fallback.Date
}

function Add-Row {
    param(
        [hashtable]$Seen,
        [hashtable]$UsageSignatures,
        [hashtable]$Groups,
        [hashtable]$Stats,
        [string]$AgentName,
        [string]$Id,
        [string]$FileKey,
        [int]$LineNumber,
        [string]$Model,
        [long]$InputTokens,
        [long]$CacheCreate,
        [long]$CacheRead,
        [long]$OutputTokens,
        [long]$TotalTokens
    )

    $Stats.Rows[$AgentName] =
        [int]$Stats.Rows[$AgentName] + 1
    if ([string]::IsNullOrWhiteSpace($Id)) {
        $Stats.KeylessRows[$AgentName] =
            [int]$Stats.KeylessRows[$AgentName] + 1
        $Id = "line:$FileKey`:$LineNumber"
    }

    $key = "$AgentName`:$Id"
    $signature = "$Model|$InputTokens,$CacheCreate,$CacheRead,$OutputTokens,$TotalTokens"
    if ($Seen.ContainsKey($key)) {
        $Stats.Duplicates[$AgentName] =
            [int]$Stats.Duplicates[$AgentName] + 1
        if ($UsageSignatures[$key] -ne $signature) {
            $Stats.DuplicateUsageMismatches[$AgentName] =
                [int]$Stats.DuplicateUsageMismatches[$AgentName] + 1
        }

        return
    }

    $Seen[$key] = $true
    $UsageSignatures[$key] = $signature
    if (-not $Groups.ContainsKey($AgentName)) {
        $Groups[$AgentName] = [pscustomobject]@{
            Records = 0
            InputTokens = [long]0
            CacheCreateTokens = [long]0
            CacheReadTokens = [long]0
            OutputTokens = [long]0
            TotalTokens = [long]0
            Models = @{}
        }
    }

    $group = $Groups[$AgentName]
    $group.Records++
    $group.InputTokens += $InputTokens
    $group.CacheCreateTokens += $CacheCreate
    $group.CacheReadTokens += $CacheRead
    $group.OutputTokens += $OutputTokens
    $group.TotalTokens += $TotalTokens
    $group.Models[$Model] = $true
}

function Get-FileIdentity {
    param([string]$Path)

    $bytes = [Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($Path))
    $hash = [Security.Cryptography.SHA256]::HashData($bytes)
    return [Convert]::ToHexString($hash).Substring(0, 16)
}

function Read-JsonLines {
    param([string]$Path)

    $stream = [IO.File]::Open(
        $Path,
        [IO.FileMode]::Open,
        [IO.FileAccess]::Read,
        [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
    $reader = [IO.StreamReader]::new($stream, [Text.Encoding]::UTF8, $true)
    try {
        while ($null -ne ($line = $reader.ReadLine())) {
            $line
        }
    }
    finally {
        $reader.Dispose()
        $stream.Dispose()
    }
}

$seen = @{}
$usageSignatures = @{}
$groups = @{}
$stats = @{
    Rows = @{}
    KeylessRows = @{}
    Duplicates = @{}
    DuplicateUsageMismatches = @{}
    CodexEventRows = 0
    CodexEventLastTotal = [long]0
    CodexEventCumulativeDelta = [long]0
    CodexEventCumulativeDrops = 0
    CodexEventCumulativeComparisons = 0
}
$codexOutputSequences = @{}

if ($Agent -in @("All", "Codex") -and (Test-Path -LiteralPath $CodexRoot)) {
    foreach ($file in Get-ChildItem -LiteralPath $CodexRoot -Recurse -File -Filter "*.jsonl") {
        $fallback = $file.LastWriteTime
        $fileKey = Get-FileIdentity $file.FullName
        $turnModels = @{}
        $lastCumulativeTotal = $null
        $dailyBaselineCumulative = $null
        $dailyLastCumulative = $null
        $lineNumber = 0
        foreach ($line in Read-JsonLines $file.FullName) {
            $lineNumber++
            try {
                $record = $line | ConvertFrom-Json `
                    -Depth 40 `
                    -DateKind String `
                    -ErrorAction Stop
            }
            catch {
                continue
            }

            if ($record.type -eq "turn_context") {
                $turnId = [string]$record.payload.turn_id
                $turnModel = [string]$record.payload.model
                if ($turnId -and $turnModel) {
                    $turnModels[$turnId] = $turnModel
                }

                continue
            }

            if ($record.type -eq "event_msg" -and
                $record.payload.type -eq "token_count") {
                $cumulativeTotal =
                    [long]$record.payload.info.total_token_usage.total_tokens
                if ((Resolve-EventDate $record.timestamp $fallback) -eq $targetDate) {
                    if ($null -eq $dailyBaselineCumulative) {
                        $dailyBaselineCumulative =
                            if ($null -eq $lastCumulativeTotal) {
                                [long]0
                            }
                            else {
                                [long]$lastCumulativeTotal
                            }
                    }

                    if ($null -ne $dailyLastCumulative) {
                        $stats.CodexEventCumulativeComparisons++
                        if ($cumulativeTotal -lt $dailyLastCumulative) {
                            $stats.CodexEventCumulativeDrops++
                        }
                    }

                    $dailyLastCumulative = $cumulativeTotal
                    $lastUsage = $record.payload.info.last_token_usage
                    if ($lastUsage) {
                        $stats.CodexEventRows =
                            [long]$stats.CodexEventRows + 1
                        $stats.CodexEventLastTotal =
                            [long]$stats.CodexEventLastTotal +
                            [long]$lastUsage.total_tokens
                    }
                }

                $lastCumulativeTotal = $cumulativeTotal
                continue
            }

            if ($record.type -ne "token_usage_record" -or -not $record.payload.usage) {
                continue
            }

            if ((Resolve-EventDate $record.timestamp $fallback) -ne $targetDate) {
                continue
            }

            $usage = $record.payload.usage
            $inputTokens = [long]$usage.input_tokens
            $cachedInput = [long]$usage.cached_input_tokens
            $cacheWrite = [long]$usage.cache_write_input_tokens
            $outputTokens = [long]$usage.output_tokens
            $totalTokens = [long]$usage.total_tokens
            $turnId = [string]$record.payload.turn_id
            $sessionId = [string]$record.payload.session_id
            if ([string]::IsNullOrWhiteSpace($sessionId)) {
                $sessionId = "unknown"
            }

            if (-not $codexOutputSequences.ContainsKey($sessionId)) {
                $codexOutputSequences[$sessionId] = @()
            }

            $codexOutputSequences[$sessionId] += $outputTokens
            $turnModel = if ($turnModels.ContainsKey($turnId)) {
                $turnModels[$turnId]
            }
            else {
                "unknown"
            }

            Add-Row `
                -Seen $seen `
                -UsageSignatures $usageSignatures `
                -Groups $groups `
                -Stats $stats `
                -AgentName "Codex" `
                -Id ([string]$record.payload.response_id) `
                -FileKey $fileKey `
                -LineNumber $lineNumber `
                -Model ([string]$turnModel) `
                -InputTokens $inputTokens `
                -CacheCreate $cacheWrite `
                -CacheRead $cachedInput `
                -OutputTokens $outputTokens `
                -TotalTokens $totalTokens
        }

        if ($null -ne $dailyLastCumulative) {
            $stats.CodexEventCumulativeDelta =
                [long]$stats.CodexEventCumulativeDelta +
                [long]$dailyLastCumulative -
                [long]$dailyBaselineCumulative
        }
    }
}

if ($Agent -in @("All", "Claude") -and (Test-Path -LiteralPath $ClaudeRoot)) {
    foreach ($file in Get-ChildItem -LiteralPath $ClaudeRoot -Recurse -File -Filter "*.jsonl") {
        $fallback = $file.LastWriteTime
        $fileKey = Get-FileIdentity $file.FullName
        $lineNumber = 0
        foreach ($line in Read-JsonLines $file.FullName) {
            $lineNumber++
            try {
                $record = $line | ConvertFrom-Json `
                    -Depth 40 `
                    -DateKind String `
                    -ErrorAction Stop
            }
            catch {
                continue
            }

            if ($record.type -ne "assistant" -or -not $record.message.usage) {
                continue
            }

            if ((Resolve-EventDate $record.timestamp $fallback) -ne $targetDate) {
                continue
            }

            $usage = $record.message.usage
            $inputTokens = [long]$usage.input_tokens
            $cacheCreate = [long]$usage.cache_creation_input_tokens
            $cacheRead = [long]$usage.cache_read_input_tokens
            $outputTokens = [long]$usage.output_tokens
            $id = [string]$record.message.id
            if ([string]::IsNullOrWhiteSpace($id)) {
                $id = [string]$record.uuid
            }

            Add-Row `
                -Seen $seen `
                -UsageSignatures $usageSignatures `
                -Groups $groups `
                -Stats $stats `
                -AgentName "Claude" `
                -Id $id `
                -FileKey $fileKey `
                -LineNumber $lineNumber `
                -Model ([string]$record.message.model) `
                -InputTokens $inputTokens `
                -CacheCreate $cacheCreate `
                -CacheRead $cacheRead `
                -OutputTokens $outputTokens `
                -TotalTokens ($inputTokens + $cacheCreate + $cacheRead + $outputTokens)
        }
    }
}

$result = foreach ($name in $groups.Keys | Sort-Object) {
    $group = $groups[$name]
    [pscustomobject]@{
        Agent = $name
        Records = $group.Records
        InputTokens = $group.InputTokens
        CacheCreateTokens = $group.CacheCreateTokens
        CacheReadTokens = $group.CacheReadTokens
        OutputTokens = $group.OutputTokens
        TotalTokens = $group.TotalTokens
        Models = @($group.Models.Keys | Sort-Object)
    }
}
$audit = foreach ($name in $stats.Rows.Keys | Sort-Object) {
    [pscustomobject]@{
        Agent = $name
        Rows = [int]$stats.Rows[$name]
        UniqueRecords = [int]$groups[$name].Records
        KeylessRows = [int]$stats.KeylessRows[$name]
        DuplicateRows = [int]$stats.Duplicates[$name]
        DuplicateUsageMismatches =
            [int]$stats.DuplicateUsageMismatches[$name]
    }
}
$adjacentOutputComparisons = 0
$adjacentOutputDrops = 0
foreach ($sequence in $codexOutputSequences.Values) {
    for ($index = 1; $index -lt $sequence.Count; $index++) {
        $adjacentOutputComparisons++
        if ($sequence[$index] -lt $sequence[$index - 1]) {
            $adjacentOutputDrops++
        }
    }
}

$codexGroup = $groups["Codex"]
$codexSemanticAudit = [pscustomobject]@{
    RecordCount = if ($codexGroup) { $codexGroup.Records } else { 0 }
    RecordTotal = if ($codexGroup) { $codexGroup.TotalTokens } else { 0 }
    EventLastUsageRows = [long]$stats.CodexEventRows
    EventLastUsageTotal = [long]$stats.CodexEventLastTotal
    RecordVsEventLastDelta =
        $(if ($codexGroup) {
            [long]$codexGroup.TotalTokens -
            [long]$stats.CodexEventLastTotal
        }
        else {
            0
        })
    EventCumulativeDelta = [long]$stats.CodexEventCumulativeDelta
    RecordVsEventCumulativeDelta =
        $(if ($codexGroup) {
            [long]$codexGroup.TotalTokens -
            [long]$stats.CodexEventCumulativeDelta
        }
        else {
            0
        })
    EventCumulativeTotalComparisons =
        [long]$stats.CodexEventCumulativeComparisons
    EventCumulativeTotalDrops =
        [long]$stats.CodexEventCumulativeDrops
    AdjacentOutputComparisons = $adjacentOutputComparisons
    AdjacentOutputDrops = $adjacentOutputDrops
}

[pscustomobject]@{
    Date = $Date
    IncludedAgents = $Agent
    DuplicatePolicy = "FirstOccurrenceWins"
    Groups = @($result)
    AuditByAgent = @($audit)
    CodexUsageSemantics = $codexSemanticAudit
} | ConvertTo-Json -Depth 6
