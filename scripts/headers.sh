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
# Every source file starts with whose it is and its license. Without --add,
# names the files that don't. With it, writes this file's own notice into them.
set -eu
cd "$(dirname "$0")/.."

missing=$(git ls-files --cached --others --exclude-standard -- '*.cs' '*.js' '*.sh' '.githooks/*' \
    | while read -r file; do
        [ ! -f "$file" ] || head -n 25 "$file" | grep -q 'SPDX-License-Identifier' || echo "$file"
    done)
[ -n "$missing" ] || exit 0

if [ "${1:-}" != --add ]; then
    echo "These have no license notice. Add it with: scripts/headers.sh --add" >&2
    echo "$missing" | sed 's/^/  /' >&2
    exit 1
fi

echo "$missing" | while read -r file; do
    new=$(mktemp)
    case $file in
        *.cs | *.js) { sed -n '3,18s/^#/\/\//p' scripts/headers.sh; echo; cat "$file"; } >"$new" ;;
        *)
            # Whatever runs it stays its first line.
            first=$(head -n 1 "$file")
            case $first in '#!'*) from=2 ;; *) first='#!/bin/sh' from=1 ;; esac
            { printf '%s\n#\n' "$first"; sed -n '3,18p' scripts/headers.sh; echo '#'; tail -n +"$from" "$file"; } >"$new"
            ;;
    esac
    cat "$new" >"$file"
    rm "$new"
done
