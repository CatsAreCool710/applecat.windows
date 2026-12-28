# On Linux and the Mac

AppleCat is also there for Linux, for the desktop and for the terminal, and for the Mac. They are newer than the one for Windows and less tried. This guide is written for Windows. Commands, settings and what they do are the same everywhere, and so are scripts. A plugin can be for some systems only, and AppleCat says so.

## Getting it

- **Linux:** there are [development builds](https://github.com/CatsAreCool710/applecat.linux/releases), and [packages for Arch Linux](https://github.com/CatsAreCool710/applecat-pkgbuilds). [How to install them](https://github.com/CatsAreCool710/applecat.linux#installing) is in its readme.
- **Mac:** there is no download yet. [Its readme](https://github.com/CatsAreCool710/applecat.mac#building-it) says how to build it.

Neither updates itself. On Linux your package manager does, or you download the new one.

## What is different

- **Keys on the Mac:** Command in place of Ctrl, and Option in place of Alt. Some belong to the Mac, so Command+Shift+M goes to the messages, and Command+Shift+F is full screen.
- **F1** lists the commands there, and doesn't open this guide.
- **Passwords:** the key to them is in your keychain on the Mac, and in the keyring of your desktop on Linux. Without either, they are forgotten when AppleCat closes, and it says so.
- **Settings and history** are in `~/Library/Application Support/AppleCat` on the Mac. On Linux they are in `~/.local/share/applecat`.
- **The system's own voice,** which this guide calls the Windows voice, is the Mac's own there, and comes from Speech Dispatcher on Linux.
- **Not there yet:** suggestions while you type, pictures inside the message list, icons for joins and other events, and selecting several messages. On Linux also spell checking and the icon in the tray.

## In the terminal

`applecat-cli` is AppleCat for the Linux terminal. New messages are lines above the one you type in, and nothing changes afterwards, so it reads well with a screen reader.

    [(status)] /connect Libera.Chat
    [(status)] /join #cats
    [#cats] Hello!

Everything is a command there. `/help` lists them, `/set` the settings and `/shortcuts` the keys. Tab completes nearly everything.

## Screen readers

- **Orca and Cthulhu** on the Linux desktop: a program read what Orca would say, and that was right. It has hardly been heard yet, and Cthulhu hasn't been tried.
- **Fenrir** in the terminal: not tried yet.
- **VoiceOver** on the Mac: only just begun.

If you do, please [say how it went](troubleshooting).
