@echo off
setlocal
cd /d "%~dp0"
set "app=%LOCALAPPDATA%\Programs\Nult"
if not exist "%app%\llama-server.exe" goto missing
if not exist "%app%\Microsoft.Web.WebView2.Core.dll" goto missing
if not exist preview mkdir preview
copy /y "%app%\*.dll" preview\ >nul || goto fail
copy /y "%app%\llama-server.exe" preview\ >nul || goto fail
copy /y bin\ui.html preview\ >nul || goto fail
copy /y bin\profiles.json preview\ >nul || goto fail
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:nult.ico /out:preview\Nult.exe /r:preview\Microsoft.Web.WebView2.Core.dll /r:preview\Microsoft.Web.WebView2.WinForms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.VisualBasic.dll Nult.cs Chat.cs ChatStorage.cs Settings.cs Engine.cs Downloader.cs
if errorlevel 1 goto fail
start "" "%CD%\preview\Nult.exe"
exit /b 0
:missing
echo Install Nult Core 2.0 first or use BUILD.cmd.
:fail
pause
exit /b 1
