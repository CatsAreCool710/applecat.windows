# Working on AppleCat

## Setting up

You need Windows and the .NET 11 SDK. After cloning, run this once in Git Bash:

```sh
scripts/setup-dev.sh
```

It turns on the hooks, switches to `dev` and gets the libraries. The hooks also use [gitleaks](https://github.com/gitleaks/gitleaks) and [shellcheck](https://www.shellcheck.net) when they are installed.

## Where things go

The repositories, each with the next as a submodule:

- **`applecat.windows`**, **`applecat.linux`** and **`applecat.mac`**: what people see, and what only that system has. The one for Linux has the terminal version too.
- **`applecat.core`**: everything AppleCat does apart from its windows: conversations, settings, history, commands, sounds, what is spoken and in what words. No interface code and no code for only one system.
- **`applecat.irc`**: IRC itself. It knows nothing about AppleCat.

If it can be tested without a window, it belongs in the core. If any IRC program could use it, it belongs in the IRC library.

A change in a library is committed in the library first, on its `dev`. Then the new commit of the submodule is committed in the repository that uses it.

To keep builds from taking the whole processor, `git config applecat.jobs 4` lets the scripts use four at a time. `git config applecat.makensis PATH` and `applecat.hhc` say where NSIS and HTML Help Workshop are, when they aren't in their usual places.

## Branches

- **`dev`** is where work happens. Larger changes get a branch from it, named for the change, such as `feat/uploads`.
- **`main`** is stable. It only takes merges from `dev`, and only when `scripts/check.sh` passes and someone has used the result with a screen reader and without one.

## Commits

One change per commit, with its tests. The first line is a plain sentence of 72 characters at most that says what changes for someone, such as `Read messages from server windows only when asked to` or `Keep the place in a list when it changes`. Then comes an empty line, and why it was changed and how it was tried.

A change that people would notice also gets a line in `CHANGELOG.md`, in the same commit: at the top of its heading, so that the newest comes first. The headings are Added, Changed, Removed, Fixed and Security, in this order. Fixed is only for what was wrong in a build that people could have.

## Checks

- **Before a commit:** not on `main`, no secrets, private files or build output, C# formatted, and a good message.
- **Before a push:** `scripts/check.sh`, which also builds without warnings and runs every test. `main` and `dev` can't be rewritten or deleted.

## Rules for the interface

- Everything works with the keyboard, with a mouse, and with a screen reader.
- Focus moves only when the user moves it. New messages never move anyone's place.
- A name says what something is, with nothing repeated and no hints on how to use it.
- What is shown by color is also shown or said another way. Colors come from `Theme`.
- Every action is in the list in `ChatWindow.Actions.cs`, which gives it a menu item and keys that can be changed. No keys with Ctrl and Alt together.
- Long lists are a `RowList`, so that only the rows on screen exist.
- No code from other IRC programs. Specifications and observed behavior are fine.
- Names in examples and tests are reserved ones, such as `irc.example.org`. No real people, servers or passwords.

## Releases

`CHANGELOG.md` is where every version's notes come from: the page of the release, what AppleCat shows before it updates, and What's new. `scripts/release.py check` says whether it is in order.

1. On `dev`: `python scripts/release.py X.Y.Z` dates the newest section and commits it.
2. `git switch main && git merge --no-ff dev && git switch dev && git merge --ff-only main && git push origin main`. The hook checks that `dev` has the merge before `main` goes up. GitHub builds the installer and the portable copy, and publishes them as `vX.Y.Z`. For 0.1.0, also set the plugins and scripts in the site workflow of [applecat-site](https://github.com/CatsAreCool710/applecat-site) to `main`.
3. On `dev`, run `python scripts/release.py next X.Y.Z` with the version after it.

To build the files of a release again and compare them with what people download, get that commit with its submodules and the version of the .NET SDK that its build on GitHub used, and run `APPLECAT_VERSION=X.Y.Z scripts/pack.sh`. `AppleCat.dll`, `AppleCat.Core.dll` and `AppleCat.Irc.dll` are the same, whatever the folder is. The installer and the zip have times in them, so compare what is in them.

Every push to `dev` that changes the program, and not only documents or tests, makes a development build, `X.Y.Z-dev.N`, for those who chose them. X.Y.Z is the version that is being worked on, and N the number of commits, so each number is one commit. `scripts/version.sh` tells it, and `scripts/pack.sh` uses the same one here.

## License

Every source file starts with the notice of the GNU General Public License, version 3 or later. `scripts/headers.sh --add` writes it into new files, and the commit hook checks for it. What you contribute is under the same license.
