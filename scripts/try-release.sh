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
# Try the written order with a local main and dev of our own, up to where a push would be checked.
set -eu
cd "$(dirname "$0")/.."

steps='git switch main && git merge --no-ff dev && git switch dev && git merge --ff-only main && git push origin main'
for file in CONTRIBUTING.md scripts/release.py; do
    if ! grep -Fq "$steps" "$file"; then
        echo "try-release: $file must bring main back into dev before the push" >&2
        exit 1
    fi
done

unset GIT_DIR GIT_INDEX_FILE GIT_WORK_TREE
base=$(cd "${TMPDIR:-/tmp}" && pwd -P)
work=$(mktemp -d "$base/applecat-branches.XXXXXXXX")
[ "$(cd "$work" && pwd -P)" = "$work" ] || exit 1
trap 'rm -rf "$work"' EXIT
git init -q --initial-branch=main "$work"
(
    cd "$work"
    git config user.name 'AppleCat tests'
    git config user.email 'tests@example.org'
    git config commit.gpgsign false
    git commit -q --allow-empty -m First
    git switch -q -c dev
    git commit -q --allow-empty -m Second
    export GIT_MERGE_AUTOEDIT=no
    git switch main && git merge --no-ff dev && git switch dev && git merge --ff-only main
    git merge-base --is-ancestor main dev
    test "$(git rev-parse main)" = "$(git rev-parse HEAD)"
)
