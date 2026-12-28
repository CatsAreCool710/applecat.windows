# Networks

## A network's settings

Each network has its own nick, login, channels to join, and commands to run on connecting. It can also have its own speech, sounds, logs and highlight words. What you leave as it is follows the settings for everything.

## Importing your networks

Import, in Networks (Ctrl+N), reads the settings files of common IRC programs and a phone's backup. Choose the file, then turn the networks that you want on or off with Space. Those you changed something in are on already.

Nicks, logins, channels and passwords come along if the file has them. Commands to run on connecting don't. Nothing connects by itself until you turn that on. In the chat, `/import FILE` does the same.

## Logging in

- **Password (SASL)** is the usual way. AppleCat logs in before it joins anything.
- **NickServ** is for networks without SASL.
- **Certificate** needs no password. `/certificate make` makes one, and `/certificate add` tells your account about it.

Register account, in the AppleCat menu, makes an account on the network you are in, with the server itself or with NickServ. AppleCat logs in to it from then on.

## Encryption on the way

AppleCat connects with TLS unless you turn that off for a network. If a server's certificate has expired, is for another server or isn't signed by anyone your computer trusts, AppleCat doesn't connect. It tells you why, and asks whether to trust that one certificate. You can also enter its fingerprint yourself, under Connection, Server in the network's settings, or with `/certificate trust FINGERPRINT`. AppleCat then accepts that certificate and no other.

## How it connects

The page Connection in Settings is for all networks. A network that needs something else can have its own, under Connection in its settings.

- **IP version:** AppleCat takes the address that answers first. You can prefer IPv4 or IPv6, or use only one.
- **Go over to IPv4:** when a connection over IPv6 broke because your computer lost its address or got no answer, AppleCat uses IPv4 for that network until you close it. This is on at first. The message about the lost connection says when it happens.
- **Reconnecting:** how long to wait, when to give up, which channels to join again, and how soon a silent server counts as gone.
- **Proxy:** one SOCKS5 or HTTP proxy for all networks, and for what AppleCat gets from the web. A network can have another one, or none.

Changes count from the next connection. `/help connecting` has the commands.

## Several networks

They can all be connected at once. Ctrl+Page down and Ctrl+Page up go from network to network. The lag of the one you are in is in the status bar, and Ctrl+Shift+G says it.

## Bouncers

A bouncer, such as ZNC or soju, stays connected while your computer is off and keeps what you miss. Add bouncer, in Networks, sets one up. [Bouncers and Ergo](bouncers) has the rest.
