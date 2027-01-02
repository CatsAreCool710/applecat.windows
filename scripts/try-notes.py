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

import datetime
import json
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile


def notes(version, *args):
    env = dict(os.environ, VERSION=version, GITHUB_REPOSITORY="example/applecat.windows")
    return subprocess.run([sys.executable, str(pathlib.Path(__file__).with_name("release.py")), *args],
                          env=env, text=True, encoding="utf-8", capture_output=True, check=True, timeout=30).stdout


for command, version in [(("notes",), "1.2.3"), (("dev-notes",), "1.2.3-dev.11")]:
    text = notes(version, *command)
    links, rule, body = text.partition("\n\n---\n\n")
    if not rule or not links.startswith("### Downloads\n\n") or (command == ("notes",) and body != notes("", *command)):
        sys.exit("The downloads must come first, followed by all the notes.")
    base = f"https://github.com/example/applecat.windows/releases/download/v{version}"
    files = [
        f"AppleCat-{version}-setup.exe",
        f"AppleCat-{version}-portable.zip",
    ]
    for name in files:
        if links.count(f"]({base}/{name})") != 1:
            sys.exit("Missing or repeated download for " + name)

# Each line is told by the build that had it first, and a build without news isn't told of.
with tempfile.TemporaryDirectory(prefix="applecat-notes-") as folder:
    root = pathlib.Path(folder)
    env = {k: v for k, v in os.environ.items() if not k.startswith("GIT_") and k != "VERSION"}

    def run(*words):
        return subprocess.run(words, cwd=root, env=env, text=True, encoding="utf-8", capture_output=True, check=True, timeout=30).stdout

    def commit(added, fixed, tag=""):
        text = "# Changelog\n\n## [0.2.0] Unreleased\n\n### Added\n\n" + added + "\n### Fixed\n\n" + fixed
        (root / "CHANGELOG.md").write_text(text + "\n## [0.1.0] - 2026-01-01\n\n### Added\n\n- Old\n", encoding="utf-8", newline="\n")
        run("git", "add", "-A")
        run("git", "-c", "user.name=AppleCat tests", "-c", "user.email=tests@example.org", "-c", "commit.gpgsign=false", "commit", "-q", "--allow-empty", "-m", "Change")
        if tag:
            run("git", "tag", tag)
        return run("git", "rev-parse", "HEAD").strip(), run("git", "log", "-1", "--format=%cs").strip()

    (root / "scripts").mkdir()
    shutil.copy(pathlib.Path(__file__).with_name("release.py"), root / "scripts")
    (root / "Directory.Build.props").write_text("<Version>0.2.0</Version>", encoding="utf-8")
    run("git", "init", "-q")
    first, day = commit("- One\n", "- Two\n")
    (root / "scripts" / "builds.txt").write_text(f"# Before\n0.2.0-dev.1 {first}\n0.1.0-dev.9 {first}\n", encoding="utf-8")
    commit("- One\n", "- Two\n", "v0.2.0-dev.2")
    commit("- Three\n- One\n", "- Two\n", "v0.2.0-dev.10")
    commit("- Three\n- One\n", "- Four\n- Two\n")
    tool = (sys.executable, "scripts/release.py")
    old = "## [0.1.0] - 2026-01-01\n\n### Added\n\n- Old\n"
    builds = f"## [0.2.0-dev.10] - {day}\n\n### Added\n\n- Three\n\n## [0.2.0-dev.1] - {day}\n\n### Added\n\n- One\n\n### Fixed\n\n- Two\n"
    told = run(*tool, "news", "0.2.0-dev.11")
    if told != f"# Changelog\n\n## [0.2.0-dev.11] - {day}\n\n### Fixed\n\n- Four\n\n{builds}\n{old}":
        sys.exit("What's new must tell each change by its build:\n" + told)
    if "## [0.2.0] Unreleased\n\n### Fixed\n\n- Four\n" not in run(*tool, "news"):
        sys.exit("What isn't in a build yet must be told as unreleased.")
    if run(*tool, "dev-notes").split("\n\n", 1)[1] != "### Fixed\n\n- Four\n\n" + builds:
        sys.exit("The page of a build must have the builds before it.")

# Old drafts do not cost a usable build. Never remove a newer draft or another kind of release.
def build(tag, draft=False, pre=True, published="2026-01-01T00:00:00Z"):
    return dict(tagName=tag, isDraft=draft, isPrerelease=pre, publishedAt=published)


versions = [build("v1.2.3-dev.7"), build("v1.2.3-dev.10"), build("v1.2.3-dev.9", draft=True),
            build("v1.2.3-dev.11"), build("v1.2.3-dev.8"), build("v1.2.3-dev.12", draft=True),
            build("v1.3.0-dev.1", draft=True), build("v1.2.2", pre=False), build("v1.2.2-dev.4", draft=True),
            build("v1.2.2-dev.6", pre=False), build("other-dev.1", draft=True),
            build("v1.2.3-dev.11", draft=True), build("v1.2.2-dev.5", draft=True, pre=False)]
result = subprocess.run([sys.executable, str(pathlib.Path(__file__).with_name("release.py")), "old-builds", "1.2.3-dev.11"],
                        input=json.dumps(versions), text=True, capture_output=True, timeout=30)
if result.returncode or sorted(result.stdout.splitlines()) != ["v1.2.2-dev.4", "v1.2.3-dev.7", "v1.2.3-dev.9"]:
    sys.exit("Keep the newest three published development builds and remove only older development drafts.")

# Packages elsewhere can still name a build of today.
now = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
versions = [build(f"v1.2.3-dev.{n}", published=now if n > 2 else "2026-01-01T00:00:00Z") for n in range(1, 8)]
result = subprocess.run([sys.executable, str(pathlib.Path(__file__).with_name("release.py")), "old-builds", "1.2.3-dev.7"],
                        input=json.dumps(versions), text=True, capture_output=True, timeout=30)
if result.returncode or sorted(result.stdout.splitlines()) != ["v1.2.3-dev.1", "v1.2.3-dev.2"]:
    sys.exit("Keep the development builds of the last two days.")
