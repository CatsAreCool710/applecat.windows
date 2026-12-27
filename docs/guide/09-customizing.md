# Making it your own

## Keyboard shortcuts

Every action can have a shortcut, on the Keyboard shortcuts page of Settings. A shortcut can also run a command:

    /bind Ctrl+F2 /away Lunch

## Aliases

An alias is a name of your own for one or more commands. AppleCat comes with some, such as `/j` for `/join`. They are on the Aliases page of Settings, where you can change and remove them, and bring back the ones that are gone.

    /alias brb /away Back soon; /me will be right back

`$*` is all that you type after the name, `$0` the first word, and `$1-` everything from the second on.

## Timers

A timer runs a command after a time, once or again and again, such as `/speak Tea is ready` after 4 minutes. Timers in the Tools menu starts, lists and stops them. So does `/timer`. They end when AppleCat is closed.

## Variables

A [variable](variables) is a name with a `$` in front that AppleCat fills in, such as `$N` for your nick. They work in aliases, shortcuts, default messages, CTCP replies, commands on connecting, and scripts.

## Finding a setting

Ctrl+F in Settings finds a setting by any words in its name or the name of its page, and goes to it.

## Settings by typing

Every setting has a name for `/set`. The [settings](settings) page lists them. `/set -default NAME` puts one back as it was at first.

## Scripts and plugins

`/script find` and `/plugin find` list what you can get, and so does Get more in the window for them, in the Tools menu. Before anything is installed, AppleCat shows who made it, its license and what it does.

That window has a tab for plugins and one for scripts. Each tab tells how many have updates. What's new says what an update brings before you install it with Update or Update all. Shift+F10 has what you can do with the selected one. Their settings are in Settings, on a page for each. What one has for a single channel or private chat, such as announcing new tracks there, is on its page in Conversation settings, which Alt+Enter opens.

Scripts are written in JavaScript. [How to write one](scripting) has everything they can do.
