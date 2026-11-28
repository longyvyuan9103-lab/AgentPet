#Requires -Version 7.5

param(
    [string]$CodexRoot = (Join-Path $HOME ".codex\sessions")
)

$ErrorActionPreference = "Stop"

function Get-LocalDate {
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
            return $parsed.LocalDateTime.ToString("yyyy-MM-dd")
        }
    }

    return $Fallback.ToString("yyyy-MM-dd")
}

function Get-FileIdentity {
    param([string]$Path)

    $bytes = [Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($Path))
    $hash = [Security.Cryptography.SHA256]::HashData($bytes)
    return [Convert]::ToHexString($hash).Substring(0, 16)
}

function Get-DayInfo {
    param(
        [hashtable]$Days,
        [string]$Date
    )

    if (-not $Days.ContainsKey($Date)) {
        $Days[$Date] = [pscustomobject]@{
            Date = $Date
            RecordRows = 0
            RecordTotal = [long]0
            EventRows = 0
            EventLastTotal = [long]0
            BaselineCumulative = [long]0
            LastCumulative = [long]0
            CumulativeDelta = [long]0
        }
    }

    return $Days[$Date]
}

$days = @{}
$seenRecords = @{}

foreach ($file in Get-ChildItem -LiteralPath $CodexRoot -Recurse -File -Filter "*.jsonl") {
    $fallback = $file.LastWriteTime
    $fileKey = Get-FileIdentity $file.FullName
    $previousCumulative = $null
    $fileDays = @{}
    $lineNumber = 0
    $stream = [IO.File]::Open(
        $file.FullName,
        [IO.FileMode]::Open,
        [IO.FileAccess]::Read,
        [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
    $reader = [IO.StreamReader]::new($stream, [Text.Encoding]::UTF8, $true)
    try {
        while ($null -ne ($line = $reader.ReadLine())) {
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

            if ($record.type -eq "event_msg" -and
                $record.payload.type -eq "token_count") {
                $date = Get-LocalDate $record.timestamp $fallback
                $info = Get-DayInfo $fileDays $date
                $cumulative = [long]$record.payload.info.total_token_usage.total_tokens
                if ($info.EventRows -eq 0) {
                    $info.BaselineCumulative = if ($null -eq $previousCumulative) {
                        [long]0
                    }
                    else {
                        [long]$previousCumulative
                    }
                }

                $info.EventRows++
                $info.EventLastTotal +=
                    [long]$record.payload.info.last_token_usage.total_tokens
                $info.LastCumulative = $cumulative
                $previousCumulative = $cumulative
                continue
            }

            if ($record.type -ne "token_usage_record" -or
                -not $record.payload.usage) {
                continue
            }

            $date = Get-LocalDate $record.timestamp $fallback
            $info = Get-DayInfo $fileDays $date
            $id = [string]$record.payload.response_id
            if ([string]::IsNullOrWhiteSpace($id)) {
                $id = "line:$fileKey`:$lineNumber"
            }

            if ($seenRecords.ContainsKey($id)) {
                continue
            }

            $seenRecords[$id] = $true
            $info.RecordRows++
            $info.RecordTotal += [long]$record.payload.usage.total_tokens
        }
    }
    finally {
        $reader.Dispose()
        $stream.Dispose()
    }

    foreach ($day in $fileDays.Values) {
        $target = Get-DayInfo $days $day.Date
        $target.RecordRows += $day.RecordRows
        $target.RecordTotal += $day.RecordTotal
        $target.EventRows += $day.EventRows
        $target.EventLastTotal += $day.EventLastTotal
        if ($day.EventRows -gt 0) {
            $target.CumulativeDelta +=
                $day.LastCumulative -
                $day.BaselineCumulative
        }
    }
}

$results = foreach ($day in $days.Values | Sort-Object Date) {
    $delta = $day.CumulativeDelta - $day.RecordTotal
    $isCurrentDay = $day.Date -eq (Get-Date -Format "yyyy-MM-dd")
    [pscustomobject]@{
        Date = $day.Date
        RecordRows = $day.RecordRows
        RecordTotal = $day.RecordTotal
        EventRows = $day.EventRows
        EventLastTotal = $day.EventLastTotal
        CumulativeDelta = $day.CumulativeDelta
        Delta = $delta
        IsCurrentDay = $isCurrentDay
        Status = if ($delta -eq 0) {
            "OK"
        }
        elseif ($isCurrentDay) {
            "CURRENT_DAY_PARTIAL"
        }
        else {
            "MISMATCH"
        }
    }
}

[pscustomobject]@{
    Days = @($results)
    MismatchDays = @($results | Where-Object Status -eq "MISMATCH")
    NonZeroDeltaDays = @($results | Where-Object Delta -ne 0)
} | ConvertTo-Json -Depth 5
