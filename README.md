# AppleCat

An IRC client for Windows that works as well with a screen reader as without one. It is written in C# with WPF. Everything but the windows is in [AppleCat.Core](https://github.com/CatsAreCool710/applecat.core), and IRC itself in [AppleCat.Irc](https://github.com/CatsAreCool710/applecat.irc), which the versions for [Linux](https://github.com/CatsAreCool710/applecat.linux) and the [Mac](https://github.com/CatsAreCool710/applecat.mac) use too.

Status: the first version is written, and not released yet. Its logic is tested automatically, partly against a real Ergo server. The windows are tried out by hand. Much of the code is written with AI: see [How AppleCat is made](#how-applecat-is-made).

## Running it

Installers and portable copies are on the [releases page](https://github.com/CatsAreCool710/applecat.windows/releases). Under **Assets**, choose the file ending in `setup.exe` to install AppleCat or `portable.zip` to run it without installing.

Windows may say "Windows protected your PC" when you start the installer, because it isn't signed with a certificate that Windows knows. Check first that the file is ours. If it is, choose More info and then Run anyway. Leave SmartScreen on: it is there for all your other downloads.

GitHub signs which repository, workflow, and commit made each download. To check one, with the [GitHub CLI](https://cli.github.com):

```powershell
gh attestation verify FILE --repo CatsAreCool710/applecat.windows --signer-workflow CatsAreCool710/applecat.windows/.github/workflows/dev.yml --source-ref refs/heads/dev
```

That is for development builds. For a finished release, it is `release.yml` and `refs/heads/main`. `SHA256SUMS` beside the downloads only finds one that was damaged on its way, since whoever could change a file there could change that too.

To build it yourself, you need 64-bit Windows 10 (version 1809 or later) or 11, and the .NET 11 SDK. Get it with its libraries, which are submodules:

```powershell
git clone --recurse-submodules https://github.com/CatsAreCool710/applecat.windows
```

Then, in its folder:

```powershell
dotnet run --project src/AppleCat
```

Settings, history and errors are kept in `%APPDATA%\AppleCat`. To keep them elsewhere, add `-- --data FOLDER`. Passwords are encrypted by Windows, for your user on that computer only.

A copy with a folder named `Data` beside `AppleCat.exe` is portable and keeps everything there. Create portable copy, in the Tools menu, makes one with your settings and history. Saved passwords go along, so anyone who has the copy can use them. You can lock them with a password of your own instead, or have them work only on your computer.

`scripts/pack.sh` makes an installer and a portable zip, both with .NET in them. It needs [NSIS](https://nsis.sourceforge.io) 3, and HTML Help Workshop for the help file. The installer is for the current user and needs no administrator rights. It sets up `irc:` and `ircs:` links and `.applecat` packages, and asks about a desktop shortcut and starting with Windows. All but the shortcut can be changed in the settings. The uninstaller can delete your settings, history, passwords, scripts and plugins too, if you choose that.

## What it does

- **Getting started:** the first start asks for your nick, look, speech and sounds, all in one window.
- **Networks:** the common ones are in the list from the start. Several at once, with password or certificate login, SOCKS5 and HTTP proxies, and reconnecting by itself. Each has its own settings for nearly everything, from encoding and speed of sending to speech, sounds and logs.
- **Bouncers:** Bouncer, in the AppleCat menu, looks after soju and ZNC: their networks, channels, playback, certificates, modules and users.
- **Buffers:** channels, private chats, servers and buffers of your own, each with its own unsent text, unread count and notification choice.
- **Messages:** replies, reactions, deleting, formatting, links and typing notices, where the server has them. Replies can name and quote what they answer for those whose programs don't show it.
- **Typing:** suggestions for commands, @nicks, #channels and :emoji, and tab completion for nearly everything.
- **Notifications:** from Windows, with a box to reply, Mark as read and Mute for 1 hour. For mentions and private messages, and if you want for kicks, friends, reactions, lost connections or every message in a channel.
- **Channel tools:** bans and quiets by nick, host, account or domain, for a time or for good, all in one window with the topic and modes, and ignoring by level, text, channel or time.
- **IRCop tools:** logging in as an operator, server bans, moving and disconnecting users, announcements and statistics.
- **Levels:** every line has levels, such as MSGS, JOINS and HILIGHT. They decide what is shown, spoken and counted as unread, and a buffer of your own can collect the lines of any of them.
- **Times:** before or after each line, in your own format, on screen and in speech.
- **Sounds:** more than 70 events, each with a sound that can be turned off or replaced, protection against floods, sound profiles, your own too, and sound themes.
- **History and logs:** kept on this computer and searchable, and written to text files if you want: one for each buffer, network or everything, in folders and with names of your choice, starting anew by the hour, day, week, month, year or size. More logs can take only some lines, such as mentions. AppleCat starts where you left off. Servers and bouncers that keep messages fill in what was missed.
- **Speech:** through NVDA, JAWS and others, or Narrator, with a choice of what is spoken and in which words and order, also for each network and buffer. Everything is, except in channels that aren't open. The fallback voice, one of the voices of Windows, speaks only if you turn it on.
- **Encryption:** FiSH keys for channels and private chats, and Off-the-Record (OTR) for private chats, with proof of who is there. What is said there stays out of files, notifications and scripts unless you choose otherwise.
- **Files:** sent to servers that take them, by pasting, dropping or from the menu. Or straight to a person and from one (DCC), going on where a broken transfer stopped.
- **Quiet:** Do not disturb, for a time or until you turn it off, and filters, sounds, notifications and speech for each buffer.
- **Scripts and plugins:** in [JavaScript and C#](applecat.core/docs/scripting.md), with commands, settings, variables, menu items and keys of their own. They live in the `scripts` and `plugins` folders beside the settings. Packages of them, which end in `.applecat`, open with Enter in File Explorer: AppleCat shows what is in one, who made it and its license, and asks before it installs it. Some are ready in [applecat-plugins](https://github.com/CatsAreCool710/applecat-plugins), with `/np` and `/sysinfo`, and [applecat-scripts](https://github.com/CatsAreCool710/applecat-scripts).
- **Backup:** settings, scripts and history in one file, with passwords only if you protect it with one.
- **Accessibility:** a page of its own in the settings, with zoom, high contrast, bold text, shapes before nicks, thicker focus outlines, larger buttons, sound names in the status bar, a frame around the window for mentions, and the fallback voice. Atkinson Hyperlegible is a font for low vision and OpenDyslexic is one for people with dyslexia. Sounds remind you of what waits.
- **Look:** light, dark, or the Windows contrast theme, with zoom from 50% to 400%, four layouts for messages, one of them your own, and your choice of spacing, icons and colors.

Alt+1 to Alt+0, Alt+Q to Alt+P and Alt+A to Alt+Semicolon go to buffers 1 to 30, Ctrl+Shift+W gives a buffer its own window, F11 is full screen, Ctrl+1 to Ctrl+0 say the newest ten messages, copy them when pressed twice, and copy their link when pressed three times, and Ctrl+Q goes to the last private chat.

F1 opens the help file, Ctrl+Shift+/ lists the commands and Ctrl+/ the keyboard shortcuts, which can be changed in the settings.

A file between people goes over a direct connection, so each of you learns the other's address, and one of you must be able to accept connections. By default they connect to you if your address can be reached from everywhere, and otherwise you to them. Direct chats work the same way, and both can be encrypted (SDCC).


## Getting help

Report a problem on [GitHub](https://github.com/CatsAreCool710/applecat.windows/issues). You can also ask in [#applecat on irc.stormux.org](ircs://irc.stormux.org:6697/applecat). The channel is public. Don't post passwords there.

## Tests

```sh
scripts/check.sh
```

This runs every check and test, and opens no window. Tests against a real [Ergo](https://github.com/ergochat/ergo) server run when `APPLECAT_ERGO` holds the path of its program. They start it for themselves, where only this computer can reach it, and are skipped otherwise.

See [CONTRIBUTING.md](CONTRIBUTING.md) for how it is put together, and [CHANGELOG.md](CHANGELOG.md) for what changed.

## Other people's work in it

- [Tolk](https://github.com/dkager/tolk) by Davy Kager, for reaching screen readers: LGPL 3.
- The [NVDA controller client](https://github.com/nvaccess/nvda) by NV Access: LGPL 2.1.
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet): MIT.
- The [Windows Community Toolkit](https://github.com/CommunityToolkit/WindowsCommunityToolkit), for notifications: MIT.
- [NAudio](https://github.com/naudio/NAudio) by Mark Heath, for playing sounds: MIT.

What is in AppleCat.Core is listed [there](applecat.core/README.md).

## How AppleCat is made

Much of AppleCat's code and text is written with AI coding tools, mainly Claude, directed by its maintainer, a programmer who uses a screen reader every day and decides what goes in and how it works. Changes are built and tested automatically before they are committed, and the maintainer tries the program out by hand. Encryption uses established libraries, listed [there](applecat.core/README.md), and no ciphers of its own. The code has been audited with AI too, which doesn't replace an independent audit by people. There hasn't been one.

Even so, AI can get things wrong in ways that aren't obvious. If something is off, please [report it](https://github.com/CatsAreCool710/applecat.windows/issues). If software made with AI isn't for you, that's completely fine, and no hard feelings: there are plenty of other good IRC clients.

## License

Copyright (C) 2026 Jeremiah Ticket.

AppleCat is free software under the [GNU General Public License](LICENSE), version 3 or, at your option, any later version. It comes without any warranty. The libraries and sounds that come with it have licenses of their own, listed above.
