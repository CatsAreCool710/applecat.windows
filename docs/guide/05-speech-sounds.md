# Speech, sounds and notifications

## Speech

AppleCat speaks through your screen reader. It speaks everything in the buffer that is open, what servers say, and mentions and private messages from the other buffers. The fallback voice is only used if you turn it on.

On the Speech page of Settings you choose what is spoken, in which words and in what order. A network or a buffer can have its own.

- Ctrl+Shift+S turns all speech on or off.
- Ctrl+F5 does that for while AppleCat is in the background.
- Shift+F5 turns the open buffer on or off.

On the Speech page, one setting is for messages in the current buffer, and Also read messages from is for the others: none of them, Status windows, all of them, or all except Status windows. Mentions and private messages have settings of their own, and each buffer can differ from this in its own settings: everything, only mentions, or nothing, whether your own messages are read there, and whether many at once are summarized.

The Speech page has a tab for each question:

- **What is spoken:** which messages and other news, and from which buffers.
- **How it is spoken:** how a message is worded. Choose one of the presets, such as with the word "mention" before or after it, with the time last, or only the message. Speech formats, under them, lets you write your own. Timestamps, emoji, links and roles are here too, and so is how messages and nicks are read in their lists.
- **In the background:** what is different while another program is in front: everything as usual, or only mentions, private messages and notices to you, and whether speech goes on while the computer is locked.
- **Summaries:** how many messages of a busy channel are read before the rest are only counted, and what you hear about the messages you missed when you come back.
- **Fallback voice:** the voice, for when no screen reader is running.

Who is typing is spoken and has a sound, also in the background. The Speech and Sounds pages each have a choice of where from: nowhere, the current buffer, private chats too, or all buffers. From a buffer that isn't open, the place is said, as in "ann is typing in #cats". Each buffer can have its own choice, under Speech and alerts.

## Messages and the nick list

The time goes before each message that is spoken. On the Speech page of Settings, under How it is spoken, you can have it after the message or not at all, and only while AppleCat is in the foreground, or only while it is in the background.

When a command such as `/lastlog` or `/names` lists lines, you hear how many there are and then the lines. Under **How it is spoken** you can have only the lines, only how many there are, or nothing. You can also choose from how many lines on a list isn't read out, which starts at 20. The lines are in the message list either way.

In **How it is spoken**, **Say formatting** starts at **Struck out only**, so you can hear which words were crossed out. Choose **All** to hear other formatting too, including bold, italic and colors. Choose **Off** for the words alone. You can also choose for just one network on its Speech page, or for one buffer under Speech and alerts. To follow the network again, type `/chanset -default speech_formatting` in that buffer.

A message that mentions you has the word "mention" after it in the list. The presets for the message list have it first, after the nick or not at all. In what is spoken as it comes, it is only there with a preset that has it.

What commands answer, from the long lists of `/help` and `/names` to a short reply, is read as it stands in the message list, with its timestamps. You can skip the timestamps of all of it on the same page.

How a message is read in the list is separate from how it looks. You can have the nick first and the time last, for example, or the role of whoever wrote it.

## Sounds

More than 70 events have a sound. Each can be turned off or have a file of your own, and [a sound theme](sound-themes) has files for many at once.

Some are off at first. Under Buffers and commands there are sounds for going to a private chat, an encrypted one, a channel, a buffer with several channels, a Status window or a buffer of your own without a channel, and back to where you were with Ctrl+Q or Ctrl+Shift+Q. "You go to another buffer" is for all others, and plays for those as well when you turn only that one on. An encrypted chat sounds like any private chat when its own sound is off. Two more are for going to the next channel in the same buffer, and to another split.

A sound profile says which sounds are on: Default, Essentials, Conversations, Channels, Comings and goings, or Everything. Change a sound in one of them on the Events tab, and it becomes Custom. Save as keeps what is on as a profile of your own, and changes to that are kept in it. `/soundprofile Night` switches to one from the message box, and `/soundprofile rename Night Evening` gives yours another name.

### Sounds of people

Someone can have a sound of their own for their messages. The People tab of Sounds in Settings lists them all, and Sound for this person in the menu of a nick adds or changes one. You choose:

- **who:** a nick, or a mask such as `*!*@example.org`
- **the sound:** one of AppleCat's, one of yours, or any file on your computer
- **where you hear it:** everywhere, only in private messages, only in channels, or only in some channels, and on all networks or one

Space turns one off without removing it. The same person can have different sounds in different places. The tab also has whether you hear them from buffers that aren't open, and what plays when one of them mentions you.

Manage people sounds on that tab is where you import sounds of your own for them: wav, mp3, flac, ogg and opus files, several at once if you like, or a zip file with many. AppleCat keeps copies, so they still play when the files are gone, and a backup has them too. It also plays, renames and removes them, and says who has which.

`/personsound` and `/own_sounds` do the same. In `/personsound ann meow -private`, meow is the sound, and `-private` is where you hear it.

A sound theme says what the sounds sound like, and goes with any profile. Sounds can play on a device of their own, such as a headset.

When a lot happens at once, sounds are held back. Different ones can play together, up to four at once. The Flood protection tab has the numbers: the time between two of the same sound, how many different ones may play together, and how many mentions in how many seconds are too many. On the When sounds play tab, you choose one sound, every sound or none for the mentions and private messages you missed.

## Notifications

They come from Windows, for mentions, private messages and more, each of which you can turn off. You can answer in the notification itself, mark the buffer as read, or mute it for an hour.

`/notifications status` tells what you are notified of, what holds notifications back, whether Windows shows them, and what became of the last one. `/notifications test` sends one after five seconds, so that you can go to another program first. The Notifications page of Settings has a button for that too.

Right-click the icon in the notification area to open AppleCat or Settings, switch Do not disturb on or off, or exit. On the General page of Settings, turn off Show an icon in the notification area to remove it, or type `/set tray_icon off`. Keep running when closed needs the icon. If Windows won't show it, closing minimizes the window instead.

## Quiet

On versions of Windows 11 that report Do not disturb, AppleCat holds back message sounds while it is on, including during a Focus session. It also does this during a presentation or while a program uses the full screen. You can change that and choose separately whether to hold back speech. Answers to what you do still come through. In Settings, choose Notifications, Do not disturb, or use `/set dnd_system_sounds off` and `/set dnd_system_speech on`.

- **Do not disturb** holds back speech, sounds and notifications, for a time, every day in hours that you choose, or until you turn it off. People you choose still get through.
- **Mute everything here,** under Mute in the Buffer menu, is for one buffer. Mute everything for, beside it, has a choice of times, from 30 minutes to a week.
- **Filters** hide messages with a text in them, everywhere or in one channel.
- **Don't speak messages containing** keeps such messages in the list and only leaves out the speech, for a channel with a file server, for example. It is on the Speech page of Settings and of a network, and in the settings of each channel and private chat. `/speechfilter` does the same.
- **Joins, quits and away,** in a channel's settings (Alt+Enter), says which of these the channel shows, and which are spoken.
- `/ignore` hides what someone writes. Ignored, friends, relay bots and nick colors, in the Tools menu, has everyone you ignore, and you can add and remove them there. If the server can hold back messages itself, its lists are there too.
