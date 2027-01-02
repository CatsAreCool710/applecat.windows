# Networks

## A network's settings

Each network has its own nick, login, channels to join, and commands to run on connecting. It can also have its own speech, sounds, logs and highlight words. What you leave as it is follows the settings for everything.

## Several servers

A network can have more than one server. When the first can't be reached, AppleCat tries the others in turn. The list is under Connection, Server in the network's settings. Each server has its own port and encryption, and can have its own password and kind of address. Make it the first moves the chosen one to the top, as `/server modify -first irc2.example.org` does.

An address can be typed in any usual way: `irc.example.org`, `irc.example.org:6697`, `irc.example.org/+6697`, or a link such as `ircs://irc.example.org`.

## Networks by command

A word says what to do, options with a dash come after it, and the name comes last. A value with spaces goes in quotes.

- `/network add -nick ann -realname "Ann Cat" Example` adds a network.
- `/server add -network Example irc.example.org +6697` gives it a server.
- `/channel add #cats Example` joins a channel there whenever it connects.
- `/network modify -nick bob Example` changes something later, and `/network remove Example` removes it. `/network remove -history -yes Example` also deletes what was said there. Without `-yes`, it only says how much that is.
- `/network modify -proxy_address proxy.example.org -proxy_user ann -proxy_password PASSWORD Example` gives it a proxy of its own.
- `/network modify -color blue Example` marks it and its buffers with a color in the buffer list and tabs.
- `/network list Example` lists what is set.

`/help network`, `/help server` and `/help channel` have all options.

## Channels to join

Under On connect in the network's settings is the list of channels. For each you can choose its key, whether to join it when connecting, and commands to run after joining, such as one that asks a bot for op. If you name bots there, the commands only run when one of them is in the channel, and `$0` in a command is its nick. Those commands are kept with your passwords.

A channel that you join with `/join`, Ctrl+J or a link is for now: AppleCat doesn't join it again at the next start. To have it joined every time, add it to that list, or turn on Join on connect in its own settings (Alt+Enter). `/channel add #cats` does it too, and `/channel remove #cats` takes it off. After a lost connection or an update, you are back in all the channels that you were in.

If you want every channel to stay in the list until you leave it, turn that on under Channels, Joining in Settings, or with `/set autojoin_joined on`.

## Importing your networks

Look for the file with the list of servers. In the file window, type `%APPDATA%` and look for a folder with the program's name. If the file you choose has no networks, AppleCat can point out a list of servers in the same folder. Highlights, aliases and ignored people stay behind.

Import, in Networks (Ctrl+N), reads the settings files of common IRC programs and a phone's backup. Choose the file, then turn the networks that you want on or off with Space. Those you changed something in are on already. Connect now is for which of them to connect to right after that: those that connected by themselves in the other program, all, or none.

Nicks, logins, channels and passwords come along if the file has them. Networks that connected by themselves there do it in AppleCat too. In the chat, `/import FILE` adds those you changed something in, and `/import -all FILE` the others too. `/import -list FILE` shows what is in it, and `/import -network Example FILE` adds only one. To connect to none of them yet, use `/import -noconnect FILE`, and `-connect` for all.

A network that you have already isn't added a second time. The list says what it would get, such as "adds 2 channels to Libera.Chat". What you set yourself stays.

If you use ZNC or soju there, on this computer or anywhere else, AppleCat uses it too and doesn't go around it. A network that you reached directly before goes through the bouncer from then on, with its channels and history. This also works when your bouncer is listed as a server of the network itself, as long as it has your login. AppleCat asks once whether to trust the bouncer's own certificate, if it has one.

When AppleCat can't tell what a server is, it asks before anything is imported: whether it's your bouncer, one of the network's own servers, or something to leave out. It also asks before an encrypted network goes through a bouncer without encryption. `/import` tells you what to type for each answer.

Some things don't come along, and AppleCat says so each time. A server whose address has nothing in common with the network isn't added to it. Passwords for an encrypted server aren't used for one without encryption, and an encrypted network never goes through a bouncer without encryption by itself, unless that is on your computer or at home.

From a file that has `servers = (` and `chatnets = {` in it, everything about networks, servers and channels comes along. That is also commands on connecting and after joining, bots to wait for, channels that aren't joined by themselves, your modes, how fast to send, the IP version and your certificate, which AppleCat copies. Only commands that tell the network something come along, such as `/msg` and `/mode`, as such a file could be from someone else and others could start programs. AppleCat tells you when it left some out. From other files, commands on connecting stay behind too.

## Logging in

Choose how to log in under Identity and login, Login in the network's settings:

- **SASL password** is the usual way. AppleCat logs in before it joins anything.
- **NickServ password** is for networks without SASL.
- **SASL EXTERNAL (certificate)** needs no password. `/certificate make` makes a certificate. Connect again, log in, and type `/certificate add` to tell your account about it.

Register account, in the AppleCat menu, makes an account on the network you are in, with the server itself or with NickServ. AppleCat logs in to it from then on. By command, it is `/network register -email you@example.org -password PASSWORD`, and `/network verify CODE` with the code you were sent.

## Your real name and modes

The network's settings have your real name and the modes you start with, such as `+i`. To change them while you are connected, choose Real name and modes in the AppleCat menu, or use `/setname` and `/umode`. That lasts until you disconnect. Not every server lets you change your real name.

## Encryption on the way

AppleCat connects with TLS unless you turn that off for a network. If a server's certificate has expired, is for another server or isn't signed by anyone your computer trusts, AppleCat doesn't connect. It tells you why, and asks whether to trust that one certificate. You can also enter its fingerprint yourself, under Connection, Server in the network's settings, or with `/certificate trust FINGERPRINT`. AppleCat then accepts that certificate and no other. AppleCat doesn't ask whether a certificate was taken back before it runs out, since the question would tell others which servers you use.

## How it connects

The page Connection in Settings is for all networks. A network that needs something else can have its own, under Connection in its settings.

- **IP version:** AppleCat takes the address that answers first. You can prefer IPv4 or IPv6, or use only one.
- **Go over to IPv4:** when a connection over IPv6 broke because your computer lost its address or got no answer, AppleCat uses IPv4 for that network until you close it. This is on at first. The message about the lost connection says when it happens.
- **Reconnecting:** how long to wait, when to give up, which channels to join again, and how soon a silent server counts as gone.
- **Proxy:** one SOCKS5 or HTTP proxy for all networks, and for what AppleCat gets from the web. A network can have another one, or none.

Changes count from the next connection. `/help connecting` has the commands.

## Several networks

They can all be connected at once. Ctrl+Page down and Ctrl+Page up go from network to network. Ctrl+Shift+G says the lag of the one you are in. The status bar shows it when it is more than a second.

## Bouncers

A bouncer, such as ZNC or soju, stays connected while your computer is off and keeps what you miss. Add bouncer, in Networks, sets one up. [Bouncers and Ergo](bouncers) has the rest.
