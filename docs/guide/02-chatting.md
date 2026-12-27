# Chatting

## Writing

Enter sends, and Shift+Enter starts a new line. Text that starts with a / is a command, and all of them are on the [commands](commands) page. Start with // to send a / as text. A command leaves the message box when you press Enter, also when it can't be done. Up brings it back to change it. What you typed and didn't send is kept when AppleCat closes.

Tab finishes what you began: a nick, a channel, a command, one of its options, or an emoji's name such as `:cat`. Press it again for the next one.

AppleCat also suggests these as you type:

- Tab uses the first suggestion.
- The Down and Up arrows choose another, and then Enter or Tab uses it.
- Enter without choosing sends what you typed. To have it use the first suggestion instead, turn on "Enter uses the first suggestion" on the Typing page of Settings.
- Escape puts the suggestions away.

Up on the first line brings back what you sent before.

Ctrl+B is bold, Ctrl+Shift+I italic and Ctrl+U underline. The Edit menu has colors too.

## Answering

The context menu of a message has Reply, React, Copy and what else can be done with it. Which of them are there depends on the server.

Older programs don't show which message a reply is for. AppleCat can quote it for them: turn on "Quote the message in replies" on the General page of Settings.

## Mentions

A message mentions you when your nick is in it as a word of its own. "apples" doesn't count for apple, and neither do links and channels with your nick in them. If your nick is a common word, choose "My nick counts only at the start of a message" under Messages in Settings.

Highlight words count as mentions too. They can be for everywhere, one network or one channel, and a `*` in one stands for any letters.

Mentions of you in the Go menu has all of them, from every conversation. Enter goes to one, and the next time it starts where you were. `/mentions` lists the latest ones here instead.

## Copying

Ctrl+C in the message list copies the message, in the format that you choose under Messages, Copying. Ctrl+Shift+C copies only its link. Ctrl and a number says one of the last ten messages, and copies it when pressed twice.

Shift+Up and Shift+Down in the message list select several messages, and Ctrl+A selects all. Ctrl+C then copies them, one on a line.

## Links

Enter on a message opens its link. When there are several, you choose from a list.

A message's menu can look up the title of its link, and so does `/title`. Under Messages in Settings, AppleCat can look up all new links, and show their pictures small under the message. That is off at first, because the sites see your address, or that of your proxy. Links in encrypted messages are never looked up by themselves.

Links in the Go menu has every link that was sent here, or everywhere. Enter opens one, and Go to message shows what was said about it.

## Long texts

When what you send has five lines or more, AppleCat asks how: as a text file with one link, where the server takes files, joined into one line, or as it is. The number of lines is under Messages in Settings.

F4 opens the selected message by itself, in a box where you can read it by letter, word and line, and select and copy a part of it. Below the message are what it answers, its reactions and when it came. `/view` does the same with the last message.

## Private chats

`/query nick` opens one, and so does Enter in the nick list. Ctrl+Q goes to the last one.

### Message requests

Private messages from strangers can wait until you accept them. Turn that on under Messages, Private chats in Settings. You hear once that someone wrote. Message requests in the Tools menu, or `/requests`, shows who is waiting, and there you accept, refuse or ignore them. Friends and people you wrote to aren't strangers.

## Being away

`/away Lunch` tells others that you are away, and `/back` that you are here. The nick list says for how long someone has been away, and `/awaylist` lists them with their reasons.

`/away -time 30m Lunch`, or `/awayfor 30m Lunch`, sets you away for half an hour. In Settings, Default messages, Away, AppleCat can also mark you away when you haven't used the computer for a while or have locked it.

The same page has two more, which are off at first:

- **Mark me back when I send a message:** messages and actions that you send yourself count. Notices, messages to services such as NickServ, and what scripts say don't.
- **Answer private messages while I'm away:** each person who writes to you gets one answer, such as "I'm away: Lunch", until you are back. Bots, services, people you ignore and encrypted OTR chats get none. The server tells people that you are away too, but not every program shows that. If another of your devices on the same bouncer answers too, people get both.

A channel can be told when you use `/away` and when you are back. Many channels don't welcome that, so none is told until you choose it, with `/awaytell` in the channel or in its settings (Alt+Enter), Channel and messages. `/awaytell list` lists the ones you chose. Going away again within five minutes isn't told.

Away limits, on the Default messages page, has how often a channel is told, after how long the same person gets another answer, and how many people are answered in a short time.
