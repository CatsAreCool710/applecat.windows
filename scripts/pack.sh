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
# The portable copy is made here and not by Velopack, which marks its own with a
# text file. Ours is portable because of the Data folder beside the program.
set -eu
cd "$(dirname "$0")/.."

export MSBUILDDISABLENODEREUSE=1
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
rm -rf artifacts/app artifacts/portable artifacts/release
mkdir -p artifacts/portable/AppleCat artifacts/release

dotnet publish src/AppleCat --configuration Release --self-contained --output artifacts/app \
    -maxcpucount:4 -p:UseSharedCompilation=false -p:DebugType=none -verbosity:quiet -nologo
cp LICENSE README.md artifacts/app/

cp -R artifacts/app/. artifacts/portable/AppleCat/
mkdir artifacts/portable/AppleCat/Data
# Windows' own tar makes zip files too, and keeps empty folders.
"$(cygpath "$SYSTEMROOT")/System32/tar.exe" -a -c -f "artifacts/release/AppleCat-$version-portable.zip" -C artifacts/portable AppleCat

dotnet tool restore
dotnet vpk pack --packId AppleCat --packTitle AppleCat --packAuthors "Jeremiah Ticket" \
    --packVersion "$version" --packDir artifacts/app --mainExe AppleCat.exe \
    --icon src/AppleCat/AppleCat.ico --shortcuts StartMenuRoot --noPortable --outputDir artifacts/release
ls -l artifacts/release
