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

**Your nick is taken.** AppleCat takes one of your alternate nicks, which are on the Defaults page of Settings, under Nick and modes (`/set alternate_nick ann_`), or in the settings of the network, or yours with a number, and goes back to yours when it is free. If it is you from a connection that broke, `/ns ghost NICK PASSWORD` or `/ns regain NICK PASSWORD` frees it, depending on the network.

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

**A channel or chat is silent.** Shift+F5 turns its speech on or off, and its settings in the Buffer menu can mute it or choose what is spoken of it. The settings of its network have a Speech page, for everything on that network. Messages with words that you chose under "Don't speak messages containing" aren't spoken anywhere.

**You heard nothing when a message came.** Type `/debug speech`. It says what took the last text, such as your screen reader, and lists the last things that weren't spoken or had no sound, each with the reason.

**There are no sounds.** Type `/debug sounds`: from then on, AppleCat says of each sound whether it played, and if not, why. `/debug sounds off` ends that. These are the usual reasons:

1. Sounds are off, or the volume is low. Sounds in Settings has both, and the profile that says which sounds there are.
2. Do not disturb is on. Ctrl+Shift+D turns it on or off.
3. Windows wants it quiet: its own Do not disturb or a focus session is on, or a program is in full screen, also on another screen. AppleCat holds its sounds back then. `/set dnd_system_sounds off` lets them play all the same.
4. The buffer is muted. That is under Mute in the Buffer menu.
5. There were many in a short time. Flood protection, on the same page as the volume, says how many may play.
6. They go to another device. That is under When sounds play.

**There are no notifications.** `/notifications status` tells what stops them, and `/notifications test` sends one. They come only while AppleCat isn't in front, unless you change that. Windows has a switch for AppleCat as well, under System, Notifications in its settings, and a Do not disturb of its own.

## Files

**A file or direct chat over DCC doesn't start.** It goes straight from one computer to the other, so one of the two has to let the other connect. AppleCat says what went wrong, and who tried to connect to which address and port. You find that again in File transfers and direct chats in the Tools menu, with `/dcc`, and in the server's buffer.

- **Nobody answered:** the address may be wrong, or a router or firewall is in between. If AppleCat adds that the server shows another address for that person, their client gave a wrong one. They have to correct it, or offer the file as a passive (reverse) DCC.
- **The connection was refused:** the computer is there, but their client isn't waiting any more, or their router doesn't pass the port on. Ask them to offer it again.
- **An address that only works inside the same network:** it starts with 10, 192.168, 172.16 to 172.31 or 100.64 to 100.127. It works only when both of you are in the same home or company. Otherwise the one who gave it has to set the address of their router.
- **They didn't connect:** they may not have accepted, or couldn't reach you. AppleCat says which address and port their client was told.
- **They didn't answer:** they may not have accepted, or their client doesn't know passive offers. Set DCC send mode to Active (`/set file_connection listen`), and they connect to you.

**You are behind a router, and others have to connect to you.** Easiest is to connect to them: leave DCC send mode, under File transfers in Settings, on Automatic (`/set file_connection automatic`). When someone makes you a passive offer, or their client can't take one, you need three things:

1. Choose a few ports, as DCC ports or with `/set file_ports 5000-5010`. Each file or chat that waits needs one. If they are all in use, AppleCat says so.
2. In the router, have these ports passed on to this computer.
3. Type the address that your router has on the internet as DCC IP address, or `/set file_address 203.0.113.5`. Once it is set, Automatic has others connect to you as well. When the router gets a new address, change it here. If your provider shares one address among several homes, nobody can connect to you, and you have to connect to them.

**You or the other person use a bouncer.** The server shows the bouncer's address and not the person's own. If you use one, AppleCat can't find out your address by itself, so set the DCC IP address as above. If the other person does, AppleCat turns their first try away: "Someone at 203.0.113.9 connected and was turned away". If it can only be them, send or take the file again within an hour, and that address is let in. When the server or bouncer takes files, uploading is easier.

**You use a proxy.** AppleCat can connect to others through it, but nobody can connect to you. So you can offer files, and take those where you connect to the other person. A passive offer fails with "They want to connect to this computer, which can't be done through a proxy". Ask for a normal one, or for an upload.

**You chose a local address,** such as that of a VPN. Files, direct chats, uploads, link titles and what scripts get from the web leave from it too. If this computer doesn't have it at the moment, or it is IPv4 and the other one IPv6, AppleCat doesn't go another way and says so.

**It still isn't clear.** Type `/rawlog open`, try again, and then `/rawlog close`. The file has the offer as it was sent, where the address is often one long number. It has addresses of you and others in it, so look before you send it to anyone. `/debugreport` has the settings that you changed and the latest errors, without addresses.

**An upload was held back.** The file tells where or when it was made, or with what, and AppleCat can't remove that. [Encryption and files](encryption-files) says what to do.

**A transfer won't continue.** If the sender doesn't answer within 15 seconds, AppleCat keeps the part you have. Ask for another offer. To start over in a separate file, type `/dcc get -new ann cat.jpg` with the sender's nick and the file name.

## Passwords

**You forgot the password of a portable copy's saved passwords.** Nobody can open them without it. After a wrong try, you can choose to put them aside and start without them. The files stay in the `Data` folder, with `.locked` at the end of their names, in case you remember it. Then type your passwords again.

**A portable copy can't read its saved passwords.** They are kept with Windows, so only the person and computer that saved them can read them. To take them along, type `/set secret_storage folder` or `password` on that computer, and copy the folder again. Or type them again.

## Starting

**AppleCat starts slowly.** Once after an update that is usual. If it is slow each time, start it without scripts and plugins: `AppleCat.exe --no-scripts`. If it is fast then, unload them one by one. If not, tell us, and send the debug report with it.

## Scripts and plugins

If something odd started after you added one, unload it in Scripts and plugins and try again. One that needs a newer AppleCat says so.

## Finding out more

- **Raw log,** in the Network menu or with `/rawlog -window`, has each line as it goes to the server and comes back. Passwords are hidden in it. Messages aren't, so look through it before you show it to anyone.
- **`/rawlog open`** writes the same lines to a file, which goes on when the window is closed. `/rawlog close` ends it.
- **`/debug speech`** says what took the last spoken text, and why the last things weren't spoken or had no sound.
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
