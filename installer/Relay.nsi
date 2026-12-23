Unicode true
RequestExecutionLevel user
ManifestDPIAware true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"

!define PAYLOAD "..\artifacts\refine\payload"
!define WEBVIEW "Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"
!ifdef VERIFY
  !define APP "Relay verification ${VERIFY}"
  !define FOLDER "RelayVerification-${VERIFY}"
  OutFile "..\artifacts\refine\SetupTest.exe"
  SetCompressor zlib
!else
  !define APP "Relay"
  !define FOLDER "RelayLibrary"
  OutFile "..\dist\Relay-${VERSION}-Setup.exe"
  SetCompressor /SOLID lzma
!endif
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${FOLDER}"
Name "${APP}"
InstallDir "$LOCALAPPDATA\Programs\${FOLDER}"
BrandingText "Relay  ${VERSION}   /   Windows x64"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "FileDescription" "Relay game library setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductName" "Relay"
VIAddVersionKey "LegalCopyright" "Relay contributors"
!define MUI_ICON "..\ui\relay.ico"
!define MUI_UNICON "..\ui\relay.ico"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_SMALLDESC
!define MUI_PAGE_HEADER_TEXT "Set up your game library"
!define MUI_PAGE_HEADER_SUBTEXT "Install for this Windows account. Your games and preferences stay in place."
!define MUI_COMPONENTSPAGE_TEXT_TOP "Relay includes the .NET runtime. Setup installs Microsoft WebView2 online if it is missing. Close Relay and any Relay ROM session before continuing."
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "Open Relay"
!define MUI_FINISHPAGE_RUN_FUNCTION OpenRelay
!define MUI_FINISHPAGE_TEXT "Relay is ready. It will look for installed launchers and games when it opens. You can add local games and ROMs at any time."
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "Uninstall Relay for this account? Your games, saves, catalog and settings are kept. Remove the optional Relay ROMs shortcut separately in Steam."
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro closeCheck
  !ifndef VERIFY
    System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "Local\RelayLibrary.Desktop")p.r1'
    ${If} $1 P<> 0
      System::Call 'kernel32::CloseHandle(p r1)'
      MessageBox MB_OK|MB_ICONEXCLAMATION "Close Relay before continuing." /SD IDOK
      SetErrorLevel 2
      Abort
    ${EndIf}
  !endif
!macroend
!macro CheckUnlocked FILE
    ${If} ${FileExists} "$INSTDIR\${FILE}"
      System::Call 'kernel32::CreateFileW(w "$INSTDIR\${FILE}",i 0x40000000,i 0,p 0,i 3,i 0,p 0)p.r1'
      ${If} $1 P= -1
        MessageBox MB_OK|MB_ICONEXCLAMATION "Close Relay and any Relay ROM game before continuing." /SD IDOK
        SetErrorLevel 2
        Abort
      ${EndIf}
      System::Call 'kernel32::CloseHandle(p r1)'
    ${EndIf}
!macroend
Function .onInit
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "Relay needs 64-bit Windows 10 version 2004 or newer." /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegStr $0 HKLM "SOFTWARE\Microsoft\Windows NT\CurrentVersion" "CurrentBuildNumber"
  ${If} $0 < 19041
    MessageBox MB_OK|MB_ICONSTOP "Windows 10 version 2004 or newer is required." /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\${FOLDER}"
FunctionEnd

Function OpenRelay
  SetOutPath "$INSTDIR"
  Exec '"$INSTDIR\Relay.exe" --welcome'
FunctionEnd
Function CheckWebView
  SetRegView 32
  ReadRegStr $0 HKLM "${WEBVIEW}" "pv"
  ${If} $0 == ""
  ${OrIf} $0 == "0.0.0.0"
    ReadRegStr $0 HKCU "${WEBVIEW}" "pv"
  ${EndIf}
  SetRegView 64
FunctionEnd

Section "Relay and Start menu shortcut" SecApp
  SectionIn RO
  !insertmacro closeCheck
  !insertmacro CheckUnlocked "Relay.exe"
  !insertmacro CheckUnlocked "Relay ROMs.exe"
  Call CheckWebView
  ${If} $0 == ""
  ${OrIf} $0 == "0.0.0.0"
    InitPluginsDir
    DetailPrint "Installing Microsoft Edge WebView2 Runtime…"
    File "/oname=$PLUGINSDIR\WebView2Setup.exe" "..\artifacts\refine\toolchain\MicrosoftEdgeWebview2Setup.exe"
    ExecWait '"$PLUGINSDIR\WebView2Setup.exe" /silent /install' $1
    Call CheckWebView
    ${If} $0 == ""
    ${OrIf} $0 == "0.0.0.0"
      MessageBox MB_OK|MB_ICONSTOP "WebView2 could not be installed. Check your internet connection or install Microsoft's WebView2 Evergreen Runtime and try again." /SD IDOK
      SetErrorLevel 3
      Abort
    ${EndIf}
  ${EndIf}
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "${PAYLOAD}\Relay.exe"
  File "${PAYLOAD}\Relay ROMs.exe"
  File "${PAYLOAD}\README.md"
  File "..\THIRD-PARTY.txt"
  SetOutPath "$INSTDIR\Licenses"
  File "${PAYLOAD}\Licenses\*.*"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\${APP}.lnk" "$INSTDIR\Relay.exe"
  WriteRegStr HKCU "${UNKEY}" "DisplayName" "${APP} Game Library"
  WriteRegStr HKCU "${UNKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNKEY}" "DisplayIcon" "$INSTDIR\Relay.exe"
  WriteRegStr HKCU "${UNKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNKEY}" "NoRepair" 1
SectionEnd
Section "Desktop shortcut" SecDesktop
  IfFileExists "$DESKTOP\${APP}.lnk" +3
    CreateShortcut "$DESKTOP\${APP}.lnk" "$INSTDIR\Relay.exe"
    WriteRegDWORD HKCU "${UNKEY}" "Desktop" 1
SectionEnd
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
 !insertmacro MUI_DESCRIPTION_TEXT ${SecApp} "Install Relay with its optional Steam ROM helper in your local Programs folder."
 !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Add a shortcut on your desktop. Existing shortcuts stay in place."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  SetRegView 64
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\${FOLDER}"
  !insertmacro closeCheck
  !insertmacro CheckUnlocked "Relay.exe"
  !insertmacro CheckUnlocked "Relay ROMs.exe"
  ReadRegDWORD $0 HKCU "${UNKEY}" "Desktop"
  ${If} $0 == 1
    Delete "$DESKTOP\${APP}.lnk"
  ${EndIf}
  Delete "$SMPROGRAMS\${APP}.lnk"
  Delete "$INSTDIR\Relay.exe"
  Delete "$INSTDIR\Relay ROMs.exe"
  Delete "$INSTDIR\README.md"
  Delete "$INSTDIR\THIRD-PARTY.txt"
  !include "..\artifacts\refine\licenses.nsh"
  RMDir "$INSTDIR\Licenses"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNKEY}"
SectionEnd
