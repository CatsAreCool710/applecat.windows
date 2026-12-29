# History and logs

## History

AppleCat keeps what was said on this computer, and starts where you left off. Going up from the first message loads older ones, also from servers and bouncers that keep them.

- Ctrl+F searches the open buffer, its network or everywhere, as you choose under In. What the bouncer keeps, too asks your bouncer as well, if it can search.
- F3 goes on to the next older message with the same words, and Shift+F3 to the next newer one.
- Ctrl+Shift+N goes to the first message you haven't read.
- `/lastlog word` lists the messages here with a word in them.
- `/scrollback goto yesterday` goes to a day, and `/scrollback goto 14:05` to a time.

How long it is kept, how large it can get and how much is fetched from the server after you were away are under History and logs in Settings. Encrypted buffers are left out unless you choose otherwise.

If you choose to keep it for less time or in less space, AppleCat tells you how many older lines that deletes, and only goes on when you say yes. After `/set history_days 30` you say it with `/set history_days 30 -yes`.

## Channels and chats that you closed

Ctrl+Shift+T opens the last one again, as in a browser, and `/reopen` does too. That goes back to when AppleCat started. For older ones, there is the list.

Closed buffers and history, in the Tools menu, lists the channels and chats that you closed and whose history is still there. Uncheck "Only closed buffers" to see the open ones too.

- Open, or Enter, shows one again to read. A channel isn't joined by that.
- Export writes it to a file, and Export all takes everything in the list.
- Delete, also with the Delete key, deletes its history for good after asking you.

`/history list` lists them too, `/history open #cats` opens one, and `/deletehistory #cats` says how much there is of one and how to delete it.

What happens to the history of a buffer as you close it is under History and logs in Settings: keep it, delete it, or ask. When it asks, you can also export it first.

`/gsearch -nick ann dinner` searches all of it from the message box. `-network`, `-channel` and `-server` choose where, the last for what your bouncer keeps.

## Text logs

These are plain files for other programs to read. They are off until you turn them on. You choose which buffers share a file, when a new one starts, and how files and folders are named. An example shows the result as you change it.

More logs can take only some lines, such as mentions from everywhere in one file. Log files that nothing was written to for some days can be deleted by themselves.

## Exporting

Export, in the window with your closed buffers and on the History page of a buffer's settings, asks what to export and how. It remembers what you chose for the next time.

- **What to export:** everything, the last days, or from one day to another, and which kinds of lines. The nicks can be replaced with nick1, nick2 and so on, for when you want to show a conversation without showing who was in it.
- **What it looks like:** text, a web page, a table for a spreadsheet, or JSON for other programs. The time can have any format, also in UTC. Colors can be kept, in a web page as real colors.
- **Files:** one for each buffer, or one for each year, month or day, and all of it in a zip file if you like. The zip file can have a password. Then 7-Zip opens it, but not every program can.

`/export` does the same. By itself it writes the buffer you are in to a text file and says where that is.

- `/export -days 7 -messages`: what people said in the last week
- `/export -from 2026-12-01 -to 2026-12-24 -format html`: some days as a web page
- `/export -all -files month -zip`: every buffer of the network, with a file for each month
- `/export -closed -network all`: everything that you closed
- `/export -network Example -buffer #cats cats.txt`: one from another network, in a file of that name

`/help export` tells about all of it.

## Backup

Back up, in the Tools menu, puts your settings, scripts and history in one file. Passwords are only in it if you protect the file with a password. `/backup create` makes one without a window, and `/backup restore FILE` says what it would replace and how to go on.
