#!/bin/sh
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

if [ ! -d ../applecat.irc/src ]; then
    echo "check: the IRC library has to be beside this folder, in applecat.irc." >&2
    exit 1
fi

if has gitleaks; then gitleaks git . --no-banner --redact --log-level warn; fi
if has shellcheck; then shellcheck scripts/*.sh .githooks/*; fi
scripts/commit-lint.sh HEAD

# Leaves nothing running afterwards, and leaves the computer some room.
export MSBUILDDISABLENODEREUSE=1
quiet="-maxcpucount:4 -p:UseSharedCompilation=false -verbosity:quiet -nologo"

dotnet restore --locked-mode -verbosity:quiet
dotnet format --verify-no-changes --no-restore
# shellcheck disable=SC2086 # Several options.
dotnet build --no-restore --configuration Release $quiet
"$(find tests/AppleCat.Tests/bin/Release -name AppleCat.Tests.exe | head -n 1)"
echo "check: all good"
