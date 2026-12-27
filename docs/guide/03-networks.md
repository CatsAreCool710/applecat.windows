# Networks and bouncers

## A network's settings

Each network has its own nick, login, channels to join, and commands to run on connecting. It can also have its own speech, sounds, logs and highlight words. What you leave as it is follows the settings for everything.

## Logging in

- **Password (SASL)** is the usual way. AppleCat logs in before it joins anything.
- **NickServ** is for networks without SASL.
- **Certificate** needs no password. `/certificate make` makes one, and `/certificate add` tells your account about it.

## Encryption on the way

AppleCat connects with TLS unless you turn that off for a network. If a server's certificate isn't right, AppleCat doesn't connect, and tells you why.

## Several networks

They can all be connected at once. Ctrl+Page down and Ctrl+Page up go from network to network. The lag of the one you are in is in the status bar, and Ctrl+Shift+G says it.

## ZNC and soju

A bouncer stays connected while your computer is off, and keeps what you miss. Add it like any network, with the login that it needs:

- **ZNC:** the user name is `user/network`, such as `ann/libera`.
- **soju:** the user name is your own. AppleCat can then list its networks and add them for you.

When you connect, AppleCat asks the bouncer for what you missed and puts it in the right place, without repeating what it has already. ZNC needs its playback module for that.

Bouncer in the AppleCat menu (Ctrl+Shift+B) looks after its networks, channels, users and certificates.
