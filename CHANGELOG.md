# Changelog

What people using AppleCat would notice, in the style of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow [Semantic Versioning](https://semver.org).

## [0.1.0] Unreleased

### Added

- Missed messages are complete: when the connection breaks while they come in, AppleCat goes on from there the next time, and a line says so when there were too many to get. The same words said twice show twice.
- What you hadn't read still counts as unread after AppleCat was closed.
- After sleep, or when the network changes, AppleCat checks its connections at once.
- `/names` lists who is in a channel.
- You are told when messages or passwords can't be saved or read.
- Encrypted messages are never kept in a file for one conversation alone. Only "Keep messages of encrypted conversations too" allows it.
- A license: the GNU General Public License, version 3 or later.
- Messages from bridges to other chats show who said them and through which bridge. Servers with relaymsg say so by themselves. For other bridges, choose Bridge to another chat in the bot's menu, or type `/bridge NICK`.
- Off-the-Record (OTR) in private chats: `/otr init` starts it or agrees to it, `/otr finish` ends it, and `/otr trust`, `/otr auth` and `/otr authq` make sure who is there. Encryption in the Conversation menu has all of it too. Nothing goes out as plain text while it starts, or after the other side ends it, and it goes along when somebody changes nick.
- Encrypted channels and private chats with FiSH: `/setkey`, `/delkey`, `/keys`, or Encryption in the Conversation menu. What is said there stays out of files, notifications and scripts unless you choose otherwise.
- Scripts in JavaScript and plugins in C#, which can change or stop everything that happens and add commands, settings, menu items and keys. See `docs/scripting.md`.
- Passwords in commands that are sent on connecting, and in commands of your own, are kept with the other passwords instead of in the settings file.
- Every setting is a command: `/set`, `/toggle`, `/chanset` and `/network set`. Everything in the menus is one too, and `/bind` changes keys.
- Tab completes commands, settings and their values, levels, networks, windows and file names.
- Joins, parts, modes and the like are kept in the history. `/scrollback`, `/find`, `/lastlog`, `/gsearch`, `/export` and `/urls` go through it.
- Text logs: `/set log on`, or `/log on` for one conversation.
- Files can be sent to servers that take them, from the menu, by pasting or dropping, or with `/upload`.
- Pinned conversations come first. Pins and mutes are shared with other clients through soju.
- ZNC playback can be what was missed, everything or nothing.
- Commands for timers, words that count as mentions, catching up, server operators and more. `/help NAME` says how each is used.
- Tab goes to the people after the message box.
- A link opened while AppleCat closes is no longer lost.
- A list of networks to start from, with the common ones in it.
- Channels and private chats in one window, with login, certificates, proxies, ZNC and soju.
- Speech and braille through the screen reader, with a choice of what is spoken.
- Replies, reactions, typing notices, deleting, mentions, friends and ignoring.
- History on this computer, with search, and older messages from servers that keep them.
- Windows notifications, light, dark and contrast themes, and text of any size.
- Commands, commands of your own with `/alias`, and keys that can be changed.
- Levels, windows of your own and routing, as usual on IRC, with `/window`, `/set` and `/ignore MASK LEVELS -pattern TEXT`.
- Looking after soju's networks with `/bouncer`, talking to it with `/bouncerserv`, and leaving channels open on a bouncer with `/detach`.
- Lists of bans, quiets and exceptions with `/bans`, `/quiets` and `/exceptions`.
- Times in the message list, with a choice of format.
- A sound for each of 52 events, with your own files and protection against floods.
- Keys for windows, for the newest messages, for the last private chat and for repeating what was spoken.
