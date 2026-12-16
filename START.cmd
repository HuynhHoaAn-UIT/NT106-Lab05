@echo off
cd /d "%~dp0"
if exist "Windows\Lab05.exe" (
    start "" "Windows\Lab05.exe"
    exit /b
)
dotnet run --project Lab05.csproj
if errorlevel 1 pause
