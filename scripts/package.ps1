param(
    [string]$Version = "0.1.0-alpha.1",
    [switch]$SkipTests,
    [switch]$IncludeCommunitySkins
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repoRoot "artifacts"
$packageRoot = Join-Path $artifactsRoot "package"
$publishRoot = Join-Path $packageRoot "SessionPaws-$Version-win-x64"
$zipPath = Join-Path $packageRoot "SessionPaws-$Version-win-x64.zip"
$stagingRoot = Join-Path $artifactsRoot (
    "package-staging-" + [guid]::NewGuid().ToString("N"))
$stagingPublishRoot = Join-Path $stagingRoot "SessionPaws-$Version-win-x64"
$stagingZipPath = Join-Path $stagingRoot "package.zip"
$offlineNuGet = Join-Path $artifactsRoot "offline-nuget"

trap {
    if (Test-Path -LiteralPath $stagingRoot) {
        Remove-Item -LiteralPath $stagingRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
    throw
}

$portableWorkRoot = [System.IO.Path]::GetFullPath(
    (Join-Path $repoRoot "..\..\work"))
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
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = "false"

$portableDotnet = Join-Path $portableWorkRoot "dotnet\dotnet.exe"
$dotnet = if (Test-Path -LiteralPath $portableDotnet) {
    (Resolve-Path -LiteralPath $portableDotnet).Path
}
else {
    (Get-Command dotnet -ErrorAction Stop).Source
}

New-Item -ItemType Directory -Path $env:APPDATA, $offlineNuGet, $stagingRoot -Force |
    Out-Null

Push-Location $repoRoot
try {
    $restoreArguments = @(
        "restore",
        "src/SessionPaws.App/SessionPaws.App.csproj",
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
        & $dotnet test "SessionPaws.sln" --no-restore
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet test failed."
        }
    }

    $includeCommunitySkinsValue =
        $IncludeCommunitySkins.IsPresent.ToString().ToLowerInvariant()
    & $dotnet publish "src/SessionPaws.App/SessionPaws.App.csproj" `
        --configuration Release `
        --runtime win-x64 `
        --self-contained true `
        --no-restore `
        --output $stagingPublishRoot `
        -p:Version=$Version `
        -p:IncludeCommunitySkins=$includeCommunitySkinsValue `
        -p:PublishSingleFile=true `
        -p:PublishTrimmed=false `
        -p:EnableCompressionInSingleFile=true `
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

$publishedExecutable = Join-Path $stagingPublishRoot "SessionPaws.App.exe"
if (-not (Test-Path -LiteralPath $publishedExecutable -PathType Leaf)) {
    throw "The self-contained publish did not produce SessionPaws.App.exe."
}

Copy-Item -LiteralPath (Join-Path $repoRoot "README.md"), `
    (Join-Path $repoRoot "LICENSE"), `
    (Join-Path $repoRoot "THIRD_PARTY.md") `
    -Destination $stagingPublishRoot
Set-Content -LiteralPath (Join-Path $stagingPublishRoot "启动 SessionPaws.cmd") `
    -Encoding utf8 `
    -Value @("@echo off`r`nstart `"`" `"%~dp0SessionPaws.App.exe`"`r`n")

Compress-Archive -LiteralPath $stagingPublishRoot `
    -DestinationPath $stagingZipPath `
    -CompressionLevel Optimal

New-Item -ItemType Directory -Path $packageRoot -Force | Out-Null
foreach ($target in @($publishRoot, $zipPath)) {
    if (Test-Path -LiteralPath $target) {
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}

Move-Item -LiteralPath $stagingPublishRoot -Destination $publishRoot
Move-Item -LiteralPath $stagingZipPath -Destination $zipPath
Remove-Item -LiteralPath $stagingRoot -Recurse -Force

Write-Output $zipPath
