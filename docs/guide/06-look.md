# How it looks

Under Appearance in Settings:

- **Theme:** light, dark or like Windows, on the Colors tab. A contrast theme of Windows is always followed.
- **Color theme:** a set of colors that go together, also on the Colors tab. See Colors below.
- **Zoom:** Ctrl+Plus, Ctrl+Minus, or Ctrl with the mouse wheel. The View menu has the default zoom. The text size in Windows' settings counts too.
- **Text sizes:** messages, the message box, the conversation list and the nick list each have their own, in percent of the zoom. 150% for messages makes only those larger. The first three are under Appearance, Window, and the last under Nick list. By command: `/set message_size 150`, `box_size`, `tree_size` and `nicklist_size`. `/set zoom 150` changes everything.
- **Font:** any that Windows has, or Atkinson Hyperlegible, which was made for people with low vision.
- **Space:** compact, normal or relaxed. It sets how far apart messages and lines are, and how much room lists and bars take. Each of these has a setting of its own too.
- **Layout:** four ways to show messages, one of them your own, with a format for each part. `/format list` lists presets for that, for speech and for reading the list, and `/format messages 2` takes one.
- **Icons and roles:** roles such as op and bot can be signs, words or icons, with or without colors.
- **Timestamps:** before or after a message, in a format of your own.

Joins, parts and quits in a row can be one line, such as "3 joined, 1 left". Enter on it shows each of them. Long messages can show only their start: Enter, or Show more, opens the rest. Both are off until you turn them on in Settings, and `/unfold` opens the newest one, or `/unfold 3` that of the third last message.

## Colors

The Colors tab, under Appearance in Settings, has everything about colors. The preview of them is on the Message list tab, next to it.

- **Color theme:** six come with AppleCat: Paper, Midnight, Green terminal, Amber terminal, and one light and one dark for people who don't tell red and green apart.
- **Manage color themes:** saves the colors you have now as a theme, makes a file of a theme to give to others, and adds one from such a file.
- **Change colors:** a color of your own for each part of messages and windows, such as the background and the accent, and for the first 16 colors that people put in messages. A name such as orange works, and so does a number such as #FF8800.

Your own colors go before those of a theme. Text is made lighter or darker when it couldn't be read on its background.

By command:

- `/colortheme` lists the themes, and `/colortheme Midnight` uses one. `/colortheme default` goes back to the usual colors.
- `/colortheme save My colors` keeps the colors you have now. `/colortheme export My colors` makes a file of them, and `/colortheme add` with the path of a file adds a theme.
- `/set color.accent orange` changes one color, and `/set color` lists all of them. `/colors -reset -yes` puts all back.
- `/colors` shows the 16 usual colors for messages with their numbers, and `/colors -all` all 99.

### In what you write

Ctrl+K opens the colors for a message. All 99 are there by name, for the text and for what is behind it, and Exact color has any other. With text selected, only that gets the color.

While there is formatting in the message box, a line above it shows how the message will look. The box itself stays plain text. Buttons for bold, italic, underline, strikethrough, color and emoji are there for the mouse. Both can be turned off under Writing, Typing in Settings, or with `/set format_preview off` and `/set format_bar off`.

Ctrl+Shift+J opens the emoji, with a field to find one by name.

Some people type `*this*` for bold and `_this_` for underlined. AppleCat shows it that way. Under Appearance, Message list, you can turn that off, or also take `/this/` for italics, several words together, and leave out the signs. The settings are `emphasis`, `emphasis_italics`, `emphasis_multiword` and `emphasis_replace`.

## Conversation tabs

The open conversations can be tabs above or below the messages, besides the list at the side or in its place. Choose where under Appearance, Window in Settings, or with `/set conversation_tabs top`, `bottom` or `none`. A click or Enter opens a conversation, and the middle button and the menu work as in the list. A tab shows how many messages are unread.

## People

- **Details of a nick:** point at one, in the nick list or in a message, for what AppleCat knows about them: their role, whether they are away, their profile and address, and the channels you share. Nothing is asked from the server for it. `/set nick_cards off` turns it off.
- **Away:** people who are away are dimmer in the nick list. `/set dim_away off` shows them like the others.
- **Pictures:** some people have a picture (avatar) in their profile, and some networks have one too. Both are off, as the sites that have the pictures can see your IP address. Turn them on under Appearance, Message list and Window, or with `/set avatars on` and `/set network_icons on`.

## With the mouse

- **Right-click** a message, conversation or nick for its menu.
- **Middle-click** a conversation to close it, which leaves a channel. It can open it in its own window instead, or do nothing.
- **Double-click** a nick for a private chat, or to look them up or write their nick.
- **The back button** goes to the conversation before.
- **Jump to latest** shows when a screen or more is below you.
- **Jump to first unread** shows when that message is out of sight and you haven't been there.
- **Drag a conversation**, in the list or in the tabs, to put it in another place. A line shows where it will be. Escape cancels.
- **Drop files** anywhere on the window to send them.
- **Point at a time** for the whole date, at a link for where it goes, or at a nick for details.

What these clicks do is under General, Scrolling and mouse in Settings. There, Page up and Page down can also scroll the messages while you are in the message box, or go half a page.

The taskbar button shows how many mentions and private messages wait. Always on top is in the View menu.

## Accessibility

The Accessibility page in Settings has what makes AppleCat easier to see and hear, in three tabs.

- **Vision:** zoom, high contrast in light and dark, bold text, full contrast for details, a thicker focus outline, and larger buttons and rows. Shapes before nicks tell people apart without colors.
- **Hearing:** the name of each sound in the status bar, and a frame around the window when you're mentioned or get a private message. It shows once and doesn't blink.
- **Windows voice:** reads messages when no screen reader is running, with the voice, speed and volume you choose.

What is spoken, and how, is on the Speech page. The font is under Appearance.

## Windows

F11 is full screen. Ctrl+Shift+W gives a conversation its own window, on another screen if you like. Closing it puts the conversation back. Every window comes back in its place the next time.

### Splits

Up to four conversations can be in the main window at once, beside each other or below each other. Each has its messages, topic and message box. Open beside and Open below, under Splits in the View menu, put the conversation you were in before next to the open one. In the menu of a conversation in the list, they put that one there. `/window beside #dogs` and `/window below #dogs` do the same.

- **Ctrl+F6** and **Ctrl+Shift+F6** go to the next and the previous split. F6 goes through the parts of all of them.
- **Close split** takes one out of the window. It stays open in the list. Each split also has a button for it, for the mouse.
- **Size:** drag what is between two of them, or go there with Tab and press the arrow keys. `/window split_size 60` gives the open one 60 percent.
- **Swap splits** lets the open one and the next change places.

The one you are in is the open conversation, for speech, sounds, commands and the lists beside it. Its name is bold and has a bar at its side, and the names of its message box and list say which one it is. The others are in view, but are treated like any conversation that isn't open: what is spoken and what makes a sound there is up to those settings, and messages count as unread until you go there. `/chanset speech_not_open on` speaks one of them all the same.

In a narrow window or with large text, they are below each other when there is no room beside each other. When there is no room for that either, you see the one you are in. The splits come back the next time you start AppleCat.

### Order and layouts

Ctrl+Shift+Page up and Ctrl+Shift+Page down move the open conversation up and down in the list, and its number with it. While you are in the list or the tabs, they move the one you are at there. Dragging one with the mouse does the same. A conversation stays in its network, and pinned ones stay above the others. On a server, the whole network moves. `/window order name` puts a network's conversations in the order of their names again.

Window order, in the Conversation menu, has the same, and Layouts. A layout keeps the numbers, order and pins of all conversations, which have their own window and which are beside each other, so that you can go from one to another. `/layout save Work` saves one, and `/layout load Work` brings it back.

Pins that soju keeps for all your programs stay as they are when you load a layout.

A window of its own can also collect lines from everywhere, such as all notices: see New window in the View menu, and `/help levels`.
