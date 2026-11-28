param(
    [string]$Version = "0.1.0-alpha.1",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repoRoot "artifacts"
$packageRoot = Join-Path $artifactsRoot "package"
$offlineNuGet = Join-Path $artifactsRoot "offline-nuget"
$publishRoot = Join-Path $packageRoot "AgentPet-$Version-win-x64"
$zipPath = Join-Path $packageRoot "AgentPet-$Version-win-x64.zip"

$env:DOTNET_CLI_HOME = Join-Path $artifactsRoot "dotnet-home"
$env:NUGET_PACKAGES = Join-Path $artifactsRoot "nuget-packages"
$env:APPDATA = Join-Path $artifactsRoot "restore-appdata"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = "false"

New-Item -ItemType Directory -Path $env:APPDATA, $offlineNuGet -Force | Out-Null

$portableDotnet = Join-Path $repoRoot "..\..\work\dotnet\dotnet.exe"
$dotnet = if (Test-Path -LiteralPath $portableDotnet) {
    (Resolve-Path -LiteralPath $portableDotnet).Path
} else {
    (Get-Command dotnet -ErrorAction Stop).Source
}

New-Item -ItemType Directory -Path $packageRoot -Force | Out-Null
foreach ($target in @($publishRoot, $zipPath)) {
    if (Test-Path -LiteralPath $target) {
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}

Push-Location $repoRoot
try {
    $restoreArguments = @(
        "restore",
        "src/AgentPet.App/AgentPet.App.csproj",
        "--configfile",
        "NuGet.Config",
        "--runtime",
        "win-x64",
        "--ignore-failed-sources"
    )
    if (Get-ChildItem -LiteralPath $offlineNuGet -Filter "*.nupkg" -ErrorAction SilentlyContinue) {
        $restoreArguments += @("--source", $offlineNuGet)
    }

    & $dotnet @restoreArguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet restore failed."
    }

    if (-not $SkipTests) {
        & $dotnet test "AgentPet.sln" --no-restore
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet test failed."
        }
    }

    & $dotnet publish "src/AgentPet.App/AgentPet.App.csproj" `
        --configuration Release `
        --runtime win-x64 `
        --self-contained true `
        --no-restore `
        --output $publishRoot `
        -p:Version=$Version `
        -p:IncludeCommunitySkins=true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=None `
        -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed."
    }
}
finally {
    Pop-Location
}

Copy-Item -LiteralPath (Join-Path $repoRoot "README.md"), `
    (Join-Path $repoRoot "LICENSE"), `
    (Join-Path $repoRoot "THIRD_PARTY.md") `
    -Destination $publishRoot
Set-Content -LiteralPath (Join-Path $publishRoot "启动 AgentPet.cmd") `
    -Encoding UTF8 `
    -Value @("@echo off`r`nstart `"`" `"%~dp0AgentPet.App.exe`"`r`n")

Compress-Archive -LiteralPath $publishRoot -DestinationPath $zipPath -CompressionLevel Optimal
Write-Output $zipPath
