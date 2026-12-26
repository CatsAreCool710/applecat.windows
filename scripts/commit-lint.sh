#!/bin/sh
# Checks that commit messages are Conventional Commits
# (https://www.conventionalcommits.org).
#
#   scripts/commit-lint.sh --file FILE   one message: the commit-msg hook
#   scripts/commit-lint.sh RANGE         every commit in a range
set -eu

pattern='^(feat|fix|perf|refactor|docs|test|build|ci|chore|style|revert)(\([a-z0-9._/-]+\))?!?: [^ ]'
longest=72

check() {
    case "$1" in
        "Merge "* | "Revert "* | "fixup! "* | "squash! "* | "amend! "*) return 0 ;;
    esac
    printf '%s\n' "$1" | grep -Eq "$pattern" && [ "${#1}" -le "$longest" ]
}

if [ "${1:-}" = --file ]; then
    subject=$(grep -v '^#' "$2" | grep -m 1 . || true)
    check "$subject" || bad="  $subject"
else
    # On its own line, so that a range git doesn't know is an error, not a pass.
    commits=$(git log --no-merges --format='%h %s' "$1")
    bad=$(printf '%s\n' "$commits" | while read -r commit subject; do
        [ -z "$commit" ] || check "$subject" || echo "  $commit $subject"
    done)
fi

if [ -n "${bad:-}" ]; then
    cat >&2 <<END
Not a Conventional Commit, or longer than $longest characters:
$bad
Write TYPE(SCOPE): what changed. The scope can be left out. For example:
  feat(history): ask for messages around a point
  fix: keep the nick after a bouncer reconnects
Types: feat fix perf refactor docs test build ci chore style revert.
A ! before the colon marks a change that breaks saved settings or history.
END
    exit 1
fi
