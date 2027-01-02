# Getting started

## Installing

AppleCat needs 64-bit Windows 10, version 1809 or later, or Windows 11. On the [releases page](https://github.com/CatsAreCool710/applecat.windows/releases), look under **Assets** for `setup.exe` at the end of the name, or `portable.zip` to run without installing.

There are two ways to have it:

- **The installer** is for you alone and needs no administrator rights. It opens `.applecat` packages with AppleCat and asks whether to open `irc:` and `ircs:` links and start with Windows. Opening links is checked at first only if no other program opens them. It goes into a folder of its own, so choose a new or an empty one.
- **The portable copy** is a zip file. Unpack it anywhere, such as on a USB stick. It keeps everything in the `Data` folder beside it. Saved passwords go along, so anyone who has the folder can use them, unless you [choose otherwise](updates-privacy).

When you start the installer, Windows may say "Windows protected your PC", with Don't run as the only button. That is because the installer isn't signed with a certificate that Windows knows, and it doesn't mean that something is wrong with the file. [Updates and privacy](updates-privacy) says how to check that a download is ours. If it is, choose More info and then Run anyway. Leave this protection of Windows on: it is there for all your other downloads.

If Windows marks the portable help file as a download, F1 offers **Read the Windows guide online**. You can also find the commands and keyboard shortcuts in the Help menu without going online.

Create portable copy, in the AppleCat menu, makes one from the AppleCat that you use, and asks whether to copy your settings, history and saved passwords too. With your data, it also asks where the saved passwords work: wherever the copy goes, there with a password of your own, or only for you on this computer. `/portable_copy -data E:\AppleCat` does so without a window, and `-passwords password` or `-passwords windows` after `-data` chooses for the passwords.

If IRC itself is new to you, [IRC basics](irc-basics) explains the words and the few commands that everybody uses.

## The first start

Setup asks for your nick, how AppleCat looks, and what it speaks and plays. Nothing in it is final: Setup in the AppleCat menu opens it again, and Settings (Ctrl+Comma) has much more.

## Joining a network

Networks (Ctrl+N) lists the well-known ones. Choose one and press Enter to connect. For one that isn't there, choose Add. When the list is too long for you, Only networks that I use leaves out the rest, and so does `/set networks_used_only on`.

Then join a channel with Ctrl+J, or by typing `/join #channel`. If you don't know any, the channel list in the Network menu shows what the network has.

## Finding your way

The main window has the list of buffers, which are the servers, channels and private chats that you have open, the messages, the message box and the nick list. F6 and Shift+F6 go from one to the next. With one pane and an empty message box, Tab goes to the nick list if it's shown and Shift+Tab goes back toward the messages, stopping at buttons like Cancel reply if they're there. Typing in the message list goes on in the message box, and Escape goes there too.

Alt+1 opens the first buffer, Alt+2 the second and so on. The [keyboard shortcuts](keys) have all of them.

## Your account

Most networks let you register your nick, so that nobody else can use it. Register account, in the Network menu, does that on the network you are in, and AppleCat logs in by itself from then on. Some networks send you an email that you have to confirm.

If you have an account already, open the network's settings and fill it in under Identity and login. Passwords are kept encrypted by Windows.

## Start options

You can tell AppleCat what to do when it starts, in the properties of a shortcut or in a terminal:

- `--connect Libera` connects to that network, or to an address such as `irc.example.org:6697`. `-c` is the same.
- `--join cats` joins #cats there, for this time only.
- `--nick ann` uses that nick, for this time only. In a new data folder, it is kept. `-n` is the same.
- `--command "/away lunch"` runs a command after that. You can give it more than once.
- `--no-connect` doesn't connect to any network by itself, and `--no-scripts` loads no scripts and plugins.
- `--temp` starts with new settings and no history, and deletes them when AppleCat closes.
- `--data FOLDER` keeps settings, history and passwords in that folder.
- `--background` starts minimized, or in the notification area if AppleCat keeps running when it is closed.
- `--quit` closes the AppleCat that is running.
- `--version` says which version it is, and `--help` lists all of these.

For example, a shortcut with this after the name of the program opens a chat with a data folder of its own, and goes to the channel each time:

    --data C:\Chats\Example --connect irc.example.org --join help

When AppleCat is running already, it does what the options say.

## Removing AppleCat

In Windows Settings, open Apps, find AppleCat in the list of installed apps and choose Uninstall. Your settings, history, scripts and plugins stay on the computer unless you choose **Settings, history, passwords, scripts and plugins** and confirm. Deleting them can't be undone.

Files you received and logs you exported to other folders stay there. Portable copies stay too. To remove one, delete its folder, including the Data folder inside it. Save anything you want to keep first.

## If something doesn't work

[Troubleshooting](troubleshooting) has the usual reasons, and how to report a problem. [With a screen reader](screen-readers) says what AppleCat does with yours.
