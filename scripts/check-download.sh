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

set -eu
folder=${1:?}
for name in dotnet-LICENSE.txt dotnet-THIRD-PARTY-NOTICES.txt; do
    if [ ! -s "$folder/Licenses/$name" ]; then
        echo "pack: $name is missing or empty" >&2
        exit 1
    fi
done
for file in "$folder"/*.xml; do
    if [ -f "$file" ]; then
        echo "pack: $file does not belong in the download" >&2
        exit 1
    fi
done
