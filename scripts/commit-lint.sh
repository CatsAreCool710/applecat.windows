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
# Checks that commit messages are Conventional Commits
# (https://www.conventionalcommits.org).
#
#   scripts/commit-lint.sh --file FILE   one message: the commit-msg hook
#   scripts/commit-lint.sh RANGE         every commit in a range
set -eu

pattern='^(feat|fix|perf|refactor|docs|test|build|ci|chore|style|revert)(\([a-z0-9._/-]+\))?!?: [^ ]'
longest=72

check() {
    case "$1" in
        "Merge "* | "Revert "* | "fixup! "* | "squash! "* | "amend! "*) return 0 ;;
        # Written by Dependabot, with whole names in it.
        "build: bump "* | "build(deps"*"): bump "* | "ci: bump "* | "ci(deps"*"): bump "*) return 0 ;;
    esac
    printf '%s\n' "$1" | grep -Eq "$pattern" && [ "${#1}" -le "$longest" ]
}

if [ "${1:-}" = --file ]; then
    subject=$(grep -v '^#' "$2" | grep -m 1 . || true)
    check "$subject" || bad="  $subject"
else
    # On its own line, so that a range git doesn't know is an error, not a pass.
    commits=$(git log --no-merges --format='%h %s' "$1")
    bad=$(printf '%s\n' "$commits" | while read -r commit subject; do
        [ -z "$commit" ] || check "$subject" || echo "  $commit $subject"
    done)
fi

if [ -n "${bad:-}" ]; then
    cat >&2 <<END
Not a Conventional Commit, or longer than $longest characters:
$bad
Write TYPE(SCOPE): what changed. The scope can be left out. For example:
  feat(history): ask for messages around a point
  fix: keep the nick after a bouncer reconnects
Types: feat fix perf refactor docs test build ci chore style revert.
A ! before the colon marks a change that breaks saved settings or history.
END
    exit 1
fi
