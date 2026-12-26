# Working on AppleCat

## Setting up

You need Windows, the .NET 11 SDK, and [AppleCat.Irc](../applecat.irc) in a folder named `applecat.irc` beside this one. After cloning, run this once in Git Bash:

```sh
scripts/setup-dev.sh
```

It turns on the hooks and switches to `dev`. The hooks also use [gitleaks](https://github.com/gitleaks/gitleaks) and [shellcheck](https://www.shellcheck.net) when they are installed.

## Where things go

- **`AppleCat.Irc`**, its own repository: IRC itself.
- **`src/AppleCat.Core`**: everything AppleCat does apart from its window: conversations, settings, history, commands, what is spoken and in what words. No interface code and no Windows code, so that another interface can use it.
- **`src/AppleCat`**: the window, and what only Windows has.

If it can be tested without a window, it belongs in the model.

## Branches

- **`dev`** is where work happens. Larger changes get a branch from it, named for the change, such as `feat/uploads`.
- **`main`** is stable. It only takes merges from `dev`, and only when `scripts/check.sh` passes and someone has used the result with a screen reader and without one.

## Commits

One change per commit, with its tests. Messages are [Conventional Commits](https://www.conventionalcommits.org), with a first line of 72 characters at most, such as `feat(history): search by date`.

Types: `feat` `fix` `perf` `refactor` `docs` `test` `build` `ci` `chore` `style` `revert`.

A change that people would notice also gets a line in `CHANGELOG.md`, in the same commit.

## Checks

- **Before a commit:** not on `main`, no secrets, private files or build output, C# formatted, and a good message.
- **Before a push:** `scripts/check.sh`, which also builds without warnings and runs every test. `main` and `dev` can't be rewritten or deleted.

## Rules for the interface

- Everything works with the keyboard, with a mouse, and with a screen reader.
- Focus moves only when the user moves it. New messages never move anyone's place.
- A name says what something is, with nothing repeated and no hints on how to use it.
- What is shown by color is also shown or said another way. Colors come from `Theme`.
- Every action is in the list in `MainWindow.Actions.cs`, which gives it a menu item and keys that can be changed. No keys with Ctrl and Alt together.
- Long lists are a `RowList`, so that only the rows on screen exist.
- No code from other IRC programs. Specifications and observed behavior are fine.
- Names in examples and tests are reserved ones, such as `irc.example.org`. No real people, servers or passwords.

## Releases

1. On `dev`, set `Version` in `Directory.Build.props` and date the section in `CHANGELOG.md`, in one commit: `chore: release X.Y.Z`.
2. Merge it: `git switch main && git merge --no-ff dev`.
3. Tag it: `git tag -a vX.Y.Z -m "X.Y.Z"`.
4. Bring `dev` along: `git switch dev && git merge main`.

## License

Every source file starts with the notice of the GNU General Public License, version 3 or later. `scripts/headers.sh --add` writes it into new files, and the commit hook checks for it. What you contribute is under the same license.
