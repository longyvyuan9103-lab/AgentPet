@echo off
setlocal

set "ROOT=%~dp0"
set "APP=%ROOT%src\AgentPet.App\bin\Debug\net8.0-windows\AgentPet.App.exe"

if not exist "%APP%" (
    where dotnet >nul 2>nul
    if errorlevel 1 (
        echo AgentPet is not built and dotnet was not found.
        echo Install the .NET 8 SDK, then run:
        echo   dotnet build "%ROOT%AgentPet.sln"
        pause
        exit /b 1
    )

    dotnet build "%ROOT%AgentPet.sln"
    if errorlevel 1 (
        echo AgentPet build failed.
        pause
        exit /b 1
    )
)

start "" "%APP%"
endlocal
