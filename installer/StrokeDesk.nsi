; StrokeDesk per-user installer (NSIS 3). Replaces the PowerShell-based Setup/Setup-Fix wrappers.
; Build: makensis installer\StrokeDesk.nsi   (after build.cmd)
; Silent: StrokeDesk-<ver>-Setup.exe /S        Uninstall: uninstall.exe /S [/DELETESETTINGS]
Unicode true
Target amd64-unicode
ManifestDPIAware true
RequestExecutionLevel user
SetCompressor /SOLID lzma

!ifndef VERSION
  !define VERSION "1.9.3"
!endif
!ifndef PAYLOAD
  !define PAYLOAD "..\build\StrokeDesk"
!endif
!ifndef ICON
  !define ICON "..\assets\pointer.ico"
!endif
!ifndef OUTFILE
  !define OUTFILE "..\build\StrokeDesk-${VERSION}-Setup.exe"
!endif
!define MUTEX "Local\StrokeDesk.v1"
!define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\StrokeDesk"

Name "StrokeDesk ${VERSION}"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\StrokeDesk"
BrandingText "StrokeDesk ${VERSION}"
ShowInstDetails nevershow
ShowUninstDetails nevershow
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1042 "ProductName" "StrokeDesk"
VIAddVersionKey /LANG=1042 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1042 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1042 "FileDescription" "StrokeDesk 설치"
VIAddVersionKey /LANG=1042 "CompanyName" "StrokeDesk"
VIAddVersionKey /LANG=1042 "LegalCopyright" "StrokeDesk"

!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh

Var OldRun
Var RunningDir
Var SourceXml
Var HadExe
Var CopiedXml
Var Prepared
Var KeepSettings

!define MUI_ICON "${ICON}"
!define MUI_UNICON "${ICON}"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "StrokeDesk ${VERSION} 설치"
!define MUI_WELCOMEPAGE_TEXT "마우스 제스처 프로그램 StrokeDesk를 설치하거나 업데이트합니다.$\r$\n$\r$\n설치 위치: $INSTDIR$\r$\n관리자 권한 없이 현재 사용자에게만 설치됩니다.$\r$\n$\r$\n기존 설치의 제스처 설정과 자동 시작 상태는 그대로 유지합니다.$\r$\n설치가 끝나면 다운로드한 설치 파일은 삭제해도 됩니다."
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE Prepare
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "설치 완료"
!define MUI_FINISHPAGE_TEXT "StrokeDesk ${VERSION} 설치가 완료되었습니다.$\r$\n$\r$\n시작 메뉴의 StrokeDesk로 실행할 수 있고, 실행 중에는 작업 표시줄 트레이 아이콘에서 설정과 종료를 할 수 있습니다."
!define MUI_FINISHPAGE_RUN "$INSTDIR\StrokeDesk.exe"
!define MUI_FINISHPAGE_RUN_TEXT "StrokeDesk 지금 실행"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Korean"

; ---------- shared helpers ----------
!macro IsRunning RESULT
  System::Call 'kernel32::OpenMutexW(i 0x00100000, i 0, w "${MUTEX}") p .s'
  Pop ${RESULT}
  ${If} ${RESULT} == 0
    StrCpy ${RESULT} 0
  ${Else}
    System::Call 'kernel32::CloseHandle(p ${RESULT})'
    StrCpy ${RESULT} 1
  ${EndIf}
!macroend

!macro Cancelled
  SetErrorLevel 2
  Quit
!macroend

; Folder of a running StrokeDesk.exe (portable copy), or "" -> $R9
Function FindRunningDir
  Push $R0
  Push $R1
  Push $R2
  Push $R3
  Push $R4
  Push $R5
  Push $R6
  Push $R7
  Push $R8
  StrCpy $R9 ""
  System::Alloc 16384
  Pop $R0
  System::Call 'kernel32::K32EnumProcesses(p R0, i 16384, *i .R1) i .R2'
  ${If} $R2 != 0
    IntOp $R1 $R1 / 4
    StrCpy $R3 0
    ${DoWhile} $R3 < $R1
      IntOp $R4 $R3 * 4
      IntPtrOp $R4 $R0 + $R4
      System::Call '*$R4(i .R5)'
      System::Call 'kernel32::OpenProcess(i 0x1000, i 0, i R5) p .R6'
      ${If} $R6 != 0
        System::Call 'kernel32::QueryFullProcessImageNameW(p R6, i 0, w .R7, *i ${NSIS_MAX_STRLEN}) i .R8'
        System::Call 'kernel32::CloseHandle(p R6)'
        ${If} $R8 != 0
          ${GetFileName} $R7 $R8
          ${If} $R8 == "StrokeDesk.exe"
            ${GetParent} $R7 $R9
            ${Break}
          ${EndIf}
        ${EndIf}
      ${EndIf}
      IntOp $R3 $R3 + 1
    ${Loop}
  ${EndIf}
  System::Free $R0
  Pop $R8
  Pop $R7
  Pop $R6
  Pop $R5
  Pop $R4
  Pop $R3
  Pop $R2
  Pop $R1
  Pop $R0
FunctionEnd

; Validates a settings file with the program's own parser. In: path on stack. Out: "0" valid, other = invalid/unreadable.
Function CheckSettings
  Exch $0
  !ifdef TESTCHECK
    ; Test builds (Wine has no .NET): accept files that contain a <Settings> root marker.
    nsExec::Exec '"$SYSDIR\findstr.exe" /m /c:"<Settings" "$0"'
  !else
    nsExec::Exec '"$PLUGINSDIR\check.exe" --check-settings "$0"'
  !endif
  Pop $0
  Exch $0
FunctionEnd

; Removes quotes and arguments from a Run value and returns the folder -> $R9
Function RunValueDir
  Exch $0
  Push $1
  Push $2
  StrCpy $R9 ""
  StrCpy $1 $0 1
  ${If} $1 == '"'
    StrCpy $0 $0 "" 1
    StrCpy $2 0
    ${Do}
      StrCpy $1 $0 1 $2
      ${If} $1 == '"'
      ${OrIf} $1 == ""
        ${Break}
      ${EndIf}
      IntOp $2 $2 + 1
    ${Loop}
    StrCpy $0 $0 $2
  ${EndIf}
  ${If} $0 != ""
    ${GetParent} $0 $R9
  ${EndIf}
  Pop $2
  Pop $1
  Pop $0
FunctionEnd

; ---------- install ----------
Function Prepare
  ${If} $Prepared == 1
    Return
  ${EndIf}
  InitPluginsDir
  !ifndef TESTCHECK
    SetOutPath "$PLUGINSDIR"
    File "/oname=$PLUGINSDIR\check.exe" "${PAYLOAD}\StrokeDesk.exe"
  !endif
  ReadRegStr $OldRun HKCU "${RUNKEY}" "StrokeDesk"
  Call FindRunningDir
  StrCpy $RunningDir $R9
  ${Do}
    !insertmacro IsRunning $0
    ${If} $0 == 0
      ${Break}
    ${EndIf}
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "실행 중인 StrokeDesk를 종료해야 합니다.$\r$\n작업 표시줄 오른쪽 트레이 아이콘을 오른쪽 클릭해 '종료'를 누른 뒤 [다시 시도]를 누르세요." /SD IDCANCEL IDRETRY retry_close
    !insertmacro Cancelled
    retry_close:
  ${Loop}

  StrCpy $SourceXml ""
  ${If} ${FileExists} "$INSTDIR\settings.xml"
    Push "$INSTDIR\settings.xml"
    Call CheckSettings
    Pop $0
    ${If} $0 != 0
      MessageBox MB_OKCANCEL|MB_ICONEXCLAMATION "설치된 설정 파일(settings.xml)을 읽을 수 없습니다.$\r$\n파일은 그대로 두고, StrokeDesk 첫 실행 때 백업한 뒤 기본 설정으로 시작합니다.$\r$\n$\r$\n계속 설치할까요?" /SD IDOK IDOK keep_broken
      !insertmacro Cancelled
      keep_broken:
    ${EndIf}
  ${Else}
    ; Previous portable settings: running copy, autostart copy, then next to this installer.
    StrCpy $1 ""
    ${If} $RunningDir != ""
    ${AndIf} ${FileExists} "$RunningDir\settings.xml"
      StrCpy $1 "$RunningDir\settings.xml"
    ${EndIf}
    ${If} $1 == ""
    ${AndIf} $OldRun != ""
      Push $OldRun
      Call RunValueDir
      ${If} $R9 != ""
      ${AndIf} ${FileExists} "$R9\settings.xml"
        StrCpy $1 "$R9\settings.xml"
      ${EndIf}
    ${EndIf}
    ${If} $1 == ""
    ${AndIf} ${FileExists} "$EXEDIR\settings.xml"
      StrCpy $1 "$EXEDIR\settings.xml"
    ${EndIf}
    ${If} $1 == ""
    ${AndIf} ${FileExists} "$EXEDIR\StrokeDesk\settings.xml"
      StrCpy $1 "$EXEDIR\StrokeDesk\settings.xml"
    ${EndIf}
    ${If} $1 != ""
      MessageBox MB_YESNOCANCEL|MB_ICONQUESTION "이전 설정을 발견했습니다.$\r$\n$1$\r$\n$\r$\n이 설정을 가져오시겠습니까? (아니요: 기본 설정)" /SD IDYES IDYES found IDNO default
      !insertmacro Cancelled
      found:
      StrCpy $SourceXml $1
      default:
    ${Else}
      MessageBox MB_YESNOCANCEL|MB_ICONQUESTION "기존 포터블 설정 파일을 가져오시겠습니까?$\r$\n예: settings.xml 선택 / 아니요: 기본 설정으로 설치" /SD IDNO IDYES pick IDNO nopick
      !insertmacro Cancelled
      pick:
      nsDialogs::SelectFileDialog open "" "StrokeDesk 설정 (settings.xml)|settings.xml|XML 파일 (*.xml)|*.xml"
      Pop $0
      ${If} $0 == ""
        !insertmacro Cancelled
      ${EndIf}
      StrCpy $SourceXml $0
      nopick:
    ${EndIf}
    ${If} $SourceXml != ""
      Push $SourceXml
      Call CheckSettings
      Pop $0
      ${If} $0 != 0
        MessageBox MB_YESNO|MB_ICONEXCLAMATION "선택한 설정 파일이 올바르지 않거나 읽을 수 없습니다.$\r$\n$SourceXml$\r$\n$\r$\n원본 파일은 변경하지 않았습니다. 기본 설정으로 계속 설치할까요? (아니요: 설치 취소)" /SD IDNO IDYES use_default
        !insertmacro Cancelled
        use_default:
        StrCpy $SourceXml ""
      ${EndIf}
    ${EndIf}
  ${EndIf}
  StrCpy $Prepared 1
FunctionEnd

Section "StrokeDesk"
  SetShellVarContext current
  Call Prepare
  StrCpy $HadExe 0
  StrCpy $CopiedXml 0
  SetOutPath "$INSTDIR"
  SetOverwrite on
  AllowSkipFiles off
  ${If} ${FileExists} "$INSTDIR\StrokeDesk.exe"
    CopyFiles /SILENT "$INSTDIR\StrokeDesk.exe" "$PLUGINSDIR\previous.exe"
    StrCpy $HadExe 1
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\settings.xml"
    CopyFiles /SILENT "$INSTDIR\settings.xml" "$INSTDIR\settings.backup.xml"
  ${EndIf}
  File "${PAYLOAD}\StrokeDesk.exe"
  ${IfNot} ${FileExists} "$INSTDIR\settings.xml"
    StrCpy $CopiedXml 1
    ${If} $SourceXml != ""
      CopyFiles /SILENT "$SourceXml" "$INSTDIR\settings.xml"
    ${Else}
      File "${PAYLOAD}\settings.xml"
    ${EndIf}
    ${IfNot} ${FileExists} "$INSTDIR\settings.xml"
      MessageBox MB_OK|MB_ICONSTOP "설정 파일을 복사하지 못했습니다. 설치 변경 사항을 되돌립니다." /SD IDOK
      Abort
    ${EndIf}
  ${EndIf}
  ${If} $OldRun != ""
    WriteRegStr HKCU "${RUNKEY}" "StrokeDesk" '"$INSTDIR\StrokeDesk.exe"'
  ${EndIf}
  WriteUninstaller "$INSTDIR\uninstall.exe"
  CreateShortcut "$SMPROGRAMS\StrokeDesk.lnk" "$INSTDIR\StrokeDesk.exe" "" "$INSTDIR\StrokeDesk.exe" 0
  DeleteRegKey HKCU "${UNINSTKEY}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "StrokeDesk"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "StrokeDesk"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\StrokeDesk.exe"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize" "$0"
SectionEnd

; Restores the previous program, removes a newly copied settings file and the autostart change.
Function .onInstFailed
  ${If} $HadExe == 1
  ${AndIf} ${FileExists} "$PLUGINSDIR\previous.exe"
    CopyFiles /SILENT "$PLUGINSDIR\previous.exe" "$INSTDIR\StrokeDesk.exe"
  ${ElseIf} $HadExe == 0
    Delete "$INSTDIR\StrokeDesk.exe"
  ${EndIf}
  ${If} $CopiedXml == 1
    Delete "$INSTDIR\settings.xml"
  ${EndIf}
  ${If} $OldRun != ""
    WriteRegStr HKCU "${RUNKEY}" "StrokeDesk" "$OldRun"
  ${EndIf}
FunctionEnd

; ---------- uninstall ----------
Function un.onInit
  SetShellVarContext current
  StrCpy $KeepSettings 1
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/DELETESETTINGS" $R1
  ${IfNot} ${Errors}
    StrCpy $KeepSettings 0
  ${Else}
    MessageBox MB_YESNOCANCEL|MB_ICONQUESTION "StrokeDesk를 제거합니다.$\r$\n기존 제스처 설정을 보존하시겠습니까? (아니요: 설정도 삭제)" /SD IDYES IDYES keep IDNO remove
    !insertmacro Cancelled
    remove:
    StrCpy $KeepSettings 0
    keep:
  ${EndIf}
  ${Do}
    !insertmacro IsRunning $0
    ${If} $0 == 0
      ${Break}
    ${EndIf}
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "트레이에서 StrokeDesk를 종료한 뒤 다시 시도하세요." /SD IDCANCEL IDRETRY un_retry
    !insertmacro Cancelled
    un_retry:
  ${Loop}
FunctionEnd

Section "Uninstall"
  SetShellVarContext current
  Delete "$INSTDIR\StrokeDesk.exe"
  ${If} $KeepSettings == 0
    Delete "$INSTDIR\settings.xml"
    Delete "$INSTDIR\settings.backup.xml"
    Delete "$INSTDIR\settings.xml.tmp"
    Delete "$INSTDIR\settings.broken-*.xml"
  ${EndIf}
  ReadRegStr $0 HKCU "${RUNKEY}" "StrokeDesk"
  ${If} $0 == '"$INSTDIR\StrokeDesk.exe"'
  ${OrIf} $0 == "$INSTDIR\StrokeDesk.exe"
    DeleteRegValue HKCU "${RUNKEY}" "StrokeDesk"
  ${EndIf}
  Delete "$SMPROGRAMS\StrokeDesk.lnk"
  DeleteRegKey HKCU "${UNINSTKEY}"
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
