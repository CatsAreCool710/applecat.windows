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
# Builds dev.terrible.fail/applecat from checkouts that are beside each other:
#
#   scripts/site/build.sh CHECKOUTS OUTPUT
#
# CHECKOUTS has windows, mac and linux at main, and windows-dev, mac-dev and linux-dev at dev,
# besides plugins and scripts. windows-dev, plugins and scripts need their submodules. OUTPUT is
# made anew. The tool that makes it is the one in windows-dev.
set -eu
[ $# -eq 2 ] || { sed -n '21,27p' "$0" >&2; exit 2; }
from=$1 output=$2
dev=$from/windows-dev plugins=$from/plugins scripts=$from/scripts
export MSBUILDDISABLENODEREUSE=1

tool=$dev/applecat.core/tools/AppleCat.Site
dotnet build "$tool" --configuration Release -p:UseSharedCompilation=false -verbosity:quiet -nologo
site() { dotnet run --project "$tool" --configuration Release --no-build -- "$@"; }

rm -rf "$output"
# Until the first release of a version, main has no guides for it, and those for dev are the only ones.
set --
for version in windows mac linux terminal; do
    folder=$version/docs/guide next=$version-dev/docs/guide
    if [ "$version" = terminal ]; then
        folder=linux/docs/terminal next=linux-dev/docs/terminal
    fi
    [ ! -d "$from/$folder" ] || set -- "$@" "$version=$from/$folder"
    set -- "$@" "$version-dev=$from/$next"
done
site docs "$dev/applecat.core/docs/scripting.md" "$dev/docs/differences.md" "$output" "$@"

"$plugins/scripts/pack.sh"
site catalog plugins "$plugins/artifacts/packages" "$output/plugins"
"$scripts/tools/pack.sh"
site catalog scripts "$scripts/artifacts/packages" "$output/scripts"

for page in index.html docs/index.html windows/index.html mac/index.html linux/index.html terminal/index.html plugins/index.json scripts/index.json; do
    [ -s "$output/$page" ] || { echo "The site has no $page." >&2; exit 1; }
done
site check "$output"
