@echo off
setlocal

set "ROOT=%~dp0"
set "APP=%ROOT%src\SessionPaws.App\bin\Debug\net8.0-windows\SessionPaws.App.exe"
set "DOTNET=%ROOT%..\..\work\dotnet\dotnet.exe"

if exist "%APP%" goto launch
if exist "%DOTNET%" goto build

set "DOTNET=dotnet"
where dotnet >nul 2>nul
if errorlevel 1 (
    echo SessionPaws is not built and dotnet was not found.
    echo Install the .NET 8 SDK, then run:
    echo   dotnet build "%ROOT%SessionPaws.sln"
    pause
    exit /b 1
)

:build
"%DOTNET%" build "%ROOT%SessionPaws.sln"
if errorlevel 1 (
    echo SessionPaws build failed.
    pause
    exit /b 1
)

:launch
start "" "%APP%"
endlocal
