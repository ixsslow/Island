@echo off
set "APP=%LOCALAPPDATA%\Programs\DynamicIsland"
taskkill /im DynamicIsland.exe /f >nul 2>nul
timeout /t 1 >nul
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Dynamic Island.lnk" 2>nul
reg delete HKCU\Software\Microsoft\Windows\CurrentVersion\Run /v DynamicIsland /f >nul 2>nul
reg delete HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\DynamicIsland /f >nul 2>nul
cd /d "%TEMP%"
(goto) 2>nul & rmdir /s /q "%APP%"
