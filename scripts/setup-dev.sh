#!/bin/sh
# Run once after cloning (on Windows, in Git Bash): turns on the hooks and
# goes to dev.
set -eu
cd "$(dirname "$0")/.."
git config core.hooksPath .githooks
git config pull.ff only
git config fetch.prune true
[ "$(git symbolic-ref --quiet --short HEAD)" = dev ] || git switch dev
for tool in dotnet gitleaks shellcheck actionlint; do
    command -v "$tool" >/dev/null 2>&1 || echo "Not installed: $tool"
done
echo "Ready. Hooks are on."
