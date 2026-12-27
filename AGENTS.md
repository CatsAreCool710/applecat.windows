# Notes for coding agents

Read [README.md](README.md) and [CONTRIBUTING.md](CONTRIBUTING.md) first. Their rules hold for every change.

- Never start AppleCat, open its windows or write tests that do. The maintainer tests the interface. Say plainly that it wasn't tried.
- Work and commit on `dev`. Push, merge into `main`, tag or open pull requests only when the maintainer asks.
- Never bypass the hooks with `--no-verify`. Fix what they report.
- Run `scripts/check.sh` before saying something is done, and say plainly what you did not test.
- A failing test is a finding. Fix its cause; don't loosen it or rerun until it passes.
- Leave nothing running. Build with `-nodeReuse:false -p:UseSharedCompilation=false`, and with `-m:` and the number from `git config applecat.jobs` when it is set.
- Ask before connecting to a public network or someone's bouncer.
- Never name other IRC clients in code, tests, documents or commit messages. Say what something does instead.
