# IRC basics

IRC is chat in text, on networks that anyone can run. This page has the words that the rest of the guide uses, and what is good to know in your first channels.

## The words

- **Network:** servers that belong together, such as Libera.Chat. Your nick and channels are only there. The same name on another network can be someone else.
- **Channel:** a room for many. Its name starts with `#`. One that nobody is in doesn't exist, and `/join` makes it.
- **Nick:** your name on a network. Two people can't have the same one at once.
- **Private chat:** just you and one other person. It is also called a query.
- **Topic:** a line that a channel shows everyone who joins. Its rules and links are often there.
- **Mode:** a setting of a channel or of yourself, as one letter with + or -.
- **Services:** programs of the network that you write to like people. NickServ looks after nicks and accounts, and ChanServ after channels.
- **Account:** a nick that you registered with a password. **SASL** is the way to log in to it before you are seen anywhere.
- **Bouncer:** a program on a computer that is always on. It stays connected for you and keeps what you miss. ZNC and soju are the usual ones. [Bouncers and Ergo](bouncers) has more.

## Who is who

A sign before a nick says what someone can do in that channel. AppleCat can show and read the word in place of the sign.

- `@` is an operator, or op. They look after the channel, and can remove people.
- `%` is a half-operator, with some of that. Many networks don't have them.
- `+` has voice, and can talk when the channel is moderated.
- `~` and `&` are the owner and admins, on networks that have them.

Someone who runs the whole network is an IRCop, or server operator.

## Commands

A message that starts with `/` is a command. Type `/` to have them suggested. To send a message that begins with one, type `//`. These are the ones that everybody uses:

- `/join #cats` joins a channel, and `/part` leaves it.
- `/msg ann Hello` writes to ann in private, and `/query ann` opens the chat.
- `/me waves` says what you do. Others see your nick before it.
- `/nick NEWNAME` changes your nick.
- `/whois ann` tells who ann is.
- `/topic` shows the topic.
- `/away Lunch` marks you away. `/away` alone sets you back. When you aren't away, it marks you away with your usual message.
- `/ignore ann` hides what ann writes.
- `/quit` disconnects from this network. To close AppleCat, choose Exit in the AppleCat menu.

`/help` and a name explains it, and is always read in full:

- `/help join`: a command, with examples
- `/help timestamps`: a subject. It tells how it works and which settings it has. `/help speech`, `/help sounds` and `/help away` are others, and `/help topics` lists more
- `/help autofocus_query`: a setting, what it can be, what it is now, and how to change it
- `/help plugin NowPlaying`: a plugin, with its commands, settings, texts and variables. For a script it is `/help script` and its name

The answer is in the message list. To have it in a window of its own instead, check "/help and a name opens a window" on the Typing tab of the Writing page in Settings, or type `/set help_window on`. The names of other commands and settings in it are links. Each opens in the same window, and the Back button returns.

Everything has a place in the menus too.

Three menus have only what makes sense right now:

- **Network,** Alt+N, is about the network you are on: connecting, joining, the channel list, your nick and away.
- **Buffer,** Alt+B, is about what is open. In a channel it has the topic and channel tools, and in a private chat Whois and sending files.
- **Message,** Alt+M, is about the message you selected, or else the newest one from someone else: reply, react, open its link, copy it.

## When you can't join or talk

A channel's modes keep people out or quiet. The letters differ a little between networks.

- **+i:** you need an invitation. `/knock #cats` asks for one, where the network has that.
- **+k:** you need a key: `/join #cats KEY`.
- **+l:** it is full. Try again later.
- **+b:** you are banned.
- **+r:** you have to be logged in to an account. On some networks this letter means something else.
- **+m:** only people with voice and ops can talk.
- **+n** and **+t** are on nearly everywhere: only those in the channel can write there, and only ops change the topic.

## Good manners

- Read the topic, and listen for a while.
- Just ask your question. You don't need to ask whether you may.
- Wait. People leave IRC on all day and may answer an hour later. If you leave, you miss it.
- Start with someone's nick when you answer them, so that they notice. Type its first letters and press Tab.
- Don't write in private to someone you don't know without asking them in the channel.
- Put long texts, such as an error, where you can link to them. AppleCat asks when you paste a lot.
- Messages all in capitals are read as shouting.
- What you write in a channel can be logged by anyone in it.
