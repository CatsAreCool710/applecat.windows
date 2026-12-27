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
#
# Runs on the web server as applecat-deploy, as the only command that its SSH key may run. It
# reads the built site as a tar on standard input, unpacks it beside the one being served, and
# switches to it at once. If anything is wrong, the one being served stays. It writes nowhere but
# in APPLECAT_SITE, /srv/applecat-site by default. See docs/site.md.
set -eu
umask 022

base=${APPLECAT_SITE:-/srv/applecat-site}
cd "$base"
new=$(mktemp -d "$base/site.XXXXXXXX")
trap '[ ! -d "$new" ] || rm -rf "$new"' EXIT
stop() {
    echo "$1 The site being served is unchanged." >&2
    exit 1
}

# Only plain files and folders, readable by all, and no more than a site needs.
head -c 209715200 | tar -C "$new" --no-same-owner --no-same-permissions -xf - || stop "The site didn't arrive whole."
[ -z "$(find "$new" ! -type f ! -type d -print -quit)" ] || stop "There is something in the site that isn't a file or folder."
for page in index.html docs/index.html plugins/index.json scripts/index.json; do
    [ -s "$new/$page" ] || stop "The site has no $page."
done
chmod -R u=rwX,go=rX "$new"

old=$(readlink "$base/current" || true)
ln -sfn "$new" "$base/current.next"
mv -T "$base/current.next" "$base/current"
trap - EXIT

# The one before stays, to go back to. Older ones go.
for site in "$base"/site.*; do
    [ "$site" = "$new" ] || [ "$site" = "$old" ] || rm -rf "$site"
done
echo "Published $(find "$new" -name index.html | wc -l) pages."
