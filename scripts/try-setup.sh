#!/bin/sh
#
# AppleCat, an accessible IRC client for Windows
# Copyright (C) 2026 Jeremiah Ticket
#
# This program is free software: you can redistribute it and/or modify it under
# the terms of the GNU General Public License as published by the Free Software
# Foundation, either version 3 of the License, or (at your option) any later
# version.
#
# This program is distributed in the hope that it will be useful, but WITHOUT ANY
# WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
# PARTICULAR PURPOSE. See the GNU General Public License for more details.
#
# You should have received a copy of the GNU General Public License along with
# this program. If not, see <https://www.gnu.org/licenses/>.
#
# SPDX-License-Identifier: GPL-3.0-or-later
#
# Tries what Setup does with the files of a folder, and the uninstaller by the same lists:
# those parts of packaging/applecat.nsi in a small program of their own, in a temporary
# folder. It opens no window, installs nothing and doesn't touch the registry.
# Without NSIS it is skipped with a note.
set -eu
cd "$(dirname "$0")/.."

makensis=
for place in "${MAKENSIS:-}" "$(git config --get applecat.makensis || true)" "$(command -v makensis || true)" \
    "$(cygpath "$(printenv 'ProgramFiles(x86)' || echo 'C:\Program Files (x86)')")/NSIS/makensis.exe"; do
    if [ -n "$place" ] && [ -x "$place" ]; then
        makensis=$place
        break
    fi
done
if [ -z "$makensis" ]; then
    echo "try-setup: NSIS isn't installed, so Setup wasn't tried." >&2
    exit 0
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
export MSYS2_ARG_CONV_EXCL='*'
to=$work/to
mkdir -p "$work/new/Sounds"
echo new > "$work/new/AppleCat.exe"
echo new > "$work/new/Sounds/a.wav"
printf 'AppleCat.exe\r\nSounds\\a.wav\r\nSounds\\\r\n' > "$work/new/files.lst"

# The parts as they are, with their variables.
{
    cat <<'NSIS'
Unicode true
; Not all of it is used here.
!pragma warning disable 6001
!pragma warning disable 6010
RequestExecutionLevel user
SilentInstall silent
SetCompressor /SOLID lzma
!define APP "AppleCat that is tried"
!define EXE "AppleCat.exe"
!define UNINST_KEY "Software\AppleCat that is tried and never there"
Name "${APP}"
OutFile "${OUTFILE}"
!include LogicLib.nsh
!include FileFunc.nsh
NSIS
    tr -d '\r' < packaging/applecat.nsi | awk '
        /^Var / { print }
        /^!macro BOTH un$/ { copies = 1 }
        /^!insertmacro BOTH "un\."$/ { copies = 0 }
        /^Function (IsFolderFree|NoticePortable|PutInPlace)$/ { copies = 1; ends = 1 }
        /^Function un\.RemoveFiles$/ { copies = 1; ends = 1; only = 1 }
        only { gsub(/un\./, "") }
        copies { print }
        ends && /^FunctionEnd$/ { copies = ends = only = 0 }'
    cat <<'NSIS'
Section
  ${GetParameters} $R0
  ${GetOptions} $R0 "/WHAT=" $R1
  ${If} $R1 == "free"
    Call IsFolderFree
  ${ElseIf} $R1 == "recorded"
    StrCpy $InstalledAt "$INSTDIR"
    Call IsFolderFree
  ${ElseIf} $R1 == "portable"
    StrCpy $Portable 0
    Call NoticePortable
    StrCpy $0 $Portable
  ${ElseIf} $R1 == "held"
    FileOpen $R4 "$INSTDIR\gone.dll" r
    Call RemoveFiles
    FileClose $R4
    IntOp $0 $Left ^ 1
  ${ElseIf} $R1 == "put"
    Call PutInPlace
    StrCpy $0 $Went
  ${Else}
    Call RemoveFiles
    IntOp $0 $Left ^ 1
  ${EndIf}
  SetErrorLevel $0
SectionEnd
NSIS
} > "$work/try.nsi"
"$makensis" /V2 "/DSOURCE=$(cygpath -w "$work/new")" "/DOUTFILE=$(cygpath -w "$work/try.exe")" "$(cygpath -w "$work/try.nsi")"

# does WHAT ANSWER: what is asked for, and 1 when it should go well or 0.
does() {
    answer=0
    "$work/try.exe" "/WHAT=$1" "/D=$(cygpath -w "$to")" || answer=$?
    [ "$answer" = "$2" ] || fail "$1 gave $answer, not $2"
}

fail() {
    echo "try-setup: $about: $1" >&2
    find "$to" >&2
    exit 1
}

# has FILE TEXT: a file with that in it.
has() {
    [ "$(cat "$to/$1" 2>/dev/null)" = "$2" ] || fail "$1 isn't there with $2 in it"
}

gone() {
    [ ! -e "$to/$1" ] || fail "$1 is still there"
}

# old LINE...: a folder with an older version, whose list has these lines too, and things of the user.
old() {
    rm -rf "$to"
    mkdir -p "$to/Data" "$to/Sounds"
    for file in AppleCat.exe Sounds/a.wav gone.dll; do echo old > "$to/$file"; done
    for file in Data/settings.json mine.txt; do echo mine > "$to/$file"; done
    printf '%s\r\n' AppleCat.exe 'Sounds\a.wav' gone.dll "Sounds\\" "$@" > "$to/files.lst"
}

about="a portable copy stays portable"
old
does portable 1
does put 1
has AppleCat.exe new
has Data/settings.json mine
gone uninstall.exe
does portable 1
rm "$to/Data/settings.json"
does portable 0
mkdir "$to/Data/Logs"
does portable 1
echo old > "$to/uninstall.exe"
does portable 0

about="an update"
old
does free 1
does put 1
has AppleCat.exe new
has Sounds/a.wav new
has mine.txt mine
gone gone.dll
gone applecat-new
gone applecat-old
does remove 1
gone AppleCat.exe
gone Sounds
has Data/settings.json mine

about="other ways to write the settings"
for name in 'Data\settings.json' '.\Data\settings.json' 'Data.\settings.json' 'data \settings.json' '\Data\settings.json' \
    'Sounds\..\Data\settings.json' '.\\Data\settings.json' 'Data/settings.json' 'Data\*.*' 'Data\settings.jso<' '.\mine.txt' 'mine.txt.'; do
    old "$name"
    does put 1
    has AppleCat.exe new
    has Data/settings.json mine
    has mine.txt mine
    does remove 1
    has Data/settings.json mine
    has mine.txt mine
done

about="someone else's list"
old
printf 'mine.txt\r\nmy AppleCat.exe\r\n' > "$to/files.lst"
does free 0
does remove 0
has AppleCat.exe old
has mine.txt mine
does put 1
has mine.txt mine
has AppleCat.exe new

about="only the registered folder with our list can be used again after a partial removal"
old
does held 0
gone AppleCat.exe
has gone.dll old
does free 0
does recorded 1
does put 1
has AppleCat.exe new
gone gone.dll
has mine.txt mine
rm "$to/AppleCat.exe"
printf 'mine.txt\r\n' > "$to/files.lst"
does recorded 0

# A folder by the name of a file can't be deleted as one, like a file in use.
about="a removal that isn't complete"
old
rm "$to/gone.dll"
mkdir "$to/gone.dll"
does remove 0
gone AppleCat.exe
gone Sounds
[ -e "$to/files.lst" ] || fail "the list is gone before everything is removed"
rmdir "$to/gone.dll"
does remove 1
gone files.lst
has mine.txt mine
old
rm "$to/AppleCat.exe"
mkdir "$to/AppleCat.exe"
does remove 0
has gone.dll old
has Sounds/a.wav old

about="a folder that is a link"
old
rm -r "$to/Sounds"
echo mine > "$to/Data/a.wav"
cmd.exe /c mklink /J "$(cygpath -w "$to/Sounds")" "$(cygpath -w "$to/Data")" >/dev/null
does remove 1
has Data/a.wav mine
echo old > "$to/AppleCat.exe"
does put 0
has AppleCat.exe old
has Data/a.wav mine
has Sounds/a.wav mine
gone applecat-new
gone applecat-old
cmd.exe /c rmdir "$(cygpath -w "$to/Sounds")"

about="an update that was cut short"
old
mkdir -p "$to/applecat-old/Sounds"
cp "$to/files.lst" "$to/applecat-old/files.lst"
cp "$work/new/files.lst" "$to/applecat-old/new.lst"
mv "$to/AppleCat.exe" "$to/applecat-old/"
: > "$to/applecat-old/begun"
does portable 1
does free 1
does put 1
has AppleCat.exe new
has Data/settings.json mine
gone gone.dll
gone applecat-old
