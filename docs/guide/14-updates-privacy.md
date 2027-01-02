# Updates and privacy

## Updates

AppleCat looks for a new version once a day, or as often as you choose on the General page of Settings, under Updates. It shows what is new, with a heading for each part, and asks before it installs anything. A portable copy updates itself in the same way. If you started AppleCat with `--data` and another folder, it exits to update. Start it with that folder again when Setup is done.

The new version is written completely before it takes the place of the old one. When something goes wrong, you still have the version from before. If the computer goes off at the very moment they change places and AppleCat doesn't start, run Setup again. It puts that right.

For a portable copy, choose its folder in Setup. Setup finishes the update, and the copy stays portable and keeps its settings and history. When AppleCat is installed on that computer too, Setup doesn't ask for a folder. Then unpack the zip with the portable copy over the old one instead. That also leaves what is in the `Data` folder as it is.

A development build updates to the next development build, and a finished release to the next release. Update AppleCat to, on the same tab, changes that, and so does `/set update_channel dev` or `stable`. Development builds have the newest changes and may have bugs. `/update` looks for a new version right away, as Check for updates in the Help menu does. `/update -install` installs it, and `/update -skip` leaves that version out.

Scripts and plugins have a check of their own there: never, when AppleCat starts, every day or every week. When some of yours have a newer version, you are told which. Update them in Scripts and plugins, or with `/script update` and `/plugin update`.

When looking for updates hasn't worked for two weeks, AppleCat tells you once, with the reason.

Setup in the AppleCat menu has one check box for both, once a day or never. When you chose something else in Settings, the check box says what, and nothing changes unless you change it there.

## Checking a download

GitHub signs which repository, workflow and commit made each download. With the [GitHub CLI](https://cli.github.com) you can check that before you start one. Put the name of the file in place of FILE, and type this on one line:

    gh attestation verify FILE --repo CatsAreCool710/applecat.windows --signer-workflow CatsAreCool710/applecat.windows/.github/workflows/dev.yml --source-ref refs/heads/dev

That is for development builds. For a finished release, type `release.yml` in place of `dev.yml`, and `refs/heads/main` in place of `refs/heads/dev`.

The file `SHA256SUMS` beside the downloads has their checksums. They only show whether a download was damaged on its way.

## What others can see

- The network sees your address, and on many networks others do too. Some hide it once you are logged in.
- Programs of others can ask which program you use and what time it is there. You choose the answers under Defaults, Default messages in Settings, or turn them off.
- Others see that you are typing, on servers that pass it on. Send typing notifications, under Privacy and security in Settings, turns that off.
- When you turn on titles or pictures of links, or pictures of people and networks, the sites that have them see your address, or that of your proxy.
- AppleCat itself sends nothing about you to anyone. It asks GitHub for updates, and the AppleCat website for the list of scripts and plugins.

## A portable copy on someone else's computer

Windows remembers what is in the menu of a program's taskbar button. So in a portable copy that menu has no recent buffers, unless you turn that on in the copy itself, under Appearance, Lists and bars in Settings, or with `/set icon_menu_portable on`. When the copy exits, its menu and notifications are taken away.

## What is kept

Settings and history are in `%APPDATA%\AppleCat`, or in the `Data` folder of a portable copy. Passwords and keys are encrypted by Windows, for you on that computer.

In a portable copy, you can choose how its saved passwords are protected. It is on the Encryption tab under Privacy and security in Settings, and `/set secret_storage`:

- **In AppleCat's folder** (`folder`): they work wherever the copy goes, for anyone who has it. A portable copy starts with this.
- **Locked with a password** (`password`): they work wherever the copy goes, and AppleCat asks for a password of your own at each start. If you forget it, the saved passwords are lost. This is the safest for a USB stick, which can get lost.
- **With Windows** (`windows`): they work for your user on this computer. Anywhere else, you type them again. Passwords saved by an older version are kept this way until you change it.

Choose on the computer where the passwords work now. Your passwords stay, and you don't have to type them again.

If something goes wrong, `errors.log` in that folder tells what. Debug report, in About AppleCat, puts the latest errors together with versions and changed settings, without names, addresses or messages, so that you can copy it into a report. Nothing is sent by itself.
