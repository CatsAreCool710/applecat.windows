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
# Builds dev.terrible.fail/applecat from checkouts, each with its submodules:
#
#   scripts/site/build.sh STABLE DEV PLUGINS SCRIPTS OUTPUT
#
# STABLE and DEV are applecat.windows at main and at dev, PLUGINS is applecat-plugins and
# SCRIPTS applecat-scripts. OUTPUT is made anew. Its tool is the one in DEV.
set -eu
[ $# -eq 5 ] || { sed -n '21,26p' "$0" >&2; exit 2; }
stable=$1 dev=$2 plugins=$3 scripts=$4 output=$5
export MSBUILDDISABLENODEREUSE=1

tool=$dev/applecat.core/tools/AppleCat.Site
dotnet build "$tool" --configuration Release -p:UseSharedCompilation=false -verbosity:quiet -nologo
site() { dotnet run --project "$tool" --configuration Release --no-build -- "$@"; }

rm -rf "$output"
# Until the first release, main has no guides, and those for dev are the only ones.
first=$stable
[ -d "$stable/docs/guide" ] || first=$dev
site docs "$first/docs/guide" "$first/applecat.core/docs/scripting.md" "$output"
site docs "$dev/docs/guide" "$dev/applecat.core/docs/scripting.md" "$output" dev

"$plugins/scripts/pack.sh"
site catalog plugins "$plugins/artifacts/packages" "$output/plugins"
"$scripts/tools/pack.sh"
site catalog scripts "$scripts/artifacts/packages" "$output/scripts"

for page in index.html docs/index.html docs/dev/index.html plugins/index.json scripts/index.json; do
    [ -s "$output/$page" ] || { echo "The site has no $page." >&2; exit 1; }
done
site check "$output"
