# On Linux and the Mac

AppleCat is also there for Linux, for the desktop and for the terminal, and for the Mac. This guide is written for Windows. Commands, settings and what they do are the same everywhere, and so are scripts. A plugin can be for some systems only, and AppleCat says so.

## Getting it

- **Linux:** there are [development builds](https://github.com/CatsAreCool710/applecat.linux/releases), and [packages for Arch Linux](https://github.com/CatsAreCool710/applecat-pkgbuilds). [How to install them](https://github.com/CatsAreCool710/applecat.linux#installing) is in its readme.
- **Mac:** there is no download yet. [Its readme](https://github.com/CatsAreCool710/applecat.mac#building-it) says how to build it.

Neither updates itself. On Linux your package manager does, or you download the new one.

## What is different

- **Keys on the Mac:** Command in place of Ctrl, and Option in place of Alt. Some belong to the Mac, so Command+Shift+M goes to the messages, and Command+Shift+F is full screen.
- **F1** lists the commands there, and doesn't open this guide.
- **Passwords:** the key to them is in your keychain on the Mac, and in the keyring of your desktop on Linux. Where there is no keyring, such as on a server, systemd protects the key if it can. Without any of these, they are forgotten when AppleCat closes, and it says so.
- **Settings and history** are in `~/Library/Application Support/AppleCat` on the Mac. On Linux they are in `~/.local/share/applecat`.
- **The system's own voice,** which this guide calls the Windows voice, is the Mac's own there, and comes from Speech Dispatcher on Linux.
- **Not there yet:** suggestions while you type, pictures inside the message list, icons for joins and other events, and selecting several messages. On Linux also spell checking and the icon in the tray.

## In the terminal

`applecat-cli` is AppleCat for the Linux terminal. It takes the whole screen: the topic at the top, then the messages, a status bar, and the line you type in. Windows can be split above and beside each other.

`/set terminal_layout plain` only writes new messages above the line you type in, and nothing changes afterwards, which can be easier with a screen reader. `/set terminal_layout windows` goes back.

    [(status)] /connect Libera.Chat
    [(status)] /join #cats
    [#cats] Hello!

Everything is a command there. `/help` lists them, `/set` the settings and `/shortcuts` the keys. Tab completes nearly everything.

## Screen readers

- **Orca and Cthulhu** on the Linux desktop.
- **Fenrir** in the Linux terminal.
- **VoiceOver** on the Mac.

If something reads badly, please [say so](troubleshooting).
