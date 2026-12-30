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
# Everything that must hold before a push: no secrets, sound scripts, good
# Runs all tests of a build in five parts at the same time, which takes a third of the time.
# Give it the configuration, Release if there is none. Opens no window.
set -eu
cd "$(dirname "$0")/.."

tests=$(find "tests/AppleCat.Tests/bin/${1:-Release}" -name AppleCat.Tests.exe | head -n 1)
[ -n "$tests" ] || { echo "test: build it first." >&2; exit 1; }
long=AppleCat.Tests.DescribedTests
told=$(mktemp -d)
trap 'rm -rf "$told"' EXIT

run() {
    part=$1
    shift
    "$tests" "$@" -longRunning 60 > "$told/$part" 2>&1 < /dev/null || echo "test: part $part failed" >> "$told/$part"
    cat "$told/$part"
}

# One class has most of the tests, so it is split by the first letters of their names.
letters() {
    part=$1
    shift
    for letter in "$@"; do
        set -- "$@" -method "$long.$letter*"
        shift
    done
    run "$part" "$@"
}

run 0 -class- "$long" &
letters 1 A B C &
letters 2 D E F G H I J K L M &
letters 3 N O P Q R S &
letters 4 T U V W X Y Z &
wait

if grep -q '^test: part' "$told"/* || [ "$(grep -l 'Total: [1-9]' "$told"/* | wc -l)" -ne 5 ]; then
    grep -hE '\[FAIL\]|^test: part' "$told"/* >&2
    exit 1
fi
