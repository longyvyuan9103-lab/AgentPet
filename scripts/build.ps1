param(
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repoRoot "artifacts"
$env:DOTNET_CLI_HOME = Join-Path $artifactsRoot "dotnet-home"
$env:NUGET_PACKAGES = Join-Path $artifactsRoot "nuget-packages"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = "false"

New-Item -ItemType Directory -Path $env:DOTNET_CLI_HOME, $env:NUGET_PACKAGES -Force |
    Out-Null

$portableDotnet = Join-Path $repoRoot "..\..\work\dotnet\dotnet.exe"
$dotnet = if (Test-Path -LiteralPath $portableDotnet) {
    (Resolve-Path -LiteralPath $portableDotnet).Path
} else {
    (Get-Command dotnet -ErrorAction Stop).Source
}

Push-Location $repoRoot
try {
    & $dotnet restore "SessionPaws.sln" --configfile "NuGet.Config"
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet restore failed."
    }

    & $dotnet build "SessionPaws.sln" --no-restore
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed."
    }

    if (-not $SkipTests) {
        & $dotnet test "SessionPaws.sln" --no-build --no-restore
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet test failed."
        }
    }
}
finally {
    Pop-Location
}
