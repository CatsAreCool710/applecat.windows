#!/usr/bin/env python3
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

"""Check the files in the notes without creating a release."""

import json
import os
import pathlib
import subprocess
import sys


def notes(version, *args):
    env = dict(os.environ, VERSION=version, GITHUB_REPOSITORY="example/applecat.windows")
    return subprocess.run([sys.executable, str(pathlib.Path(__file__).with_name("release.py")), *args],
                          env=env, text=True, encoding="utf-8", capture_output=True, check=True, timeout=30).stdout


for command, version in [(("notes",), "1.2.3"), (("dev-notes",), "1.2.3-dev.11"), (("dev-notes", "HEAD"), "1.2.3-dev.12")]:
    text = notes(version, *command)
    links, rule, body = text.partition("\n\n---\n\n")
    if not rule or not links.startswith("### Downloads\n\n") or body != notes("", *command):
        sys.exit("The downloads must come first, followed by all the notes.")
    base = f"https://github.com/example/applecat.windows/releases/download/v{version}"
    files = [
        f"AppleCat-{version}-setup.exe",
        f"AppleCat-{version}-portable.zip",
    ]
    for name in files:
        if links.count(f"]({base}/{name})") != 1:
            sys.exit("Missing or repeated download for " + name)

# Old drafts do not cost a usable build. Never remove a newer draft or another kind of release.
def build(tag, draft=False, pre=True):
    return dict(tagName=tag, isDraft=draft, isPrerelease=pre)


versions = [build("v1.2.3-dev.7"), build("v1.2.3-dev.10"), build("v1.2.3-dev.9", draft=True),
            build("v1.2.3-dev.11"), build("v1.2.3-dev.8"), build("v1.2.3-dev.12", draft=True),
            build("v1.3.0-dev.1", draft=True), build("v1.2.2", pre=False), build("v1.2.2-dev.4", draft=True),
            build("v1.2.2-dev.6", pre=False), build("other-dev.1", draft=True),
            build("v1.2.3-dev.11", draft=True), build("v1.2.2-dev.5", draft=True, pre=False)]
result = subprocess.run([sys.executable, str(pathlib.Path(__file__).with_name("release.py")), "old-builds", "1.2.3-dev.11"],
                        input=json.dumps(versions), text=True, capture_output=True, timeout=30)
if result.returncode or sorted(result.stdout.splitlines()) != ["v1.2.2-dev.4", "v1.2.3-dev.7", "v1.2.3-dev.9"]:
    sys.exit("Keep the newest three published development builds and remove only older development drafts.")
