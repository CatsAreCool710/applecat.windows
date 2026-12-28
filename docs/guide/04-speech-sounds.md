# Speech, sounds and notifications

## Speech

AppleCat speaks through your screen reader. It speaks everything in the conversation that is open, and mentions and private messages from the others. The Windows voice is only used if you turn it on.

On the Speech page of Settings you choose what is spoken, in which words and in what order. A network or a conversation can have its own.

- Ctrl+Shift+S turns all speech on or off.
- Ctrl+F5 does that for while AppleCat is in the background.
- Shift+F5 turns the open conversation on or off.

On the Speech page, one setting is for messages in the current conversation, and Also read messages from is for the others: none of them, server windows, all of them, or all except server windows. Mentions and private messages have settings of their own, and each conversation can differ from this in its own settings: everything, only mentions, or nothing, whether your own messages are read there, and whether many at once are summarized.

The tab When it is spoken says what is spoken while another program is in front: everything as usual, or only mentions, private messages and notices to you. It also has whether speech goes on while the computer is locked, and how many messages of a busy channel are read before the rest are summarized.

Who is typing in the current conversation is spoken in the background too, and has a sound. The Speech and Sounds pages each have a setting to turn that off, and each conversation can have sound, speech, both or nothing.

## Messages and the nick list

What commands answer, from the long lists of `/help` and `/names` to a short reply, is read as it stands in the message list, with its timestamps. On the Speech page of Settings, under How it is spoken, you can skip the timestamps of all of it.

How a message is read in the list is separate from how it looks. You can have the nick first and the time last, for example, or the role of whoever wrote it.

## Sounds

More than 60 events have a sound. Each can be turned off or have a file of your own.

A sound profile says which sounds are on: Default, Essentials, Conversations, Channels, Comings and goings, or Everything. Change a sound in one of them on the Events tab, and it becomes Custom. Save as keeps what is on as a profile of your own, and changes to that are kept in it. `/soundprofile Night` switches to one from the message box.

Someone can have a sound of their own, on the Sounds of people tab or with `/personsound ann private`. You choose whether you also hear it from conversations that aren't open, and what plays when that person mentions you.

A sound theme says what the sounds sound like, and goes with any profile. Sounds can play on a device of their own, such as a headset.

When a lot happens at once, sounds are held back. The Flood protection tab has the numbers for that: the time between two sounds, and how many mentions in how many seconds are too many. For mentions you missed while you were away, you choose one sound, every sound or none.

## Notifications

They come from Windows, for mentions, private messages and more, each of which you can turn off. You can answer in the notification itself, mark the conversation as read, or mute it for an hour.

## Quiet

- **Do not disturb** holds back speech, sounds and notifications, for a time, every day in hours that you choose, or until you turn it off. People you choose still get through.
- **Mute everything** in the Conversation menu is for one conversation. Mute everything for has a choice of times, from 30 minutes to a week.
- **Filters** hide messages with a text in them, everywhere or in one channel.
- **Don't speak messages containing** keeps such messages in the list and only leaves out the speech, for a channel with a file server, for example. It is on the Speech page of Settings and of a network, and in the settings of each channel and private chat. `/speechfilter` does the same.
- **Joins, parts and quits,** in a channel's settings, says which of these the channel shows, and which are spoken.
- `/ignore` hides what someone writes. Ignored, friends and relay bots, in the Tools menu, has everyone you ignore, and you can add and remove them there. If the server can hold back messages itself, its lists are there too.
