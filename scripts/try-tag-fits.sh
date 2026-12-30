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
# Tries tag-fits.sh with a repository of its own in a temporary folder.
set -eu
fits=$(cd "$(dirname "$0")" && pwd)/tag-fits.sh
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
git init --quiet "$work"
cd "$work"
run() {
    git -c user.name=Test -c user.email=test@example.invalid -c commit.gpgsign=false -c tag.gpgsign=false -c core.hooksPath=/dev/null "$@"
}
run commit --quiet --allow-empty -m One
one=$(git rev-parse HEAD)
run commit --quiet --allow-empty -m Two
two=$(git rev-parse HEAD)
run tag v1.0.0 "$one"
run tag -a -m Text v1.1.0 "$one"

fail() {
    echo "try-tag-fits: $1" >&2
    exit 1
}
for tag in v1.0.0 v1.1.0; do
    "$fits" "$tag" "$one" . || fail "$tag is that commit, and was refused"
    if "$fits" "$tag" "$two" . 2>/dev/null; then fail "$tag is another commit, and was taken"; fi
done
"$fits" v1.0 "$two" . || fail "a tag that isn't there was refused"
if "$fits" v1.0.0 "$one" ./missing 2>/dev/null; then fail "nobody could be asked, and it was taken"; fi
echo "try-tag-fits: all good"
