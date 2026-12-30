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
; It ends with 2 when it was canceled or there is nothing to update, 3 when files couldn't
; be written, and 4 when the folder has other files in it. The uninstaller ends with 3 when
; files couldn't be deleted.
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
Var InstalledAt
; 1 when AppleCat updates itself, when it is a portable copy, and when it stays closed.
Var Updating
Var Portable
Var NoStart
Var WelcomeTitle
Var WelcomeText
; What is done with each file of a list, the list, the file or folder, and whether all went well.
Var Job
Var ListFile
Var Entry
Var IsFolder
Var Went
; 1 when the version from before couldn't be put back, so that parts of both are there.
Var Broken
; 1 when another program still uses a file that was to be deleted, and the first of them.
Var Left
Var FirstLeft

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
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE CheckFolder
!insertmacro MUI_PAGE_DIRECTORY
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipComponents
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

; ---- The program's files, by the lists that scripts/pack.sh makes: files, then the
; folders, the deepest first. Nothing that isn't on a list is moved or deleted, and a
; folder only when it is empty.
;
; A new version is written to applecat-new first. Then what is there goes to applecat-old,
; and the new one takes its place. While applecat-old\begun is there, that isn't done, and
; Recover puts the old version back: at once when something fails, or when Setup runs again
; after the computer went off.

; Sets $0 to 1 when $Entry, from a list, is a name in the program's own folder, written in the
; only way that lists have it, or else to 0. Windows would find the same file by other ways to
; write it too. Portable.cs reads lists by the same rules.
Function ${un}IsSafe
  StrCpy $0 0
  ; The settings of a portable copy.
  StrCpy $4 "$Entry\" 5
  ${If} $4 == "Data\"
    Return
  ${EndIf}
  StrCpy $5 0
  ; The character before. No part of the name is empty, or ends with a dot or a space.
  StrCpy $6 "\"
  ${Do}
    StrCpy $4 $Entry 1 $5
    ${If} $4 == "\"
    ${OrIf} $4 == ""
      ${If} $6 == "\"
      ${OrIf} $6 == "."
      ${OrIf} $6 == " "
        Return
      ${EndIf}
    ${EndIf}
    ${If} $4 == ""
      ${Break}
    ${EndIf}
    ${If} $4 == ":"
    ${OrIf} $4 == "*"
    ${OrIf} $4 == "?"
    ${OrIf} $4 == "/"
    ${OrIf} $4 == "<"
    ${OrIf} $4 == ">"
    ${OrIf} $4 == "|"
    ${OrIf} $4 == '"'
      Return
    ${EndIf}
    StrCpy $6 $4
    IntOp $5 $5 + 1
  ${Loop}
  StrCpy $0 1
FunctionEnd

; Sets $0 to 1 when a folder on the way to $Entry is a link to somewhere else, or else to 0.
; Files that Windows keeps elsewhere, as OneDrive does, aren't links.
Function ${un}IsLinked
  StrCpy $9 "$INSTDIR"
  ${If} $Job == "clean new"
    StrCpy $9 "$INSTDIR\applecat-new"
  ${ElseIf} $Job == "clean old"
    StrCpy $9 "$INSTDIR\applecat-old"
  ${EndIf}
  StrCpy $0 0
  StrCpy $5 0
  ${Do}
    StrCpy $4 $Entry 1 $5
    ; A file that is a link itself is moved or deleted, and not what it leads to.
    ${If} $4 == ""
    ${AndIf} $IsFolder == 0
      Return
    ${EndIf}
    ${If} $4 == "\"
    ${OrIf} $4 == ""
      StrCpy $6 $Entry $5
      StrCpy $6 "$9\$6"
      System::Call 'kernel32::GetFileAttributesW(w r6) i .r7'
      ${If} $7 == -1
        ; It isn't there.
        Return
      ${EndIf}
      IntOp $7 $7 & 0x400
      ${If} $7 != 0
        ; Its kind is the tenth number of what Windows finds.
        System::Call '*(&i592) p .r8'
        System::Call 'kernel32::FindFirstFileW(w r6, p r8) p .r7'
        System::Call 'kernel32::FindClose(p r7)'
        System::Call '*$8(i, i, i, i, i, i, i, i, i, i .r7)'
        System::Free $8
        IntOp $7 $7 & 0x20000000
        ${If} $7 != 0
          StrCpy $0 1
          Return
        ${EndIf}
      ${EndIf}
    ${EndIf}
    ${If} $4 == ""
      Return
    ${EndIf}
    IntOp $5 $5 + 1
  ${Loop}
FunctionEnd

; Sets $0 to 1 when $ListFile is a list of AppleCat's files, or else to 0. All of them have
; AppleCat itself in them, and other programs have files of this name too.
Function ${un}IsOurList
  StrCpy $0 0
  ClearErrors
  FileOpen $1 "$ListFile" r
  ${If} ${Errors}
    Return
  ${EndIf}
  ${Do}
    ClearErrors
    FileRead $1 $3
    ${If} ${Errors}
      ${Break}
    ${EndIf}
    ${If} $3 == "${EXE}$\r$\n"
    ${OrIf} $3 == "${EXE}$\n"
    ${OrIf} $3 == "${EXE}"
      StrCpy $0 1
      ${Break}
    ${EndIf}
  ${Loop}
  FileClose $1
FunctionEnd

; Moves the file $6 to $7. $Went is 0 when that couldn't be done.
Function ${un}Move
  ${GetParent} "$7" $8
  CreateDirectory "$8"
  ClearErrors
  Rename "$6" "$7"
  ${If} ${Errors}
    DetailPrint "Couldn't move $6"
    StrCpy $Went 0
  ${EndIf}
FunctionEnd

; Does $Job with one file or folder.
Function ${un}DoJob
  StrCpy $6 ""
  ${If} $Job == "remove"
    StrCpy $6 "$INSTDIR\$Entry"
  ${ElseIf} $Job == "clean new"
    StrCpy $6 "$INSTDIR\applecat-new\$Entry"
  ${ElseIf} $Job == "clean old"
    StrCpy $6 "$INSTDIR\applecat-old\$Entry"
  ${EndIf}
  ${If} $6 != ""
    ${If} $IsFolder == 1
      RMDir "$6"
    ${Else}
      Delete "$6"
      ${If} ${FileExists} "$6"
        DetailPrint "Couldn't delete $6"
        ${If} $Left == 0
          StrCpy $FirstLeft "$6"
        ${EndIf}
        StrCpy $Left 1
      ${EndIf}
    ${EndIf}
    Return
  ${EndIf}

  ${If} $IsFolder == 1
    ${If} $Job == "tidy"
      RMDir "$INSTDIR\$Entry"
    ${ElseIf} $Job == "put in"
      CreateDirectory "$INSTDIR\$Entry"
    ${EndIf}
    Return
  ${EndIf}

  ${If} $Job == "put away"
  ${AndIf} $Went == 1
  ${AndIf} ${FileExists} "$INSTDIR\$Entry"
    StrCpy $6 "$INSTDIR\$Entry"
    StrCpy $7 "$INSTDIR\applecat-old\$Entry"
  ${ElseIf} $Job == "put in"
  ${AndIf} $Went == 1
    StrCpy $6 "$INSTDIR\applecat-new\$Entry"
    StrCpy $7 "$INSTDIR\$Entry"
  ${ElseIf} $Job == "take out"
  ${AndIf} ${FileExists} "$INSTDIR\$Entry"
  ${AndIfNot} ${FileExists} "$INSTDIR\applecat-new\$Entry"
    ; The new version was complete before anything was moved, so what is missing there is here.
    StrCpy $6 "$INSTDIR\$Entry"
    StrCpy $7 "$INSTDIR\applecat-new\$Entry"
  ${ElseIf} $Job == "bring back"
  ${AndIf} ${FileExists} "$INSTDIR\applecat-old\$Entry"
  ${AndIfNot} ${FileExists} "$INSTDIR\$Entry"
    StrCpy $6 "$INSTDIR\applecat-old\$Entry"
    StrCpy $7 "$INSTDIR\$Entry"
  ${EndIf}
  ${If} $6 != ""
    Call ${un}Move
  ${EndIf}
FunctionEnd

; Does $Job with everything on the list $ListFile. Without that list, or with someone else's, nothing.
Function ${un}EachIn
  Call ${un}IsOurList
  ${If} $0 == 0
    ${If} ${FileExists} "$ListFile"
      DetailPrint "Not a list of ${APP}'s files: $ListFile"
    ${EndIf}
    Return
  ${EndIf}
  ClearErrors
  FileOpen $1 "$ListFile" r
  ${If} ${Errors}
    Return
  ${EndIf}
  ${Do}
    ClearErrors
    FileRead $1 $Entry
    ${If} ${Errors}
      ${Break}
    ${EndIf}
    ; The end of the line.
    ${Do}
      StrCpy $3 $Entry 1 -1
      ${If} $3 == "$\r"
      ${OrIf} $3 == "$\n"
        StrCpy $Entry $Entry -1
      ${Else}
        ${Break}
      ${EndIf}
    ${Loop}
    StrCpy $IsFolder 0
    StrCpy $3 $Entry 1 -1
    ${If} $3 == "\"
      StrCpy $IsFolder 1
      StrCpy $Entry $Entry -1
    ${EndIf}
    ${If} $Entry != ""
      Call ${un}IsSafe
      ${If} $0 == 1
        Call ${un}IsLinked
        IntOp $0 $0 ^ 1
      ${EndIf}
      ${If} $0 == 1
        Call ${un}DoJob
      ${Else}
        DetailPrint "Left alone: $Entry"
        ${If} $Job == "put in"
          ; A new version without it wouldn't be whole.
          StrCpy $Went 0
        ${EndIf}
      ${EndIf}
    ${EndIf}
  ${Loop}
  FileClose $1
FunctionEnd

; Takes the two folders for updating away, with what the lists in them name. When a file
; is still in use, the lists stay with it, and the next Setup takes it away.
Function ${un}CleanUp
  StrCpy $Left 0
  StrCpy $Job "clean new"
  StrCpy $ListFile "$INSTDIR\applecat-new\files.lst"
  Call ${un}EachIn
  ${If} $Left == 0
    Delete "$INSTDIR\applecat-new\files.lst"
    RMDir "$INSTDIR\applecat-new"
  ${EndIf}
  StrCpy $Left 0
  StrCpy $Job "clean old"
  StrCpy $ListFile "$INSTDIR\applecat-old\files.lst"
  Call ${un}EachIn
  StrCpy $ListFile "$INSTDIR\applecat-old\new.lst"
  Call ${un}EachIn
  ${If} $Left == 0
    Delete "$INSTDIR\applecat-old\files.lst"
    Delete "$INSTDIR\applecat-old\new.lst"
    RMDir "$INSTDIR\applecat-old"
  ${EndIf}
FunctionEnd

; Puts the old version back when a switch to a new one isn't done. $Went is 0 when that
; couldn't be done either. Everything stays then, for the next time.
Function ${un}Recover
  StrCpy $Went 1
  StrCpy $Broken 0
  ${If} ${FileExists} "$INSTDIR\applecat-old\begun"
    DetailPrint "Putting the version from before back"
    StrCpy $Job "take out"
    StrCpy $ListFile "$INSTDIR\applecat-old\new.lst"
    Call ${un}EachIn
    StrCpy $Job "tidy"
    Call ${un}EachIn
    StrCpy $Job "bring back"
    Call ${un}EachIn
    StrCpy $ListFile "$INSTDIR\applecat-old\files.lst"
    Call ${un}EachIn
    ${If} $Went == 0
      StrCpy $Broken 1
      Return
    ${EndIf}
    ${If} ${FileExists} "$INSTDIR\applecat-old\files.lst"
      ClearErrors
      CopyFiles /SILENT "$INSTDIR\applecat-old\files.lst" "$INSTDIR\files.lst"
      ${If} ${Errors}
        StrCpy $Went 0
        StrCpy $Broken 1
        Return
      ${EndIf}
    ${Else}
      Delete "$INSTDIR\files.lst"
    ${EndIf}
    Delete "$INSTDIR\applecat-old\begun"
  ${EndIf}
  Call ${un}CleanUp
FunctionEnd
!macroend
!insertmacro BOTH ""
!insertmacro BOTH "un."

; Sets $0 to 1 when AppleCat may go into the folder: it is new or empty, or AppleCat is in
; it already. Or else to 0, as it would get mixed up with what is there.
Function IsFolderFree
  StrCpy $0 1
  ${If} $Portable == 1
  ${OrIf} ${FileExists} "$INSTDIR\applecat-old\begun"
    Return
  ${EndIf}
  StrCpy $ListFile "$INSTDIR\files.lst"
  Call IsOurList
  ${If} ${FileExists} "$INSTDIR\${EXE}"
    ${If} $0 == 1
    ${OrIf} $InstalledAt == "$INSTDIR"
      StrCpy $0 1
      Return
    ${EndIf}
  ${ElseIf} $0 == 1
  ${AndIf} $InstalledAt == "$INSTDIR"
    ; A removal that stopped halfway leaves both the list and its entry in Windows.
    Return
  ${EndIf}
  StrCpy $0 1
  ClearErrors
  FindFirst $1 $2 "$INSTDIR\*.*"
  ${DoUntil} ${Errors}
    ; The folder for a new version may be left from a Setup that was stopped.
    ${If} $2 != ""
    ${AndIf} $2 != "."
    ${AndIf} $2 != ".."
    ${AndIf} $2 != "applecat-new"
      StrCpy $0 0
      ${Break}
    ${EndIf}
    ClearErrors
    FindNext $1 $2
  ${Loop}
  FindClose $1
FunctionEnd

; An interrupted update can have moved the old program and its list aside already.
Function NoticePortable
  ${If} $Portable == 1
  ${OrIf} ${FileExists} "$INSTDIR\uninstall.exe"
    Return
  ${EndIf}
  ${IfNot} ${FileExists} "$INSTDIR\applecat-old\begun"
    ${IfNot} ${FileExists} "$INSTDIR\${EXE}"
      Return
    ${EndIf}
    StrCpy $ListFile "$INSTDIR\files.lst"
    Call IsOurList
    ${If} $0 != 1
      Return
    ${EndIf}
  ${EndIf}

  ; An empty Data folder doesn't make it a portable copy.
  ClearErrors
  FindFirst $1 $2 "$INSTDIR\Data\*.*"
  ${If} ${Errors}
    Return
  ${EndIf}
  ${DoUntil} ${Errors}
    ${If} $2 != ""
    ${AndIf} $2 != "."
    ${AndIf} $2 != ".."
      StrCpy $Portable 1
      ${Break}
    ${EndIf}
    ClearErrors
    FindNext $1 $2
  ${Loop}
  FindClose $1
FunctionEnd

Function CheckFolder
  ; Another folder may have been chosen before.
  StrCpy $Portable 0
  Call NoticePortable
  ${If} $Portable == 1
    ${If} ${FileExists} "$INSTDIR\applecat-old\begun"
      MessageBox MB_OKCANCEL|MB_ICONINFORMATION "An update of the portable ${APP} in $INSTDIR was cut short. Setup finishes it now. It stays a portable copy and keeps its settings and history." /SD IDOK IDOK finish
    ${Else}
      MessageBox MB_OKCANCEL|MB_ICONINFORMATION "This is a portable ${APP}. Setup updates it, and it stays portable. It keeps its settings and history." /SD IDOK IDOK finish
    ${EndIf}
    Abort
    finish:
    Return
  ${EndIf}
  Call IsFolderFree
  ${If} $0 == 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "There are other files in $INSTDIR. Choose an empty folder or a new one, such as $INSTDIR\${APP}." /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

; Writes the new version beside the old one, and then has them change places. $Went is 0
; when that failed. The old version is as it was then, unless $Broken is 1.
Function PutInPlace
  Call Recover
  ${If} $Went == 0
    Return
  ${EndIf}
  SetOutPath "$INSTDIR\applecat-new"
  SetOverwrite try
  ClearErrors
  ; First, so that the next Setup knows what is there if this one is stopped.
  File "${SOURCE}\files.lst"
  File /r "${SOURCE}\*.*"
  ${If} ${Errors}
    StrCpy $Went 0
  ${EndIf}
  ; A folder that is in use can't be deleted.
  SetOutPath "$INSTDIR"

  ${If} $Went == 1
    CreateDirectory "$INSTDIR\applecat-old"
    ClearErrors
    ${If} ${FileExists} "$INSTDIR\files.lst"
      CopyFiles /SILENT "$INSTDIR\files.lst" "$INSTDIR\applecat-old\files.lst"
    ${EndIf}
    CopyFiles /SILENT "$INSTDIR\applecat-new\files.lst" "$INSTDIR\applecat-old\new.lst"
    ${IfNot} ${Errors}
      FileOpen $1 "$INSTDIR\applecat-old\begun" w
      FileClose $1
    ${EndIf}
    ${If} ${Errors}
    ${OrIfNot} ${FileExists} "$INSTDIR\applecat-old\begun"
    ${OrIfNot} ${FileExists} "$INSTDIR\applecat-old\new.lst"
      StrCpy $Went 0
    ${EndIf}
  ${EndIf}

  ${If} $Went == 1
    StrCpy $Job "put away"
    StrCpy $ListFile "$INSTDIR\applecat-old\files.lst"
    Call EachIn
    ; What has the same name as something new, and was on no list.
    StrCpy $ListFile "$INSTDIR\applecat-old\new.lst"
    Call EachIn
  ${EndIf}
  ${If} $Went == 1
    StrCpy $Job "tidy"
    StrCpy $ListFile "$INSTDIR\applecat-old\files.lst"
    Call EachIn
    StrCpy $Job "put in"
    StrCpy $ListFile "$INSTDIR\applecat-old\new.lst"
    Call EachIn
  ${EndIf}
  ${If} $Went == 1
    ClearErrors
    CopyFiles /SILENT "$INSTDIR\applecat-old\new.lst" "$INSTDIR\files.lst"
    ${If} ${Errors}
    ${OrIfNot} ${FileExists} "$INSTDIR\${EXE}"
      StrCpy $Went 0
    ${EndIf}
  ${EndIf}
  ${If} $Went == 1
    ; From here on it is the new version.
    Delete "$INSTDIR\applecat-old\begun"
    ${If} ${FileExists} "$INSTDIR\applecat-old\begun"
      StrCpy $Went 0
    ${EndIf}
  ${EndIf}
  ${If} $Went == 1
    Call CleanUp
  ${Else}
    Call Recover
    StrCpy $Went 0
  ${EndIf}
FunctionEnd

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

; A portable copy gets no shortcuts.
Function SkipComponents
  ${If} $Installed != ""
  ${OrIf} $Updating == 1
  ${OrIf} $Portable == 1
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
  Call NoticePortable
  ; A silent install shows no page to choose another one.
  Call IsFolderFree
  ${If} $0 == 0
    MessageBox MB_OK|MB_ICONSTOP "There are other files in $INSTDIR, so ${APP} isn't installed there. Choose an empty folder or a new one." /SD IDOK
    SetErrorLevel 4
    Abort
  ${EndIf}
  Call CloseRunning
  Call PutInPlace
  ${If} $Went == 0
    ${If} $Updating == 1
      ; .onInstFailed tells it.
    ${ElseIf} $Broken == 1
      MessageBox MB_OK|MB_ICONSTOP "Not every file could be written to $INSTDIR, and the version from before couldn't be put back whole. Another program may be using a file there. Close it or restart the computer, then run Setup again, which puts that right. Your settings, history and passwords are kept." /SD IDOK
    ${Else}
      MessageBox MB_OK|MB_ICONSTOP "Not every file could be written to $INSTDIR, so nothing was changed there. Another program may be using one of them, or a folder there is a link to another place. Put that right, then try again." /SD IDOK
    ${EndIf}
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
    ExecWait '"$INSTDIR\${EXE}" --open-packages' $0
    ${If} $0 != 0
      DetailPrint "Packages couldn't be set up. The General page of ${APP}'s settings has them too."
    ${EndIf}
  ${EndIf}
SectionEnd

Section /o "Open irc: and ircs: links with ${APP}" SecLinks
  ${If} $Installed == ""
  ${AndIf} $Updating != 1
  ${AndIf} $Portable != 1
    ${If} ${Silent}
      ExecWait '"$INSTDIR\${EXE}" --open-links-if-free' $0
    ${Else}
      ExecWait '"$INSTDIR\${EXE}" --open-links' $0
    ${EndIf}
    ${If} $0 != 0
      DetailPrint "Links couldn't be set up. The General page of ${APP}'s settings has them too."
    ${EndIf}
  ${EndIf}
SectionEnd

; Leave the box unchecked if either scheme already has a program. Windows' choice always wins.
!macro CheckLinks scheme
  ReadRegStr $0 HKCR "${scheme}\shell\open\command" ""
  ${If} $0 != ""
    Return
  ${EndIf}
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\Shell\Associations\UrlAssociations\${scheme}\UserChoiceLatest\ProgId" "ProgId"
  ${If} $0 == ""
    ReadRegStr $0 HKCU "Software\Microsoft\Windows\Shell\Associations\UrlAssociations\${scheme}\UserChoice" "ProgId"
  ${EndIf}
  ${If} $0 != ""
  ${AndIf} $0 != "AppleCat.irc"
    Return
  ${EndIf}
!macroend

Function OfferLinks
  !insertmacro CheckLinks irc
  !insertmacro CheckLinks ircs
  !insertmacro SelectSection ${SecLinks}
FunctionEnd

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
    StrCpy $0 0
    ${If} ${FileExists} "$INSTDIR\${EXE}"
    ${OrIf} ${FileExists} "$INSTDIR\applecat-old\begun"
      StrCpy $0 1
    ${EndIf}
    ${If} $0 == 0
    ${OrIfNot} ${FileExists} "$INSTDIR\Data\*.*"
      MessageBox MB_OK|MB_ICONSTOP "There is no portable ${APP} in $INSTDIR." /SD IDOK
      SetErrorLevel 2
      Abort
    ${EndIf}
    Return
  ${EndIf}

  ReadRegStr $InstalledAt HKCU "${UNINST_KEY}" "InstallLocation"
  ReadRegStr $Installed HKCU "${UNINST_KEY}" "DisplayVersion"
  ReadRegStr $InstalledNumber HKCU "${UNINST_KEY}" "VersionNumber"
  ; After a Setup that was cut short it is in applecat-old.
  ${IfNot} ${FileExists} "$INSTDIR\${EXE}"
  ${AndIfNot} ${FileExists} "$INSTDIR\applecat-old\begun"
    StrCpy $Installed ""
  ${EndIf}

  ${If} $Installed == ""
    Call OfferLinks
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
  ${AndIf} $Broken == 1
    ; Half of one version and half of another must not run.
    MessageBox MB_OK|MB_ICONSTOP "${APP} couldn't be updated, and the version from before couldn't be put back whole. Another program may be using a file in $INSTDIR. Close it or restart the computer, then run Setup again, which puts that right. It is on https://github.com/CatsAreCool710/applecat.windows/releases. Your settings, history and passwords are kept." /SD IDOK
  ${ElseIf} $Updating == 1
    MessageBox MB_OK|MB_ICONSTOP "${APP} couldn't be updated, so you still have the version from before. The page https://github.com/CatsAreCool710/applecat.windows/releases has the installer and the portable copy." /SD IDOK
    Call IsRunning
    ${If} $NoStart != 1
    ${AndIf} $0 == 0
    ${AndIf} ${FileExists} "$INSTDIR\${EXE}"
      Exec '"$INSTDIR\${EXE}"'
    ${EndIf}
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
  ; It may be gone already, when not everything could be removed the last time.
  ClearErrors
  ExecWait '"$INSTDIR\${EXE}" --delete-data' $0
  ${If} ${Errors}
  ${OrIf} $0 != 0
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

; Deletes the program's files. $Left is 1 when some are still there, with $FirstLeft one of them.
; The list stays then, for the next time. scripts/try-setup.sh tries this too.
Function un.RemoveFiles
  StrCpy $Left 1
  StrCpy $ListFile "$INSTDIR\files.lst"
  Call un.IsOurList
  ${If} $0 == 1
    ; AppleCat itself first. While it can't be deleted, everything it needs stays with it.
    Delete "$INSTDIR\${EXE}"
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\${EXE}"
    ; It is in use, or no list says what else belongs to it.
    StrCpy $FirstLeft "$INSTDIR\${EXE}"
    Return
  ${EndIf}
  ${If} $0 == 0
  ${AndIf} ${FileExists} "$ListFile"
    ClearErrors
    FileOpen $1 "$ListFile" r
    ${If} ${Errors}
      StrCpy $FirstLeft "$ListFile"
      Return
    ${EndIf}
    FileClose $1
  ${EndIf}

  StrCpy $Left 0
  StrCpy $Job "remove"
  Call un.EachIn
  ; CleanUp takes these lists away once nothing of an update is left.
  ${If} $Left == 0
    ${If} ${FileExists} "$INSTDIR\applecat-old\files.lst"
    ${OrIf} ${FileExists} "$INSTDIR\applecat-old\new.lst"
      StrCpy $Left 1
      StrCpy $FirstLeft "$INSTDIR\applecat-old"
    ${ElseIf} ${FileExists} "$INSTDIR\applecat-new\files.lst"
      StrCpy $Left 1
      StrCpy $FirstLeft "$INSTDIR\applecat-new"
    ${EndIf}
  ${EndIf}
  ${If} $Left == 0
    Call un.IsOurList
    ${If} $0 == 1
      Delete "$INSTDIR\files.lst"
    ${EndIf}
  ${EndIf}
FunctionEnd

Section "un.${APP}" UnMain
  SectionIn RO
  Call un.CloseRunning
  Call un.Recover
  ExecWait '"$INSTDIR\${EXE}" --unregister'
  Call un.RemoveFiles
  ${If} $Left == 1
    ; The uninstaller and what Windows has about it stay too, or nothing could remove the rest.
    StrCpy $1 ""
    ${If} ${FileExists} "$INSTDIR\${EXE}"
      ; Setup takes the folder while AppleCat is in it, and writes the list anew.
      StrCpy $1 " If that doesn't help, install ${APP} again in the same folder first."
    ${EndIf}
    MessageBox MB_OK|MB_ICONEXCLAMATION "${APP} isn't completely removed. This is still there: $FirstLeft$\r$\n$\r$\nAnother program may be using it. Close that program or restart the computer, then uninstall ${APP} again.$1" /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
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
