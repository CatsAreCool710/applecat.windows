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
#
# Makes what people download, in artifacts/release: an installer, and a zip with
# a portable copy. Both have .NET in them. Installs and starts nothing.
#
# The installer needs NSIS 3 (https://nsis.sourceforge.io), and the help file HTML
# Help Workshop. When they aren't where they usually are, MAKENSIS and HHC say where
# makensis.exe and hhc.exe are, or git config applecat.makensis and applecat.hhc.
set -eu
cd "$(dirname "$0")/.."

# find_tool NAME SETTING PLACE...: the first of these that is there.
find_tool() {
    name=$1
    shift
    for place in "$@"; do
        if [ -n "$place" ] && [ -x "$place" ]; then
            echo "$place"
            return
        fi
    done
    echo "$name isn't installed, or isn't where it was looked for. See the start of $0." >&2
    return 1
}
programs=$(cygpath "$(printenv 'ProgramFiles(x86)' || echo 'C:\Program Files (x86)')")
makensis=$(find_tool NSIS "${MAKENSIS:-}" "$(git config --get applecat.makensis || true)" "$(command -v makensis || true)" "$programs/NSIS/makensis.exe")
hhc=$(find_tool "HTML Help Workshop" "${HHC:-}" "$(git config --get applecat.hhc || true)" "$(command -v hhc || true)" "$programs/HTML Help Workshop/hhc.exe")

export MSBUILDDISABLENODEREUSE=1
jobs=${APPLECAT_JOBS:-$(git config --get applecat.jobs || true)}
quiet="${jobs:+-maxcpucount:$jobs} -p:UseSharedCompilation=false -verbosity:quiet -nologo"
version=${APPLECAT_VERSION:-$(scripts/version.sh)}
rm -rf artifacts
mkdir -p artifacts/portable artifacts/release

# What's new, by development build when this is one.
case $version in
    *-dev.*) python scripts/release.py news "$version" >artifacts/news.md ;;
    *) cp CHANGELOG.md artifacts/news.md ;;
esac

# The name of this folder isn't in them, so the same commit gives the same files wherever it is built.
# shellcheck disable=SC2086 # Several options.
dotnet publish src/AppleCat --configuration Release --self-contained --output artifacts/app "-p:Version=$version" -p:DebugType=none \
    -p:ContinuousIntegrationBuild=true "-p:AppleCatNews=$(cygpath -m "$PWD")/artifacts/news.md" "-p:PathMap=$(cygpath -w "$PWD")=/applecat" $quiet
cp LICENSE README.md artifacts/app/
rm -f artifacts/app/*.xml
sh scripts/check-download.sh artifacts/app

# The help file. Its compiler answers 1 when all is well.
# shellcheck disable=SC2086
dotnet build applecat.core/tools/AppleCat.Site --configuration Release $quiet
dotnet run --project applecat.core/tools/AppleCat.Site --configuration Release --no-build -- \
    help docs/guide applecat.core/docs/scripting.md artifacts/help "$version"
(cd artifacts/help && "$hhc" AppleCat.hhp >hhc.log || true)
[ -s artifacts/help/AppleCat.chm ] || { cat artifacts/help/hhc.log >&2; exit 1; }
cp artifacts/help/AppleCat.chm artifacts/app/

# What the installer puts there, so that it and the uninstaller delete that and
# nothing else: files, then folders from the inside out, which end with a \.
(
    cd artifacts/app
    { find . -type f ! -name files.lst; find . -mindepth 1 -type d | sort -r | sed 's:$:/:'; } \
        | sed 's:^\./::; s:/:\\:g; s:$:\r:' > ../files.lst
    mv ../files.lst files.lst
)

# Four numbers. The last one is that of a development build, and a release comes after all of its own.
case $version in
    *-dev.*) numbers=${version%%-*}.${version##*.} ;;
    *) numbers=${version%%[-+]*}.65535 ;;
esac
MSYS2_ARG_CONV_EXCL='*' "$makensis" /V2 "/DVERSION=$version" "/DNUMBER=$numbers" \
    "/DSOURCE=$(cygpath -w "$PWD/artifacts/app")" "/DOUTFILE=$(cygpath -w "$PWD/artifacts/release")\\AppleCat-$version-setup.exe" \
    ${APPLECAT_SETUP_NAME:+"/DAPP=$APPLECAT_SETUP_NAME"} "$(cygpath -w packaging/applecat.nsi)"

mv artifacts/app artifacts/portable/AppleCat
mkdir artifacts/portable/AppleCat/Data
# Windows' own tar makes zip files too, and keeps empty folders.
"$(cygpath "$SYSTEMROOT")/System32/tar.exe" -a -c -f "artifacts/release/AppleCat-$version-portable.zip" -C artifacts/portable AppleCat

# Only what people download is kept.
rm -r artifacts/portable artifacts/help artifacts/news.md
ls -l artifacts/release
