# Changelog

What people using AppleCat would notice, in the style of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow [Semantic Versioning](https://semver.org).

The newest section is the notes of a release: on its page, in AppleCat before it updates, and under What's new in the Help menu.

## [0.1.0] Unreleased

The first version.

### Added

- **Keyboard shortcuts** lists only what has a shortcut. Add takes an action or a command, which you can type or choose from a list of everything, and the shortcut, which you can type or press. `/bind -list` shows every action.
- **More shortcuts:** Alt+Shift+Up and Alt+Shift+Down go through the mentions of you, Ctrl+Shift+H lists all of them, Ctrl+Shift+R marks everything as read, Ctrl+Shift+Q goes to the last viewed conversation, and F2 changes the topic.
- **More text styles:** strikethrough (Ctrl+Shift+X), monospace and reverse, under Format in the Edit menu. Ctrl+O goes back to plain text.
- **Menu items of scripts as commands:** what a script puts into the menu of messages or nicks can be told which one, such as `/read_thread 3` for the third last message, or `/edit_note bob`.
- **Connection settings** have a page of their own: prefer IPv4 or IPv6, how to connect again, which channels to join then, and one proxy for all networks. Each network can differ.
- **No more losing the connection every few minutes** because of IPv6: AppleCat goes over to IPv4 after such a loss. You can turn that off.
- **Plugins in the status bar:** what is playing, your AI usage, room temperatures or how busy the computer is, in a format of your own. You turn each on under Status bar in the Extras menu. Say status (Ctrl+I) reads them.
- **Finding faults:** `/debug` shows why a sound didn't play, all about a message, hidden characters, and what scripts do. `/rawlog` writes the raw log to a file, and `/recv` acts as if the server had sent a line.
- **For script and plugin makers:** check for mistakes and reload when saved, in the menu of a script or plugin or with `/script` and `/plugin`. `/plugin new` begins a plugin.
- **For sound theme makers:** `/soundtheme` can begin a theme, check it, play all of its sounds and pack it. The Themes tab has a Check button.
- **Running programs:** `/exec` runs a command and reads you what it writes, such as `/exec ipconfig`. `/exec -o` sends that to the open channel or chat, and `/exec -msg` to anyone. The General page of Settings has a tab for it.
- **When timestamps are spoken:** always, only while AppleCat is in the foreground, or only in the background.
- **Roles and notes from scripts and plugins:** they can say what someone is on a network that AppleCat doesn't know well, such as a subscriber, and add a note to a message. They can also make a new password before each connection.
- **More guides:** the words and commands of IRC, bouncers and Ergo, what AppleCat does with a screen reader, making a sound theme, and troubleshooting. F1 opens them.
- **Who wants to write to you:** when you only take messages from people you accept, AppleCat tells you who else tries, and how to let them.
- **More services:** `/as` and `/x3` ask AuthServ and X3, on the networks that have them.
- **Text sizes** of their own for messages, the message box and the conversation list, as the nick list has. They are under Appearance, Window. The setting for the zoom is called `zoom` now, not `text_size`.
- **Safer updates:** a new version is written completely before it takes the place of the old one, and the old one comes back when that fails. Setup no longer installs into a folder with other files in it.
- **Bookmarks:** keep a message for later, with a note. They are in the Go menu.
- **Layouts:** move conversations up and down with Ctrl+Shift+Page up and Page down, and save the whole order, with pins and windows, to go back to it.
- **Conversation settings** have what is spoken there: everything, only mentions or nothing, your own messages, and whether many at once are summarized. They also show the pictures of links, or not.
- **Hidden lines:** something that Settings hides everywhere can still be shown in one conversation.
- **What you missed** can be told when you come back from another program, with who wrote and how many mention you. `/missed` does it at any time.
- **Sounds of people:** give someone a sound of their own, for all their messages or only for private ones, some channels or a network. The People tab of Sounds in Settings lists them, and Sound in the menu of a nick adds one. You also choose what plays when that person mentions you.
- **Manage people sounds:** import sound files, or a zip file with many, and use them for people. AppleCat keeps copies, and backups have them too. It is a button on the People tab of Sounds in Settings.
- **Server features:** what a server offers and what of it is used, in the Tools menu or with `/cap`. The settings of a network turn each one on or off.
- **Mouse and scrolling:** choose what a double click on a nick and a middle click on a conversation do. Page up and Page down can scroll the messages from the message box, or go half a page.
- **Several pictures:** all pictures of a message are shown, as wide as you like. Click one to see it larger, or hide it.
- **Find their messages** goes back through what one person said.
- **Do not disturb** can turn itself on every day, in hours you choose.
- **Keys for sites:** a script or plugin that needs one signs in with its own command, such as `/roomtemp signin`, or on its page in Settings.
- **Names of variables** from scripts and plugins start with the name of what they are from, such as `$nowplaying.title`, so that no two are the same.
- **Shortcuts of your own** go before the number keys, so Alt+Q and the like can do something else.
- **Extras menu:** scripts and plugins can put what they add in a menu of its own. It is only there when something is in it.
- **Script editor:** New script and Edit, under Scripts and plugins, or `/script new` and `/script edit`. F5 saves a script and loads it again, and a mistake is read out with its line.
- **Topic:** Tab after `/topic ` puts the topic in the message box, so that you can change a part of it. Changing it no longer loses its colors.
- **Spam protection**, once you turn it on, keeps messages silent that are repeated or name many people at once, or doesn't show them at all. AppleCat also warns about strangers who pass for NickServ or a friend, or want you to type a dangerous command. That can be turned off.
- **Fake links:** also numbers for addresses, names such as `example.com.other.net`, dangerous kinds of files and e-mail addresses. You can list sites that you trust, and sites to always be asked about.
- **Joins, parts and quits** in a row can be one line, if you turn that on. Enter shows each of them.
- **Long messages** can show only their start, with Show more. That is off at first.
- **Space:** compact, normal or relaxed, in one choice under Appearance, and compact lists and bars for more messages on the screen. Text art is made to fit the window.
- **Your profile:** pronouns, status and more, on networks that keep them.
- **Read receipts** in private chats, if both sides turn them on.
- **Logging in:** when NickServ asks who you are, AppleCat offers to log in and remember it. It logs in to QuakeNet without sending your password.
- **Ignoring** can also be left to the server, so that private messages from someone don't even reach you.
- **Previous unread:** Ctrl+Shift+E goes back through conversations with something new, as Ctrl+Shift+A goes on.
- **More settings:** the device that sounds play on, whether the computer stays awake while connected, asking before a pasted command runs, notifications for errors and for friends who go offline, deleting old log files, and what happens to the history of a conversation that you close.
- **Pinned conversations** can be put in an order, and `/export` can take only some days or only messages, leave out addresses, or write every conversation.
- **Sounds for what you do:** giving or taking op and voice, banning, lifting a ban, changing the topic, inviting someone and changing your nick each have a sound of their own.
- **Fake links:** AppleCat asks before it opens a link that may go somewhere else than it seems, such as one with lookalike letters, and says where it really goes. Copying one tells you too.
- **Number keys do more:** Ctrl and a number three times copies the link in that message. Ctrl+Shift and a number copies it in another format, goes to it, or opens its link. Settings has what each press does.
- **Show picture** opens the picture of a link in a window, to copy, save or see in full size. Pictures under messages no longer need the titles of links.
- **Pictures and sounds of scripts and plugins:** they can show a picture in a window or under a line, and play sounds of their own.
- **Message requests:** private messages from people you don't know can wait until you accept them.
- **Shortcuts for commands:** put a command, or several, on any keys, also on two keys one after the other. An action can have more than one shortcut.
- **Many more settings:** what is spoken in the background, which events notify you, every number of the sound flood protection, how large the history gets, what to hold with a number key, whether Enter sends, and more. All of them are in Settings and in `/set`.
- **More for scripts and plugins:** they can show lists, ask questions, show pages, fill every menu and put a text in the status bar.
- **Ban search:** `/bans ann` shows the bans that keep ann out.
- **Conversation list** in the View menu shows or hides it.
- **Get more** has a tab for plugins and one for scripts.
- **Wide `/names`:** as many columns as fit in the window.
- **Speech filters:** messages that contain a text of your choice stay in the list and aren't spoken, everywhere, on one network or in one channel.
- **Joins, parts and quits** can be hidden, or shown and not spoken, in each channel's settings.
- **Development builds** are offered the next one by themselves. `/set update_channel stable` keeps to finished releases.
- **Import**, in Networks, brings your networks over from the settings file of another IRC program or a phone's backup.
- **Direct chats:** DCC chat, in the menu of a nick, talks straight to someone without the server. Chats and files over DCC can be encrypted.
- **Jump to latest** and **Jump to first unread** are buttons over the messages, in every conversation. They show only when you are far enough up, or when the first unread message is out of sight. Tab reaches them after the messages.
- **Mentions and links** have a window each in the Go menu, from every conversation. Enter goes to a mention, or opens a link.
- **Finding:** F3 and Shift+F3 go to the next older or newer message with the same words, and Ctrl+Shift+N to the first one you haven't read. Search can ask your bouncer too.
- **Selecting several:** messages to copy at once, and nicks to mention, invite, ignore, op or kick together.
- **Long texts** can go out as a file with one link, or joined into one line, in place of many messages.
- **Networks** can be moved up and down in the list. `/server` with an address connects right away.
- **Link titles:** a message's menu can look up what its link goes to, and Messages in Settings can do it for all new links, with pictures if you like.
- **Server notices** for IRCops can be sorted by kind, each into a window of its own, or hidden.
- **Timers** in the Tools menu run a command after a time, once or again and again.
- **Conversation menu:** Ask for an invite, and Look up someone, also who had a nick before.
- **Server's own lists** of who is silenced, and who may write to you, beside the people you ignore.
- **Menus:** Invite to channel for a nick, Detach for a channel on soju or ZNC, and items from scripts and plugins for messages, nicks and conversations.
- **Away:** sending a message can mark you back, and people who write to you privately can get one answer each while you are away. Settings has the limits, under Default messages.
- **Command output,** such as that of `/help` and `/names`, is read with its timestamps, as it stands in the list. Speech settings can skip them.
- **Status bar:** shows what screen readers are told, such as why a command didn't work.
- **Drafts:** what you typed and didn't send is still there after AppleCat was closed.
- **Right to left:** Arabic, Hebrew and the like are laid out that way.
- **Conversation settings** have a page for each script and plugin that has something to set for one channel or private chat.
- **Message viewer:** F4 opens the selected message by itself, to read by letter and word and to copy a part.
- **Lists** that change while you are in them keep your place. Space on a sound event says only what changed.
- **Away:** for a time with `/away -time 30m`, while the computer is locked, and told to the channels that you choose with `/awaytell`. People going away and coming back have sounds.
- **Certificates:** expired and unsigned ones are refused, with the reason. You can trust one by its fingerprint, here and on soju or ZNC.
- **Accounts:** Register account in the AppleCat menu makes one on the network, and logs in to it from then on.
- **Ignored, friends and relay bots:** one window for all of them, with levels and times for who is ignored.
- **Saved history:** a list of every conversation with history, to export or delete one at a time.
- **Settings:** Ctrl+F finds any setting by its name.
- **Netsplits:** everyone who leaves or comes back in one is told in one line.
- **Leaving:** a channel can stay open after you leave it, and you choose for each whether it is joined on connecting.
- **Message list:** new messages and new days are separators of their own, which screen readers announce as such. New messages moves on when you read elsewhere, and goes when you leave the conversation.
- **Networks:** the common ones are in the list from the start. Several at once, with login by password, certificate or key, proxies, and settings of their own for nearly everything.
- **Bouncers:** Add bouncer in Networks connects to soju or ZNC, also before it has any networks, and its window adds them. It looks after networks, channels, playback, certificates and users. A server that turns out to be a bouncer can be set up as one. Missed messages are fetched, each once.
- **Messages:** replies, reactions, deleting, formatting, links and typing notifications, where the server has them. Replies can quote what they answer, for people with older clients.
- **Typing:** screen readers read words as you type them. There are suggestions for commands, @nicks, #channels and :emoji, which say how to choose them, tab completion, spelling, and a question when a message was all in capitals.
- **Speech:** through NVDA, JAWS and others, or Narrator. You choose what is spoken, in which words and order, and where the network's name and the word mention go. A Windows voice can read when no screen reader is running, with its own speed and volume. Typing in the current conversation is heard in the background too, unless you turn that off.
- **Accessibility:** a page in the settings with zoom, high contrast, bold text, shapes before nicks, thicker focus outlines, larger buttons, sound names, and a frame around the window for mentions.
- **Look:** light, dark or your contrast theme, four message layouts, one of them your own, and your choice of colors, fonts, icons and spacing. Zoom with Ctrl+Plus, Ctrl+Minus or Ctrl and the mouse wheel.
- **Windows:** full screen with F11, and a window of its own for any conversation with Ctrl+Shift+W, on any screen. Everything comes back in its place.
- **Mouse:** a button to the newest messages, middle-click to close, files dropped anywhere, and whole dates and addresses when you point at them. The taskbar button shows how many mentions and private messages wait.
- **Sounds and notifications:** 58 sound events with profiles, your own too, and themes, protection against floods, and Windows notifications with Reply, Mark as read and Mute for 1 hour.
- **Quiet:** Do not disturb, for a time or until you turn it off, and speech, sounds, notifications and filters for each conversation.
- **Mentions:** your nick counts when it is a word of its own, and highlight words can have wildcards.
- **Away:** how long people have been away, in the nick list, WHOIS and private chats, and Away for you by yourself or after a while.
- **Channel and IRCop tools:** bans by nick, host, account or domain, for a time or for good, modes, topic, server bans, announcements and statistics.
- **History and logs:** kept on this computer and searchable, with text logs in files, folders and names of your choice.
- **Encryption:** FiSH for channels and private chats, and Off-the-Record for private chats. Passwords are protected by Windows.
- **Files:** sent to servers that take them, or straight to a person.
- **Commands:** everything is one, settings included. Short ones such as `/j` are aliases that you can change or remove, and keys can run commands.
- **Scripts and plugins:** in JavaScript and C#, with commands, settings pages, variables and keys. They come in packages that open with Enter in File Explorer, or from Get more in Scripts and plugins. A tab for each tells what has updates, and what is new in them.
- **Help:** a help file with F1, all commands with Ctrl+Shift+/, all keyboard shortcuts with Ctrl+/, and `/help` for each command, with examples and what else to look at.
- **Updates:** stable versions or development builds from GitHub, as often as you like, with what's new before you update, as a page with headings. The portable copy updates too. Scripts and plugins are checked as often as you choose for them.
- **Installer and portable copy:** the installer sets up `irc:` links and `.applecat` packages, and asks about starting with Windows. The uninstaller asks whether your settings and history go too.
- **Backup:** settings, scripts and history in one file, with passwords only if you protect it with one.

### Changed

- What a command answers is in the message list, and no longer only spoken. That goes for scripts and plugins too, such as `/np -me`.
- Timestamps are spoken before new messages, as they are read in the message list. You can turn that off on the Speech page of Settings.
- The help is about Windows only. Linux and the Mac have a page on the website.
- **Long pastes:** AppleCat also asks about one very long line that makes many messages, and about commands such as `/me` with many lines after them. It says how long sending takes and where an upload goes, offers your own upload site, and no longer offers to upload what you write in an encrypted chat.
- A connection that breaks every few minutes is retried more slowly each time, until one lasts 10 minutes.
- For server operators on UnrealIRCd, server notices are sorted by what the server says they are about, not only by their words.
- **Removing a network** asks about its history only when there is some. For one that never connected it is just yes or no.
- **New sounds** for kicks, failed file transfers and what you do yourself, which are easier to tell apart.
- **Settings:** what is about reading is under Speech now, also for timestamps. Links, spam, encryption and privacy have a page together.
- **Keyboard shortcuts** list commands of scripts and plugins that a key is handy for.
- **Get more** opens on the tab that you came from.
- **Speech:** Read messages from, on the Speech page, chooses between the current conversation, that and server windows, all conversations, and all except server windows.

### Fixed

- **Blank lines** in the message box, the message viewer and the script editor are read as blank. Windows gave screen readers the line after it instead, which was then read twice.
- **Connecting:** some networks take IPv6 addresses away every few minutes, and AppleCat lost its connections each time. It uses IPv4 after that has happened once, and connects again sooner.
- **A ban behind your bouncer** no longer cuts AppleCat off from the bouncer. You see the message and stay connected.
- When a server says that you come back too often, AppleCat waits, also after a change of network or waking up. Connect in the AppleCat menu connects at once. It was unavailable while AppleCat waited.
- People you ignore are held back by the server again when your bouncer reaches its network anew.
- **Closed private chats stay closed** until someone writes something new there. They could come back after connecting, also for messages that you had read or sent on another device.
- **What you send from another device,** such as your phone, is read in the background too, as are reactions, deleted messages and channels you join or leave.
- **Ctrl+Tab** no longer goes through the rows of a list, such as the networks. In windows with tabs it goes to the next one from everywhere, also from the buttons at the bottom.
- **Off-the-Record** chats that AppleCat answers by itself always start, also on a slow connection.
- **Short replies to commands**, such as how to use `/whois`, are lines in the message list and are read with their timestamp. "Skip timestamps when reading command output" is for all of them.
- **Busy channels:** when you have them summarized, answers to your own commands are read in full, and so are errors.
- **Filters** of Mentions, Links and the lists of plugins say how many are left once you stop typing.
- **Export:** `/export cats.txt` writes to your own folder, and not beside the program, and says where the file is.
- **Scripts use your proxy:** what a script gets from the web goes through the network's proxy, so sites don't see the address that you hide.
- **Commands** always leave the message box when you press Enter, also when they don't exist. Up brings them back.
- **Certificates:** the question about one that can't be trusted can't be answered by accident while you type.
- **Passwords:** a password that NickServ refused doesn't replace the one that works. Passwords in key commands are protected like the others.
- **Bans for a time** end even if you weren't an operator for a while. A kick followed by joining again leaves you where you are.
- **Getting scripts and plugins** no longer takes focus somewhere else.
- **Shortcuts** are named after the keys on your keyboard, not a US one.
- **Search** says which network a message is from, and goes to old messages at once.
- **Large text and several screens:** long labels and rows of buttons go on in the next line, and dialogs fit the screen that they are on. Zoom changes open ones too.
- **Contrast themes:** who is away can be read in the selected row of the nick list.
- **Speech:** a server window can be kept from being read while another conversation is open, in its own settings.
- **Notes** in dialogs can be read line by line with the arrows.
