# With a screen reader

This page is about what AppleCat does with your screen reader, and what has been tried.

## What has been tried

- **NVDA:** used every day by AppleCat's maintainer, and what AppleCat was made with.
- **JAWS:** AppleCat speaks through it in the same way. We don't know of anyone who has tried it.
- **Narrator:** gets what AppleCat says through Windows. It hasn't been tried either.
- **SuperNova, ZoomText and System Access:** may work, as the library that AppleCat speaks with knows them. They haven't been tried.
- **Orca, Cthulhu, Fenrir and VoiceOver** are for the other systems. See [On Linux and the Mac](linux-mac).

If something reads badly with yours, that is a bug. [Troubleshooting](troubleshooting) says how to report it.

## Who says what

Two voices take turns, though they sound the same:

- **Your screen reader** reads what has the focus, as in any program: the message that you go to in the list, a button, what you type.
- **AppleCat** has your screen reader say what happens by itself: new messages, someone joining, the answer to a command. This works while another program is in front too.

So what is spoken as it comes, and how a message reads in the list, are two things with settings of their own. Both are on the Speech page of Settings. You can have the nick first in one and the time first in the other.

With no screen reader running, AppleCat is silent. The voice of Windows can read messages then, if you turn it on under Accessibility, Windows voice.

## The message list

Each message is one item, read in one go: who, what, and whatever else you chose. Reactions and what it replies to can be part of it.

- Typing goes on in the message box, so you can start to answer from the list.
- Enter opens a link in the message, or lets you choose when there are several.
- When new messages come while you read older ones, you stay where you are.
- F4 opens the message as text, to go through by word and letter.

## Without leaving the message box

- **Ctrl+1 to Ctrl+0** read the last ten messages, the newest first. Press twice to copy one, and three times to copy its link.
- **F12** says the last thing again.
- **Ctrl+I** says where you are, how you are connected and what is unread.
- **Alt+1 to Alt+0** open the first ten conversations.

## Braille

What AppleCat has your screen reader say goes to the braille display as well, where the screen reader does that. How long it stays there is up to your screen reader. The message list is read from the list itself, so it stays for as long as you are on it. AppleCat has hardly been tried with braille yet.

## Too much, or too little

- **Ctrl+Shift+S** turns all speech on or off, **Ctrl+F5** the speech in the background, and **Shift+F5** the open conversation.
- Under Speech, When it is spoken, a busy channel can be summarized: after so many messages, you hear how many more there were.
- The settings of a conversation have whether everything, only mentions, or nothing is spoken there, and whether joins, parts and quits are.
- Texts that you never want to hear, such as the lines of a file server, go under "Don't speak messages containing" in the same place.
- Under How it is spoken, a nick can be said only once for several messages in a row, and links and emoji can be shorter or left out.

## Keys that clash

If a key does something in your screen reader or in another program, it may not reach AppleCat. Every shortcut can be changed under Keyboard shortcuts in Settings, and what a second and third press of the number keys does too.
