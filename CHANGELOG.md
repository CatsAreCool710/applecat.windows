# Changelog

What people using AppleCat would notice, in the style of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow [Semantic Versioning](https://semver.org).

## [0.1.0] Unreleased

### Fixed

- The arrow keys go through all tabs of a page. Before, they only went to those in the same row.
- Off-the-Record: when a nick changes hands during a conversation, nothing you type goes there unencrypted any more until you say so. Before, the next message did.
- Two people's histories and settings are no longer joined when one takes the nick of the other.
- NickServ only gets your password by itself once a login with it has worked. Until then you are asked to type `/login`.
- The topic of an encrypted channel is encrypted too.
- Missed messages: "New messages" starts at the oldest one, and moves on when you read on another device.
- Highlight words can have spaces and signs with `*`, ignore capitals in every language, and `?` is just a question mark.
- First message no longer goes to the newest one. Your place comes back even when its line wasn't kept.
- Text logs for each day are closed when the day is over, and messages with several lines can't look like messages of others.
- Forgotten history is wiped from the file, not only taken off its lists.
- A portable copy can't be made inside the data folder, and one that couldn't be finished is started over.

### Changed

- The menus are laid out anew: AppleCat, Edit, View, Conversation, Go, Speech, Tools and Help. What was in the Message menu is in the menu of each message.
- Settings have fewer pages, with tabs. How messages and timestamps look is under Appearance, and what is read in the message list and nick list is under Speech.
- Text logs: which conversations share a file, how often a new one starts, and the folders are separate choices, with an example of the result. A name of your own can have `{week}`, `{hour}` and `{weekday}` too, and can be a path anywhere.
- `/ban`, `/kickban` and the like take `-host`, `-nick`, `-user`, `-domain` or `-account`, several nicks, and `-time 30m`. Someone who isn't there is looked up first. `/unban` also takes a number from `/bans`.
- Speech is on or off for each conversation, with separate choices for the background and for when another conversation is open. `/ftts` turns speech on or off, `/ftts here` only in this conversation, and `/ftts background` only while AppleCat is in the background. Shift+F5 and Ctrl+F5 do the last two.
- Speaking incoming messages in the background now does what it says for the current conversation too.
- "Alerts for" is gone. Speech, sounds and notifications each have a switch, and Mute everything also silences mentions.
- Message and event sounds are for the current conversation or all of them, with one switch for the background.
- Settings that were "Default, Yes or No" are plain checkboxes that show what applies.

### Added

- An installer, and a portable copy to download.
- A first start that asks for your nick and the most common settings. Setup in the Help menu opens it again.
- About AppleCat, with the licenses of everything in it.
- A Bouncer window for soju and ZNC (Ctrl+Shift+B), Channel tools (Ctrl+Shift+M) and IRCop tools.
- The role of who wrote a message is read with it, and how messages read is separate from how they look.
- The lag is in the status bar. Ctrl+Shift+G says it.
- `irc:` and `ircs:` links and `.applecat` packages open in AppleCat. The installer sets that up, and asks whether AppleCat starts with Windows. The settings have all three, and show what Windows really does.
- Back up and restore settings, scripts and history, in the Tools menu.
- Scripts and plugins come in packages: Enter on an `.applecat` file in File Explorer shows its version, author, license and what it does, and asks before installing it. Install and Remove are also under Scripts and plugins.
- Scripts and plugins have their settings on pages of their own in the settings window, once they are loaded.
- Enter on a message opens its link, or lists them when there are several. Without one it opens the menu, as before.
- Login by certificate, by key and with any SASL method, and many more settings for each network.
- Sound presets and themes, and a skin tone for emoji.
- Whether writing to someone opens a private chat, whether unused ones close, and a question before pasting many lines or exiting.
- `/set -clear`, `-default` and `-section`.
- How the message list looks is up to you, in the settings under Appearance: a layout of your own with formats, colors for each part, dividers, shading, the width of the nick column, and roles such as op and bot as signs, words or icons, there and in the nick list.
- A conversation can have its own window, on another screen if you like: Own window in the View menu, or Ctrl+Shift+W. It does everything the main window does. Closing it puts the conversation back.
- Full screen with F11, for each window.
- Every window comes back where it was, on the same screen, also with screens of different scales.
- Icons for joins, parts and other events, for encrypted messages, and in the list of conversations.
- `/names` lists nicks in columns, with a summary at the end. `/names -count` gives only the summary, and `-ops`, `-halfops`, `-voices` and `-normal` only those nicks.
- Ctrl+1 to Ctrl+0 pressed twice copies that message, and so does `/copy`. What is copied of a message is up to you, in the settings.
- Channel modes and bans have a window, in the Conversation menu: turn modes on and off, set the key and limit, and add or remove bans, exceptions and mutes.
- Bold, italic, underline, color and plain text while you type, in the Edit menu.
- Shortcuts can run commands: `/bind Ctrl+F2 /away lunch`.
- New commands: `/url`, `/markread`, `/wii`, `/describe`, `/onotice`, `/anick` and `/aaway`. `/whois` takes a server or a second nick, `/list` takes a text to look for, and `/friend` shows who is online.
- Spelling in the language of Windows or one you choose, with a dictionary of your own.
- Hosts in joins, parts and quits, if you turn that on.
- A Go menu for moving between conversations and panes. File transfers are in the Tools menu.
- F6 stops at the topic too. Tab says when there is nothing to finish, and leaves the message box when you press it again.
- The message list says where new messages start and which are mentions, and marks both with a bar.
- Dialogs scroll when large text makes them taller than the screen, and more windows follow the text size.
- Clearer wording in menus, settings, commands and messages.
- Windows notifications have a Reply box, Mark as read and Mute for 1 hour, one for each conversation, and go away once you read it there. They no longer pop up for what a screen reader has just read, unless you want that.
- Notifications for kicks, and if you turn them on for lost connections, friends, reactions to your messages and every message in a conversation.
- The sound for a mention or private message can come again every few minutes until you read it.
- Roles: the nick list and messages show bots and server operators, and speech can say op, voiced or bot before nicks. `{role}` works in speech formats.
- For low vision and hearing: the Atkinson Hyperlegible font, the same contrast for times and details, a thicker focus outline, and sound names in the status bar.
- Suggestions while you type a command, `@nick`, `#channel` or `:emoji`. Up and Down choose, Tab uses one, Escape hides them. The first is spoken when you pause.
- Emoji by name: `:heart:` turns into ❤️.
- Timestamps are the server's, in your time zone. For servers whose clock is wrong, new messages can use this computer's clock instead.
- Replies start with the nick they are for, and can quote the message for people with older clients. AppleCat leaves the quote out where it shows what a reply answers. An answer to you counts as a mention.
- Logs can start a new file at a size, and conversations and networks can have file names of their own. `/log open mentions.log HILIGHT` keeps more logs, for some lines or places only.
- `/knockout` bans for five minutes, or as long as you say. `/mute` and `/unmute` work on servers with quiets.
- Ignoring for a time (`-time 1h`), on all networks (`-all`), except for some (`-except`), and only in speech (`/speechignore`).
- Being marked away after some minutes without keyboard or mouse, and rejoining after a kick, both off unless you turn them on.
- Commands on connect can be AppleCat's own and your aliases, with `/wait SECONDS` between them. Your modes on a network have a field, and `/umode` shows them.
- Speech formats: choose the words, the order and where the time goes, such as "ann on #cats: hello" or "ann says hello", for all networks or for one. There are sets to start from.
- Emoji in speech can be counted or skipped, and links can be read as only their site.
- CTCP replies are your own texts: VERSION, TIME, PING, USERINFO, FINGER and any other, for all networks or one, in Settings, with `/set ctcp_version_reply` or with `/ctcpreplies`. An empty one isn't sent. TIME, USERINFO and FINGER are empty until you set them.
- Quit, part, kick and away messages, for all networks or one. They, CTCP replies and aliases can have variables, such as `$N` for your nick. `/variables` lists them.
- The message list remembers the line you were on, also after AppleCat was closed, and AppleCat opens the conversation that was open last. Loading older messages leaves you on the line you were on.
- History and logging: names and folders for text logs with `{network}`, `{name}`, `{year}`, `{month}` and `{day}`, the time before each line, which lines go in, and marks for opening, closing and new days.
- Networks have settings of their own for speech, notifications, sounds, highlight words, filters, history, logs and more. Channels have highlight words too: `/hilight -network` and `/hilight -channel`. A `*` in one stands for anything.
- A conversation is spoken with its network when that isn't the one you are in. Each network can have a spoken name.
- Chat layout: messages in one line, in columns or under the nick, with your choice of spacing, line height, what is around nicks, and colors. The time can have a color and marks of its own, or show only when it changes.
- Joins, parts and quits of those who haven't said anything lately can be hidden.
- A portable copy keeps its settings and history beside the program. Create portable copy in the Tools menu makes one.
- After a crash or a damaged file, AppleCat says so and goes on with what could be saved. When Windows shuts down, it saves first.
- Screen readers get whole shortcuts, such as Alt+M, in every dialog. The server password is on the same page as the server.
- Files go straight to people and come from them (DCC): `/dcc send NICK FILE`, `/dcc get`, or File transfers in the Tools menu. A broken transfer goes on where it stopped. Nothing is taken without your yes, except from accounts in `trusted_senders`. Windows is told that received files came from someone else.
- `/login` logs in without connecting again. AppleCat also logs in again when NickServ asks, but only the NickServ it saw first on that connection.
- Servers without SASL can log you in through NickServ, with the password kept with the others.
- After connecting, one line says how many messages you missed.
- ZNC's networks are listed, like soju's, and `/bouncer add` and `/bouncer remove` work with ZNC.
- Do not disturb, with Ctrl+Shift+D or `/dnd 2h`. It holds back speech and sounds, and Windows notifications unless you let them through, and can mark you away.
- Filters for words that you don't want to see, everywhere or in one conversation, with `/filter`.
- Speech, sounds and notifications can be turned off or on for each conversation, for a while or for good. Alt+Enter opens all of a conversation's settings.
- The Up key goes back to what you sent in that conversation.
- Joining a channel says who is there, the topic and who set it.
- Settings and the network editor have a list of pages at the side. Pages with a lot in them have tabs.
- Missed messages are complete: when the connection breaks while they come in, AppleCat goes on from there the next time, and a line says so when there were too many to get. The same words said twice show twice.
- What you hadn't read still counts as unread after AppleCat was closed.
- After sleep, or when the network changes, AppleCat checks its connections at once.
- `/names` lists who is in a channel.
- You are told when messages or passwords can't be saved or read.
- Encrypted messages are never kept in a file for one conversation alone. Only "Keep messages of encrypted conversations too" allows it.
- A license: the GNU General Public License, version 3 or later.
- Messages from bridges to other chats show who said them and through which bridge. Servers with relaymsg say so by themselves. For other bridges, choose Mark as relay bot in the bot's menu, or type `/bridge NICK`.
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
- Speech and braille through the screen reader, with a choice of what is spoken. Everything in the open conversation is, your own messages too, and other channels stay quiet unless you choose otherwise. The Windows voice speaks only if you turn it on.
- Replies, reactions, typing notices, deleting, mentions, friends and ignoring.
- History on this computer, with search, and older messages from servers that keep them.
- Windows notifications, light, dark and contrast themes, and text of any size.
- Commands, commands of your own with `/alias`, and keys that can be changed.
- Levels, windows of your own and routing, with `/window`, `/set` and `/ignore MASK LEVELS -pattern TEXT`.
- Looking after soju's networks with `/bouncer`, talking to it with `/bouncerserv`, and leaving channels open on a bouncer with `/detach`.
- Lists of bans, quiets and exceptions with `/bans`, `/quiets` and `/exceptions`.
- Times in the message list, with a choice of format.
- A sound for each of 52 events, with your own files and protection against floods.
- Keys for windows, for the newest messages, for the last private chat and for repeating what was spoken.
