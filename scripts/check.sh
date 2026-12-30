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
# commit messages, formatting, a build without warnings, and every test.
# Tools that aren't installed are skipped with a note. Opens no window.
set -eu
cd "$(dirname "$0")/.."

has() {
    command -v "$1" >/dev/null 2>&1 && return 0
    echo "check: $1 isn't installed, so its check was skipped." >&2
    return 1
}

if [ ! -d applecat.core/applecat.irc/src ]; then
    echo "check: the libraries are missing. Run: git submodule update --init --recursive" >&2
    exit 1
fi

if git ls-files -s '*.sh' .githooks | grep -v '^100755'; then
    echo "check: use git update-index --chmod=+x on these." >&2
    exit 1
fi
if has gitleaks; then gitleaks git . --no-banner --redact --log-level warn; fi
if has shellcheck; then shellcheck scripts/*.sh .githooks/*; fi
if has actionlint; then actionlint; fi
if has python; then
    python scripts/release.py check
    python scripts/try-notes.py
fi
scripts/commit-lint.sh HEAD
scripts/headers.sh
scripts/try-setup.sh
scripts/try-tag-fits.sh
scripts/try-release.sh

# Leaves nothing running afterwards. To keep some of the computer free, set how many
# things are built at once: git config applecat.jobs 4
export MSBUILDDISABLENODEREUSE=1
jobs=${APPLECAT_JOBS:-$(git config --get applecat.jobs || true)}
quiet="${jobs:+-maxcpucount:$jobs} -p:UseSharedCompilation=false -verbosity:quiet -nologo"

dotnet restore --locked-mode -verbosity:quiet
dotnet format --verify-no-changes --no-restore --exclude applecat.core
# shellcheck disable=SC2086 # Several options.
dotnet build --no-restore --configuration Release $quiet
"$(find tests/AppleCat.Tests/bin/Release -name AppleCat.Tests.exe | head -n 1)"
echo "check: all good"
