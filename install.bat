@echo off
cd /d "%~dp0"
if not exist dist\DynamicIsland.exe (echo Run build.bat first & pause & exit /b 1)
set "APP=%LOCALAPPDATA%\Programs\DynamicIsland"
taskkill /im DynamicIsland.exe /f >nul 2>nul
timeout /t 1 >nul
mkdir "%APP%" 2>nul
copy /y dist\* "%APP%" >nul || (echo Copy failed & pause & exit /b 1)
copy /y uninstall.bat "%APP%" >nul
powershell -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Programs')+'\Dynamic Island.lnk');$s.TargetPath=$env:APP+'\DynamicIsland.exe';$s.Save()"
set "KEY=HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\DynamicIsland"
reg add %KEY% /v DisplayName /d "Dynamic Island" /f >nul
reg add %KEY% /v UninstallString /d "\"%APP%\uninstall.bat\"" /f >nul
start "" "%APP%\DynamicIsland.exe"
echo Installed
pause
