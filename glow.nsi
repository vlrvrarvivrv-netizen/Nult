Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!define MUI_ICON "nult.ico"
Name "Nult"
OutFile "Nult-Glow-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\Nult"
RequestExecutionLevel user
SetCompressor zlib
!define MUI_WELCOMEPAGE_TITLE "Установка Nult"
!define MUI_WELCOMEPAGE_TEXT "Локальный чат для Windows x64 с моделью Qwen2.5-Coder 3B Abliterated. Для личных исследований.$\r$\n$\r$\nЗакройте Nult перед обновлением. Если модели ещё нет, Nult скачает её (1,93 ГБ). Для первого запуска оставьте 4,2 ГБ свободного места. При отсутствии WebView2 мастер загрузит его с сайта Microsoft. При необходимости откроется установщик Microsoft Visual C++."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "bin/LICENSE-Qwen"
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\Nult.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"
Section
${IfNot} ${RunningX64}
MessageBox MB_OK "Требуется Windows x64."
Abort
${EndIf}
SetOutPath "$INSTDIR"
File "bin/*"
SetRegView 64
IfFileExists "$WINDIR\Sysnative\msvcp140_codecvt_ids.dll" 0 installvc
IfFileExists "$WINDIR\Sysnative\vcruntime140_1.dll" donevc
installvc:
InitPluginsDir
File /oname=$PLUGINSDIR\vc.exe vc.exe
ExecWait '"$PLUGINSDIR\vc.exe" /install /passive /norestart' $0
donevc:
IfFileExists "$PROGRAMFILES32\Microsoft\EdgeWebView\Application\*.*" webdone
IfFileExists "$LOCALAPPDATA\Microsoft\EdgeWebView\Application\*.*" webdone
InitPluginsDir
File /oname=$PLUGINSDIR\edge.exe edge.exe
ExecWait '"$PLUGINSDIR\edge.exe" /silent /install' $0
webdone:
SetOutPath "$LOCALAPPDATA\NultData"
!ifdef OFFLINE
SetCompress off
File /oname=coder.tmp "model"
Delete "$OUTDIR\coder.gguf"
Rename "$OUTDIR\coder.tmp" "$OUTDIR\coder.gguf"
!endif
SetOutPath "$INSTDIR"
CreateShortcut "$DESKTOP\Nult.lnk" "$INSTDIR\Nult.exe"
CreateShortcut "$SMPROGRAMS\Nult.lnk" "$INSTDIR\Nult.exe"
WriteUninstaller "$INSTDIR\Uninstall.exe"
WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Nult" "DisplayName" "Nult"
WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Nult" "UninstallString" '"$INSTDIR\Uninstall.exe"'
SectionEnd
Section "Uninstall"
SetRegView 64
DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Nult"
Delete "$DESKTOP\Nult.lnk"
Delete "$SMPROGRAMS\Nult.lnk"
Delete "$LOCALAPPDATA\NultData\coder.gguf"
Delete "$LOCALAPPDATA\NultData\coder.gguf.part"
Delete "$INSTDIR\Uninstall.exe"
!include "remove.nsh"
RMDir "$INSTDIR"
SectionEnd
