; AppleCat, an accessible IRC client for Windows
; Copyright (C) 2026 Jeremiah Ticket
; SPDX-License-Identifier: GPL-3.0-or-later
;
; The installer. It installs for the current user only, without administrator
; rights. scripts/pack.sh builds it, and passes:
;   /DVERSION=0.1.0       the version
;   /DNUMBER=0.1.0.0      the same as four numbers, which are what is compared
;   /DSOURCE=<folder>     the published program, with files.lst in it
;   /DOUTFILE=<file>      the installer to write
;   /DAPP=<name>          only for trying it out beside the real one
;
; AppleCat runs it to update itself, with these:
;   /UPDATE               asks nothing, waits for AppleCat to end, and starts it again
;   /PORTABLE             only replaces the program's files, for a portable copy
;   /NOSTART              doesn't start it again
;   /D=<folder>           where it is; the last one, and without quotes
;
; A newer installer updates an older AppleCat in its folder, and asks nothing
; that was chosen before. Settings, history and passwords are in
; %APPDATA%\AppleCat. An update never touches them, and the uninstaller only when it is
; told to, on its page or with /DELETEDATA.
; Links, packages and starting with Windows are done by AppleCat itself, which also has
; both in its settings.

Unicode true
ManifestDPIAware true
SetCompressor /SOLID lzma
; .NET is large and repeats itself far apart.
SetCompressorDictSize 64

!ifndef APP
  !define APP "AppleCat"
!endif
!define EXE "AppleCat.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP}"

Name "${APP}"
OutFile "${OUTFILE}"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\${APP}"
InstallDirRegKey HKCU "${UNINST_KEY}" "InstallLocation"
BrandingText "${APP} ${VERSION}"

VIProductVersion "${NUMBER}"
VIAddVersionKey "ProductName" "${APP}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${NUMBER}"
VIAddVersionKey "FileDescription" "${APP} Setup"
VIAddVersionKey "LegalCopyright" "Copyright (C) 2026 Jeremiah Ticket"

!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!include WordFunc.nsh

; The version that is there already, or empty; and as four numbers.
Var Installed
Var InstalledNumber
; 1 when AppleCat updates itself, when it is a portable copy, and when it stays closed.
Var Updating
Var Portable
Var NoStart
Var WelcomeTitle
Var WelcomeText

!define MUI_ICON "..\src\AppleCat\AppleCat.ico"
!define MUI_UNICON "..\src\AppleCat\AppleCat.ico"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_NODESC
!define MUI_WELCOMEPAGE_TITLE "$WelcomeTitle"
!define MUI_WELCOMEPAGE_TEXT "$WelcomeText"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Start ${APP}"
!define MUI_UNCONFIRMPAGE_TEXT_TOP "This removes ${APP} from this computer. The next page asks whether to delete your settings, history and passwords too."
!define MUI_UNCOMPONENTSPAGE_TEXT_TOP "Choose what to remove. Text logs, exports and backups are never deleted."

!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipWhenItself
!insertmacro MUI_PAGE_WELCOME
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipWhenUpdating
!insertmacro MUI_PAGE_DIRECTORY
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipWhenUpdating
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipWhenItself
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_COMPONENTS
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro BOTH un
; Sets $0 to 1 while AppleCat runs from the install folder, or else to 0. Its
; program can't be opened for writing then.
Function ${un}IsRunning
  StrCpy $0 0
  ${If} ${FileExists} "$INSTDIR\${EXE}"
    ClearErrors
    FileOpen $1 "$INSTDIR\${EXE}" a
    ${If} ${Errors}
      StrCpy $0 1
    ${Else}
      FileClose $1
    ${EndIf}
  ${EndIf}
FunctionEnd

; Closes AppleCat after asking. It leaves its networks and saves, as with Exit.
; A silent install gives up and doesn't ask.
Function ${un}CloseRunning
  Call ${un}IsRunning
  ${If} $0 == 0
    Return
  ${EndIf}
  MessageBox MB_OKCANCEL|MB_ICONQUESTION "${APP} is running. Setup has to close it to go on." /SD IDCANCEL IDOK close
  SetErrorLevel 2
  Abort
  close:
  DetailPrint "Closing ${APP}"
  ExecWait '"$INSTDIR\${EXE}" --quit'
  StrCpy $3 0
  ${Do}
    Call ${un}IsRunning
    ${If} $0 == 0
      Return
    ${EndIf}
    ${If} $3 >= 60
      ${Break}
    ${EndIf}
    Sleep 250
    IntOp $3 $3 + 1
  ${Loop}
  ; A window may be open in it that waits for an answer, or it uses a data
  ; folder of its own.
  ${Do}
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "${APP} is still running. Close it, then choose Retry." /SD IDCANCEL IDRETRY retry
    SetErrorLevel 2
    Abort
    retry:
    Call ${un}IsRunning
    ${If} $0 == 0
      Return
    ${EndIf}
  ${Loop}
FunctionEnd

; Deletes what an installer put there, from its list: files, then the folders
; when nothing else is in them. Nothing of anyone else's is ever deleted.
Function ${un}RemoveFiles
  ClearErrors
  FileOpen $1 "$INSTDIR\files.lst" r
  ${If} ${Errors}
    Return
  ${EndIf}
  ${Do}
    ClearErrors
    FileRead $1 $2
    ${If} ${Errors}
      ${Break}
    ${EndIf}
    ; The end of the line.
    ${Do}
      StrCpy $3 $2 1 -1
      ${If} $3 == "$\r"
      ${OrIf} $3 == "$\n"
        StrCpy $2 $2 -1
      ${Else}
        ${Break}
      ${EndIf}
    ${Loop}
    ${If} $2 != ""
      StrCpy $3 $2 1 -1
      ${If} $3 == "\"
        StrCpy $2 $2 -1
        RMDir "$INSTDIR\$2"
      ${Else}
        Delete "$INSTDIR\$2"
      ${EndIf}
    ${EndIf}
  ${Loop}
  FileClose $1
  Delete "$INSTDIR\files.lst"
FunctionEnd
!macroend
!insertmacro BOTH ""
!insertmacro BOTH "un."

Function SkipWhenItself
  ${If} $Updating == 1
    Abort
  ${EndIf}
FunctionEnd

Function SkipWhenUpdating
  ${If} $Installed != ""
  ${OrIf} $Updating == 1
    Abort
  ${EndIf}
FunctionEnd

Section "${APP} (required)" SecMain
  SectionIn RO
  ${If} $Updating == 1
    ; It is ending by itself, which takes a moment.
    DetailPrint "Waiting for ${APP} to close"
    StrCpy $3 0
    ${Do}
      Call IsRunning
      ${If} $0 == 0
      ${OrIf} $3 >= 120
        ${Break}
      ${EndIf}
      Sleep 250
      IntOp $3 $3 + 1
    ${Loop}
  ${EndIf}
  Call CloseRunning
  ; What an older version had and this one doesn't would stay behind.
  Call RemoveFiles
  SetOutPath "$INSTDIR"
  SetOverwrite try
  ClearErrors
  File /r "${SOURCE}\*.*"
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "Not every file could be written to $INSTDIR. ${APP} isn't installed completely. Run Setup again." /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  ${If} $Portable == 1
    Return
  ${EndIf}
  ; A Data folder would make this a portable copy. RMDir only takes an empty one.
  RMDir "$INSTDIR\Data"
  WriteUninstaller "$INSTDIR\uninstall.exe"

  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "${APP}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "VersionNumber" "${NUMBER}"
  WriteRegStr HKCU "${UNINST_KEY}" "Publisher" "Jeremiah Ticket"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\${EXE}"
  WriteRegStr HKCU "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKCU "${UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  SectionGetSize ${SecMain} $0
  WriteRegDWORD HKCU "${UNINST_KEY}" "EstimatedSize" $0
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1

  ; An update leaves all of this as it is, also when it was turned off or removed.
  ${If} $Installed == ""
    CreateShortcut "$SMPROGRAMS\${APP}.lnk" "$INSTDIR\${EXE}"
    ; Packages, and irc: and ircs: links. A program that was chosen for links in
    ; Windows' settings keeps them.
    ExecWait '"$INSTDIR\${EXE}" --open-packages' $0
    ExecWait '"$INSTDIR\${EXE}" --open-links' $1
    ${If} $0 != 0
    ${OrIf} $1 != 0
      DetailPrint "Links or packages couldn't be set up. The General page of ${APP}'s settings has them too."
    ${EndIf}
  ${EndIf}
SectionEnd

Section /o "Desktop shortcut" SecDesktop
  ${If} $Installed == ""
  ${AndIf} $Portable != 1
    CreateShortcut "$DESKTOP\${APP}.lnk" "$INSTDIR\${EXE}"
  ${EndIf}
SectionEnd

Section /o "Start ${APP} with Windows" SecStartup
  ${If} $Installed == ""
  ${AndIf} $Portable != 1
    ExecWait '"$INSTDIR\${EXE}" --start-with-windows' $0
    ${If} $0 != 0
      DetailPrint "Starting with Windows couldn't be set up. The General page of ${APP}'s settings has it too."
    ${EndIf}
  ${EndIf}
SectionEnd

Function .onInit
  SetShellVarContext current
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  ${IfNot} ${Errors}
    StrCpy $Updating 1
    SetAutoClose true
  ${EndIf}
  ClearErrors
  ${GetOptions} $R0 "/NOSTART" $R1
  ${IfNot} ${Errors}
    StrCpy $NoStart 1
  ${EndIf}
  ClearErrors
  ${GetOptions} $R0 "/PORTABLE" $R1
  ${IfNot} ${Errors}
    ; Only what is one already: the program with its Data beside it.
    StrCpy $Portable 1
    StrCpy $Updating 1
    SetAutoClose true
    ${IfNot} ${FileExists} "$INSTDIR\${EXE}"
    ${OrIfNot} ${FileExists} "$INSTDIR\Data\*.*"
      MessageBox MB_OK|MB_ICONSTOP "There is no portable ${APP} in $INSTDIR." /SD IDOK
      SetErrorLevel 2
      Abort
    ${EndIf}
    Return
  ${EndIf}

  ReadRegStr $Installed HKCU "${UNINST_KEY}" "DisplayVersion"
  ReadRegStr $InstalledNumber HKCU "${UNINST_KEY}" "VersionNumber"
  ${IfNot} ${FileExists} "$INSTDIR\${EXE}"
    StrCpy $Installed ""
  ${EndIf}

  ${If} $Installed == ""
    StrCpy $WelcomeTitle "Install ${APP} ${VERSION}"
    StrCpy $WelcomeText "${APP} is installed for you only, and needs no administrator rights."
    Return
  ${EndIf}

  ; 0: the same version, 1: the one installed is newer, 2: it is older.
  ${VersionCompare} "$InstalledNumber" "${NUMBER}" $0
  ${If} $0 == 1
    MessageBox MB_YESNO|MB_ICONEXCLAMATION|MB_DEFBUTTON2 "${APP} $Installed is installed, which is newer than ${VERSION}. The older version may not understand its settings and history. Replace it anyway?" /SD IDNO IDYES older
    SetErrorLevel 2
    Abort
    older:
    StrCpy $WelcomeTitle "Go back from ${APP} $Installed to ${VERSION}"
  ${ElseIf} $0 == 2
    StrCpy $WelcomeTitle "Update ${APP} from $Installed to ${VERSION}"
  ${Else}
    StrCpy $WelcomeTitle "Install ${APP} ${VERSION} again"
  ${EndIf}
  StrCpy $WelcomeText "${APP} is in $INSTDIR. Your settings, history and passwords are kept."
FunctionEnd

Function .onInstSuccess
  ${If} $Updating == 1
  ${AndIf} $NoStart != 1
    Exec '"$INSTDIR\${EXE}"'
  ${EndIf}
FunctionEnd

Function .onInstFailed
  ${If} $Updating == 1
    MessageBox MB_OK|MB_ICONSTOP "${APP} couldn't be updated. The page https://github.com/CatsAreCool710/applecat.windows/releases has the installer and the portable copy." /SD IDOK
  ${EndIf}
FunctionEnd

; Off unless it is chosen. AppleCat does this itself: it knows its own files by name
; and deletes nothing else. A build with another name, for trying Setup, must never
; get at the real AppleCat's data, so it doesn't have this.
!if "${APP}" == "AppleCat"
Section /o "un.Settings, history, passwords, scripts and plugins" UnData
  MessageBox MB_YESNO|MB_ICONEXCLAMATION|MB_DEFBUTTON2 "Delete your settings, history, passwords, scripts and plugins too? This can't be undone." /SD IDYES IDYES delete
  Return
  delete:
  Call un.CloseRunning
  ExecWait '"$INSTDIR\${EXE}" --delete-data' $0
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "Not everything in $APPDATA\AppleCat could be deleted." /SD IDOK
  ${EndIf}
SectionEnd
!endif

Function un.onInit
  SetShellVarContext current
!ifdef UnData
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/DELETEDATA" $R1
  ${IfNot} ${Errors}
    !insertmacro SelectSection ${UnData}
  ${EndIf}
!endif
FunctionEnd

Section "un.${APP}" UnMain
  SectionIn RO
  Call un.CloseRunning
  ExecWait '"$INSTDIR\${EXE}" --unregister'
  Call un.RemoveFiles
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"
  ; What Windows has may belong to a copy in another folder by now.
  ReadRegStr $1 HKCU "${UNINST_KEY}" "InstallLocation"
  ${If} $1 == "$INSTDIR"
    Delete "$SMPROGRAMS\${APP}.lnk"
    Delete "$DESKTOP\${APP}.lnk"
    DeleteRegKey HKCU "${UNINST_KEY}"
  ${EndIf}
SectionEnd
