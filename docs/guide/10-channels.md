# Running a channel

Channel tools (Ctrl+Shift+M) has the topic, the modes, the bans and mutes, and who can join in spite of them. If you aren't an op, you can look but not change anything.

## Bans

A ban can be for a host, a nick, an account or a whole domain, and for a time or for good. A ban for a time is lifted by AppleCat, so it has to be connected then.

    /ban -time 30m ann
    /kickban ann Enough
    /unban ann

`/set ban_type` says what a ban goes by when you don't, and `custom` takes the parts you name, as in `/set ban_type custom nick domain`. With `kick_first_on_kickban`, `/kickban` kicks first.

A wildcard stands for everyone who fits. More than six people need `-yes`, or what `max_wildcard_modes` says.

    /kick spam* Enough
    /voice -yes *

`/wall` writes to the other ops only.

`/bans` lists them with numbers, and `/unban 2` removes the second. `/bans ann` shows only those that keep ann out. The lists in Channel tools tell who added each one and when, where the server says so.

## Joining

The Joining tab of the Channels page of Settings says what happens when you join one, or are invited. A channel that is joined on connecting is also joined when someone invites you to it. One that is unavailable for now, as after a netsplit, is tried again every five minutes. `/rmrejoins` stops that.

## Leaving

Ctrl+W leaves a channel and closes it. You go back to the buffer you used last. To go to the next one in the list instead, choose it under Buffers, Opening and closing in Settings, or type `/set buffer_after_close neighbor`. Ctrl+Shift+T opens it again and joins it, and pressed once more, the one that you closed before.

Leave and join again, in the Buffer menu, leaves a channel and joins it again, as `/cycle` does. After a kick, it joins it again.

If you close channels by mistake, let AppleCat ask first, or only leave the channel at first and close it with the next Ctrl+W. For that, look for "closing a channel" with Ctrl+F in Settings. Ctrl+W can also close the window, as in some other programs.

Leave but keep open, in the Buffer menu, leaves it there to read. So does `/part -keep`, and the Joining tab of the Channels page of Settings can make `/part` always do that. Join on connect, in the channel's settings (Alt+Enter), says whether it is joined when you connect.

## Services

ChanServ keeps a channel yours while you are gone. `/cs help` tells what it can do on your network.

## Server operators

IRCop tools in the Network menu is for the people who run a network. Server notices there sorts what the server tells them, so that each kind can have a window of its own or be hidden. UnrealIRCd says what each notice is about, and AppleCat goes by that. Other servers only have words for it, so there it can be wrong at times.
