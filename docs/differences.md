# Where the versions differ

IRC itself, the commands, the settings, history, bouncers and scripts are the same everywhere. A backup of one version opens in the others. This page has what is different, by the chapters of the guides. What isn't here works in the same way.

"The Linux desktop" is the version with windows, `applecat`. "The terminal" is `applecat-cli`.

## Getting started

- **Windows:** an installer, or a portable copy that runs from any folder. The other versions have no portable copy, but `--data FOLDER` keeps everything in a folder of your choice.
- **Mac:** a disk image. macOS asks before it opens AppleCat for the first time.
- **Linux:** packages for Arch Linux, and archives to unpack for others. The desktop version and the terminal version are installed apart, and you can have both.
- **The help:** F1 opens the guide on Windows, the Mac and the Linux desktop. The list of commands is on Shift+F1 on the Mac, and on Ctrl+Shift+/ on Windows and the Linux desktop. In the terminal, type `/help`.

## Chatting

- **Terminal:** a new line in a message is Alt+Enter, and Shift+Enter elsewhere. `/topic` and Tab puts in the topic, so that you can change it. There is no menu for a message or a nick: everything in them is a command, such as `/reply`, `/react` and `/whois`.
- **Copying in the terminal:** the text goes to the computer that you sit at, also over SSH, if its terminal allows that.

## With a screen reader

- **Windows:** NVDA, JAWS, Narrator, ZoomText and System Access.
- **Mac:** VoiceOver.
- **Linux desktop:** Orca and Cthulhu. With Orca 49 or later, or with Cthulhu, you also hear AppleCat while another program is in front.
- **Terminal:** Fenrir, Orca and Cthulhu read what comes on the screen by themselves, so AppleCat leaves that to them. It only speaks while it isn't on the screen, such as in another window of tmux. `/set screen_reader on` leaves out what would be read again and again, such as the status bar.
- **Choosing one:** on Linux, Speak through in Settings or `/set speech_through` chooses the screen reader when several are running.

## Speech, sounds and notifications

- **The fallback voice** is one of Windows' own, one of the Mac's own, or that of Speech Dispatcher on Linux. It is off at first everywhere.
- **Speech in the background** is turned on and off with Ctrl+F5, and with Option+F5 on the Mac.
- **What plays sounds on Linux** is found by AppleCat itself. You can choose PipeWire, PulseAudio or ALSA instead.
- **How many wait** is on the button in the taskbar, on the icon in the Dock on the Mac, and on Linux on the icon in the dock or panel, where the desktop can show it.
- **Replying in a notification** works on Windows and the Mac, and on Linux where the desktop has a box for it.

## How it looks

- **Terminal:** the size of the text and the font are those of your terminal. Colors and color themes are the same as elsewhere, in as many colors as your terminal has. There is no background picture, no pictures of people and no tabs. Pictures in messages are links.
- **Splits** show several buffers at once in every version. In the terminal, `/buffer split` makes one and F6 goes to the next. Elsewhere F6 goes through the parts of the window, and Ctrl+F6, or Command+F6, from one split to the next.
- **A window of its own** for a buffer is there on Windows, the Mac and the Linux desktop.
- **Always on top** is there on Windows and the Mac. On Linux, the desktop does that.
- **Title bar:** on Linux it has the colors of your theme only where the desktop leaves it to programs, as GNOME does.
- **Contrast:** AppleCat follows a contrast theme of Windows, and Increase contrast on the Mac. Every version has a high contrast of its own too.
- **Graphics card:** the Mac always draws with it. On Windows and Linux it can be turned off.
- **Buttons below the message box:** on the Mac, Tab reaches them when Keyboard navigation is on in System Settings.

## Networks

- **Lists and forms** are windows on Windows, the Mac and the Linux desktop. In the terminal, `/network`, `/server` and `/channel` add, change and remove everything. They work in the other versions too.

## Encryption and files

- **Off-the-Record** comes with AppleCat on Windows. On the Mac and on Linux it needs libotr, such as `brew install libotr` with Homebrew, or the package of your distribution.

## Making it your own

- **Keys on the Mac:** Command in place of Ctrl, and Option in place of Alt. Some belong to macOS, so a few are others. The [Mac's own list](../mac/keys/) has all of them.
- **Keys in the terminal** are a list of their own, since a terminal doesn't pass on all keys. The line you type in also has the keys of your shell, and those in `~/.inputrc`.
- **Running programs:** `/exec` uses the Command Prompt or PowerShell on Windows, and `/bin/sh` elsewhere.
- **Plugins** can be for some systems only, and say so. Scripts work everywhere, unless theirs says something else.
- **Windows of a script or plugin** are numbered lines in the terminal. Type a number to choose one.

## Updates and privacy

- **Windows and the Mac:** AppleCat looks for updates and installs them when you say so.
- **Linux:** your package manager updates AppleCat, or you download the new one. Scripts and plugins are updated in AppleCat everywhere.
- **Settings and history** are in `%APPDATA%\AppleCat` on Windows, in `~/Library/Application Support/AppleCat` on the Mac, and in `~/.local/share/applecat` on Linux. The desktop and the terminal version share them there, and one of them runs at a time.
- **Passwords** are encrypted by Windows, or with a key that is in the Mac's keychain or in the keyring of your Linux desktop. On a Linux computer without a keyring, systemd protects the key. If that isn't there either, passwords are forgotten when AppleCat closes, and it says so.

## Keyboard shortcuts

- **Exit:** Alt+F4 on Windows, Command+Q on the Mac, and Ctrl+Q on the Linux desktop. In the terminal, `/quit` leaves AppleCat. In the other versions, `/quit` only leaves the network.
- **Reopen the closed buffer:** Ctrl+Shift+T, or Command+Shift+T on the Mac, and `/reopen` in the terminal. On the Mac, Command+W closes the buffer, and it can close the window instead. What Ctrl+W does is a choice on Windows and the Linux desktop too. In the terminal, it deletes a word.
- **Redo:** Ctrl+Y on Windows, Ctrl+Shift+Z on the Linux desktop, and Command+Shift+Z on the Mac.
- **Tabs in Settings:** Ctrl+Tab on Windows and the Linux desktop. On the Mac, Control+Tab, or Command+Shift and a bracket.
- **Last private chat:** Ctrl+D, or Command+D on the Mac, and Alt+Q in the terminal.
- **The next buffer:** Ctrl+Tab, or Control+Tab on the Mac, and Alt+Right in the terminal.
- **The last ten messages:** Ctrl, or Command on the Mac, and a number. In the terminal, Alt+Up and Alt+Down read message by message.
