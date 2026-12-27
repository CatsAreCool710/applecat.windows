# AppleCat

An IRC client for Windows that works as well with a screen reader as without one. It is written in C# with WPF, on top of its own IRC library, [AppleCat.Irc](../applecat.irc).

Status: the first version is written. Its logic is tested automatically, partly against a real Ergo server. The window is only tested by hand, and ZNC and soju haven't been tried yet.

## Running it

It needs 64-bit Windows 10 (version 1809 or later) or 11, the .NET 11 SDK, and the `applecat.irc` folder beside this one.

```powershell
dotnet run --project src/AppleCat
```

Settings, history and errors are kept in `%APPDATA%\AppleCat`. To keep them elsewhere, add `-- --data FOLDER`. Passwords are encrypted by Windows, for your user on that computer only.

A copy with a folder named `Data` beside `AppleCat.exe` is portable and keeps everything there. Create portable copy, in the AppleCat menu, makes one with your settings and history. Passwords have to be typed again on another computer.

`scripts/pack.sh` makes an installer and a portable zip, both with .NET in them. It hasn't been tried yet.

## What it does

- **Networks:** the common ones are in the list from the start. Several at once, with password or certificate login, SOCKS5 and HTTP proxies, ZNC and soju, and reconnecting by itself.
- **Conversations:** channels and private chats, each with its own unsent text, unread count and notification choice.
- **Messages:** replies, reactions, deleting, formatting, links and typing notices, where the server has them. Replies can name and quote what they answer for those whose programs don't show it.
- **Typing:** suggestions for commands, @nicks, #channels and :emoji, and tab completion for nearly everything.
- **Notifications:** from Windows, with a box to reply, Mark as read and Mute for 1 hour. For mentions and private messages, and if you want for kicks, friends, reactions, lost connections or every message in a channel.
- **Channel tools:** bans and quiets by nick, host, account or domain, for a time or for good, and ignoring by level, text, channel or time.
- **Windows and levels:** every line has levels, such as MSGS, JOINS and HILIGHT. They decide what is shown, spoken and counted as unread, and a window of your own can collect the lines of any of them.
- **Times:** before or after each line, in your own format, on screen and in speech.
- **Sounds:** 54 events, each with a sound that can be turned off or replaced, and protection against floods.
- **History and logs:** kept on this computer and searchable, and written to text files if you want: one for each conversation, network or everything, in folders and with names of your choice, starting anew by the hour, day, week, month, year or size. More logs can take only some lines, such as mentions. AppleCat starts where you left off. Servers and bouncers that keep messages fill in what was missed.
- **Speech:** through NVDA, JAWS and others, or Narrator, with a choice of what is spoken and in which words and order, also for each network and conversation. Everything is, except in channels that aren't open. The Windows voice speaks only if you turn it on.
- **Encryption:** FiSH keys for channels and private chats, and Off-the-Record (OTR) for private chats, with proof of who is there. What is said there stays out of files, notifications and scripts unless you choose otherwise.
- **Files:** sent to servers that take them, by pasting, dropping or from the menu. Or straight to a person and from one (DCC), going on where a broken transfer stopped.
- **Quiet:** Do not disturb, for a time or until you turn it off, and filters, sounds, notifications and speech for each conversation.
- **Scripts and plugins:** in [JavaScript and C#](docs/scripting.md), with commands, settings, menu items and keys of their own.
- **Easier to see and hear:** a font for low vision, thicker focus outlines, full contrast, sound names in the status bar, reminders for what waits, and roles such as op or bot in speech and the nick list.
- **Look:** light, dark, or the Windows contrast theme, with text of any size, three layouts for messages, and your choice of spacing and colors.

Alt+1 to Alt+0, Alt+Q to Alt+P and Alt+A to Alt+; go to windows 1 to 30, Ctrl+1 to Ctrl+0 say the newest ten messages, and Ctrl+Q goes to the last private chat.

F1 lists the commands and Shift+F1 the keys. Keys can be changed in the settings.

A file between people goes over a direct connection, so each of you learns the other's address, and one of you must be able to accept connections. By default they connect to you if your address can be reached from everywhere, and otherwise you to them. Direct chats and encrypted transfers (SDCC) aren't supported.

Not included yet: link previews, and opening `irc:` links from other programs without setting that up yourself.

## Tests

```sh
scripts/check.sh
```

This runs every check and test, and opens no window. Tests against a real [Ergo](https://github.com/ergochat/ergo) server run when `APPLECAT_ERGO` holds the path of its program. They start it for themselves, where only this computer can reach it, and are skipped otherwise.

See [CONTRIBUTING.md](CONTRIBUTING.md) for how it is put together, and [CHANGELOG.md](CHANGELOG.md) for what changed.

## Other people's work in it

- [Tolk](https://github.com/dkager/tolk) by Davy Kager, for reaching screen readers: LGPL 3.
- The [NVDA controller client](https://github.com/nvaccess/nvda) by NV Access: LGPL 2.1.
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) and [Microsoft.Data.Sqlite](https://learn.microsoft.com/dotnet/standard/data/sqlite/): MIT. SQLite itself is in the public domain.
- [libotr](https://otr.cypherpunks.ca/), and [libgcrypt and libgpg-error](https://gnupg.org/) which it needs, for Off-the-Record: LGPL 2.1. [Where these files are from](src/AppleCat/native/README.md).
- [Bouncy Castle](https://www.bouncycastle.org/) for FiSH, and [MimeMapping](https://github.com/zone117x/MimeMapping) for the kinds of files: MIT.
- [Jint](https://github.com/sebastienros/jint) by Sebastien Ros, for scripts: BSD 2-Clause.
- [Atkinson Hyperlegible](src/AppleCat/Fonts/OFL.txt), a font by the Braille Institute: SIL Open Font License 1.1.
- The [Windows Community Toolkit](https://github.com/CommunityToolkit/WindowsCommunityToolkit), for notifications: MIT.
- [NAudio](https://github.com/naudio/NAudio) by Mark Heath, for playing sounds: MIT.
- The [sounds](src/AppleCat/Sounds/README.md) by Jeremiah Ticket and Storm Dragon: WTFPL, and some GPL 3 or later.
- [Unicode's names for emoji](src/AppleCat.Core/Data/README.md): Unicode License.

## License

Copyright (C) 2026 Jeremiah Ticket.

AppleCat is free software under the [GNU General Public License](LICENSE), version 3 or, at your option, any later version. It comes without any warranty. The libraries and sounds that come with it have licenses of their own, listed above.
