# Making a sound theme

A sound theme is a zip file with sounds in it, which anyone can add to AppleCat.

## The easy way

1. Under Sounds, Events in Settings, choose an event and then a file of your own for it. Do that for as many as you like.
2. On the Profiles and themes tab, choose Save your sounds as a theme. Type a name for it and yours as the author.

That makes the zip file. Give it to others, who add it with Add on the same tab, or with `/soundtheme add FILE`. `/soundtheme save My sounds` makes it from the message box.

## From a folder

Commands help with a theme that you make outside AppleCat:

1. `/soundtheme new ~/Bells` makes a folder with a `theme.txt`, and with `names.txt`, which lists the names that the sounds need. `~` is your own folder.
2. Put your sounds in it, and type the name of the theme and yours in `theme.txt`.
3. `/soundtheme check ~/Bells` says what to mend: names that no event has, sounds that are long, silent, begin late, or are much louder or quieter than the rest, and what is still missing.
4. `/soundtheme add ~/Bells` uses it. Do that again after each change.
5. `/soundtheme play` plays every sound after its name, and `/soundtheme play stop` ends it. `/soundtheme play Channels` plays only one group, and `/soundtheme play -theme Bells` another theme.
6. `/soundtheme pack ~/Bells` makes the zip file for others.

If a sound doesn't play when you expect it, `/debug sounds` shows each one with the reason.

## By hand

Put these into a zip file:

- **theme.txt,** with a line `Name:` and a line `Author:`. A line `Description:` can follow.
- **The sounds,** each named after its event, such as `mention.wav`.

      Name: Small bells
      Author: Ann
      Description: Quiet and short

The sounds can be wav, mp3, flac, ogg or opus files, which play on Windows, the Mac and Linux alike, of up to 5 MB each and 50 MB together. What the theme has no sound for keeps AppleCat's own, so a theme with three sounds is fine. Files with other names are left out.

Adding a theme with the same name and author again replaces the one from before. So keep both when you make a new version.

Short sounds work best: messages can come quickly, and the next one starts while the last still plays. Make sure that you may pass on the files you use.

## The names

### Messages

- `message`: Channel message
- `own_message`: Your message
- `action`: Action
- `own_action`: Your action
- `notice`: Notice
- `own_notice`: Your notice
- `private`: Private message
- `own_private`: Your private message
- `mention`: Mention
- `highlight_word`: Highlight word
- `reacted`: Reaction to you
- `own_reaction`: Your reaction
- `typing`: Typing
- `away`: Away reply
- `ctcp`: CTCP request
- `reminder`: Reminder of a missed mention

### Channels

- `join`: Join
- `part`: Part
- `quit`: Quit
- `netsplit`: Netsplit
- `kick`: Kick
- `own_kick`: You kick someone
- `own_ban`: You ban or mute someone
- `own_unban`: You lift a ban or mute
- `own_op`: You op someone
- `own_deop`: You deop someone
- `own_voice`: You voice someone
- `own_devoice`: You devoice someone
- `own_topic`: You change the topic
- `own_invite`: You invite someone
- `nick`: Nick change
- `topic`: Topic change
- `knock`: Knock
- `gone_away`: Someone goes away
- `back`: Someone comes back

### You

- `own_join`: You join a channel
- `own_part`: You leave a channel
- `kicked`: You are kicked
- `banned`: You are banned from a channel
- `locked`: You can't join a channel
- `invite`: Invite
- `op`: You are opped
- `deop`: You are deopped
- `voice`: You are voiced
- `devoice`: You are devoiced
- `own_nick`: You change your nick
- `own_away`: You are marked away
- `own_back`: You are back from away

### Account

- `identify`: NickServ asks you to identify
- `identified`: Logged in
- `identify_failed`: Login failed
- `memo`: Memo

### Connection

- `connected`: Connected
- `disconnected`: Connection lost
- `connect_failed`: Couldn't connect
- `send_failed`: Message not sent
- `lag_high`: High lag
- `lag_ok`: Lag back to normal

### Friends and files

- `notify_online`: Friend online
- `notify_offline`: Friend offline
- `dcc_offer`: File offered
- `dcc_done`: File transfer complete
- `dcc_failed`: File transfer failed
- `upload_done`: Upload complete

### Encryption

- `encrypted`: Encryption turned on
- `unencrypted`: Encryption turned off

### Server notices

- `snote_connect`: Someone connects to the server
- `snote_exit`: Someone leaves the server
- `snote_alert`: Kill, ban or flood
- `snote`: Other server notice
- `wallops`: Wallops

### Buffers and commands

- `buffer_opened`: You open a buffer
- `buffer_closed`: You close a buffer
- `command_failed`: A command didn't work
- `switched`: You go to another buffer
- `switched_private`: You go to a private chat
- `switched_encrypted`: You go to an encrypted private chat
- `switched_channel`: You go to a channel
- `switched_shared`: You go to a buffer with several channels
- `switched_item`: You go to another channel in the same buffer
- `switched_status`: You go to a Status window
- `switched_window`: You go to a buffer of your own without a channel
- `switched_split`: You go to another split
- `switched_back`: You go back to where you were
- `copied`: Something is copied
- `edge`: First or last message
