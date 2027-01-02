# History and logs

## History

AppleCat keeps what was said on this computer, and starts where you left off. Going up from the first message loads older ones, also from servers and bouncers that keep them.

- Ctrl+F searches the open buffer, its network or everywhere, as you choose under In. What the bouncer keeps, too asks your bouncer as well, if it can search.
- Some words narrow a search down, alone or with others: `from:ann` for who wrote it, `in:#cats` and `on:Example` for the channel and network, `before:2026-12-24`, `after:2026-12` and `during:2025` for when, `has:link`, and `mentions:me`. Words in quotes, such as `"see you there"`, are looked for as they are. That works in `/search`, `/gsearch`, `/find` and `/lastlog` too.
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
- Repair history, or `/history repair`, saves what it can read from a damaged history file. It keeps the old file beside the new one.

`/history list` lists them too, `/history open #cats` opens one, and `/deletehistory #cats` says how much there is of one and how to delete it.

What happens to the history of a buffer as you close it is under History and logs in Settings: keep it, delete it, or ask. When it asks, you can also export it first.

`/gsearch -nick ann dinner` searches all of it from the message box. `-network`, `-channel` and `-server` choose where, the last for what your bouncer keeps.

## Text logs

These are plain files for other programs to read. They are off until you turn them on. You choose which buffers share a file, when a new one starts, and how files and folders are named. An example shows the result as you change it.

More logs can take only some lines, such as mentions from everywhere in one file. Log files that nothing was written to for some days can be deleted by themselves.

## Importing old logs

Import old logs, in the Tools menu, puts text logs into the history, so that you can read and search them like everything else. It reads the usual kinds from other chat programs, and AppleCat's own logs and text exports.

- **Add files and Add folder** put logs in the list. AppleCat reads each and says which channel or chat it is for, how many lines it has and from when. A log with several channels in it gets a place in the list for each. You can also drop files on the window.
- **Change,** or Enter, says where a log belongs, when its name and folder don't. With several selected, it sets the network or the year of all of them.
- **Import** takes everything that is ready. Stop ends it, and Import goes on from there later.

What is in the history already isn't added again, so you can import a log twice. Old messages don't count as unread. Lines older than what you keep would soon be deleted again, so set how long history is kept first.

`/import_log FILE` does it for one log. At first it only says what is in it, and with `-yes` at the end it imports it.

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

Back up, in the AppleCat menu, puts your settings, scripts and history in one file. Passwords are only in it if you protect the file with a password. `/backup create` makes one without a window, and `/backup restore FILE` says what it would replace and how to go on.
