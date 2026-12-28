# How it looks

Under Appearance in Settings:

- **Theme:** light, dark or like Windows, on the Colors tab. A contrast theme of Windows is always followed.
- **Color theme:** a set of colors that go together, also on the Colors tab. See Colors below.
- **Zoom:** Ctrl+Plus, Ctrl+Minus, or Ctrl with the mouse wheel. The View menu has the default zoom. The text size in Windows' settings counts too.
- **Text sizes:** messages, the message box, the conversation list and the nick list each have their own, in percent of the zoom. 150% for messages makes only those larger. The first three are under Appearance, Window, and the last under Nick list. By command: `/set message_size 150`, `box_size`, `tree_size` and `nicklist_size`. `/set zoom 150` changes everything.
- **Font:** any that Windows has, or Atkinson Hyperlegible, which was made for people with low vision.
- **Font of the window:** another one for lists, menus, dialogs and the status bar. By command, `/set window_font Verdana`.
- **Title bar:** it has the colors of the theme. `/set color_title_bar off` leaves it to Windows. Windows 10 only makes it light or dark.
- **Space:** compact, normal or relaxed. It sets how far apart messages and lines are, and how much room lists and bars take. Each of these has a setting of its own too.
- **Layout:** four ways to show messages, one of them your own, with a format for each part. `/format list` lists presets for that, for speech and for reading the list, and `/format messages 2` takes one.
- **Icons and roles:** roles such as op and bot can be signs, words or icons, with or without colors.
- **Timestamps:** before or after a message, in a format of your own.
- **Emoji:** in color, and larger when a message has nothing but up to five of them. Turn these off on the Message list tab, or with `/set color_emoji off` and `/set large_emoji off`. Windows has no pictures for the flags of countries, so you see their two letters. A contrast theme shows all emoji in its own colors.
- **What you search for:** after `/find`, F3 or going to a message from the search window, the words are marked in the messages until you press Escape, open another conversation or type `/find -clear`. F3 still goes on after Escape. `/set mark_found off` turns the marks off, and `/set color.found orange` changes their color, as Change colors does.

Joins, parts and quits in a row can be one line, such as "3 joined, 1 left". Enter on it shows each of them. Long messages can show only their start: Enter, or Show more, opens the rest. Both are off until you turn them on in Settings, and `/unfold` opens the newest one, or `/unfold 3` that of the third last message.

## Colors

The Colors tab, under Appearance in Settings, has everything about colors. An example at the top shows conversations, messages and a button in the colors that you choose, and a field says the same in words, such as "Very dark purple background, very light purple text, light purple accent".

- **Color theme:** these come with AppleCat:
  - Light: Paper, Lilac (purple, with pink and blue), Cotton candy (pink and light blue), Sky, Mint, Peach and Pearl.
  - Dark: Midnight, Twilight (purple, with pink and blue), Berry (pink), Blueberry (blue and purple), Ocean, Forest, Ember, Sunset, Cocoa, Slate, Black, Green terminal and Amber terminal.
  - One light and one dark for people who don't tell red and green apart.
- **Day and night:** one theme for when Windows uses light colors, and one for when it uses dark ones.
- **Accent color:** the color in buttons, marks and what is selected. It is that of the theme, the same as in Windows, or one that you choose, such as purple, blue or pink.
- **Manage color themes:** shows an example of each theme before you use it. You can change the colors of a theme, save those you have now as one, make a file of a theme to give to others, and add one from such a file.
- **Color manager:** a color of your own for each part of messages and windows, such as the background and the accent, and for the first 16 colors that people put in messages. A name such as orange works, and so does a number such as #FF8800.

Your own colors go before those of a theme. Text is made lighter or darker when it couldn't be read on its background.

Conversations with something new have a color in the list of conversations and in the tabs, besides the bold text and the count: one for new messages, one for private messages and one for mentions of you. Muted conversations have none. The three are among the colors that you can change. `/set activity_colors off` turns them off.

A network can have a color too, which marks it and its conversations with a bar at their side. It is on the Server tab of the network's settings, and `/network modify -color blue Example` does the same.

By command:

- `/colortheme` lists the themes, and `/colortheme Midnight` uses one. `/colortheme default` goes back to the usual colors.
- `/colortheme save My colors` keeps the colors you have now. `/colortheme export My colors` makes a file of them, and `/colortheme add` with the path of a file adds a theme.
- `/colortheme show Twilight` shows a few messages in its colors and says what they are.
- `/colortheme day Lilac` and `/colortheme night Twilight` choose the themes for day and night. With `off` in place of a name, that ends.
- `/set accent purple` changes the accent color, `/set accent system` follows Windows, and `/set accent theme` goes back to that of the theme.
- `/set color.link orange` changes one color, and `/set color` lists all of them. `/colors -reset -yes` puts all back.
- `/colors` shows the 16 usual colors for messages with their numbers, and `/colors -all` all 99.

### In what you write

Ctrl+K opens the colors for a message. All 99 are there by name, for the text and for what is behind it, and Exact color has any other. With text selected, only that gets the color.

While there is formatting in the message box, a line above it shows how the message will look. The box itself stays plain text. Buttons for bold, italic, underline, strikethrough, color and emoji are there for the mouse. Both can be turned off under Writing, Typing in Settings, or with `/set format_preview off` and `/set format_bar off`.

Ctrl+Shift+J opens the emoji, with a field to find one by name.

Some people type `*this*` for bold and `_this_` for underlined. AppleCat shows it that way. Under Appearance, Message list, you can turn that off, or also take `/this/` for italics, several words together, and leave out the signs. The settings are `emphasis`, `emphasis_italics`, `emphasis_multiword` and `emphasis_replace`.

## Effects

These are off at first, under Appearance, Window in Settings. None of them does anything while a contrast theme of Windows is on, except for moving pictures.

- **Background picture:** a file to show behind the messages. AppleCat makes it as faint as text needs, however harsh the picture is, so a higher strength doesn't always show more of it. By command, `/set background_picture ~/Pictures/cats.jpg` and `/set background_strength 20`. One conversation can have its own, or none, in its settings or with `/chanset background_picture none`.
- **Window opacity:** less than 100% shows what is behind the window, and makes all text harder to read. 40% is the least. Dialogs stay solid. By command, `/set window_opacity 90`.
- **Moving pictures:** GIF files in messages, pictures of people and the picture window can move while you point at them or their message is selected, or always. By themselves they stop after five seconds. The picture window has Play to start and stop them. By command, `/set animations hover`, `always` or `never`. When Windows is set to show no animations, nothing moves.

## Conversation tabs

The open conversations can be tabs above or below the messages, besides the list at the side or in its place. Choose where under Appearance, Window in Settings, or with `/set conversation_tabs top`, `bottom` or `none`. A click or Enter opens a conversation, and the middle button and the menu work as in the list. A tab shows how many messages are unread.

## People

- **Details of a nick:** point at one, in the nick list or in a message, for what AppleCat knows about them: their role, whether they are away, their profile and address, and the channels you share. Nothing is asked from the server for it. `/set nick_cards off` turns it off.
- **Color of a nick:** Nick color, in the menu of a nick, gives someone a color of your choice on that network, in messages and in the nick list. It works even when nicks have no colors otherwise, and stays with the nick, not with a new one they take. `/nick_color ann purple` does the same, and `/nick_color ann default` goes back to the automatic one. Ignored, friends, relay bots and nick colors, in the Tools menu, has all of them.
- **Away:** people who are away are dimmer in the nick list. `/set dim_away off` shows them like the others.
- **Pictures:** some people have a picture (avatar) in their profile, and some networks have one too. Both are off, as the sites that have the pictures can see your IP address. Turn them on under Appearance, Message list and Window, or with `/set avatars on` and `/set network_icons on`.

## With the mouse

- **Point at a message** for buttons to reply, react, copy, and More for its menu. They are where the message has no words, so a message that fills all its lines has none. `/set message_buttons off` hides them.
- **Right-click** a message, conversation or nick for its menu.
- **Middle-click** a conversation to close it, which leaves a channel. It can open it in its own window instead, or do nothing.
- **Double-click** a nick for a private chat, or to look them up or write their nick.
- **The back button** goes to the conversation before.
- **Marks beside the scroll bar** show where things are in the messages that are loaded: a line across for the first unread message, a dash at the left for one that was found, a dot for a mention, and a ribbon at the right for a bookmark. Point at one to read what it is, and click it to go there. The keyboard has F3, the bookmarks, the mentions and First unread message for the same. `/set scroll_marks off` turns them off.
- **New messages** scroll in by themselves while you are at the bottom, or within two lines of it, and also after you read a few lines back. Scroll further up, and nothing moves until you are back at the bottom, choose Jump to latest or write something.
- **Jump to latest** shows once a screen and 50 newer messages are below you. Set another number under Settings, or with `/set scroll_jump_latest 20`. 0 never shows it.
- **Jump to first unread** shows when that message is out of sight and you haven't been there, with the time it is from. It goes away once you go there or write something. `/set scroll_jump_unread off` never shows it.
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
