# Making it your own

## Keyboard shortcuts

The Keyboard shortcuts page of Settings lists every shortcut there is. Add makes one: type what it does, or find it in the list of everything that can have one, and then type or press the shortcut. What it does is an action, such as `search`, or a command with its slash. Reset all gives every action its usual shortcut again.

`/bind` does the same:

    /bind Ctrl+F2 /away Lunch
    /bind F8,A /join #cats
    /bind Ctrl+F3 /away Lunch; /disconnect Lunch

The second has two keys: F8, and then A. The third runs two commands. An action can have several shortcuts. `/bind` alone lists all shortcuts, and `/bind -list` every action that can have one. `/bind -delete Ctrl+F2` takes one away, and `/bind -reset F9` gives a key back what it usually does. `/bind -reset -all -yes` does so for all of them.

The tab Number keys has what to hold with a number to go to a buffer or to read a recent message. Two of these can't have the same keys: choose what another one has, and they change places. Alt+Shift+1 to Alt+Shift+0 open buffers 11 to 20. If you already use any of those keys, you keep them and that group starts with None. You can change it here or with `/set keys_more_buffers`. Alt with a letter opens its menu. To bring back an old shortcut, type `/bind Alt+Q /11`, for example.

## Aliases

An alias is a name of your own for one or more commands. AppleCat comes with some, such as `/j` for `/join`. They are on the Aliases page of Settings, where you can change and remove them, and bring back the ones that are gone.

    /alias brb /away Back soon; /me will be right back

`$*` is all that you type after the name, `$0` the first word, and `$1-` everything from the second on.

## Running programs

`/exec` runs a command of Windows and reads you what it writes. Only you see it.

    /exec ipconfig

`/exec -o` sends it to the open channel or chat instead, and `/exec -msg ann` to ann. Mistakes that the program writes stay with you either way.

AppleCat treats output in the first two seconds after the program starts as an answer to your command. After that, the speech settings of the buffer apply. You hear up to 20 lines at a time. After three seconds of quiet, or when you type something to the program with `/exec -in`, AppleCat starts counting again. When the program ends, it tells you how many lines it left out of the message list.

`/exec -window %0` moves the output of program 0 to your current buffer. If you close the buffer, new lines go to the server buffer.

`/exec` by itself lists what is still running, and `/exec -close %0` ends number 0. All of them end when AppleCat closes.

Commands run in your own folder, with the Command Prompt. Both can be changed on the General page of Settings, under Running programs, along with how many lines are shown and sent.

It can do all that you can do on this computer, and doesn't ask first. Only run what you know. If you use `/exec` in an alias, leave out variables with the words of others, such as `$topic`, as the shell would run what they wrote. `/help exec` has all of its options.

## Timers

A timer runs a command after a time, once or again and again, such as `/speak Tea is ready` after 4 minutes. Timers in the Tools menu starts, lists and stops them. So does `/timer`. They end when AppleCat is closed.

## Variables

A [variable](variables) is a name with a `$` in front that AppleCat fills in, such as `$N` for your nick. They work in aliases, shortcuts, default messages, CTCP replies, commands on connecting, and scripts.

## Finding a setting

Ctrl+F in Settings finds a setting by any words in its name or the name of its page, and goes to it. Ctrl+Tab and Ctrl+Shift+Tab go through the tabs of the open page, and Ctrl+Page down and Ctrl+Page up to the next page or the one before.

## Settings by typing

Everything in Settings has a name for `/set`, and everything with a name is in a window. The [settings](settings) page lists them. Only what Windows itself keeps has commands instead: `/start_with_windows`, `/open_irc_links` and `/open_packages` each turn something on, and off when you type them again. `/set -default NAME` puts one back as it was at first. For a setting that is a list, `/set -add spelling_words purr` adds one word, and `-remove` takes one out.

`/help set NAME` tells what a setting can be, what it is now and what it was at first. `/set -default NAME` puts it back, and `/set -add NAME` and `/set -remove NAME` change one entry of a list.

## Scripts and plugins

`/script find` and `/plugin find` list what you can get, and so does Get more in the window for them, in the Tools menu. `/script refresh` and `/plugin refresh` look for what is new there right away. Get more can show one category at a time, such as Channel games, and `/script find -category` lists the categories. Before anything is installed, AppleCat shows who made it, its license and what it does.

Some scripts use a library, which is a script with functions for others. It is installed and updated along with them, and AppleCat tells you so. It isn't removed while a script needs it.

That window has a tab for plugins, one for scripts, and one for what removed ones left behind. The first two tell how many have updates. What's new says what an update brings before you install it with Update or Update all. Shift+F10 has what you can do with the selected one. Their settings are in Settings, on a page for each. What one has for a single channel or private chat, such as announcing new tracks there, is on its page in Buffer settings, which Alt+Enter opens.

Updates leave alone what you made or changed. The list marks those, and Update all leaves them out and says so. When you update such a one by itself, AppleCat asks first. Your own files are then kept in `before-update`, in the folder that Open folder shows. While something is on its way, Cancel stops it, and nothing is installed.

Remove asks what to do with the data that a script or plugin has, such as its settings and files. Keep it, and it is there again when you install the same one again, or delete it too. Passwords and keys are deleted either way. The script or plugin itself goes to the Recycle Bin, so you can get it back. The Left behind tab lists what is still there of those that you removed earlier, and how large it is. You can delete it there for one, several or all of them. That can't be undone, but a backup that you made before still has it. By typing, `/script remove hello` and `/script cleanup` do the same, and `/plugin remove` and `/plugin cleanup` do it for plugins.

`/help plugin` and the name of a plugin tells how to use it, and `/help script` does that for a script. All of it can be set by typing:

- `/help plugin NowPlaying`: its commands, settings, texts and variables, with examples
- `/help NowPlaying.format`: one setting. `/set NowPlaying.format` shows what it is now
- `/set -preset NowPlaying.format`: the texts that it offers, with what each would say now. Put a number or name after it to take one
- `/set NowPlaying.format /me is listening to $title[ by $artist]`: a text of your own. What starts with `$` is filled in, and a part in square brackets is left out when there is nothing to fill in
- `/chanset NowPlaying.announce on`: a setting that every channel and private chat has for itself

Some need a key for a site, such as RoomTemps for Sensibo. Each signs in with a command of its own, such as `/roomtemp signin`, or with the button on its page in Settings. The page where you get the key opens in your browser, and you paste the key into AppleCat, which keeps it encrypted. `/roomtemp signout` forgets it. No script or plugin asks for the password of your account.

What they add to the [variables](variables) starts with their name or a short one, such as `$np.title` for NowPlaying. In their own settings, the short name is enough.

Scripts are written in JavaScript. [How to write one](scripting) has everything they can do, and there are pages about [games](games) and [plugins](plugins).

If you use another editor, `/script watch hello` loads the script again each time that you save it. `/script check hello` says what to mend before you give it to others. `/script test hello` tries it out in a pretend channel, with people, a bot and a lost connection, and says what went wrong. Nothing goes to a real network. All three are in the menu on Shift+F10 too. For plugins, `/plugin new Hello` begins one.

New script and Edit, on the Scripts tab, open an editor. So do `/script new hello` and `/script edit hello`. AppleCat keeps your changes whenever you stop typing for two seconds, and at least every ten seconds. If AppleCat or the computer stops before you save, your changes are there the next time you open the script.

If the script changed in the meantime, choose Newer script or What I wrote. Newer script has focus first. If AppleCat can't read the changes it kept, Problems says where to find them. You can go on editing without losing that copy.

When you sign out of Windows, AppleCat tries a temporary folder if it can't keep your changes beside the script. At the next start it tells you where to find them. Move them somewhere you can keep them before Windows clears that folder. If neither place works, AppleCat asks Windows to wait for you to save the script.

- Ctrl+S saves. F5 saves the script and loads it again, so that you can try it at once.
- If something is wrong with it, AppleCat says what and in which line, and puts the caret there. Problems keeps the message.
- Ctrl+G goes to a line, Ctrl+F finds a text, and F3 and Shift+F3 go to the next and previous place with it.
- A new line begins as far in as the one before. Tab goes to the buttons.
