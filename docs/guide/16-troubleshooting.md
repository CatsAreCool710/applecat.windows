# Troubleshooting

## Connecting

**It can't connect.** The server's own buffer says why. Check the address and the port in the network's settings: 6697 is usual with TLS, and 6667 without. If other networks work, this one may be down.

**The certificate can't be trusted.** AppleCat says what is wrong with it. If it has expired or the server signed it itself, ask the people who run the network for its fingerprint. When it is the one that AppleCat shows, you can trust that certificate and no other. If you can't ask anyone, don't. Also check the date on your computer: with a wrong one, every certificate looks expired.

**It says that you connect too often, or are throttled.** AppleCat waits longer then. Each new try by hand makes it worse.

**You are banned.** AppleCat stops trying. The message usually says whom to write to. Behind a bouncer, AppleCat stays connected to the bouncer.

**The connection is lost again and again.** AppleCat comes back by itself, more slowly each time. Ctrl+Shift+G says the lag, which shows whether the connection is slow. The status bar has it when it is more than a second.

**It breaks every few minutes, always after the same time.** That is often IPv6: some routers give out addresses that run out too soon. AppleCat goes over to IPv4 by itself after the first time. To begin with IPv4, choose Prefer IPv4 under Connection in Settings, or type `/set ip_version prefer_ipv4`. If the server has only IPv6, look for a newer version of your router's software.

**A quiet connection is cut off.** Some routers forget connections that say nothing. A lower number of seconds between two checks, under Connection, Reconnecting, keeps it going.

## Nick and login

**Your nick is taken.** AppleCat takes one of your alternate nicks, which are on the General page of Settings, under Program (`/set alternate_nick ann_`), or in the settings of the network, or yours with a number, and goes back to yours when it is free. If it is you from a connection that broke, `/ns ghost NICK PASSWORD` or `/ns regain NICK PASSWORD` frees it, depending on the network.

**The login fails.** Check the account name: it can differ from your nick. If the network has no SASL, choose NickServ password as the login method. Some want you to confirm your email address first.

**You can't join a channel.** [IRC basics](irc-basics) has what each reason means. If you have to be logged in, put the login into the network's settings and don't type it each time. With a password (SASL), you are logged in before AppleCat joins anything.

## Messages

**A message wasn't sent.** AppleCat says why. Press Up in the message box to bring the text back, and send it again.

**The times are wrong.** AppleCat shows the server's time, in your time zone. If a server's clock is wrong, type `/set timestamp_own_clock on`.

**Old messages are missing.** What your bouncer or server no longer has can't be brought back. Under History and logs, look whether the history on this computer is on and how long it is kept.

**You don't see someone's messages.** Look under Ignored, friends, relay bots and nick colors in the Tools menu. Also check the filters under Messages in Settings. Someone new may wait under message requests in the Tools menu.

**Joins and quits are missing.** They can be hidden, grouped, or left out for people who haven't said anything lately. The page Joins, quits and away in the channel's settings (Alt+Enter) has what is shown there.

## Speech, sounds and notifications

**Nothing is spoken.** Check these in turn:

1. Is speech on? Ctrl+Shift+S turns it on or off and says which.
2. Is it on here? Shift+F5 does the same for the open buffer.
3. Is AppleCat in the background? Ctrl+F5 is for that.
4. Is Do not disturb on? Ctrl+Shift+D turns it on or off, and it can turn itself on at the hours you chose.

Without a screen reader, nothing is spoken unless the fallback voice is on.

**Too much is spoken.** See [With a screen reader](screen-readers).

**There are no sounds.** Sounds has a switch, a volume and a profile. Many sounds in a short time are held back; Flood protection there says how many. Under When playing, the sounds can go to another device than you hear.

**There are no notifications.** `/notifications status` tells what stops them, and `/notifications test` sends one. They come only while AppleCat isn't in front, unless you change that. Windows has a switch for AppleCat as well, under System, Notifications in its settings, and a Do not disturb of its own.

## Files

**A file offered to you, or by you, doesn't start.** It goes straight from one computer to the other, so one of the two has to accept connections. Under File transfers in Settings, change the DCC send mode so that the other side does that. If you are behind a router, choose a few ports there and open them in the router. When the server or your bouncer takes files, uploading is much easier.

**An upload was held back.** The file tells where or when it was made, or with what, and AppleCat can't remove that. [Encryption and files](encryption-files) says what to do.

**A transfer won't continue.** If the sender doesn't answer within 15 seconds, AppleCat keeps the part you have. Ask for another offer. To start over in a separate file, type `/dcc get -new ann cat.jpg` with the sender's nick and the file name.

## Scripts and plugins

If something odd started after you added one, unload it in Scripts and plugins and try again. One that needs a newer AppleCat says so.

## Finding out more

- **Raw log,** in the Tools menu or with `/rawlog -window`, has each line as it goes to the server and comes back. Passwords are hidden in it. Messages aren't, so look through it before you show it to anyone.
- **`/rawlog open`** writes the same lines to a file, which goes on when the window is closed. `/rawlog close` ends it.
- **`/debug sounds`** shows each sound, and why it didn't play.
- **`/debug line`** tells all about the newest line, such as its levels and hidden characters.
- **`/debug errors`** lists the mistakes of scripts and plugins.
- **`/cap`** lists what a server can do and what of that is used.
- **Debug report,** in About AppleCat or with `/debugreport`, has versions, the settings that you changed and the latest errors. It leaves out nicks, channels, networks, addresses, messages and passwords.

## Reporting a problem

Open an issue on [GitHub](https://github.com/CatsAreCool710/applecat.windows/issues). Issues are public. You can also ask in [#applecat on irc.stormux.org](ircs://irc.stormux.org:6697/applecat). The channel is public. Don't post passwords there.

When you report a problem, include as much of this as you can.

- what you did, what you expected, and what happened
- the version, from About AppleCat
- your screen reader and its version, if it is about reading
- the debug report, after you have read it
