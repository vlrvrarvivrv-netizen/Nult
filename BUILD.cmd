@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0build.ps1"
if errorlevel 1 (echo Build failed) else (echo Nult-Core-2.0-Setup.exe)
pause
