@echo off
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File Source\Scripts\Night.ps1 -Build -GameDir "%CD%\Game"
if errorlevel 1 exit /b 1
powershell -NoProfile -ExecutionPolicy Bypass -File Source\Launcher\Build.ps1 -GameDir "%CD%\Game"
if errorlevel 1 exit /b 1
echo Ready: "%CD%\Game\REVORA.exe" and "%CD%\REVORA-Launcher.exe"
