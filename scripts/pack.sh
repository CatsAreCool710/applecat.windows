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
# The installer needs NSIS 3 (https://nsis.sourceforge.io). MAKENSIS can say
# where its makensis.exe is.
set -eu
cd "$(dirname "$0")/.."

for place in "${MAKENSIS:-}" "$(command -v makensis || true)" \
    "$HOME/tools/NSIS/makensis.exe" "/c/Program Files (x86)/NSIS/makensis.exe"; do
    if [ -n "$place" ] && [ -x "$place" ]; then
        makensis=$place
        break
    fi
done
[ -n "${makensis:-}" ] || { echo "NSIS isn't installed, or MAKENSIS doesn't say where it is." >&2; exit 1; }

export MSBUILDDISABLENODEREUSE=1
# What it is called: the version in Directory.Build.props, or for development builds
# what APPLECAT_VERSION says, such as 0.2.0-dev.42.
version=${APPLECAT_VERSION:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)}
rm -rf artifacts/app artifacts/portable artifacts/release
mkdir -p artifacts/portable/AppleCat artifacts/release

dotnet publish src/AppleCat --configuration Release --self-contained --output artifacts/app \
    "-p:Version=$version" -maxcpucount:4 -p:UseSharedCompilation=false -p:DebugType=none -verbosity:quiet -nologo
cp LICENSE README.md artifacts/app/

# What the installer puts there, so that it and the uninstaller delete that and
# nothing else: files, then folders from the inside out, which end with a \.
(
    cd artifacts/app
    { find . -type f ! -name files.lst; find . -mindepth 1 -type d | sort -r | sed 's:$:/:'; } \
        | sed 's:^\./::; s:/:\\:g; s:$:\r:' > ../files.lst
    mv ../files.lst files.lst
)

cp -R artifacts/app/. artifacts/portable/AppleCat/
mkdir artifacts/portable/AppleCat/Data
# Windows' own tar makes zip files too, and keeps empty folders.
"$(cygpath "$SYSTEMROOT")/System32/tar.exe" -a -c -f "artifacts/release/AppleCat-$version-portable.zip" -C artifacts/portable AppleCat

# Four numbers. The last one is that of a development build, and a release comes after all of its own.
case $version in
    *-dev.*) numbers=${version%%-*}.${version##*.} ;;
    *) numbers=${version%%[-+]*}.65535 ;;
esac
MSYS2_ARG_CONV_EXCL='*' "$makensis" /V2 "/DVERSION=$version" "/DNUMBER=$numbers" \
    "/DSOURCE=$(cygpath -w "$PWD/artifacts/app")" "/DOUTFILE=$(cygpath -w "$PWD/artifacts/release")\\AppleCat-$version-setup.exe" \
    ${APPLECAT_SETUP_NAME:+"/DAPP=$APPLECAT_SETUP_NAME"} "$(cygpath -w packaging/applecat.nsi)"
ls -l artifacts/release
