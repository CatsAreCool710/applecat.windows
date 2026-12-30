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
# tag-fits.sh TAG COMMIT [REPOSITORY]: whether a release can have that tag, which is when nobody has it yet, or it
# is that commit already. Otherwise GitHub would take the tag as it is, and the release would name other source
# than it was built from.
set -eu
tag=$1
commit=$2
found=$(git ls-remote "${3:-origin}" "refs/tags/$tag" "refs/tags/$tag^{}")

# A tag with a text of its own has two lines, and the last one is its commit.
at=$(printf '%s\n' "$found" | tail -n 1 | cut -f 1)
if [ -n "$at" ] && [ "$at" != "$commit" ]; then
    echo "The tag $tag is there already, and it is $at and not $commit. Look at who made it before anything is released." >&2
    exit 1
fi
