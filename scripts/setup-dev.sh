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
# Run once after cloning (on Windows, in Git Bash): turns on the hooks and
# goes to dev, and gets the libraries.
set -eu
cd "$(dirname "$0")/.."
git config core.hooksPath .githooks
git config pull.ff only
git config fetch.prune true
[ "$(git symbolic-ref --quiet --short HEAD)" = dev ] || git switch dev
git submodule update --init --recursive
for tool in dotnet gitleaks shellcheck actionlint; do
    command -v "$tool" >/dev/null 2>&1 || echo "Not installed: $tool"
done
echo "Ready. Hooks are on."
