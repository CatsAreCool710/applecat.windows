# Bouncers and Ergo

A bouncer stays connected while your computer is off, and keeps what you miss. You can also use it from several programs at once, such as AppleCat here and another one on your phone. ZNC and soju are bouncers. Ergo is a server that can do the same by itself.

## Adding one

1. In Networks (Ctrl+N), choose Add bouncer.
2. Choose soju or ZNC, and fill in its address and your login there. It doesn't need to have any networks yet.
3. Once AppleCat is connected, the Bouncer window opens with the networks it has. New network adds one to the bouncer, and to AppleCat too unless you turn that off. Add to AppleCat and Add all bring in those it already has.

By command, that is `/network add -bouncer soju -bouncer_user ann -bouncer_password PASSWORD Home bouncer.example.org`, with `znc` for ZNC.

Each of its networks is then one of your networks here. What you change about the bouncer itself is under Bouncer in the AppleCat menu.

If you added a soju or ZNC as an ordinary network, AppleCat recognizes it when it connects. Bouncer in the AppleCat menu, or `/bouncer use`, sets it up as one with the same login.

If the bouncer can't connect to a network because its certificate has expired or isn't signed, type `/bouncer trust NAME FINGERPRINT`. ZNC needs the SHA-256 one. With soju, you can also edit that network in the Bouncer window and fill it in there. Get the fingerprint from the people who run the network.

### Where the bouncer itself is

Its networks are in the buffer list, and the bouncer itself usually isn't: it has nothing to talk in. It is there while you are at it, while it can't connect, and while it is the only one you have. Its services, such as BouncerServ or `*status`, are left out in the same way.

- **To see it,** press Ctrl+Shift+B and choose Messages from the bouncer.
- **To always have it in the list,** turn that on in Settings under Connection, Bouncers, or type `/set show_bouncers on`. In a network's settings, under Bouncer, it is for one of them.

You hear about what goes wrong anyway. If the bouncer can't reach one of its networks, that is told in the network's own window, and the Networks window (Ctrl+N) says why for each.

### Networks that you add elsewhere

If you add a network to your bouncer from another program or your phone, AppleCat tells you once and how to add it here. To have them added without being asked, type `/set bouncer_add_networks on`. One that you removed here isn't offered or added again, but you can still bring it in from the Bouncer window.

A network that is in your list already isn't added a second time. It goes through the bouncer from then on, and keeps its name, history and settings. While it is connected without the bouncer, AppleCat leaves it alone and tells you how to change it over: `/bouncer import NAME`.

## The Bouncer window

Ctrl+Shift+B opens it from anywhere. With more than one bouncer, it asks which one, unless you are on one of its networks. It has:

- **Networks:** new ones, changing and removing them, connecting and disconnecting, the bouncer's own login on each, and commands it sends when it connects. With soju also whether you are away while no client is connected, and a certificate to log in with.
- **Channels:** with soju what a detached channel passes on, and what brings it back. With ZNC how many lines it keeps. When you are connected to soju without a network, type the network too, such as `#cats/libera`.
- **Certificates:** logging in to the bouncer without a password.
- **Modules:** with ZNC, loading and unloading them, and which there are.
- **Administration:** users, a notice to everyone and the status, if you run the bouncer.

## The bouncer by command

`/bouncer` works anywhere, and so do `/soju` and `/znc`, which tell the bouncer something directly. The answers come where you typed it. If you have more than one bouncer, type it on a network of the one that you mean. Options come before the name, as with `/network`.

- `/bouncer add -name Example -import irc.example.org` adds a network to the bouncer, and to AppleCat too.
- `/bouncer modify -nick bob Example` changes one, and `/bouncer remove -yes Example` removes one. Without `-yes`, it only says what goes with it.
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

When you disconnect, ZNC stays on the network, so others don't see your quit message. The one they read when ZNC itself quits is set with `/controlpanel Set QuitMsg $me Back tomorrow`.

### Modules worth loading

Some of what ZNC can do is in modules. `/znc ListMods` lists those that are loaded.

- **controlpanel** lets AppleCat add, change and remove networks on ZNC. Load it once with `/znc LoadMod controlpanel`. If a command needs it and it isn't loaded, AppleCat tells you.
- **playback** gives you exactly what you missed. See below.
- **route_replies** keeps answers to the program that asked. Load it on each of your networks with `/znc LoadMod route_replies`.
- **clientbuffer** keeps apart what each of your devices has read, for those without playback. It doesn't come with ZNC. Give each device a Client ID first: once it is loaded, a device that it doesn't know gets nothing it missed.
- **buffextras** also keeps who joined, left or changed nicks. AppleCat shows those as it does others.
- **certauth** lets you log in to ZNC with a certificate. A ZNC administrator loads it. Make a certificate with `/certificate make`, or in the network's settings under Identity and login, Certificate. Then add it under Certificates in the Bouncer window, or with `/bouncer certificate add`.

### What you missed on ZNC

ZNC needs its **playback** module for AppleCat to get exactly what you missed. It doesn't come with ZNC: whoever runs the ZNC adds it, and loads it once with `/znc LoadMod playback`. Without it, ZNC sends what it kept in its own way, and that can be more than you missed, or less when another of your programs was connected.

Under Identity and login, Bouncer in the network's settings:

- **Playback** is how much to get: what you missed, everything, or nothing.
- **Clear playback once received** has ZNC forget it. Leave this off if you use other programs too, because they can't get it afterwards.

`/playback` asks again for what was said in the open buffer.

ZNC keeps notices to you, such as answers from NickServ, only while none of your programs is connected. The first one that connects gets them. With the playback module they are lost: ZNC holds them back, and forgets them.

### Several programs at once

If several of your programs are connected at once, the answer to a `/whois` in one can show up in the others. That includes what AppleCat asks by itself, about friends and the people in your channels. The route_replies module stops that.

`/znc help` lists what else ZNC can do.

## soju

These are the same in all programs that use your soju, if the program knows them too:

- your channels and networks
- what you send, whichever program it is from
- how far you have read
- muted and pinned buffers

The last can be turned off for this computer: Share muted buffers and Share pinned buffers, under Identity and login, Bouncer, or `/network set share_mutes off` and `share_pins off`.

These stay here: the order of buffers, layouts, which private chats are open, highlight words, sounds and all other settings.

**History:** soju keeps messages for as long as whoever runs it has set. Going up past the oldest message gets older ones from there. The search (`/search`) has "What the bouncer keeps, too", if your soju can do that. It also finds what was said before you used AppleCat.

**Muting:** a buffer that you mute for a time, such as two hours, is only muted here. One that stays muted is muted in your other programs too.

**Blocking someone everywhere:** where your bouncer can do it, as soju can, the menu of a nick has Block in all my programs. What they say on that network is hidden in every program that uses your soju. It goes by the nick, so it ends if they take another. Ignored, friends, relay bots and nick colors, in the Tools menu, lists them under Blocked in all your programs, also those you blocked from another program. `/ignore -bouncer ann` and `/unignore -bouncer ann` do the same.

**Detached channels:** under Channels in the Bouncer window you choose which messages of a channel still come in while it is detached, what brings it back, and after how long without messages soju detaches it by itself. `/help bouncer` has the commands.

**Away:** soju marks you as away on a network while none of your programs is connected, and back when one is. The Bouncer window turns that off, or `/bouncer away NAME off`.

**Files:** when your soju takes uploads, paste or drop a file to get a link for it.

**Logging in without a password:** make a certificate with `/certificate make`, or in the network's settings under Identity and login, Certificate. Then add it under Certificates in the Bouncer window, or with `/bouncer certificate add`. Then turn on "Log in with the certificate instead of the password" in the network's settings.

`/soju help` lists what else soju can do.

## Ergo

Ergo is an IRC server with much of a bouncer in it, so you don't need one there. What it allows is up to whoever runs it.

1. **Make an account** with Register account in the AppleCat menu, or with `/network register -email you@example.org -password PASSWORD`.
2. **Log in:** choose SASL password as the login method, under Identity and login, Login in the network's settings.
3. **Stay connected:** `/persistence set on` keeps you on the server while AppleCat is closed. `/persistence get` asks whether it does.

Then your channels and private messages wait for you, on every device that logs in to the same account. AppleCat tells the server the Client ID of this computer, so that it knows how far each device got. It also gets the history from the server, and how far you read elsewhere.
