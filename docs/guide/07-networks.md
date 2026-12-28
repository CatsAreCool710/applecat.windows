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

## Several networks

They can all be connected at once. Ctrl+Page down and Ctrl+Page up go from network to network. The lag of the one you are in is in the status bar, and Ctrl+Shift+G says it.

## Bouncers

A bouncer, such as ZNC or soju, stays connected while your computer is off and keeps what you miss. Add bouncer, in Networks, sets one up. [Bouncers and Ergo](bouncers) has the rest.
