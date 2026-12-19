@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0build.ps1"
if errorlevel 1 (echo Build failed. If Windows blocked the script, review build.ps1 and unblock it in Properties.) else (echo Nult-Core-2.0-Offline.exe)
pause