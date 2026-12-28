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
# Whether the program itself is another one than at REV: exit code 0 when it is, 1 when only
# documents, tests and the like have changed, here and in the libraries.
#
#   scripts/changed.sh REV
set -eu
cd "$(dirname "$0")/.."

# Compares a folder with what it was: folder, old commit, new commit, and what counts in it.
same() {
    folder=$1 old=$2 new=$3
    shift 3
    [ "$old" = "$new" ] || git -C "$folder" diff --quiet "$old" "$new" -- "$@" 2>/dev/null
}

# What can't be found counts as changed: a build too many is better than one too few.
at() { git -C "$1" rev-parse --verify --quiet "$2:$3" || echo unknown; }

settings='Directory.Build.props Directory.Build.targets Directory.Packages.props global.json'
# shellcheck disable=SC2086 # Each is a word of its own.
same . "$1" HEAD src packaging scripts/pack.sh $settings || exit 0

old=$(at . "$1" applecat.core) new=$(at . HEAD applecat.core)
# shellcheck disable=SC2086
same applecat.core "$old" "$new" src $settings || exit 0

# shellcheck disable=SC2086
same applecat.core/applecat.irc "$(at applecat.core "$old" applecat.irc)" "$(at applecat.core "$new" applecat.irc)" src $settings || exit 0
exit 1
