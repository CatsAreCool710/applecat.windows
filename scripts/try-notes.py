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
