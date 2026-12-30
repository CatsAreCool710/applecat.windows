#!/usr/bin/env python3
"""Versions and their notes, all from CHANGELOG.md.

    release.py check          Is the changelog in order? CI asks this too.
    release.py 0.2.0          Dates the newest section as 0.2.0, and commits that.
    release.py next 0.3.0     Starts the section for the version after it, and commits that.
    release.py notes          The newest section's text, for the page of a release.
    release.py dev-notes REV  What the newest section has gained since REV, and all of it, for a development build.
    release.py old-builds V   Names old development builds and drafts in the release list on standard input.

The notes are what people see on the page of a release, in AppleCat before it updates, and
under What's new after it. So a version without notes, or with an odd section, is refused.
"""

import datetime
import json
import os
import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LOG = ROOT / "CHANGELOG.md"
PROPS = ROOT / "Directory.Build.props"
KINDS = ["Added", "Changed", "Removed", "Fixed", "Security"]
VERSION = re.compile(r"\d+\.\d+\.\d+")
HEAD = re.compile(r"^## \[([^\]\n]+)\] ?(.*)$", re.M)


def fail(text):
    sys.exit("release.py: " + text)


def git(*words):
    return subprocess.run(["git", *words], cwd=ROOT, check=True, capture_output=True, text=True, encoding="utf-8").stdout.strip()


def write(path, text):
    path.write_text(text, encoding="utf-8", newline="\n")


def sections(text):
    heads = list(HEAD.finditer(text))
    return [(h[1], h[2], text[h.end():(heads[i + 1].start() if i + 1 < len(heads) else len(text))].strip()) for i, h in enumerate(heads)]


def program_version():
    return re.search(r"<Version>(.*?)</Version>", PROPS.read_text(encoding="utf-8"))[1]


def number(version):
    return tuple(int(n) for n in version.split("."))


def check():
    """Returns the newest section, once everything is in order."""
    found = sections(LOG.read_text(encoding="utf-8"))
    if not found:
        fail("CHANGELOG.md has no versions")
    for i, (version, date, body) in enumerate(found):
        if not VERSION.fullmatch(version):
            fail(f"[{version}] isn't a version such as 0.2.0")
        if i and number(version) >= number(found[i - 1][0]):
            fail(f"{version} has to be older than {found[i - 1][0]}, which is above it")
        if date == "Unreleased":
            if i:
                fail(f"{version} is unreleased, but not the newest")
        else:
            try:
                datetime.date.fromisoformat(date.removeprefix("- "))
            except ValueError:
                fail(f"{version} needs a date such as - 2026-12-31, or Unreleased")
        kinds = re.findall(r"^### (.*)$", body, re.M)
        if [k for k in KINDS if k in kinds] != kinds:
            fail(f"{version}: the headings are {', '.join(KINDS)}, each once and in this order")
        if date != "Unreleased" and not re.search(r"^- ", body, re.M):
            fail(f"{version} says nothing")
        if empty := [k for k, rest in re.findall(r"^### (.*)\n+(.*)", body, re.M) if not rest.startswith("- ")]:
            fail(f"{version}: nothing is under {empty[0]}")
    if found[0][0] != program_version():
        fail(f"the newest section is {found[0][0]}, but Directory.Build.props has {program_version()}")
    return found[0]


def clean_dev():
    if git("branch", "--show-current") != "dev":
        fail("switch to dev first")
    if git("status", "--porcelain"):
        fail("commit or put away your changes first")


def commit(message):
    git("add", LOG.name, PROPS.name)
    git("commit", "-m", message)
    print(git("log", "--oneline", "-1"))


def set_version(version):
    write(PROPS, re.sub(r"<Version>.*?</Version>", f"<Version>{version}</Version>", PROPS.read_text(encoding="utf-8")))


def release(version):
    clean_dev()
    now, date, body = check()
    if date != "Unreleased":
        fail(f"{now} is released already. Start the one after it with: release.py next VERSION")
    if not re.search(r"^- ", body, re.M):
        fail("nothing is written under Unreleased")
    released = [v for v, _, _ in sections(LOG.read_text(encoding="utf-8"))[1:]]
    if released and number(version) <= number(released[0]):
        fail(f"{version} isn't newer than {released[0]}")
    text = LOG.read_text(encoding="utf-8")
    write(LOG, text.replace(f"## [{now}] Unreleased", f"## [{version}] - {datetime.date.today().isoformat()}", 1))
    set_version(version)
    check()
    commit(f"Release {version}")
    print("git switch main && git merge --no-ff dev && git switch dev && git merge --ff-only main && git push origin main")
    print("GitHub then builds and publishes it.")


def start_next(version):
    clean_dev()
    now, date, _ = check()
    if date == "Unreleased":
        fail(f"{now} isn't released yet")
    if number(version) <= number(now):
        fail(f"{version} isn't newer than {now}")
    text = LOG.read_text(encoding="utf-8")
    write(LOG, text.replace(f"## [{now}]", f"## [{version}] Unreleased\n\n## [{now}]", 1))
    set_version(version)
    commit(f"Start {version}")


def print_notes(body):
    version = os.environ.get("VERSION")
    if version:
        project = os.environ.get("GITHUB_REPOSITORY", "CatsAreCool710/applecat.windows")
        base = f"https://github.com/{project}/releases/download/v{version}"
        print("### Downloads\n")
        print(f"- [Installer for Windows]({base}/AppleCat-{version}-setup.exe)")
        print(f"- [Portable copy for Windows, with settings in its own folder]({base}/AppleCat-{version}-portable.zip)")
        print("\n---\n")
    print(body)


def dev_notes(since):
    _, date, body = check()
    parts = []
    if since:
        before = set(git("show", f"{since}:{LOG.name}").splitlines())
        gained = []
        for kind, lines in re.findall(r"^### (.*)\n+((?:- .*\n?)+)", body, re.M):
            new = [line for line in lines.splitlines() if line.startswith("- ") and line not in before]
            if new:
                gained.append(f"#### {kind}\n\n" + "\n".join(new))
        parts.append("### Since the last development build\n\n" + ("\n\n".join(gained) or "Nothing that you would notice."))
    if date == "Unreleased" and body:
        parts.append("### Everything new in the next version\n\n" + re.sub(r"^### ", "#### ", body, flags=re.M))
    print_notes("\n\n".join(parts) or "Nothing that you would notice.")


def old_builds(version):
    def number_of(value):
        match = re.fullmatch(r"v(\d+)[.](\d+)[.](\d+)-dev[.](\d+)", value)
        return tuple(map(int, match.groups())) if match else None

    current = number_of("v" + version)
    if not current:
        fail("expected a development build")
    builds = []
    for release in json.load(sys.stdin):
        tag = release["tagName"]
        build = number_of(tag)
        if not build or not release["isPrerelease"]:
            continue
        if release["isDraft"]:
            if build < current:
                print(tag)
        else:
            builds.append((build, tag))
    for build, tag in sorted(builds, reverse=True)[3:]:
        if build < current:
            print(tag)


def main(words):
    sys.stdout.reconfigure(encoding="utf-8", newline="\n")
    match words:
        case ["check"]:
            print("The changelog is in order, at " + check()[0])
        case ["old-builds", version]:
            old_builds(version)
        case ["notes"]:
            print_notes(check()[2])
        case ["dev-notes", *rest] if len(rest) < 2:
            dev_notes(rest[0] if rest else "")
        case ["next", version] if VERSION.fullmatch(version):
            start_next(version)
        case [version] if VERSION.fullmatch(version):
            release(version)
        case _:
            sys.exit(__doc__)


main(sys.argv[1:])
