# Networks and bouncers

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

## ZNC and soju

A bouncer stays connected while your computer is off, and keeps what you miss.

1. In Networks (Ctrl+N), choose Add bouncer.
2. Choose soju or ZNC, and fill in its address and your login there. It doesn't need to have any networks yet.
3. Once AppleCat is connected, the Bouncer window opens with the networks it has. New network adds one to the bouncer, and to AppleCat too unless you turn that off. Add to AppleCat and Add all bring in those it already has.

If the bouncer can't connect to a network because its certificate has expired or isn't signed, edit that network in the Bouncer window and fill in the fingerprint of the certificate to trust, or type `/bouncer trust NAME FINGERPRINT`. Get the fingerprint from the people who run the network.

Each of its networks is then one of your networks here. What you change about the bouncer itself is under Bouncer in the AppleCat menu.

If you added a soju or ZNC as an ordinary network, AppleCat recognizes it when it connects. Bouncer in the AppleCat menu, or `/bouncer use`, sets it up as one with the same login.

When you connect, AppleCat asks the bouncer for what you missed and puts it in the right place, without repeating what it has already. ZNC needs its playback module for that.

The Bouncer window (Ctrl+Shift+B) has:

- **Networks:** new ones, changing and removing them, connecting and disconnecting, the bouncer's own login on each, and commands it sends when it connects. With soju also whether you are away while no client is connected, and a certificate to log in with.
- **Channels:** with soju what a detached channel passes on, and what brings it back. With ZNC how many lines it keeps. When you are connected to soju without a network, type the network too, such as `#cats/libera`.
- **Certificates:** logging in to the bouncer without a password.
- **Administration:** users, a notice to everyone and the status, if you run the bouncer.
