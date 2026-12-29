# History and logs

## History

AppleCat keeps what was said on this computer, and starts where you left off. Going up from the first message loads older ones, also from servers and bouncers that keep them.

- Ctrl+F searches the open buffer, its network or everywhere, as you choose under In. What the bouncer keeps, too asks your bouncer as well, if it can search.
- F3 goes on to the next older message with the same words, and Shift+F3 to the next newer one.
- Ctrl+Shift+N goes to the first message you haven't read.
- `/lastlog word` lists the messages here with a word in them.
- `/scrollback goto yesterday` goes to a day, and `/scrollback goto 14:05` to a time.

How long it is kept, how large it can get and how much is fetched from the server after you were away are under History and logs in Settings. Encrypted buffers are left out unless you choose otherwise.

Saved history, in the Tools menu, lists every buffer with history, also those that are closed. You can export one to a text file or delete it. `/history list` lists them too, and `/deletehistory #cats` says how much there is of one and how to delete it.

`/gsearch -nick ann dinner` searches all of it from the message box. `-network`, `-channel` and `-server` choose where, the last for what your bouncer keeps.

## Text logs

These are plain files for other programs to read. They are off until you turn them on. You choose which buffers share a file, when a new one starts, and how files and folders are named. An example shows the result as you change it.

More logs can take only some lines, such as mentions from everywhere in one file. Log files that nothing was written to for some days can be deleted by themselves.

## Exporting

`/export` writes the history of a buffer to a text file and says where it is. `/export cats.txt` puts it in your own folder. `-days 7` takes only the last week, `-messages` only what people said, `-nohosts` leaves out where they connect from, and `-all` writes every buffer of the network. `-network Example -buffer #cats` takes one from another network.

## Backup

Back up, in the Tools menu, puts your settings, scripts and history in one file. Passwords are only in it if you protect the file with a password. `/backup create` makes one without a window, and `/backup restore FILE` says what it would replace and how to go on.
