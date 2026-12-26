# AppleCat

An IRC client for Windows that works as well with a screen reader as without one. It is written in C# with WPF, on top of its own IRC library, [AppleCat.Irc](../applecat.irc).

Status: the first version is written. Its logic is tested automatically, partly against a real Ergo server. The window hasn't been tried yet, and neither have ZNC and soju.

## Running it

It needs 64-bit Windows 10 or 11, the .NET 11 SDK, and the `applecat.irc` folder beside this one.

```powershell
dotnet run --project src/AppleCat
```

Settings, history and errors are kept in `%APPDATA%\AppleCat`. To keep them elsewhere, add `-- --data FOLDER`, or make a folder named `Data` beside `AppleCat.exe`. Passwords are encrypted by Windows, for your user on that computer only.

## What it does

- **Networks:** the common ones are in the list from the start. Several at once, with password or certificate login, SOCKS5 and HTTP proxies, ZNC and soju, and reconnecting by itself.
- **Conversations:** channels and private chats, each with its own unsent text, unread count and notification choice.
- **Messages:** replies, reactions, deleting, formatting, links, typing notices and tab completion, where the server has them.
- **History:** kept on this computer and searchable. Servers and bouncers that keep messages fill in what was missed.
- **Speech:** through NVDA, JAWS and others, or Narrator, with a choice of what is spoken. Busy channels are summed up.
- **Look:** light, dark, or the Windows contrast theme, with text of any size.

F1 lists the commands and Shift+F1 the keys. Keys can be changed in the settings.

Not included yet: file transfers and uploads, FiSH and OTR encryption, scripts, link previews, opening `irc:` links from other programs without setting that up yourself, and an installer.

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

## License

Not chosen yet.
