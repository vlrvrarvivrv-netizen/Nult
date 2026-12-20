Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!define MUI_ICON "nult.ico"
Name "Nult"
OutFile "Nult-Inner.exe"
InstallDir "$LOCALAPPDATA\Programs\Nult"
RequestExecutionLevel user
SetCompress off
!define MUI_WELCOMEPAGE_TITLE "Установка Nult"
!define MUI_WELCOMEPAGE_TEXT "Локальный чат для Windows x64 с моделью Nult Core 4B и поддержкой Vision.$\r$\n$\r$\nЗакройте Nult перед обновлением. В компактной сборке для Vision и отсутствующего WebView2 нужен интернет."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "bin\Notice.txt"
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
File /x "nult.norm" /x "LICENSE-Qwen" "bin\*"
SetRegView 64
IfFileExists "$WINDIR\Sysnative\msvcp140_codecvt_ids.dll" 0 installvc
IfFileExists "$WINDIR\Sysnative\vcruntime140_1.dll" donevc
installvc:
InitPluginsDir
File /oname=$PLUGINSDIR\vc.exe payload\vc.exe
ExecWait '"$PLUGINSDIR\vc.exe" /install /passive /norestart' $0
IfErrors failed
StrCmp $0 0 donevc
StrCmp $0 3010 donevc
StrCmp $0 1638 donevc failed
donevc:
IfFileExists "$PROGRAMFILES32\Microsoft\EdgeWebView\Application\*.*" webdone
IfFileExists "$LOCALAPPDATA\Microsoft\EdgeWebView\Application\*.*" webdone
InitPluginsDir
!ifdef COMPACT
File /oname=$PLUGINSDIR\edge.exe payload\bootstrap.exe
!else
File /oname=$PLUGINSDIR\edge.exe payload\edge.exe
!endif
ExecWait '"$PLUGINSDIR\edge.exe" /silent /install' $0
IfErrors failed
StrCmp $0 0 webdone
failed:
MessageBox MB_OK "Ошибка установки компонентов Windows ($0)."
SetErrorLevel 1
Abort
webdone:
SetOutPath "$LOCALAPPDATA\NultData"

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
Delete "$INSTDIR\Uninstall.exe"
!include "remove.nsh"
RMDir "$INSTDIR"
SectionEnd
