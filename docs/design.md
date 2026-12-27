# Design

Why AppleCat is built the way it is. The [README](../README.md) says what it does, and [CONTRIBUTING](../CONTRIBUTING.md) how to work on it.

## Aims

- **As good with a screen reader as without one.** Ordinary Windows controls, plus speech and braille sent straight to the screen reader. People are assumed to know how to use theirs: no tutorials and no hints about keys.
- **Good to look at too.** The same window has colored nicks, formatting, themes and panes that can be resized. Nothing is shown by color alone.
- **Written from scratch,** from the IRC specifications and the way real servers behave.
- **Nothing important stays silent.** What someone does gets an answer, also when it fails.

## Parts

Each part only knows those above it.

1. **The IRC library** speaks the protocol. It has no interface, no Windows code and no packages, and knows nothing about AppleCat.
2. **The shared part** has conversations, commands, settings, history, logs, scripts, and what is spoken and when. It has no Windows code and no interface either, so that programs for other systems and for the command line can be built on it.
3. **The window** is WPF, and what only Windows has: saved passwords, notifications, sound and the installer. They sit behind small interfaces.

Everything that could be of use elsewhere belongs in the shared part.

## C# and WPF

A message can have a colored nick, bold text and links, and still be one list item with one clean sentence for a screen reader. That lets one window serve everyone. WPF has UI Automation built in, and needs no tools for C++.

- **WinUI 3** had no good evidence of how its lists behave with screen readers in a busy chat.
- **Windows Forms** reads well, but rows that look good have to be drawn by hand.
- **A web view** is heavy, and browse mode gets in the way.
- **Avalonia** could do the windows on other systems. In December 2026 it had open bugs that matter for chat: moving through a list isn't announced on Windows, nor is new text, and Orca ignores its apps.

## The IRC library

- **The session is a pure state machine.** A message goes in, and new state and actions come out. It never touches the network, so every case can be tested at once.
- **A network belongs to one owner** across reconnects: what was asked for, retries, rejoining, history and bouncers. Queues feed it. The window gets finished changes.
- **Login ends in one place,** after every reply is in. SCRAM only counts once the server has proved itself too.
- **A failed login stops retries.** Disconnecting always wins over a wait.
- **Any data proves that a connection is alive,** not only the answer to a ping.
- **Names are compared by the server's rules,** never by plain lower case.
- **Messages are split between whole characters,** never inside a color code.
- **Copies are found by message ID.** Time and text only count for replays, so saying the same twice stays twice.
- **Replayed events never change what is true now,** never alert and never answer.
- **One bad line is skipped.** Nothing from outside can add a line to what is sent, and passwords never reach a log.
- **Bouncers and servers are told apart by more than one capability,** since some offer those of others.

## Getting WPF right

- **Text boxes can read a line twice** when there is a blank line above it, so Read as text has none.
- **NVDA doesn't speak an item's status.** What is worth hearing is in its name.
- **Tooltips can be spoken twice,** so they never repeat a name.
- **The text size setting of Windows stops working** where a font size is set by hand. All sizes come from one scale.
- **The Windows 11 theme has weak focus outlines** and ignores contrast themes in places. AppleCat draws its own outline, and uses only the system's colors with a contrast theme.
- **WPF can crash at launch on Arm with NVDA running.** AppleCat is built for 64-bit Intel, which those computers can run.
- **Lists build only the rows on screen,** and never start again to change one. Hidden messages are left out, so that positions are right.
- **Focus goes to the row,** not the list around it.

## Speech

NVDA drops an app's notifications while another program has the keyboard, so mentions would be silent. Speech goes straight to the screen reader instead. Only answers to what someone just did interrupt; the rest waits its turn.

## Libraries

Cryptography is never written here: .NET does TLS and SCRAM, Bouncy Castle the ciphers of FiSH, and libotr all of Off-the-Record. SQLite keeps the history, Windows Data Protection the passwords, Jint runs JavaScript, and Velopack makes the installer.

## Packaging

- .NET is included. WPF programs can't be trimmed, so the download is large.
- Installing needs no administrator. Updates are never installed without asking.
- A folder named `Data` beside the program makes a copy portable.
- MSIX would get in the way of that.

## Sources

- [IRCv3 specifications](https://ircv3.net/irc/) and [parser tests](https://github.com/ircdocs/parser-tests)
- WPF bugs: [lines read twice](https://github.com/dotnet/wpf/issues/7190), [contrast themes](https://github.com/dotnet/wpf/issues/12200), [focus outline](https://github.com/dotnet/wpf/issues/11054), [text size](https://github.com/dotnet/wpf/issues/5405), [positions](https://github.com/dotnet/wpf/issues/8642)
- NVDA: [item status](https://github.com/nvaccess/nvda/issues/13973), [tooltips](https://github.com/nvaccess/nvda/issues/15213), [Arm](https://github.com/nvaccess/nvda/issues/21273)
- [WPF list performance](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/optimizing-performance-controls)
