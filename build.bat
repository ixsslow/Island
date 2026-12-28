@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo Install .NET 10 SDK first & pause & exit /b 1)
dotnet publish DynamicIsland.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=true -o dist
if errorlevel 1 (echo BUILD FAILED - copy the errors above) else (echo DONE: dist\DynamicIsland.exe)
pause
