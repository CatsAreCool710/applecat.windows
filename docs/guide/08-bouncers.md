# Bouncers and Ergo

A bouncer stays connected while your computer is off, and keeps what you miss. You can also use it from several programs at once, such as AppleCat here and another one on your phone. ZNC and soju are bouncers. Ergo is a server that can do the same by itself.

## Adding one

1. In Networks (Ctrl+N), choose Add bouncer.
2. Choose soju or ZNC, and fill in its address and your login there. It doesn't need to have any networks yet.
3. Once AppleCat is connected, the Bouncer window opens with the networks it has. New network adds one to the bouncer, and to AppleCat too unless you turn that off. Add to AppleCat and Add all bring in those it already has.

By command, that is `/network add -bouncer soju -bouncer_user ann -bouncer_password PASSWORD Home bouncer.example.org`, with `znc` for ZNC.

Each of its networks is then one of your networks here. What you change about the bouncer itself is under Bouncer in the AppleCat menu.

If you added a soju or ZNC as an ordinary network, AppleCat recognizes it when it connects. Bouncer in the AppleCat menu, or `/bouncer use`, sets it up as one with the same login.

If the bouncer can't connect to a network because its certificate has expired or isn't signed, edit that network in the Bouncer window and fill in the fingerprint of the certificate to trust, or type `/bouncer trust NAME FINGERPRINT`. Get the fingerprint from the people who run the network.

## The Bouncer window

Ctrl+Shift+B opens it. It has:

- **Networks:** new ones, changing and removing them, connecting and disconnecting, the bouncer's own login on each, and commands it sends when it connects. With soju also whether you are away while no client is connected, and a certificate to log in with.
- **Channels:** with soju what a detached channel passes on, and what brings it back. With ZNC how many lines it keeps. When you are connected to soju without a network, type the network too, such as `#cats/libera`.
- **Certificates:** logging in to the bouncer without a password.
- **Administration:** users, a notice to everyone and the status, if you run the bouncer.

## The bouncer by command

`/bouncer` works in any window of the bouncer's networks. Options come before the name, as with `/network`.

- `/bouncer add -name Example -import irc.example.org` adds a network to the bouncer, and to AppleCat too.
- `/bouncer modify -nick bob Example` changes one, and `/bouncer remove Example` removes one.
- `/bouncer channel modify -relay highlight #cats` passes on only highlights while the channel is detached, with soju. With ZNC, `-buffer 500` sets how many lines it keeps.
- `/bouncer user add -admin bob PASSWORD` adds a user, if you run the bouncer.

`/help bouncer` has all of it.

## What you missed

When you connect, AppleCat asks for what came since it was last there, and puts it in the right place without repeating what it has already. A private chat that you closed only opens again when someone else has written something new there, which you didn't read on another device either.

## What stays the same with any bouncer

- **Disconnecting AppleCat,** or closing it, leaves the bouncer on the network. Others still see you there. To leave a network altogether, disconnect it in the Bouncer window or with `/bouncer off NAME`.
- **Leaving a channel** leaves it in all your programs. To close it only here, use `/detach #cats`. The bouncer stays in it and keeps what is said, and `/join #cats` brings it back.
- **A ban on the network** is shown to you, and AppleCat stays connected to the bouncer.
- **Client ID,** under Identity and login, Bouncer in the network's settings, is a name for this program on this computer. Give each device another one. AppleCat puts the login together from your user name, the network and this name.

## ZNC

ZNC needs its **playback** module for AppleCat to get exactly what you missed. It doesn't come with ZNC: whoever runs the ZNC adds it. Then turn it on once, with `/znc LoadMod playback`. Without it, ZNC sends what it kept in its own way, and that can be more than you missed, or less when another of your programs was connected.

Under Identity and login, Bouncer in the network's settings:

- **Playback** is how much to get: what you missed, everything, or nothing.
- **Clear playback once received** has ZNC forget it. Leave this off if you use other programs too, because they can't get it afterwards.

`/playback` asks again for what was said in the open conversation.

If several of your programs are connected at once, the answer to a `/whois` in one can show up in the others. ZNC's own module route_replies stops that: `/znc LoadMod route_replies`.

`/znc help` lists what else ZNC can do.

## soju

These are the same in all programs that use your soju, if the program knows them too:

- your channels and networks
- what you send, whichever program it is from
- how far you have read
- muted and pinned conversations

The last can be turned off for this computer: Share muted conversations and Share pinned conversations, under Identity and login, Bouncer, or `/network set share_mutes off` and `share_pins off`.

These stay here: the order of conversations, layouts, which private chats are open, highlight words, sounds and all other settings.

**History:** soju keeps messages for as long as whoever runs it has set. Going up past the oldest message gets older ones from there. The search (`/search`) has "What the bouncer keeps, too", if your soju can do that. It also finds what was said before you used AppleCat.

**Files:** when your soju takes uploads, paste or drop a file to get a link for it.

**Logging in without a password:** open Certificates in the Bouncer window and add yours, or type `/bouncer certificate add`. Then turn on "Log in with the certificate instead of the password" in the network's settings.

`/soju help` lists what else soju can do.

## Ergo

Ergo is an IRC server with much of a bouncer in it, so you don't need one there. What it allows is up to whoever runs it.

1. **Make an account** with Register account in the AppleCat menu, or with `/network register -email you@example.org -password PASSWORD`.
2. **Log in** with a password (SASL), under Identity and login in the network's settings.
3. **Stay connected:** `/persistence set on` keeps you on the server while AppleCat is closed. `/persistence get` asks whether it does.

Then your channels and private messages wait for you, on every device that logs in to the same account. AppleCat tells the server the Client ID of this computer, so that it knows how far each device got. It also gets the history from the server, and how far you read elsewhere.
