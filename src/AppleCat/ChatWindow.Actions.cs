// AppleCat, an accessible IRC client for Windows
// Copyright (C) 2026 Jeremiah Ticket
//
// This program is free software: you can redistribute it and/or modify it under
// the terms of the GNU General Public License as published by the Free Software
// Foundation, either version 3 of the License, or (at your option) any later
// version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY
// WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
// PARTICULAR PURPOSE. See the GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along with
// this program. If not, see <https://www.gnu.org/licenses/>.
//
// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Irc.Net;
using AppleCat.Irc.Protocol;
using AppleCat.Irc.Session;

namespace AppleCat;

/// <summary>Everything that can be done, with its keys, and the menus made from it.</summary>
internal sealed partial class ChatWindow : IClientActions
{
    private static readonly string[] UsualReactions = ["👍", "❤️", "😂", "🎉", "😮", "😢", "👎"];

    /// <summary>The menu that also has what scripts and plugins add.</summary>
    private const string ToolsMenu = "Too_ls";

    /// <summary>How the text in the message box looks.</summary>
    private const string FormatMenu = "_Format";

    /// <summary>Where the open conversation is among the others.</summary>
    private const string OrderMenu = "Order and layo_ut";

    private const string MuteMenu = "_Mute";

    /// <summary>From one message to another, wherever the keyboard is.</summary>
    private const string BetweenMenu = "Between me_ssages";

    /// <summary>The network that the open buffer is on, with what can be done there now.</summary>
    private const string NetworkMenu = "_Network";

    /// <summary>The message that is selected, or the newest one that someone else wrote.</summary>
    private const string MessageMenu = "_Message";

    /// <summary>The menu of what is open, which has only what makes sense there.</summary>
    private const string BufferMenu = "_Buffer";

    private static readonly string[] NetworkIds =
    [
        "networks", "network_settings", "bouncer", "", "connect", "reconnect", "disconnect", "log_in", "", "join", "chat", "channels", "look_up", "",
        "away", "change_nick", "real_name", "own_profile", "register", "", "capabilities", "operator", "raw",
    ];

    /// <summary>What is about a channel or a person.</summary>
    private static readonly string[] TalkIds = ["topic", "change_topic", "ask_for_invite", "channel_modes", "whois", "", "send_file", "send_held_back", "send_later", "send_to_person", "direct_chat", "encryption"];

    private static readonly string[] HereIds = ["speech_here", "sounds_here", "notifications_here", "mute_here", "mute_for"];

    private static readonly string[] OrderIds = ["pinned", "move_up", "move_down", "layouts", "change_window", "protected"];

    private static readonly string[] ReadingIds = ["mark_read", "mark_all_read", "history", "read_as_text", "clear"];

    private static readonly string[] LeavingIds = ["leave", "rejoin", "detach_channel", "close", "reopen"];

    /// <summary>
    /// What is done at once and waits for nobody, so that as commands these answer as other commands do:
    /// with a line where they were typed, and not at all after /^. None may open a dialog, or need what
    /// is in the message box, which is empty while a command is done.
    /// </summary>
    private static readonly HashSet<string> AnsweringIds =
    [
        "speech_here", "speech_background", "do_not_disturb", "mute_here", "sounds_here", "notifications_here", "status",
        "nick_list", "conversation_list", "topic_bar", "status_bar", "menu_bar", "unread_only", "fit_lists", "split_grid", "always_on_top", "full_screen", "zoom_in", "zoom_out", "default_zoom",
        "next", "previous", "next_channel", "status_window", "protected", "last_window", "last_query", "next_network", "previous_network", "activity", "previous_activity", "first_unread",
        "pinned", "move_up", "move_down", "split_beside", "split_below", "swap_splits", "split_wider", "split_narrower", "split_higher", "split_lower", "split_equal", "copy_words", "copy_with_time", "copy_nick",
        "mark_read", "mark_all_read", "capabilities", "start_with_windows", "open_packages",
    ];

    /// <summary>The menu that is only there when a script or plugin has put something in it.</summary>
    private const string ExtrasMenu = "E_xtras";

    private readonly List<AppAction> _actions = [];

    /// <summary>The menus of the menu bar that have only what makes sense now, and what fills each.</summary>
    private readonly List<(MenuItem Menu, Action<ItemCollection> Fill)> _live = [];

    private IEnumerable<string> CommandKeys => _app.Preferences.CommandKeys.Keys.Where(k => !k.StartsWith(Shortcuts.TerminalPrefix, StringComparison.Ordinal));
    private readonly List<(string Title, string[] Ids)> _menus =
    [
        ("Apple_Cat", ["settings", "setup", "", "backup", "restore", "portable_copy", "", "close_window", "exit"]),
        ("E_dit", ["undo", "redo", "", "cut", "copy_text", "paste", "select_all", "", "send_message", "", "search", "find_older", "find_newer", "", "emoji", "say_formatting", "bold", "italic", "underline", "strikethrough", "monospace", "reverse", "color", "plain"]),
        ("_View", ["full_screen", "own_window", "", "conversation_list", "unread_only", "nick_list", "fit_lists", "topic_bar", "status_bar", "menu_bar", "", "zoom_in", "zoom_out", "default_zoom", "", "always_on_top", "split_beside", "split_below", "next_split", "previous_split", "swap_splits", "split_grid", "split_wider", "split_narrower", "split_higher", "split_lower", "split_equal", "close_split"]),
        (NetworkMenu, NetworkIds),
        (BufferMenu, ["new_window", "", .. TalkIds, "", .. ReadingIds, "", .. HereIds, .. OrderIds, "", "conversation_settings", "", .. LeavingIds]),
        (MessageMenu, ["reply", "react", "", "link", "show_picture", "view_message", "", "copy", "copy_words", "copy_with_time", "copy_nick", "copy_link", "", "bookmark", "", "delete"]),
        ("_Go", ["go_to", "next", "previous", "next_network", "previous_network", "last_window", "last_query", "next_channel", "status_window", "", "activity", "previous_activity", "first_unread", "", "mentions_window", "links_window", "bookmarks", "", "messages", "next_area", "previous_area", "", "message_up", "message_down", "mention_up", "mention_down", "person_up", "person_down", "link_up", "link_down", "message_first", "message_last"]),
        ("_Speech", ["speech", "speech_background", "do_not_disturb", "", "repeat", "earlier_speech", "status", "lag"]),
        (ToolsMenu, ["files", "scripts", "", "ignored", "message_requests", "spam_caught", "", "timers", "scheduled", "", "saved_history", "import_logs"]),
        (ExtrasMenu, []),
        ("_Help", ["help", "commands", "shortcuts", "", "update", "whats_new", "about"]),
    ];

    private KeyMap _keys = new([], []);

    /// <summary>The selected message, or the newest one that someone wrote.</summary>
    private ChatLine? Message => _messages.Selected ?? _shown?.Buffer.Lines.LastOrDefault(l => l is { IsChat: true, IsOwn: false });

    /// <summary>Everything in the menus is a command too, by the names that changed keys are saved under.</summary>
    IReadOnlyList<ClientAction> IClientActions.Actions => [.. _actions.Select(a => new ClientAction(a.Id, a.Name, _keys.KeysOf(a) ?? "", () =>
    {
        if (!a.CanRun())
        {
            return false;
        }

        if (AnsweringIds.Contains(a.Id))
        {
            a.Run();
            return true;
        }

        // Not inside the script or command that asks: a dialog would keep it waiting past its time.
        _ = Dispatcher.BeginInvoke(a.Run);
        return true;
    })
    {
        RunForCommandAsync = a.Id is "open_irc_links" or "find_older" or "find_newer" ? quiet => AnswerAsync(a, quiet) : null,
    })];

    // Keep the answer with the command while reading older messages. Only a question can wait until afterwards.
    private async Task<bool> AnswerAsync(AppAction action, bool quiet)
    {
        if (!action.CanRun())
        {
            return false;
        }

        if (action.Id == "open_irc_links")
        {
            ChangeLinkHandling(quiet);
        }
        else
        {
            var newer = action.Id == "find_newer";
            Announce(await _app.Finding.AgainAsync(_shown!, newer) ?? (newer ? "Found a newer message" : "Found an older message"));
        }

        return true;
    }

    string? IClientActions.DescribeNotifications() => Main._outside?.Describe();

    TimeSpan? IClientActions.IdleTime => Outside.IdleTime();

    string IClientActions.Input
    {
        get => _box.Text;
        set => _box.Put(value);
    }

    string? IClientActions.Bind(string action, string? keys)
    {
        var changed = _app.Preferences.Keys;
        if (keys is null)
        {
            changed.Remove(action);
        }
        else if (keys.Length == 0)
        {
            changed[action] = "";
        }
        else if (WhyNotKeys(keys, _keys.All.Where(k => _keys.Find(k)!.Id != action).Concat(CommandKeys)) is { } problem)
        {
            return problem;
        }
        else
        {
            var chosen = KeyText.Canon(keys)!;
            FreeKeys(chosen, action);
            _app.Preferences.CommandKeys.Remove(chosen);
            changed[action] = chosen;
        }

        _app.ApplyPreferences();
        return null;
    }

    async Task<string?> IClientActions.PickFileAsync(string title, IReadOnlyList<string> types)
    {
        // Not inside the script that asks, which would count the time until something is chosen.
        await Dispatcher.Yield();
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = title,
            Filter = (types.Count > 0 ? $"{string.Join(", ", types)}|{string.Join(';', types.Select(t => "*." + t))}|" : "") + "All files|*.*",
        };
        return picker.Ask(this) ? picker.FileName : null;
    }

    async Task<string?> IClientActions.PickFolderAsync(string title)
    {
        await Dispatcher.Yield();
        var picker = new Microsoft.Win32.OpenFolderDialog { Title = title };
        return picker.Ask(this) ? picker.FolderName : null;
    }

    void IClientActions.Insert(string text) => _box.Insert(text);

    async Task<IReadOnlyList<string>?> IClientActions.AskAsync(Question question)
    {
        await Dispatcher.Yield();

        // While AppleCat starts quietly there may be no window yet that it could belong to.
        return new QuestionWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle == 0 ? null : this, _app, question).Ask();
    }

    bool IClientActions.ShowList(ListContent list)
    {
        if (Main._separate.OfType<ListWindow>().FirstOrDefault(w => w.Content == list) is { } open)
        {
            _ = Dispatcher.BeginInvoke(() => Dialog.BringUp(open));
            return true;
        }

        var window = new ListWindow(this, list, _app.Announcer.Answer) { ShowActivated = IsActive };
        list.Opened();
        _ = Dispatcher.BeginInvoke(() =>
        {
            // It can have been closed again at once.
            if (list.IsOpen)
            {
                window.Show();
            }
        });
        return true;
    }

    bool IClientActions.EditScript(string name)
    {
        _ = Dispatcher.BeginInvoke(() => ScriptEditor.Open(Main, _app, name));
        return true;
    }

    bool IClientActions.OpensHelp => _app.Preferences.HelpOpensWindow;

    bool IClientActions.ShowHelp(HelpText text)
    {
        _ = Dispatcher.BeginInvoke(() => HelpTextWindow.Show(this, text, OpenLink, ShowCommands));
        return true;
    }

    bool IClientActions.ShowScreen(ScreenContent screen)
    {
        if (Main._separate.OfType<ScreenWindow>().FirstOrDefault(w => w.Screen == screen) is { } open)
        {
            _ = Dispatcher.BeginInvoke(() => Dialog.BringUp(open));
            return true;
        }

        var window = new ScreenWindow(this, screen) { ShowActivated = IsActive };
        screen.Opened();
        _ = Dispatcher.BeginInvoke(() =>
        {
            if (screen.IsOpen)
            {
                window.Show();
            }
        });
        return true;
    }

    Task<string?> IClientActions.CheckBackgroundAsync(string path) => Backdrops.WhyNotAsync(path);

    bool IClientActions.ShowPicture(ShownPicture picture)
    {
        _ = Dispatcher.BeginInvoke(async () =>
        {
            if (await PictureWindow.ForAsync(this, _app, picture) is { } window)
            {
                window.ShowActivated = IsActive;
                window.Show();
            }
            else if (IsLoaded)
            {
                Announce("Windows can't show this picture");
            }
        });
        return true;
    }

    bool IClientActions.ShowPage(string title, string markdown)
    {
        _ = Dispatcher.BeginInvoke(() => new PageWindow(this, _app, title, markdown) { ShowActivated = IsActive }.Show());
        return true;
    }

    string? IClientActions.BindCommand(string keys, string? command)
    {
        if (command is null)
        {
            _app.Preferences.CommandKeys.Remove(KeyText.Canon(keys) ?? keys);
        }
        else if (WhyNotKeys(keys, _keys.All.Concat(CommandKeys)) is { } problem)
        {
            return problem;
        }
        else
        {
            var chosen = KeyText.Canon(keys)!;
            FreeKeys(chosen, "");
            _app.Preferences.CommandKeys[chosen] = command;
        }

        _app.ApplyPreferences();
        return null;
    }

    /// <summary>What is wrong with keys, with these others there.</summary>
    private static string? WhyNotKeys(string keys, IEnumerable<string> others) => KeyText.WhyNot(keys)
        ?? (KeyText.Canon(keys)! is var chosen && KeyText.Blocker(chosen, others) is { } other
            ? $"{other} is a shortcut, so {chosen} can't be one. To free it, type /bind -delete {other}" : null);

    /// <summary>Whatever has these keys has none now, unless it is <paramref name="action"/>.</summary>
    private void FreeKeys(string keys, string action)
    {
        if (_keys.Find(keys) is { } other && other.Id != action)
        {
            _app.Preferences.Keys[other.Id] = "";
        }
    }

    // The name of an action may be that of a key too, such as Clear.
    string? IClientActions.KeyOf(string text) => _actions.Exists(a => a.Id.Equals(text, StringComparison.OrdinalIgnoreCase)) ? null : KeyText.Canon(text);

    string? IClientActions.UsualKeyUse(string keys) => KeyText.UsualUse(keys);

    ClientAction? IClientActions.ActionWith(string keys) => (_keys.Find(keys) ?? _keys.PadZoom(keys)) is { } action ? Find(action) : null;

    ClientAction? IClientActions.ResetKeys(string keys)
    {
        if (_actions.Find(a => a.UsualKeys.Length > 0 && KeyText.Canon(a.UsualKeys) == keys) is not { } usual)
        {
            // Something else may have them now, which has others usually.
            if (_keys.Find(keys) is { } had)
            {
                _app.Preferences.Keys.Remove(had.Id);
                _app.ApplyPreferences();
            }

            return null;
        }

        FreeKeys(keys, usual.Id);
        _app.Preferences.CommandKeys.Remove(keys);
        _app.Preferences.Keys.Remove(usual.Id);
        _app.ApplyPreferences();
        return Find(usual);
    }

    private ClientAction Find(AppAction action) => ((IClientActions)this).Actions.First(a => a.Name == action.Id);

    /// <summary>Dots mean that the command needs a choice to finish. Opening a window or confirming needs none.</summary>
    private static string MenuTitle(string id, string title) => id switch
    {
        "ask_for_invite" or "backup" or "change_nick" or "change_topic" or "change_window" or "chat" or "color" or "delete" or "emoji" or "go_to"
            or "import_logs" or "join" or "look_up" or "mute_for" or "new_window" or "own_profile" or "portable_copy" or "react" or "real_name" or "register"
            or "restore" or "search" or "send_file" or "send_later" or "send_to_person" => title + "…",
        _ => title,
    };

    private void MakeActions()
    {
        void Add([System.Diagnostics.CodeAnalysis.ConstantExpected] string id, string title, string keys, Action run, Func<bool>? canRun = null, Func<bool>? isOn = null, string group = "") =>
            _actions.Add(new AppAction(id, MenuTitle(id, title), keys, () =>
            {
                Program.Watch?.Doing(id, _shown?.Kind);
                run();
            })
            { CanRun = canRun ?? (() => true), IsOn = isOn, Group = group });
        bool HasShown() => _shown is not null;
        bool IsChannel() => _shown?.Kind == ConversationKind.Channel;
        bool HasMessage() => Message is not null;

        Add("networks", "_Networks", "Ctrl+N", ShowNetworks);
        Add("network_settings", "Ne_twork settings", "", () => NetworkEditor.Edit(this, _app, _shown!.Network), HasShown);
        Add("connect", "_Connect", "", () => _ = _shown!.Network.ConnectAsync(),
            () => _shown?.Network.State is ConnectionState.Disconnected or ConnectionState.WaitingToReconnect);
        Add("disconnect", "_Disconnect", "", () => _ = _shown!.Network.DisconnectAsync(),
            () => _shown is not null && _shown.Network.State != ConnectionState.Disconnected);
        Add("reconnect", "_Reconnect", "", () => _ = Commands.RunOwnAsync(_app, _shown!, "reconnect", ""), () => _shown?.Network.IsConnected == true);
        Add("own_profile", "Your pro_file", "", () => _ = ChangeProfileAsync(_shown!.Network), () => _shown?.Network.Profiles.IsOffered == true);
        Add("change_nick", "Change nic_k", "", ChangeNick, () => _shown?.Network.IsConnected == true);
        Add("real_name", "Real na_me and modes", "", () => _ = ChangeRealNameAsync(_shown!.Network), () => _shown?.Network.IsConnected == true);
        Add("away", "_Away", "", () => _ = Commands.RunOwnAsync(_app, _shown!, "away", ""), () => _shown?.Network.IsConnected == true, () => _shown?.Network.IsAway == true);
        Add("mark_read", "Mar_k as read", "", () => _ = Commands.RunOwnAsync(_app, _shown!, "markread", ""), HasShown);
        Add("mark_all_read", "Mark a_ll as read", "Ctrl+Shift+R", () => _ = Commands.RunOwnAsync(_app, _shown!, "markread", "all"), HasShown);
        Add("mentions_window", "Mentions _of you", "Ctrl+Shift+H", () => _ = ShowFoundAsync(isLinks: false));
        Add("links_window", "Lin_ks", "", () => _ = ShowFoundAsync(isLinks: true));
        Add("find_older", "Find next ol_der", "F3", () => _ = FindAgainAsync(isNewer: false), HasShown);
        Add("find_newer", "Find next ne_wer", "Shift+F3", () => _ = FindAgainAsync(isNewer: true), HasShown);
        Add("first_unread", "_First unread message", "Ctrl+Shift+N", () =>
        {
            if (!_app.Finding.GoToFirstUnread(_shown!))
            {
                Announce("Nothing unread here");
            }
        }, HasShown);
        Add("detach_channel", "Close, but sta_y in it on the bouncer", "", () => _ = DetachAsync(_shown!), () => CanDetach(_shown));
        Add("log_in", "_Log in again", "", () => _ = _shown!.Network.LogInAsync(), () => _shown?.Network is { IsConnected: true, HasLogin: true });
        Add("register", "Re_gister account", "", () => _ = RegisterAccount.AskAsync(this, _shown!.Network), () => _shown?.Network is { IsConnected: true, Account: null });
        Add("ignored", "I_gnored, friends, relay bots and nick colors", "", () => new IgnoredWindow(this, _shown!.Network).ShowDialog(), HasShown);
        Add("saved_history", "Closed buffers and _history", "", () => new SavedHistoryWindow(this, _app).ShowDialog());
        Add("import_logs", "Import old _logs", "", () => new ImportLogsWindow(this, _app).ShowDialog());
        Add("bouncer", "_Bouncer", "Ctrl+Shift+B", () => OpenBouncer(), () => _app.Bouncers.Count > 0);
        Add("settings", "_Settings", "Ctrl+,", () => ChangeSettings());
        Add("do_not_disturb", "D_o not disturb", "Ctrl+Shift+D", ToggleQuiet, isOn: () => _app.Quiet.IsOn);
        Add("raw", "Ra_w log", "", Main.ShowRaw);
        Add("backup", "_Back up", "", () => _ = BackUpAsync());
        Add("restore", "_Restore a backup", "", () => _ = RestoreAsync());
        Add("portable_copy", "Create _portable copy", "", () => _ = MakePortableAsync());
        Add("exit", "E_xit", "", () => _ = Main.AskToExitAsync());

        // Editing works on whatever had the keyboard before the menu.
        void Edit(string id, string title, string gesture, RoutedUICommand command) => _actions.Add(new AppAction(id, title, "", () => command.Execute(null, FocusManager.GetFocusedElement(this)))
        {
            Gesture = gesture,
            CanRun = () => FocusManager.GetFocusedElement(this) is { } on && command.CanExecute(null, on),
        });
        Edit("undo", "_Undo", "Ctrl+Z", ApplicationCommands.Undo);
        Edit("redo", "_Redo", "Ctrl+Y", ApplicationCommands.Redo);
        Edit("cut", "Cu_t", "Ctrl+X", ApplicationCommands.Cut);
        _actions.Add(new AppAction("copy_text", "_Copy", "", () =>
        {
            if (FocusManager.GetFocusedElement(this) is { } on && ApplicationCommands.Copy.CanExecute(null, on))
            {
                ApplicationCommands.Copy.Execute(null, on);
            }
            else if (_messages.Selected is { } line)
            {
                CopySelected(line);
            }
        })
        {
            Gesture = "Ctrl+C",
            CanRun = () => (FocusManager.GetFocusedElement(this) is { } on && ApplicationCommands.Copy.CanExecute(null, on)) || _messages.Selected is not null,
        });
        _actions.Add(new AppAction("paste", "_Paste", "", () =>
        {
            // From the message list too, which has nowhere of its own to put it.
            if (!Pastes(FocusManager.GetFocusedElement(this)))
            {
                _box.Focus();
            }

            ApplicationCommands.Paste.Execute(null, FocusManager.GetFocusedElement(this));
        })
        {
            Gesture = "Ctrl+V",
            CanRun = () => Pastes(FocusManager.GetFocusedElement(this)) || ApplicationCommands.Paste.CanExecute(null, _box),
        });
        static bool Pastes(IInputElement? on) => on is not null && ApplicationCommands.Paste.CanExecute(null, on);
        _actions.Add(new AppAction("select_all", "Select _all", "", () =>
        {
            if (_messages.IsKeyboardFocusWithin)
            {
                _messages.SelectEverything();
            }
            else
            {
                ApplicationCommands.SelectAll.Execute(null, FocusManager.GetFocusedElement(this));
            }
        })
        {
            Gesture = "Ctrl+A",
            CanRun = () => FocusManager.GetFocusedElement(this) is { } on && ApplicationCommands.SelectAll.CanExecute(null, on),
        });

        Add("send_message", "Se_nd message", "", () => _box.Send(), HasShown);
        Add("join", "_Join channel", "Ctrl+J", Join, HasShown);
        Add("chat", "_Private chat", "Ctrl+P", OpenChat, HasShown);
        Add("ask_for_invite", "Ask for an in_vite", "", AskForInvite, () => _shown?.Network.IsConnected == true);
        Add("look_up", "Look _up someone", "", LookUp, () => _shown?.Network.IsConnected == true);
        Add("channels", "Channel l_ist", "Ctrl+Shift+L", () => new ChannelListWindow(this, _app, _shown!.Network).Show(), HasShown);
        Add("go_to", "_Go to buffer", "Ctrl+G", GoTo, HasShown);
        Add("next", "_Next buffer", "Ctrl+Tab", () => Go(_app.Neighbor(1)), HasShown);
        Add("previous", "Pre_vious buffer", "Ctrl+Shift+Tab", () => Go(_app.Neighbor(-1)), HasShown);
        Add("new_window", "New _buffer", "", MakeWindow, () => _app.Networks.Count > 0);
        Add("change_window", "What this _buffer shows", "", () => OwnBufferWindow.Change(this, _app, _shown!.Buffer), () => _shown is { IsTalk: true } or { Buffer.Window.IsStatus: false }, group: OrderMenu);
        Add("next_channel", "Type to ne_xt channel", "Ctrl+Shift+K", () =>
        {
            if (_app.NeighborPart(1) is { } part)
            {
                _app.Current = part;
            }
            else
            {
                Announce(_shown!.Buffer.IsStatus ? "There is no other server in this window" : "There is no other channel in this buffer");
            }
        }, HasShown);
        Add("status_window", "Status windo_w", "", () => _app.OpenStatus(_shown!.Network), HasShown);
        Add("last_window", "L_ast viewed buffer", "Ctrl+Shift+Q", () => Go(_app.GoingBack()), () => _app.Previous is not null);
        Add("next_network", "Nex_t network", "Ctrl+Page down", () => GoToNetwork(1), HasShown);
        Add("previous_network", "Previous netwo_rk", "Ctrl+Page up", () => GoToNetwork(-1), HasShown);
        Add("last_query", "Last private c_hat", "Ctrl+Q", () =>
        {
            if (_app.NextQuery() is { } query)
            {
                if (query == _shown)
                {
                    _app.Announcer.Arrived(query.Spoken);
                }

                Go(query);
            }
            else
            {
                Announce("No private chats");
            }
        });
        void GoToUnread(bool isBack)
        {
            if (_app.NextWithActivity(isBack) is { } next)
            {
                Go(next);
            }
            else
            {
                Announce("Nothing unread");
            }
        }

        Add("activity", "Next _unread", "Ctrl+Shift+A", () => GoToUnread(isBack: false), HasShown);
        Add("previous_activity", "Previous unrea_d", "Ctrl+Shift+E", () => GoToUnread(isBack: true), HasShown);
        Add("topic", "Say _topic", "Ctrl+T", () => Announce(_topic.Text.Length > 0 ? _topic.Text : "No topic"), IsChannel);
        Add("change_topic", "Chan_ge topic", "F2", ChangeTopic, IsChannel);
        Add("channel_modes", "Ch_annel tools", "Ctrl+Shift+M", () => new ChannelWindow(this, _shown!).ShowDialog(), () => IsChannel() && _shown!.IsIn);
        Add("rejoin", "Leave and _join again", "", () => _ = RejoinAsync(_shown!), () => IsChannel() && _shown!.Network.IsConnected);
        Add("spam_caught", "Caught s_pam", "", () => new SpamWindow(this, _app).ShowDialog());
        Add("message_requests", "Message re_quests", "", () => _ = Commands.RunOwnAsync(_app, _shown!, "requests", ""), HasShown);
        Add("timers", "_Timers", "", () => new TimersWindow(this, _app, _shown!).ShowDialog(), HasShown);
        Add("scheduled", "Sche_duled messages", "", () => new LaterWindow(this, _app).ShowDialog());
        Add("operator", "IRC_op tools", "", () => new OperatorWindow(this, _app, _shown!).ShowDialog(), () => _shown?.Network.IsConnected == true);
        Add("say_formatting", "Say formatting at the _caret", "", () => _box.SayFormatting(), HasShown, group: FormatMenu);
        Add("bold", "_Bold", "Ctrl+B", () => _box.Format('\u0002', "Bold"), HasShown, group: FormatMenu);
        Add("italic", "_Italic", "Ctrl+Shift+I", () => _box.Format('\u001d', "Italic"), HasShown, group: FormatMenu);
        Add("underline", "Underli_ne", "Ctrl+U", () => _box.Format('\u001f', "Underline"), HasShown, group: FormatMenu);
        Add("color", "C_olor", "Ctrl+K", PickColor, HasShown, group: FormatMenu);
        Add("strikethrough", "_Strikethrough", "Ctrl+Shift+X", () => _box.Format('\u001e', "Strikethrough"), HasShown, group: FormatMenu);
        Add("monospace", "_Monospace", "", () => _box.Format('\u0011', "Monospace"), HasShown, group: FormatMenu);
        Add("reverse", "Re_verse colors", "", () => _box.Format('\u0016', "Reverse colors"), HasShown, group: FormatMenu);
        Add("emoji", "Emo_ji", "Ctrl+Shift+J", PickEmoji, HasShown);
        Add("plain", "P_lain text", "Ctrl+O", () => _box.Format('\u000f', "Plain text"), HasShown, group: FormatMenu);
        Add("encryption", "Encry_ption", "", () =>
        {
            var shown = _shown!;
            if (EncryptionWindow.For(this, shown) is { } command)
            {
                _ = Commands.DoAsync(_app, shown, command);
            }
        }, () => _shown is { IsTalk: true, Kind: not ConversationKind.Direct });
        Add("history", "Load _older messages", "Ctrl+Shift+O", () => _ = LoadOlderAsync(isAsked: true), HasShown);
        Add("search", "_Search history", "Ctrl+F", () => ShowSearch(_shown!, ""), HasShown);
        Add("read_as_text", "Read this buffer as te_xt", "Ctrl+Shift+Y", ReadAsText, HasShown);
        Add("clear", "Clea_r this buffer (history stays)", "", () => _ = Commands.RunOwnAsync(_app, _shown!, "clear", ""), HasShown);
        Add("leave", "Lea_ve but keep open", "", () => _ = _shown!.Network.LeaveAsync(_shown, staysOpen: true), () => IsChannel() && _shown!.IsIn);
        Add("close", "_Close", "Ctrl+W", () => _ = _shown!.Buffer.Network.CloseByHandAsync(_shown.Buffer), HasShown);
        Add("protected", "Protect _from closing", "", () =>
        {
            var here = _shown!.Buffer;
            here.IsProtected = !here.IsProtected;
            Announce(here.IsProtected ? "Protected from closing" : "Not protected from closing");
        }, HasShown, () => _shown?.Buffer.IsProtected == true, group: OrderMenu);
        Add("reopen", "Reope_n closed buffer", "Ctrl+Shift+T", () => _ = _app.ReopenBufferAsync(), () => _app.CanReopen);
        Add("close_window", "Close _window", "", Close);

        Add("reply", "_Reply", "Ctrl+R", () => Reply(_shown!, Message!), () => Message is { IsChat: true });
        Add("react", "R_eact", "Ctrl+E", () => AskReaction(Message!), () => CanReact(Message));
        Add("view_message", "_Open message in a window", "F4", () => View(Message!), HasMessage);
        Add("copy", "_Copy message", "", () => Copy(Message!), HasMessage);
        Add("copy_link", "Copy lin_k", "Ctrl+Shift+C", () => CopyLink(Message!), HasMessage);
        Add("show_picture", "Show _picture", "", () => _ = ShowPictureAsync(Message!), () => Message is { } line && HasPicture(line));
        Add("copy_words", "Copy only what was _said", "", () => CopyText(Message!.ShownPlainText), HasMessage);
        Add("copy_with_time", "Copy with _time and nick", "", () => CopyText(_app.Wording.Copied(Message!, Wording.CopyFormats[^1].Format)), HasMessage);
        Add("copy_nick", "Copy _nick", "", () => CopyText(Message!.Sender), () => Message is { IsChat: true });
        Add("link", "Open _link", "Ctrl+L", OpenLinkOfMessage, HasMessage);
        Add("delete", "_Delete", "", () => Delete(Message!), () => CanDelete(Message));
        Add("message_up", "_Previous message", "Alt+Up", () => Read(-1), HasShown, group: BetweenMenu);
        Add("message_down", "_Next message", "Alt+Down", () => Read(1), HasShown, group: BetweenMenu);
        Add("mention_up", "Previous _mention", "Alt+Shift+Up", () => ReadTo(StepTo.Mention, isBack: true), HasShown, group: BetweenMenu);
        Add("mention_down", "Next m_ention", "Alt+Shift+Down", () => ReadTo(StepTo.Mention, isBack: false), HasShown, group: BetweenMenu);
        Add("person_up", "Previous message of the _same person", "Alt+Page up", () => ReadTo(StepTo.SamePerson, isBack: true), HasShown, group: BetweenMenu);
        Add("person_down", "Next message of the same pers_on", "Alt+Page down", () => ReadTo(StepTo.SamePerson, isBack: false), HasShown, group: BetweenMenu);
        Add("link_up", "Previous message with a lin_k", "Alt+Shift+Page up", () => ReadTo(StepTo.Link, isBack: true), HasShown, group: BetweenMenu);
        Add("link_down", "Next message with a l_ink", "Alt+Shift+Page down", () => ReadTo(StepTo.Link, isBack: false), HasShown, group: BetweenMenu);
        Add("message_first", "_First message", "Alt+Home", () => Read(-1_000_000), HasShown, group: BetweenMenu);
        Add("message_last", "L_ast message", "Alt+End", () => Read(1_000_000), HasShown, group: BetweenMenu);

        Add("next_area", "Next _pane", "F6", () => MoveArea(1));
        Add("previous_area", "Previous pan_e", "Shift+F6", () => MoveArea(-1));
        Add("whois", "W_hois", "", () => _ = _shown!.Network.WhoisAsync(_shown.Nick), () => _shown is { IsPrivate: true, Network.IsConnected: true });
        Add("send_to_person", "Send a file d_irectly (DCC)", "", () => FilesWindow.Send(this, _app, _shown!.Network, _shown.Nick),
            () => _shown is { IsPrivate: true, Network.IsConnected: true });
        Add("direct_chat", "Chat _directly (DCC)", "", () => _ = Commands.RunOwnAsync(_app, _shown!, "dcc", "chat " + _shown!.Nick),
            () => _shown is { IsPrivate: true, Network.IsConnected: true } and not { Kind: ConversationKind.Direct, IsIn: true });
        Add("files", "File trans_fers and direct chats", "Ctrl+Shift+F", () => new FilesWindow(this, _app).ShowDialog());
        Add("send_later", "Send later", "", () => SendLater((where, text) => LaterWindow.Add(this, _app, where, text)),
            () => _shown is { IsTalk: true, Kind: not ConversationKind.Direct });
        Add("send_file", "Upload _file", "Ctrl+Shift+U", SendFile, () => _shown?.Network.CanSendFiles == true);
        Add("send_held_back", "Upload file that was held bac_k", "", () => _ = _app.Uploads.SendHeldBackAsync(_shown!),
            () => _shown is { } shown && shown.Network.CanSendFiles && _app.Uploads.HeldBack?.Where == shown);
        Add("pinned", "Keep at the top of the _list", "", () =>
        {
            _shown!.Buffer.IsPinned = !_shown.Buffer.IsPinned;
            Announce(_shown.Buffer.IsPinned ? "Pinned" : "Not pinned");
        }, () => _shown is { IsTalk: true, IsPart: false }, () => _shown?.IsPinned == true, group: OrderMenu);
        Add("move_up", "Move _up", "Ctrl+Shift+Page up", () => MoveWindow(-1), HasShown, group: OrderMenu);
        Add("move_down", "Move _down", "Ctrl+Shift+Page down", () => MoveWindow(1), HasShown, group: OrderMenu);
        Add("layouts", "Saved la_youts", "", () => new LayoutsWindow(this, _app).ShowDialog(), group: OrderMenu);
        Add("bookmark", "_Bookmark message", "", () => AddBookmark(Message!), HasMessage);
        Add("bookmarks", "_Bookmarks", "", () => _ = ShowBookmarksAsync());
        Add("capabilities", "Ser_ver features", "", () => _ = Commands.RunOwnAsync(_app, _shown!, "cap", "info"), HasShown);
        Add("messages", "_Messages", "Ctrl+M", () => _messages.FocusRow());
        Add("full_screen", "_Full screen", "F11", () =>
        {
            SetFullScreen(!_isFullScreen);
            Announce("Full screen " + (_isFullScreen ? "on" : "off"));
        }, isOn: () => _isFullScreen);
        Add("own_window", "Open in its own _window", "Ctrl+Shift+W", () => Main.ToggleOwnWindow(_shown!), HasShown, () => _main is not null);
        Add("nick_list", "Nick l_ist", "Ctrl+Shift+P", () => Toggle("Nick list", p => p.ShowsPeople = !p.ShowsPeople),
            isOn: () => _app.Preferences.ShowsPeople);
        Add("conversation_list", "Buffer li_st", "", () => Toggle("Buffer list", p => p.ShowsConversations = !p.ShowsConversations),
            isOn: () => _app.Preferences.ShowsConversations);
        Add("topic_bar", "Topic _bar", "", () => Toggle("Topic bar", p => p.ShowsTopic = !p.ShowsTopic), isOn: () => _app.Preferences.ShowsTopic);
        Add("status_bar", "Stat_us bar", "", () => Toggle("Status bar", p => p.ShowsStatusBar = !p.ShowsStatusBar), isOn: () => _app.Preferences.ShowsStatusBar);
        Add("menu_bar", "_Menu bar", "", () => Toggle("Menu bar", p => p.ShowsMenuBar = !p.ShowsMenuBar), isOn: () => _app.Preferences.ShowsMenuBar);
        Add("unread_only", "Only unr_ead buffers in the list", "", () => Toggle("Only unread buffers in the list", p => p.TreeFilter = p.TreeFilter == TreeFilter.All ? TreeFilter.Unread : TreeFilter.All),
            isOn: () => _app.Preferences.TreeFilter == TreeFilter.Unread);
        Add("fit_lists", "Make _lists as wide as their names", "", FitLists);
        Add("speech", "_Speech", "Ctrl+Shift+S", () => Toggle("Speech", p => p.Speaks = !p.Speaks), isOn: () => _app.Preferences.Speaks);
        Add("speech_here", "_Speech here", "Shift+F5", () =>
        {
            _shown!.Speaks = !_shown.Speaks;
            Announce(_shown.SpeechText);
        }, HasShown, () => _shown?.Speaks == true);
        Add("lag", "Say _lag", "Ctrl+Shift+G", () => _ = Commands.RunOwnAsync(_app, _shown!, "lag", ""), HasShown);
        Add("speech_background", "Speech in the bac_kground", "Ctrl+F5", () => Toggle("Speech in the background", p => p.SpeaksInBackground = !p.SpeaksInBackground),
            isOn: () => _app.Preferences.SpeaksInBackground);
        Add("mute_here", "Mute _everything here", "", () =>
        {
            _shown!.IsMuted = !_shown.IsMuted;
            Announce($"{_shown.Title} {(_shown.IsMuted ? "muted" : "not muted")}");
        }, HasShown, () => _shown?.IsMuted == true, group: MuteMenu);
        Add("mute_for", "Mute everything _for a while", "", () => MuteFor(_shown!), HasShown, group: MuteMenu);
        Add("sounds_here", "Mute _sounds here", "", () =>
        {
            _shown!.SoundsMutedUntil = _shown.SoundsMutedUntil is null ? DoNotDisturb.Always : null;
            Announce($"Sounds {(_shown.SoundsMutedUntil is null ? "on" : "off")} in {_shown.Title}");
        }, HasShown, () => _shown?.SoundsMutedUntil is not null, group: MuteMenu);
        Add("notifications_here", "Mute _notifications here", "", () =>
        {
            _shown!.NotificationsMutedUntil = _shown.NotificationsMutedUntil is null ? DoNotDisturb.Always : null;
            Announce($"Notifications {(_shown.NotificationsMutedUntil is null ? "on" : "off")} in {_shown.Title}");
        }, HasShown, () => _shown?.NotificationsMutedUntil is not null, group: MuteMenu);
        Add("conversation_settings", "Buffer s_ettings", "Alt+Enter", () => new ConversationWindow(this, _shown!).ShowDialog(), HasShown);
        Add("repeat", "_Repeat last speech", "F12", _app.Announcer.Repeat);
        Add("earlier_speech", "Repeat _earlier speech", "Shift+F12", _app.Announcer.Earlier);
        Add("status", "Say s_tatus", "Ctrl+I", () => Announce(string.Join(". ",
            [.. _shown is null ? ["Not connected"] : (string[])[_shown.Spoken, Wording.StateOf(_shown.Network)], .. _app.Extensions.StatusTexts])));
        Add("zoom_in", "_Zoom in", "Ctrl++", () => Scale(_app.Preferences.TextScale + 0.1));
        Add("zoom_out", "Zoom _out", "Ctrl+-", () => Scale(_app.Preferences.TextScale - 0.1));
        Add("default_zoom", "_Default zoom", "Ctrl+Numpad 0", () => Scale(1));
        Add("always_on_top", "_Always on top", "", () => Toggle("Always on top", p => p.StaysOnTop = !p.StaysOnTop), isOn: () => _app.Preferences.StaysOnTop);

        Add("scripts", "_Scripts and plugins", "", () => new ScriptsWindow(this, _app, (page, on) => ChangeSettings(page, on)).ShowDialog());

        // Only commands: the settings have them too.
        Add("start_with_windows", "Start with Windows", "", () => Tell(Registration.Try(
            () => Registration.Own.StartWithWindows(!Registration.Own.StartsWithWindows)), "Start with Windows", Registration.Own.StartsWithWindows),
            isOn: () => Registration.Own.StartsWithWindows);
        Add("open_irc_links", "Open irc: links with AppleCat", "", () => ChangeLinkHandling(quiet: false), isOn: () => LinkChoice.IsOn());
        Add("open_packages", "Open .applecat packages with AppleCat", "", () => Tell(Registration.Try(
            () => Registration.Own.OpenPackages(!Registration.Own.OpensPackages)), "Open .applecat packages with AppleCat", Registration.Own.OpensPackages),
            isOn: () => Registration.Own.OpensPackages);

        Add("help", "AppleCat _help", "F1", ShowHelp);
        Add("commands", "_Commands", "Ctrl+Shift+Slash", ShowCommands);
        Add("shortcuts", "_Keyboard shortcuts", "Ctrl+Slash", ShowKeys);
        Add("setup", "Set_up", "", () => SetUp());
        Add("whats_new", "What's _new", "", () => HelpWindow.Show(this, WhatIsNew.Title, HelpPage.OfMarkdown(WhatIsNew.All), OpenFromPage));
        Add("update", "Check for _updates", "", () => _ = CheckForUpdatesAsync());
        Add("about", "_About AppleCat", "", () => new AboutWindow(this, _folder, _app).ShowDialog());
        MakeSplitActions();
    }

    internal sealed record LinkHandling(Func<bool> IsOn, Func<bool, string?> Change, Action<bool> Ask);

    private LinkHandling? _linkChoice;
    internal LinkHandling LinkChoice
    {
        get => _linkChoice ??= new(() => Registration.Own.OpensLinks, wanted => Registration.Try(() => Registration.Own.OpenLinks(wanted)), AskWindowsForLinks);
        set => _linkChoice = value;
    }

    private void ChangeLinkHandling(bool quiet)
    {
        var choice = LinkChoice;
        var wanted = !choice.IsOn();
        var problem = choice.Change(wanted);
        Tell(problem, "Open irc: links with AppleCat", choice.IsOn());
        if (wanted && !quiet && problem is null)
        {
            _ = Dispatcher.BeginInvoke(() =>
            {
                if (!_isExiting && choice.IsOn())
                {
                    choice.Ask(true);
                }
            });
        }
    }

    private void Tell(string? problem, string what, bool isOn) => Announce(problem ?? $"{what} {(isOn ? "on" : "off")}");

    /// <summary>Where another program was chosen for links, only the user can change that, in Windows' settings.</summary>
    private void AskWindowsForLinks(bool wanted)
    {
        if (wanted && Registration.Own.IsOtherChosen
            && ChoiceWindow.Agrees(this, "Another program is chosen for irc: links in Windows. Open Windows settings to choose AppleCat?", "irc: links", "_Open Windows settings", accepts: true))
        {
            Outside.OpenLinkSettings(_app);
        }
    }

    private async Task BackUpAsync()
    {
        var ask = new BackupWindow(this);
        if (ask.ShowDialog() != true)
        {
            return;
        }

        var usual = Backup.UsualPath(_app);
        var picker = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save backup",
            FileName = Path.GetFileName(usual),
            Filter = "AppleCat backup|*.zip",
            InitialDirectory = Path.GetDirectoryName(usual),
        };
        if (!picker.Ask(this))
        {
            return;
        }

        Announce("Backing up");
        try
        {
            Announce(await SaveBackupAsync(_app, picker.FileName, ask.HasHistory, ask.Password));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e);
            MessageBox.Show(this, "The backup couldn't be made: " + e.Message, "Back up", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    internal static async Task<string> SaveBackupAsync(ChatApp app, string path, bool hasHistory, string password)
    {
        var (_, told) = await Backup.CreateWithReportAsync(app, path, hasHistory, password);
        return "Backup saved" + told;
    }

    private async Task RestoreAsync()
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Title = "Restore a backup", Filter = "AppleCat backup|*.zip|All files|*.*" };
        if (!picker.Ask(this))
        {
            return;
        }

        while (true)
        {
            try
            {
                var ask = new RestoreWindow(this, Backup.Look(picker.FileName));
                if (ask.ShowDialog() != true)
                {
                    return;
                }

                if (!MayLeave(this, _app))
                {
                    return;
                }

                Announce("Restoring");
                await PrepareRestoreAsync(picker.FileName, ask.Password);
                await Main.LeaveOnceAsync();
                return;
            }
            catch (WrongPasswordException)
            {
                MessageBox.Show(this, "That isn't the password of this backup.", "Restore", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                ErrorLog.Write(e);
                MessageBox.Show(this, "The backup can't be used, and nothing was changed: " + e.Message, "Restore", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
        }
    }

    private async Task MakePortableAsync()
    {
        var picker = new Microsoft.Win32.OpenFolderDialog { Title = "Folder for the portable copy" };
        if (!picker.Ask(this))
        {
            return;
        }

        var folder = picker.FolderName;
        var problem = await Portable.WhyNotAsync(Portable.ProgramFolder, _folder, folder);
        if (Main._isExiting || !IsLoaded)
        {
            return;
        }

        if (problem is not null)
        {
            MessageBox.Show(this, problem + ".", "Create portable copy", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var takesData = ChoiceWindow.Ask(
            this,
            "Copy your settings, history and saved passwords too?\n\nWith your data, you can choose next where the saved passwords work. A portable copy that is already there keeps its own data.",
            "Create portable copy", "Copy _with data", "Copy _program only");
        if (takesData == MessageBoxResult.Cancel)
        {
            return;
        }

        PasswordStorage? passwords = null;
        var password = "";
        if (takesData == MessageBoxResult.Yes && _app.Secrets is MovableSecrets own && Portable.DataBeside(folder) is null)
        {
            var place = new Core.Extensions.ExtensionSetting("place", "Key to the saved passwords in the copy", own.NameOf(own.UsualForCopy ?? own.Storage))
            {
                Kind = Core.Extensions.ExtensionSettingKind.Choice,
                Choices = [.. Enum.GetValues<PasswordStorage>().Select(own.NameOf)],
                ChoiceLabels = [.. own.Choices.Take(3).Select(c => c.Label)],
            };
            if (await ((IClientActions)this).AskAsync(new("Create portable copy", "In the folder, passwords work on every computer, for anyone who has the copy. With Windows, they have to be typed again on other computers.", [place])) is not [var chosen])
            {
                return;
            }

            if (own.UsualForCopy is not null || chosen != own.NameOf(own.Storage))
            {
                passwords = Enum.GetValues<PasswordStorage>().First(p => own.NameOf(p) == chosen);
            }

            if (passwords == PasswordStorage.Password)
            {
                if (await ChatApp.AskNewPasswordAsync(this) is not { } typed)
                {
                    return;
                }

                password = typed;
            }
        }

        Announce("Copying");
        try
        {
            var answer = await CopyToAsync(folder, takesData == MessageBoxResult.Yes, passwords, password);
            if (!Main._isExiting && IsLoaded)
            {
                Announce(answer);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e);
            if (!Main._isExiting && IsLoaded)
            {
                MessageBox.Show(this, "The copy couldn't be finished: " + e.Message, "Create portable copy", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    /// <summary>Puts what scripts and plugins can do in the menus, with its keys.</summary>
    private void UseExtensions()
    {
        _actions.RemoveAll(a => a.IsAdded);
        foreach (var action in _app.Extensions.Actions.Where(a => !_actions.Exists(o => o.Id.Equals(a.Name, StringComparison.OrdinalIgnoreCase))).ToList())
        {
            _actions.Add(new AppAction(action.Name, Plain(action.About), action.Keys, () => action.Run())
            {
                IsAdded = true,
                Place = action.Place,
                Group = action.Group,
                CanRun = () => action.IsFor?.Invoke(Here) != false,
                IsOn = action.IsOn is { } isOn ? () => isOn(Here) : null,
            });
        }

        _keys = new KeyMap(_actions, _app.Preferences.Keys, CommandKeys);
        BuildMenus();
    }

    /// <summary>What something from a script or plugin is about when it isn't used in the menu of a row.</summary>
    private ActionTarget Here => new(_shown, _shown is { Kind: ConversationKind.Chat } chat ? chat.Name : "");

    // ---- Menus.

    /// <summary>The menu of the menu bar that has what scripts and plugins put there. Those of messages and nicks are only in the menus of rows.</summary>
    private static ActionPlace? PlaceOf(string menu) => menu switch
    {
        "Apple_Cat" => ActionPlace.Program,
        "E_dit" => ActionPlace.Edit,
        "_View" => ActionPlace.View,
        BufferMenu => ActionPlace.Conversation,
        "_Go" => ActionPlace.Go,
        "_Speech" => ActionPlace.Speech,
        ToolsMenu => ActionPlace.Tools,
        ExtrasMenu => ActionPlace.Extras,
        "_Help" => ActionPlace.Help,
        _ => null,
    };

    /// <summary>What a menu within a menu is called. Ours have an access key in the name, and those of scripts and plugins are names.</summary>
    private static string GroupOf(AppAction action) => action.IsAdded ? Plain(action.Group) : action.Group;

    /// <summary>The menu for a group within a menu, which is made for the first in it.</summary>
    /// <param name="title">Its title, where an underscore is before the access key.</param>
    private static ItemCollection GroupIn(ItemCollection items, string title)
    {
        if (title.Length == 0)
        {
            return items;
        }

        if (items.OfType<MenuItem>().FirstOrDefault(i => i.HasItems && (string)i.Header == title) is not { } menu)
        {
            menu = new MenuItem { Header = title };
            items.Add(menu);
        }

        return menu.Items;
    }

    private void BuildMenus()
    {
        _menu.Items.Clear();
        _live.Clear();
        foreach (var (title, own) in _menus)
        {
            var place = PlaceOf(title);
            var added = _actions.Where(a => a.IsAdded && a.Place == place).Select(a => a.Id).ToList();
            string[] ids = own.Length == 0 ? [.. added] : added.Count > 0 ? [.. own, "", .. added] : own;
            if (ids.Length == 0)
            {
                continue;
            }

            var menu = new MenuItem { Header = title };
            Action<ItemCollection>? fill = title switch
            {
                NetworkMenu => FillNetworkMenu,
                BufferMenu => FillBufferMenu,
                MessageMenu => FillOpenMessageMenu,
                _ => null,
            };
            if (fill is not null)
            {
                // These have only what makes sense now, so they are made again whenever they open.
                fill(menu.Items);
                _live.Add((menu, fill));
                menu.SubmenuOpened += (_, e) =>
                {
                    if (e.OriginalSource == menu)
                    {
                        fill(menu.Items);
                        Theme.Size(menu);
                    }
                };
                _menu.Items.Add(menu);
                continue;
            }

            var refresh = new List<Action>();
            foreach (var id in ids)
            {
                if (id.Length == 0)
                {
                    menu.Items.Add(new Separator());
                    continue;
                }

                var action = _actions.Find(a => a.Id == id)!;
                var item = Item(action);
                refresh.Add(() =>
                {
                    item.IsEnabled = action.CanRun();
                    item.IsChecked = action.IsOn?.Invoke() ?? false;
                    if (action.IsAdded)
                    {
                        Show(item, item.IsEnabled);
                    }
                });
                GroupIn(menu.Items, GroupOf(action)).Add(item);
            }

            menu.SubmenuOpened += (_, e) =>
            {
                if (e.OriginalSource == menu)
                {
                    refresh.ForEach(r => r());
                    foreach (var group in menu.Items.OfType<MenuItem>().Where(i => i.HasItems))
                    {
                        Show(group, group.Items.OfType<MenuItem>().Any(i => i.Visibility == Visibility.Visible));
                    }
                }
            };
            _menu.Items.Add(menu);
        }

        _messages.ContextMenu ??= MakeContextMenu(_messages, m => FillMessageMenu(m.Items, _messages.Selected));
        _people.ContextMenu ??= MakeContextMenu(_people, FillNickMenu);
        if (_tree is { } tree)
        {
            tree.ContextMenu ??= MakeContextMenu(tree, m => FillConversationMenu(m, tree.Selected));
        }

        if (_tabs is { } tabs)
        {
            tabs.ContextMenu ??= MakeContextMenu(tabs, m => FillConversationMenu(m, tabs.SelectedConversation));
        }
    }

    private MenuItem Item(AppAction action, string? title = null)
    {
        var item = new MenuItem
        {
            Header = title ?? action.Title,
            InputGestureText = _keys.KeysOf(action) is { } shown ? KeyText.Shown(shown) : action.Gesture,
            IsCheckable = action.IsOn is not null,
            IsChecked = action.IsOn?.Invoke() ?? false,
            IsEnabled = action.CanRun(),
        };
        item.Click += (_, _) => action.Run();
        return item;
    }

    /// <summary>A line before what comes next, and never two together or one on top.</summary>
    private static void AddLine(ItemCollection items)
    {
        if (items.Count > 0 && items[^1] is not Separator)
        {
            items.Add(new Separator());
        }
    }

    private static void RemoveLastLine(ItemCollection items)
    {
        if (items.Count > 0 && items[^1] is Separator)
        {
            items.RemoveAt(items.Count - 1);
        }
    }

    /// <summary>Puts what can be done now in a menu. What is in a group gets a menu of its own there.</summary>
    /// <param name="fits">Says whether something makes sense for what is open.</param>
    /// <param name="titleOf">Gives another title than usual.</param>
    private void Put(ItemCollection into, IEnumerable<string> ids, Func<string, bool>? fits = null, Func<string, string?>? titleOf = null)
    {
        foreach (var id in ids)
        {
            if (id.Length == 0)
            {
                AddLine(into);
            }
            else if (_actions.Find(a => a.Id == id) is { } action && fits?.Invoke(id) != false && (action.CanRun() || id == "new_window"))
            {
                // A menu with nothing in it would never open, so the first is always there.
                GroupIn(into, GroupOf(action)).Add(Item(action, titleOf?.Invoke(id)));
            }
        }
    }

    private void FillNetworkMenu(ItemCollection items)
    {
        items.Clear();
        Put(items, NetworkIds);
        RemoveLastLine(items);
    }

    private void FillOpenMessageMenu(ItemCollection items)
    {
        items.Clear();
        FillMessageMenu(items, Message, hasKeys: true);
        if (items.Count == 0)
        {
            items.Add(new MenuItem { Header = "No message here", IsEnabled = false });
        }
    }

    /// <summary>
    /// What makes sense for what is open: a server, a channel, a chat or a buffer of the user's.
    /// Everything has the same letter and is in the same order wherever it is.
    /// </summary>
    private void FillBufferMenu(ItemCollection items)
    {
        items.Clear();
        var (shown, own) = (_shown, _shown?.Buffer.Window is { IsStatus: false } ? _shown.Buffer : null);
        var kind = own is null ? shown?.Kind : ConversationKind.Window;
        var part = own is not null && shown != own ? shown : null;
        bool Fits(string id) => id switch
        {
            "ask_for_invite" => shown is { Kind: ConversationKind.Channel, IsIn: false },
            "pinned" => kind != ConversationKind.Server,
            "leave" or "rejoin" or "detach_channel" => shown?.Kind == ConversationKind.Channel && own is null,
            "topic" or "change_topic" or "channel_modes" => shown?.Kind == ConversationKind.Channel,
            "whois" or "send_to_person" or "direct_chat" => shown?.IsPrivate == true,
            "send_file" or "send_held_back" or "send_later" or "encryption" => shown?.IsTalk == true,
            _ => true,
        };
        string? Title(string id) => id switch
        {
            "conversation_settings" => SettingsTitle(shown?.Kind),
            "close" when own is null && LeavesAndCloses(shown) => "Leave and _close",
            _ => null,
        };
        void Add(params IEnumerable<string> ids) => Put(items, ids, Fits, Title);

        Add("new_window", "");
        if (part is not null)
        {
            // What is about the one that the user types to, and not the whole buffer.
            var its = new MenuItem { Header = Plain(part.Title) };
            Put(its.Items, [.. TalkIds, "", .. HereIds, "", "conversation_settings"], Fits, Title);
            RemoveLastLine(its.Items);
            items.Add(its);
            AddLine(items);
        }
        else
        {
            Add([.. TalkIds, ""]);
        }

        Add([.. ReadingIds, "", .. part is null ? HereIds : [], .. OrderIds, ""]);
        if (shown?.Buffer is { Parts.Count: > 0 } several)
        {
            items.Add(TypeToItems(several));
        }

        if (part is not null)
        {
            items.Add(Item(SettingsTitle(ConversationKind.Window), () => new ConversationWindow(this, own!).ShowDialog()));
        }
        else
        {
            Add("conversation_settings");
        }

        Add(["", .. LeavingIds]);
        AddFromScripts(items, ActionPlace.Conversation, Here);
        RemoveLastLine(items);
    }

    private bool LeavesAndCloses(Conversation? where) => where is { Kind: ConversationKind.Channel, IsIn: true } && _app.Preferences.JoinedClosing == JoinedClosing.Leave;

    private static string SettingsTitle(ConversationKind? kind) => kind switch
    {
        ConversationKind.Server => "Server s_ettings",
        ConversationKind.Channel => "Channel s_ettings",
        ConversationKind.Window or null => "Buffer s_ettings",
        _ => "Chat s_ettings",
    };

    /// <summary>The channels and chats in a buffer of the user's, to choose which one to type to.</summary>
    internal MenuItem TypeToItems(Conversation own)
    {
        var to = new MenuItem { Header = "T_ype to" };
        foreach (var part in own.Parts)
        {
            to.Items.Add(Item(Plain(part.TalkName), () => Go(part, focusesBox: true), part == own.Talk));
        }

        return to;
    }

    /// <summary>A menu for Shift+F10 and the right mouse button, which is filled each time it opens.</summary>
    internal static ContextMenu MakeContextMenu(FrameworkElement on, Action<ContextMenu> fill)
    {
        var menu = new ContextMenu();
        on.ContextMenuOpening += (_, e) =>
        {
            menu.Items.Clear();
            fill(menu);
            Theme.Size(menu);
            e.Handled = menu.Items.Count == 0;
        };
        menu.Opened += (_, _) =>
        {
            if (InputManager.Current.MostRecentInputDevice is KeyboardDevice)
            {
                menu.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => (menu.Items.Count > 0 ? menu.Items[0] as MenuItem : null)?.Focus());
            }
        };
        menu.Closed += (_, _) =>
        {
            // Set when it is opened by Enter, and wrong for the mouse.
            menu.ClearValue(ContextMenu.PlacementProperty);
            menu.ClearValue(ContextMenu.PlacementTargetProperty);
        };
        return menu;
    }

    /// <summary>Opens a list's menu at its selected row.</summary>
    private void OpenMenuOn(RowList list)
    {
        var menu = list.ContextMenu;
        menu.Items.Clear();
        FillMessageMenu(menu.Items, _messages.Selected);
        if (menu.Items.Count > 0)
        {
            Theme.Size(menu);
            menu.PlacementTarget = list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) as UIElement ?? list;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    /// <summary>Something in a menu. With <paramref name="isOn"/> it can be on or off, and screen readers say so.</summary>
    internal static MenuItem Item(string title, Action run, bool? isOn = null)
    {
        var item = new MenuItem { Header = title, IsCheckable = isOn is not null, IsChecked = isOn == true };
        item.Click += (_, _) => run();
        return item;
    }

    /// <summary>Names can have an underscore, which menus take for an access key.</summary>
    internal static string Plain(string text) => text.Replace("_", "__", StringComparison.Ordinal);

    /// <summary>All menus with something in them, for tests.</summary>
    internal IEnumerable<(string Name, ItemCollection Items)> MenusFor(Conversation where, ChatLine line, string nick)
    {
        ContextMenu Filled(Action<ContextMenu> fill)
        {
            var menu = new ContextMenu();
            fill(menu);
            return menu;
        }

        var open = _shown;
        _shown = where;
        _live.ForEach(l => l.Fill(l.Menu.Items));
        yield return ("Menu bar", _menu.Items);
        yield return ("Message", Filled(m => FillMessageMenu(m.Items, line)).Items);
        yield return ("Buffer list", Filled(m => FillConversationMenu(m, where)).Items);
        yield return ("Server", Filled(m => FillConversationMenu(m, where.Network.Server)).Items);
        yield return ("Nick list", Filled(m => FillPersonMenu(m.Items, where, nick)).Items);
        _shown = open;
    }

    /// <param name="hasKeys">It is the one in the menu bar, which shows the shortcuts.</param>
    private void FillMessageMenu(ItemCollection items, ChatLine? line, bool hasKeys = false)
    {
        if (line is null or { IsSeparator: true } || _shown is not { } shown)
        {
            return;
        }

        void Add(string id, MenuItem item)
        {
            if (hasKeys && _actions.Find(a => a.Id == id) is { } action && _keys.KeysOf(action) is { } keys)
            {
                item.InputGestureText = KeyText.Shown(keys);
            }

            items.Add(item);
        }

        if (_messages.Several is { Count: > 1 } several)
        {
            // What is about one message would leave open which.
            Add("copy", Item($"_Copy {several.Count} messages", () => CopyAll(several)));
            Add("copy_words", Item("Copy only what was _said", () => CopyMany(several.Select(l => l.ShownPlainText), several.Count)));
            return;
        }

        var home = ChatApp.HomeOf(shown, line);
        if (line is { IsChat: true, IsDeleted: false })
        {
            Add("reply", Item("_Reply", () => Reply(shown, line)));
            if (CanReact(line))
            {
                var react = new MenuItem { Header = "R_eact" };
                AddReactions(react.Items, shown, line);
                items.Add(react);
            }
        }

        if (ChatApp.CanSendAgain(line))
        {
            items.Add(Item("Send a_gain", () => _ = ChatApp.SendAgainAsync(shown, line)));
        }

        if (line.IsFolded)
        {
            items.Add(Item("S_how all of it", line.Unfold));
        }
        else if (!line.Group.IsEmpty)
        {
            items.Add(Item("S_how each line", () => shown.ShowEach(line)));
        }

        AddLine(items);
        foreach (var link in _app.LinksOf(line, home.Network.Rules).Select(l => l.Target).Distinct().Take(20))
        {
            items.Add(Item("Open " + Plain(Wording.Shorten(link, 80)), () => OpenTarget(link, line)));
        }

        if (LinkPreviews.LinkIn(line) is not null && line.Preview is null)
        {
            items.Add(Item("Look up the link's _title", () => _ = LookUpTitleAsync(home, line)));
        }

        if (HasPicture(line))
        {
            Add("show_picture", Item("Show _picture", () => _ = ShowPictureAsync(line)));
            if (line.Preview is { Image.IsEmpty: false })
            {
                items.Add(Item("Hide pict_ure", () => LinkPreviews.Hide(line)));
            }
        }

        Add("view_message", Item("_Open message in a window", () => View(line)));
        AddLine(items);
        Add("copy", Item("_Copy message", () => Copy(line)));
        var copies = new MenuItem { Header = "Copy _as" };
        foreach (var (name, text) in _app.Wording.CopiesOf(line))
        {
            // With the text itself, so that it is clear what each one copies.
            copies.Items.Add(Item(Plain($"{name}, {Wording.Shorten(text, 80)}"), () => CopyText(text)));
        }

        items.Add(copies);
        if (LinksOf(line).Count > 0)
        {
            Add("copy_link", Item("Copy lin_k", () => CopyLink(line)));
        }

        AddLine(items);
        if (line is { IsChat: true, IsDeleted: false })
        {
            Add("bookmark", Item("_Bookmark message", () => AddBookmark(line)));
            items.Add(Item("F_ind their messages", () => _ = FindTheirsAsync(line)));
        }

        if (line.IsChat && !line.IsOwn && line.Sender.Length > 0)
        {
            // Whoever is behind a bridge isn't on this network, so there is nothing to do to them.
            var who = line.RelayedBy.Length > 0 ? line.RelayedBy : line.Sender;
            var sender = new MenuItem { Header = Plain(who) };
            FillPersonMenu(sender.Items, home, who);
            items.Add(sender);
        }

        AddLine(items);
        if (CanDelete(line))
        {
            Add("delete", Item(MenuTitle("delete", "_Delete"), () => Delete(line)));
        }

        AddFromScripts(items, ActionPlace.Message, new(home, line.RelayedBy.Length > 0 ? line.RelayedBy : line.Sender, line));
        RemoveLastLine(items);
    }

    /// <summary>What scripts and plugins have for this menu.</summary>
    private void AddFromScripts(ItemCollection items, ActionPlace place, ActionTarget target)
    {
        if (_app.Extensions.ActionsFor(place, target) is not { Count: > 0 } actions)
        {
            return;
        }

        AddLine(items);
        foreach (var action in actions)
        {
            var item = Item(Plain(action.About), () => action.RunOn!(target), action.IsOn?.Invoke(target));
            if (_actions.Find(a => a.IsAdded && a.Id == action.Name) is { } added && _keys.KeysOf(added) is { } keys)
            {
                item.InputGestureText = KeyText.Shown(keys);
            }

            GroupIn(items, Plain(action.Group)).Add(item);
        }
    }

    /// <summary>There is a picture, or a link that may go to one.</summary>
    private static bool HasPicture(ChatLine line) => !line.IsDeleted && (Pictures.Below(line).Any() || LinkPreviews.LinkIn(line) is not null);

    internal async Task ShowPictureAsync(ChatLine line, Func<string[], int?>? choose = null)
    {
        var pictures = Pictures.Below(line).ToArray();
        if (pictures.Length > 0)
        {
            choose ??= choices => PickWindow.For(this, "Pictures", "_Pictures", choices);
            var at = pictures.Length == 1 ? 0 : choose([.. pictures.Select(p => p.PictureText.Length > 0 ? p.PictureText : p.Target)]);
            if (at is { } picked)
            {
                var picture = pictures[picked];
                if (!Pictures.Below(line).Contains(picture))
                {
                    Announce("The picture is no longer there");
                }
                else if (_app.Client?.ShowPicture(new(picture.Title.Length > 0 ? picture.Title : "Picture", picture.PictureText, picture.Image, picture.Target)) != true)
                {
                    Announce("This program can't show pictures");
                }
            }

            return;
        }

        if (_shown is { } shown && await _app.ShowPictureAsync(ChatApp.HomeOf(shown, line), line) is { } problem)
        {
            Announce(problem);
        }
    }

    /// <summary>What a number key does with a message.</summary>
    private void Do(MessageAction action, ChatLine line)
    {
        switch (action)
        {
            case MessageAction.Read:
                _app.Announcer.Answer(line.ToString(), line);
                break;
            case MessageAction.Copy:
                Copy(line);
                break;
            case MessageAction.CopyOther:
                CopyText(_app.Wording.CopiedOtherwise(line));
                break;
            case MessageAction.CopyLink:
                CopyLink(line);
                break;
            case MessageAction.OpenLink:
                OpenOneOf(LinksOf(line), line);
                break;
            case MessageAction.GoTo:
                _messages.GoTo(line);
                _messages.FocusRow(line);
                break;
            case MessageAction.View:
                View(line);
                break;
            case MessageAction.Reply:
                Reply(_shown!, line);
                break;
            case MessageAction.Picture:
                _ = ShowPictureAsync(line);
                break;
        }
    }

    private async Task LookUpTitleAsync(Conversation home, ChatLine line) => Announce(await _app.LinkPreviews.AskAsync(home, line));

    /// <summary>One message as the user set it, or all that are selected.</summary>
    private void CopySelected(ChatLine line)
    {
        if (_messages.Several is { Count: > 1 } several)
        {
            CopyAll(several);
        }
        else
        {
            Copy(line);
        }
    }

    private void CopyAll(IReadOnlyList<ChatLine> lines) => CopyMany(lines.Select(l => _app.Wording.Copied(l)), lines.Count);

    private void CopyMany(IEnumerable<string> texts, int count) => Clipboards.Copy(_app, string.Join(Environment.NewLine, texts), $"Copied {count} messages");

    /// <summary>For a channel that only takes people who were invited.</summary>
    private void AskForInvite()
    {
        var network = _shown!.Network;
        AskForInvite(() => FieldsWindow.For(
            this,
            "Ask for an invite",
            "The ops of the channel are asked to let you in. Not every server has this.",
            new Field("_Channel", _shown is { Kind: ConversationKind.Channel, IsIn: false } ? _shown.Name : "") { WhyNot = t => network.Rules.IsChannel(t) && !t.Any(char.IsWhiteSpace) ? null : "Type a channel, such as #cats" },
            new Field("_Message to them")), (where, text) => _ = RunMenuAsync(where, text));
    }

    internal void AskForInvite(Func<string[]?> ask, Action<Conversation, string> send)
    {
        var where = _shown!;
        if (ask() is [var channel, var message])
        {
            send(where, $"/knock {channel} {message}");
        }
    }

    /// <summary>Someone who is there, or who last had a nick.</summary>
    private void LookUp() => LookUp(() => FieldsWindow.For(
        this,
        "Look up someone",
        null,
        new Field("_Nick", _shown!.Nick) { WhyNot = Field.Word },
        new Field("_Look for", "0", FieldKind.Choice) { Choices = ["Who has it now", "Who had it before"] }),
        (where, text) => _ = RunMenuAsync(where, text));

    internal void LookUp(Func<string[]?> ask, Action<Conversation, string> send)
    {
        var where = _shown!;
        if (ask() is [var nick, var way])
        {
            send(where, $"/{(way == "0" ? "whois" : "whowas")} {nick}");
        }
    }

    private static bool CanDetach(Conversation? where) => where is { Kind: ConversationKind.Channel, IsIn: true, Network.CanDetach: true };

    /// <summary>The bouncer stays in the channel and keeps what is said there.</summary>
    private async Task DetachAsync(Conversation where)
    {
        if (await Commands.RunOwnAsync(_app, where, "detach", where.Name))
        {
            Announce($"Detached from {where.Name}. The bouncer stays in it. Joining it brings it back");
        }
    }

    /// <summary>Opens one message by itself, in a box that can be read by letter and word.</summary>
    private void View(ChatLine line) =>
        TextWindow.ForMessage(this, line, () => Copy(line), LinksInMessage(line, Join)).Separate(this).Show();

    internal Action? LinksInMessage(ChatLine line, Action<ChatNetwork, string> join)
    {
        var network = ChatApp.HomeOf(_shown!, line).Network;
        return LinksOf(line) is { Count: > 0 } links ? () => OpenOneOf(links, network, join) : null;
    }

    private Task<bool> RunMenuAsync(Conversation where, string command)
    {
        var words = command.TrimStart('/').Split(' ', 2);
        return Commands.RunOwnAsync(_app, where, words[0], words.Length == 2 ? words[1] : "");
    }

    private void FillPersonMenu(ItemCollection items, Conversation? where, string? nick)
    {
        if (where is null || nick is null)
        {
            return;
        }

        var network = where.Network;
        void Run(string command) => _ = RunMenuAsync(where, command);
        items.Add(Item("_Private chat", () => Go(network.OpenChat(nick), focusesBox: true)));
        items.Add(Item("_Mention", () =>
        {
            _box.Mention(nick);
            _box.Focus();
        }));
        items.Add(Item("_Whois", () => _ = network.WhoisAsync(nick)));
        items.Add(Item("Show _details", () => ShowText(nick, string.Join(Environment.NewLine, NickCard.Of(where, nick)))));
        items.Add(Item("_Copy nick", () => Clipboards.Copy(_app, nick, "Copied")));
        if (ToInviteTo(network, [nick]).Count > 0)
        {
            items.Add(Item("In_vite to channel…", () => Invite(network, [nick])));
        }

        items.Add(new Separator());
        items.Add(Item(MenuTitle("send_to_person", "Send a file d_irectly (DCC)"), () => FilesWindow.Send(this, _app, network, nick)));
        items.Add(Item("C_hat directly (DCC)", () => _ = Commands.RunOwnAsync(_app, _shown?.Network == network ? _shown : network.Server, "dcc", "chat " + nick)));
        items.Add(new Separator());
        var isFriend = network.Config.Friends.Contains(nick, network.Names);
        items.Add(Item("_Friend", () =>
        {
            network.SetFriend(nick, !isFriend);
            Announce(isFriend ? $"{nick} is no longer a friend" : $"{nick} is a friend");
        }, isFriend));
        items.Add(Item("Sou_nd for this person…", () => ChooseSoundOf(network, nick)));
        items.Add(Item("Nick co_lor…", () =>
        {
            var window = new NickColorWindow(this, network, nick);
            if (window.ShowDialog() == true)
            {
                Announce(window.Said);
            }
        }));
        var isAllowed = _app.Quiet.Lets(nick);
        items.Add(Item("_Allow during Do not disturb", () =>
        {
            _app.Quiet.Let(nick, !isAllowed);
            Announce($"{nick} {(isAllowed ? "no longer allowed" : "allowed")} during Do not disturb");
        }, isAllowed));
        var isBridge = network.IsBridge(nick);
        items.Add(Item("Mark as relay _bot", () =>
        {
            network.SetBridge(nick, !isBridge);
            Announce(isBridge ? $"{nick} is no longer marked as a relay bot" : $"{nick} is marked as a relay bot. Its messages show who wrote them");
        }, isBridge));

        items.Add(new Separator());
        var isIgnored = network.HasIgnored(nick);
        items.Add(Item("I_gnore", () =>
        {
            network.SetIgnored(nick, !isIgnored);
            Announce(isIgnored ? $"No longer ignoring {nick}" : $"Ignoring {nick}");
        }, isIgnored));
        if (network.Blocks.IsAvailable && network.Blocks.WhyNotNick(nick) is null)
        {
            var isBlocked = network.Blocks.Has(nick);
            items.Add(Item("Bloc_k in all my programs", () => Announce(network.Blocks.Set(nick, !isBlocked)
                ? BouncerBlocks.Said(network, nick, !isBlocked, isBlocked) : network.Blocks.WhyNot ?? ""), isBlocked));
        }

        items.Add(new Separator());
        var ask = new MenuItem { Header = "C_TCP" };
        ask.Items.Add(Item("_Ping", () => Run($"ping {nick}")));
        ask.Items.Add(Item("_Version", () => Run($"version {nick}")));
        ask.Items.Add(Item("_Time", () => Run($"time {nick}")));
        items.Add(ask);
        if (where.Kind != ConversationKind.Channel || !where.IsOperator)
        {
            AddFromScripts(items, ActionPlace.Nick, new(where, nick));
            return;
        }

        var status = where.FindPerson(nick)?.Status ?? "";
        var power = new MenuItem { Header = "_Operator" };
        power.Items.Add(status.Contains('@', StringComparison.Ordinal)
            ? Item("De_op", () => Run($"deop {nick}")) : Item("_Op", () => Run($"op {nick}")));
        power.Items.Add(status.Contains('+', StringComparison.Ordinal)
            ? Item("De_voice", () => Run($"devoice {nick}")) : Item("_Voice", () => Run($"voice {nick}")));
        power.Items.Add(Item("_Kick…", () => AskReason("Kick", nick, reason => Run($"kick {nick} {reason}"))));
        power.Items.Add(Item("Kick and _ban…", () => AskReason("Kick and ban", nick, reason => Run($"kickban {nick} {reason}"))));
        power.Items.Add(Item("_More op tools", () => new ChannelWindow(this, where, nick).ShowDialog()));
        items.Add(power);
        AddFromScripts(items, ActionPlace.Nick, new(where, nick));
    }

    /// <summary>A sound of their own for someone. The one for all places is changed when there is one.</summary>
    private void ChooseSoundOf(ChatNetwork network, string nick)
    {
        var all = _app.Preferences.SoundsOfPeople;
        var old = all.Find(p => p is { Place: PersonPlace.Anywhere, Network: "" } && network.Names.Equals(p.Who, nick));
        var window = new PersonSoundWindow(this, old, nick, _app.DataFolder, _app.Networks.Select(n => n.Title), sound =>
        {
            if (Sounds.All.FirstOrDefault(s => s.File == sound) is { } known)
            {
                Main._outside!.Play(known.Event, SoundThemes.FilesOf(_app.DataFolder, _app.Preferences.SoundTheme, _app.Preferences.SoundFiles), _app.Preferences.SoundVolume);
            }
            else if (PersonSounds.FileOf(_app.DataFolder, sound) is { } file)
            {
                Main._outside!.Play(SoundEvent.Message, new Dictionary<SoundEvent, string> { [SoundEvent.Message] = file }, _app.Preferences.SoundVolume);
            }
        }, its => all.Exists(p => p != old && p.IsAbout(its)) ? $"{its.Who} has a sound for that already. The People tab of Sounds in Settings has it" : null);
        if (window.ShowDialog() != true || window.Its is not { } now)
        {
            return;
        }

        if (old is not null)
        {
            all.Remove(old);
        }

        PersonSounds.Set(all, now);
        _app.ApplyPreferences();
        Announce(now.ToString());
    }

    /// <summary>The channels that we are in and not all of them are.</summary>
    private static List<Conversation> ToInviteTo(ChatNetwork network, IReadOnlyList<string> nicks) =>
        [.. network.Conversations.Where(c => c is { Kind: ConversationKind.Channel, IsIn: true } && nicks.Any(n => c.FindPerson(n) is null))];

    private void Invite(ChatNetwork network, IReadOnlyList<string> nicks)
    {
        var channels = ToInviteTo(network, nicks);
        if (PickWindow.For(this, $"Invite {Wording.Names([.. nicks])}", "_Channel", [.. channels.Select(c => c.Name)]) is { } picked)
        {
            foreach (var nick in nicks.Where(n => channels[picked].FindPerson(n) is null))
            {
                _ = Commands.RunOwnAsync(_app, channels[picked], "invite", $"{nick} {channels[picked].Name}");
            }
        }
    }

    /// <summary>The menu of the nick list, which is about all that are selected.</summary>
    private void FillNickMenu(ContextMenu menu)
    {
        var nicks = _people.SelectedRows<Person>().Select(p => p.Nick).ToList();
        if (nicks.Count < 2 || _shown is not { } where)
        {
            FillPersonMenu(menu.Items, _shown, nicks.FirstOrDefault());
            return;
        }

        var network = where.Network;
        var items = menu.Items;
        void Run(string command) => _ = RunMenuAsync(where, command);
        items.Add(Item($"_Mention {nicks.Count} nicks", () =>
        {
            _box.Mention(string.Join(", ", nicks));
            _box.Focus();
        }));
        items.Add(Item("_Copy nicks", () => Clipboards.Copy(_app, string.Join(", ", nicks), $"Copied {nicks.Count} nicks")));
        if (ToInviteTo(network, nicks).Count > 0)
        {
            items.Add(Item("_Invite to channel…", () => Invite(network, nicks)));
        }

        items.Add(Item("I_gnore", () =>
        {
            nicks.ForEach(n => network.SetIgnored(n, true));
            Announce($"Ignoring {Wording.Names([.. nicks])}");
        }));
        if (!where.IsOperator)
        {
            return;
        }

        var all = string.Join(' ', nicks);
        var power = new MenuItem { Header = "_Operator" };
        power.Items.Add(Item("_Op", () => Run($"op {all}")));
        power.Items.Add(Item("De_op", () => Run($"deop {all}")));
        power.Items.Add(Item("_Voice", () => Run($"voice {all}")));
        power.Items.Add(Item("De_voice", () => Run($"devoice {all}")));
        power.Items.Add(Item("_Kick…", () => AskReason("Kick", $"{nicks.Count} nicks", reason => Run($"kick {string.Join(',', nicks)} {reason}"))));
        power.Items.Add(Item("Kick and _ban…", () => AskReason("Kick and ban", $"{nicks.Count} nicks", reason => Run($"kickban {string.Join(',', nicks)} {reason}"))));
        items.Add(power);
    }

    private void AddServerItems(ItemCollection items, ChatNetwork network)
    {
        if (network.State is ConnectionState.Disconnected or ConnectionState.WaitingToReconnect)
        {
            items.Add(Item("Co_nnect", () => _ = network.ConnectAsync()));
        }

        if (network.State != ConnectionState.Disconnected)
        {
            items.Add(Item("_Disconnect", () => _ = network.DisconnectAsync()));
        }

        items.Add(Item("C_hannel list", () => new ChannelListWindow(this, _app, network).Show()));
    }

    private void FillConversationMenu(ContextMenu menu, Conversation? conversation)
    {
        if (conversation is null)
        {
            return;
        }

        // One Status window for all is about the server that is typed to there.
        var server = conversation.IsStatus ? conversation.Talk : null;
        var network = (server ?? conversation).Network;
        menu.Items.Add(Item("_Open", () => Go(conversation, focusesBox: true)));
        if (server is not null)
        {
            AddServerItems(menu.Items, network);
        }
        else
        {
            if (conversation is { Kind: ConversationKind.Channel, IsIn: false } && network.IsConnected)
            {
                menu.Items.Add(Item("_Join", () => _ = _app.JoinAsync(network, conversation.Name)));
            }

            if (conversation is { Kind: ConversationKind.Channel, IsIn: true })
            {
                menu.Items.Add(Item("Ch_annel tools", () => new ChannelWindow(this, conversation).ShowDialog()));
            }

            if (conversation.IsPrivate)
            {
                menu.Items.Add(Item("W_hois", () => _ = network.WhoisAsync(conversation.Nick)));
            }
        }

        if (server is null && conversation.IsTalk && !network.Server.IsListed)
        {
            // Its server has no place in the list to do this at.
            var there = new MenuItem { Header = "Se_rver" };
            AddServerItems(there.Items, network);
            there.Items.Add(Item("_Status window", () => _app.OpenStatus(network)));
            there.Items.Add(Item("Ne_twork settings", () => NetworkEditor.Edit(this, _app, network)));
            menu.Items.Add(there);
        }

        // The same names, letters and order as in the Buffer menu.
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Open in its own _window", () => Main.ToggleOwnWindow(conversation), _app.HasOwnWindow(conversation)));
        menu.Items.Add(SplitItems(conversation));
        menu.Items.Add(Item("_Speech here", () => Told(() => conversation.Speaks = !conversation.Speaks, () => conversation.SpeechText), conversation.Speaks));
        var areSoundsOff = conversation.SoundsMutedUntil is not null;
        var mute = new MenuItem { Header = MuteMenu };
        menu.Items.Add(mute);
        mute.Items.Add(Item("Mute _sounds here", () => Told(
            () => conversation.SoundsMutedUntil = areSoundsOff ? null : DoNotDisturb.Always, () => $"Sounds {(areSoundsOff ? "on" : "off")} in {conversation.Title}"), areSoundsOff));
        var areNoticesOff = conversation.NotificationsMutedUntil is not null;
        mute.Items.Add(Item("Mute _notifications here", () => Told(
            () => conversation.NotificationsMutedUntil = areNoticesOff ? null : DoNotDisturb.Always, () => $"Notifications {(areNoticesOff ? "on" : "off")} in {conversation.Title}"), areNoticesOff));
        mute.Items.Add(Item("Mute _everything here", () => Told(
            () => conversation.IsMuted = !conversation.IsMuted, () => $"{conversation.Title} {(conversation.IsMuted ? "muted" : "not muted")}"), conversation.IsMuted));
        mute.Items.Add(Item(MenuTitle("mute_for", "Mute everything _for a while"), () => MuteFor(conversation)));
        var order = new MenuItem { Header = OrderMenu };
        menu.Items.Add(order);
        if (conversation.IsTalk)
        {
            order.Items.Add(Item("Keep at the top of the _list", () => Told(
                () => conversation.IsPinned = !conversation.IsPinned, () => conversation.IsPinned ? "Pinned" : "Not pinned"), conversation.IsPinned));
        }

        if (conversation.Window is { IsStatus: false })
        {
            order.Items.Add(Item(MenuTitle("change_window", "What this _buffer shows"), () => OwnBufferWindow.Change(this, _app, conversation)));
        }

        order.Items.Add(Item("E_xtra lines shown here…", () => ChangeLevels(conversation)));
        order.Items.Add(Item("Protect _from closing", () => Told(
            () => conversation.IsProtected = !conversation.IsProtected, () => conversation.IsProtected ? "Protected from closing" : "Not protected from closing"), conversation.IsProtected));
        if (conversation.Window is { IsStatus: true })
        {
            menu.Items.Add(TypeToItems(conversation));
        }
        else if (conversation.Window is not null)
        {
            if (conversation.Parts.Count > 0)
            {
                menu.Items.Add(TypeToItems(conversation));
            }
        }
        else if (conversation.IsTalk)
        {
            var into = new MenuItem { Header = "Show together w_ith" };
            if (_shown is { Buffer: { IsTalk: true } here } && here != conversation)
            {
                into.Items.Add(Item(Plain(here.Title), () =>
                {
                    _app.Share(here, conversation);
                    Announce($"{conversation.Title} and {here.Title} are in one buffer");
                }));
            }

            foreach (var window in _app.Windows.Where(w => !w.IsStatus))
            {
                into.Items.Add(Item(window.Name.Replace("_", "__", StringComparison.Ordinal), () =>
                {
                    _app.Hold(window, conversation);
                    Announce($"{conversation.Title} is in {window.Name}");
                }));
            }

            into.Items.Add(Item(MenuTitle("new_window", "_New buffer"), () =>
            {
                if (OwnBufferWindow.Make(this, _app, conversation) is { } made)
                {
                    Go(made, focusesBox: true);
                }
            }));
            menu.Items.Add(into);
        }

        var its = server ?? conversation;
        menu.Items.Add(Item(SettingsTitle(its.Kind), () => new ConversationWindow(this, its).ShowDialog()));
        if (server is not null)
        {
            menu.Items.Add(Item("Ne_twork settings", () => NetworkEditor.Edit(this, _app, network)));
        }

        menu.Items.Add(new Separator());
        if (server is null)
        {
            if (conversation is { Kind: ConversationKind.Channel, IsIn: true })
            {
                menu.Items.Add(Item("Lea_ve but keep open", () => _ = network.LeaveAsync(conversation, staysOpen: true)));
                menu.Items.Add(Item("Leave and _join again", () => _ = RejoinAsync(conversation)));
            }

            if (CanDetach(conversation))
            {
                menu.Items.Add(Item("Close, but sta_y in it on the bouncer", () => _ = DetachAsync(conversation)));
            }
        }

        menu.Items.Add(Item(LeavesAndCloses(conversation) ? "Leave and _close" : "_Close", () => _ = network.CloseByHandAsync(conversation)));

        AddFromScripts(menu.Items, ActionPlace.Conversation, new(conversation));
    }

    /// <summary>
    /// Past the next or previous one in the list, as dragging it does: the one that the user is at in
    /// the list or the tabs, or else the open one. Alt with a number goes to it at its new place.
    /// </summary>
    private void MoveWindow(int by)
    {
        var isInTabs = _tabs?.IsKeyboardFocusWithin == true;
        var moved = (isInTabs ? _tabs!.SelectedConversation : _tree?.IsKeyboardFocusWithin == true ? _tree.Selected : null) ?? _shown!.Buffer;
        var isMoved = _app.ListOrder.Step(moved, by);
        if (isMoved && isInTabs)
        {
            _tabs!.FocusRow();
        }

        Announce(isMoved ? _app.ListOrder.Describe(moved) : $"{moved.Title} is {(by < 0 ? "first" : "last")} already");
    }

    /// <summary>Asks how long to mute a conversation, and does it.</summary>
    private void MuteFor(Conversation conversation)
    {
        (string Name, TimeSpan Time)[] times =
        [
            ("30 minutes", TimeSpan.FromMinutes(30)), ("1 hour", TimeSpan.FromHours(1)), ("8 hours", TimeSpan.FromHours(8)), ("1 day", TimeSpan.FromDays(1)), ("1 week", TimeSpan.FromDays(7)),
        ];
        if (PickWindow.For(this, $"Mute {conversation.Title}", "_For", [.. times.Select(t => t.Name)]) is { } picked)
        {
            conversation.MutedUntil = _app.Clock.GetUtcNow() + times[picked].Time;
            Announce($"{conversation.Title} muted for {times[picked].Name}");
        }
    }

    /// <summary>Asks what a buffer of the user's is to have, and opens it.</summary>
    private void MakeWindow()
    {
        if (OwnBufferWindow.Make(this, _app) is { } made)
        {
            Go(made, focusesBox: true);
        }
    }

    private void ChangeLevels(Conversation conversation)
    {
        if (LevelsWindow.For(this, $"Extra lines shown in {conversation.Title}", conversation.Levels) is { } levels)
        {
            conversation.Levels = levels;
            Announce(LevelText.Write(levels));
        }
    }

    /// <summary>Does something and says how it is now.</summary>
    private void Told(Action action, Func<string> text)
    {
        action();
        Announce(text());
    }

    internal void SendLater(Func<Conversation, string, bool> add)
    {
        var (where, box) = (_shown!, _box);
        var original = box.Text;
        if (!add(where, original) || original.Length == 0)
        {
            return;
        }

        // An upload or a reply to a notification may have arrived meanwhile.
        var pane = All.Select(w => w.PaneOf(where)).FirstOrDefault(p => p?.Shown?.Buffer == where.Buffer);
        if (pane is not null)
        {
            pane.Box.TakeOut(original);
        }
        else if (where.Draft.StartsWith(original, StringComparison.Ordinal))
        {
            where.Draft = WriteBox.After(where.Draft, original);
            where.IsDraftTyped = false;
        }
    }

    private void SendFile()
    {
        var (where, box) = (_shown!, _box);
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = $"Send a file to {where.Title}", Multiselect = true };

        if (dialog.Ask(this))
        {
            _ = box.OfferAsync(where, dialog.FileNames, false, box.Ask);
        }
    }

    // ---- Messages.

    private bool CanReact(ChatLine? line) => line is not null && _shown is not null && ChatNetwork.CanReactTo(_shown, line);

    private bool CanDelete(ChatLine? line) =>
        line is { IsChat: true, IsDeleted: false, MessageId: not null } && _shown is not null
        && ChatApp.HomeOf(_shown, line) is var home && home.Network.CanDelete && (line.IsOwn || home.IsOperator);

    private void Read(int by)
    {
        // With focus in the list, the screen reader reads the line that it goes to by itself.
        var line = _messages.Step(by);
        if (!_messages.IsKeyboardFocusWithin)
        {
            Announce(line?.ToString() ?? "No messages");
        }
    }

    private void ReadTo(StepTo to, bool isBack)
    {
        var (line, problem) = _messages.StepTo(_shown!, to, isBack);
        if (line is null || !_messages.IsKeyboardFocusWithin)
        {
            Announce(line?.ToString() ?? problem);
        }
    }

    private void Reply(Conversation shown, ChatLine line)
    {
        if (shown != _shown)
        {
            return;
        }

        // A line in a window of the user's is answered in the channel or chat it is from.
        if (ChatApp.ReplyPlace(shown, line) is not { } where)
        {
            Announce("Can't reply to this message");
            return;
        }

        where.ReplyingTo = line;
        Go(where, focusesBox: true);
    }

    private void CancelReply()
    {
        if (_shown is not null)
        {
            _shown.ReplyingTo = null;
        }

        _box.Focus();
        Announce("Reply canceled");
    }

    private void AskReaction(ChatLine line)
    {
        if (_shown is { } shown && EmojiWindow.For(this, "React", _app.Preferences, Announce) is { } reaction)
        {
            _ = shown.Network.ReactAsync(shown, line, reaction);
        }
    }

    /// <summary>Copies the link of a message, or the one chosen from several.</summary>
    private void CopyLink(ChatLine line)
    {
        var links = LinksOf(line);
        if (links.Count == 0)
        {
            Announce("No link in this message");
        }
        else if (links.Count == 1)
        {
            CopyText(links[0]);
        }
        else if (PickWindow.For(this, "Copy link", "_Links", links) is { } picked)
        {
            CopyText(links[picked]);
        }
    }

    /// <summary>Copies something and says what, because it isn't all of the message.</summary>
    private void CopyText(string text) => Clipboards.Copy(_app, text, "Copied " + Wording.Shorten(text, 100));

    private void Copy(ChatLine line) => Clipboards.Copy(_app, _app.Wording.Copied(line), "Copied");

    private void Delete(ChatLine line)
    {
        if (_shown is { } shown && ChoiceWindow.Agrees(
            this, $"Ask the server to delete this message for everyone?\n\n{Wording.Shorten(line.PlainText, 200)}", "Delete message", "_Delete for everyone"))
        {
            _ = shown.Network.DeleteAsync(shown, line);
        }
    }

    internal async Task LoadOlderAsync(bool isAsked, Func<ChatApp, Conversation, bool, Task<int>>? load = null)
    {
        var pane = _pane;
        if (pane.Shown is not { } shown)
        {
            return;
        }

        if (pane.IsLoadingOlder)
        {
            if (isAsked)
            {
                Announce("Still loading");
            }

            return;
        }

        pane.IsLoadingOlder = true;
        try
        {
            var top = pane.Messages.RememberTop();
            var at = pane.Messages.Selected;
            var stays = shown.StayingAt(at ?? shown.Lines.FirstOrDefault());
            var before = shown.Lines.Count;
            await (load ?? Commands.LoadOlderAsync)(_app, shown, isAsked);
            if (shown == pane.Shown)
            {
                // Whoever moved on in the meantime stays where they are now.
                pane.Messages.StayAt(pane.Messages.Selected is { } now && now != at ? now : stays, shown.Lines.Count - before, top);
            }
        }
        finally
        {
            pane.IsLoadingOlder = false;
        }
    }

    private void ReadAsText()
    {
        var text = TextWindow.ForBuffer(this, _shown!.Buffer);
        text.ShowActivated = IsActive;
        text.Separate(this).Show();
    }

    // ---- The user's profile.

    private async Task ChangeProfileAsync(ChatNetwork network)
    {
        var details = ProfileDetail.All;
        var before = details.Select(network.Profiles.Own).ToArray();
        string[] labels = ["_Display name", "_Pronouns", "_Status", "_About you", "_Homepage", "Nick _color, such as 33AA55", "Address of a pic_ture"];
        var fields = details.Select((d, i) => new Field(labels[i], before[i]) { WhyNot = d.WhyNot }).ToArray();
        if (FieldsWindow.For(this, $"Your profile on {network.Title}", "Everyone on this network can see it. Leave out what you don't want to tell.", fields) is not { } after)
        {
            return;
        }

        var changed = 0;
        for (var i = 0; i < details.Length; i++)
        {
            if (after[i] != before[i])
            {
                changed += await network.Profiles.SetAsync(details[i], after[i]) ? 1 : 0;
            }
        }

        Announce(changed > 0 ? "Profile sent" : "Nothing changed");
    }

    // ---- Links.

    private List<string> LinksOf(ChatLine message) =>
        [.. _app.LinksOf(message, ChatApp.HomeOf(_shown!, message).Network.Rules).Select(l => l.Target).Distinct()];

    /// <summary>
    /// Enter on a message: its link, a list when it has more, and its menu when it has none. A
    /// channel's name only counts in the menu, since a slip of the finger would join it.
    /// </summary>
    private void ChooseMessage()
    {
        if (Message is { IsFolded: true } folded)
        {
            folded.Unfold();
            Announce(folded.Listed);
        }
        else if (_messages.Selected is ChatLine { Group.IsEmpty: false } group && _shown is not null)
        {
            Announce($"{_shown.ShowEach(group)} lines");
        }
        else if (Message is { } message && _shown is not null && LinksOf(message).Where(l => !ChatApp.HomeOf(_shown, message).Network.Rules.IsChannel(l)).ToList() is { Count: > 0 } links)
        {
            OpenOneOf(links, message);
        }
        else
        {
            OpenMenuOn(_messages);
        }
    }

    private void OpenLinkOfMessage() => OpenOneOf(LinksOf(Message!), Message!);

    private void OpenOneOf(List<string> links, ChatLine message) =>
        OpenOneOf(links, ChatApp.HomeOf(_shown!, message).Network, Join);

    private void OpenOneOf(List<string> links, ChatNetwork network, Action<ChatNetwork, string> join)
    {
        switch (links.Count)
        {
            case 0:
                Announce("No link in this message");
                break;
            case 1:
                OpenTarget(links[0], network, join);
                break;
            default:
                if (PickWindow.For(this, "Links", "_Links", links) is { } picked)
                {
                    OpenTarget(links[picked], network, join);
                }

                break;
        }
    }

    private void Join(ChatNetwork network, string channel) => _ = _app.JoinAsync(network, channel);

    /// <summary>Opens a link. A channel is one of the network that the line with the link is from.</summary>
    private void OpenTarget(string target, ChatLine? line) =>
        OpenTarget(target, line is not null && _shown is { } shown ? ChatApp.HomeOf(shown, line).Network : _shown?.Network, Join);

    private void OpenTarget(string target, ChatNetwork? network, Action<ChatNetwork, string> join)
    {
        if (network is not null && network.Rules.IsChannel(target))
        {
            if (_app.Networks.Contains(network))
            {
                join(network, target);
            }
            else
            {
                Announce($"{network.Title} was removed");
            }
        }
        else
        {
            Outside.Browse(_app, target, OpenLink);
        }
    }

    /// <summary>A link on a page to read.</summary>
    private void OpenFromPage(string target) => OpenTarget(target, null);

    internal static LinkPlan? PlanForLink(ChatApp app, IrcLink link, Func<string, IReadOnlyList<string>, int?> choose)
    {
        var plan = LinkPlan.For(app, link);
        if (plan.Choices.Count == 0)
        {
            return plan;
        }

        if (choose(plan.Question, [.. plan.Choices.Select(n => n.Title)]) is not { } picked || picked < 0 || picked >= plan.Choices.Count)
        {
            return null;
        }

        var network = plan.Choices[picked];
        return StillMatches(network, link) ? LinkPlan.For(network, link) : null;
    }

    internal static bool ConfirmLink(ChatNetwork network, IrcLink link, Func<bool> agrees, Func<bool> hasNick) =>
        agrees() && StillMatches(network, link) && hasNick() && StillMatches(network, link);

    private static bool StillMatches(ChatNetwork network, IrcLink link)
    {
        var now = LinkPlan.For(network.App, link);
        return now.Network == network || now.Choices.Contains(network);
    }

    /// <summary>Opens an irc: link or a package. They can come from anywhere, so nothing is joined or installed unasked.</summary>
    private void OpenLink(string text)
    {
        if (IconMenu.IsCall(text))
        {
            if (text == IconMenu.Quiet)
            {
                ToggleQuiet();
            }
            else if (IconMenu.Find(_app, text) is { } wanted)
            {
                Go(wanted, focusesBox: true);
            }
            else
            {
                Announce("That buffer isn't open any more");
            }

            return;
        }

        if (Program.IsPackage(text))
        {
            InstallWindow.Open(this, _app, text);
            return;
        }

        if (IrcLink.Parse(text) is not { } link)
        {
            return;
        }

        var plan = PlanForLink(_app, link, (question, names) => PickWindow.For(this, question, "_Network", names));
        if (plan is null)
        {
            return;
        }

        if (plan.Place is { } place)
        {
            Go(place);
        }
        else if (plan.ToAdd is { } config)
        {
            if (NetworkEditor.Add(this, _app, config, link.Channel is null ? null : link.Key) is { } added)
            {
                _ = added.ConnectAsync();
                Go(added.Server, focusesBox: true);
            }
        }
        else if (plan.Network is { } network && ConfirmLink(network, link,
            () => MessageBox.Show(this, plan.Question, "AppleCat", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes,
            () => NetworksWindow.HasNick(this, _app, network)))
        {
            var wasConnected = network.IsConnected;
            _ = plan.FollowAsync(link);
            if (!wasConnected)
            {
                Go(network.Server, focusesBox: true);
            }
        }
    }

    // ---- Conversations and the rest.

    private void Join()
    {
        // Kept, because another conversation can come up while the question is open.
        var network = _shown!.Network;
        if (AskWindow.For(this, $"Join channel on {network.Title}", "_Channel", "#", "_Key (optional)",
            c => network.Rules.ReadChannelName(c) is null ? "Invalid channel name" : null) is ({ } name, { } key))
        {
            _ = _app.JoinAsync(network, network.Rules.ReadChannelName(name)!, key.Length > 0 ? key : null);
        }
    }

    private void OpenChat()
    {
        var network = _shown!.Network;
        if (AskWindow.For(this, $"Private chat on {network.Title}", "_Nick",
            whyNot: n => n.Length == 0 || n.Any(char.IsWhiteSpace) || network.Rules.IsChannel(n) ? "Invalid nick" : null) is { } nick)
        {
            Go(network.OpenChat(nick.Trim()), focusesBox: true);
        }
    }

    private void GoTo()
    {
        var window = new GoToWindow(this, _app);
        if (window.ShowDialog() == true)
        {
            Go(window.Chosen, focusesBox: true);
        }
    }

    internal static bool MayReplace(string what, string original, string text, Func<string> latest, Func<string, bool> ask)
    {
        if (text == original)
        {
            return false;
        }

        var now = latest();
        while (now != original && now != text)
        {
            if (!ask($"The {what} was changed meanwhile to {now}. Replace it with yours?"))
            {
                return false;
            }

            original = now;
            now = latest();
        }

        return text != now;
    }

    private bool Replace(string question) =>
        ChoiceWindow.Agrees(this, question, "AppleCat", "_Replace");

    private void ChangeNick()
    {
        var network = _shown!.Network;
        var original = network.Nick;
        if (AskWindow.For(this, $"Nick on {network.Title}", "_Nick", original)?.Trim() is { Length: > 0 } nick
            && MayReplace("nick", original, nick, () => network.Nick, Replace))
        {
            _ = Commands.RunOwnAsync(_app, network.Server, "nick", nick);
        }
    }

    /// <summary>Leaves a channel and joins it again, or only joins it after a part or kick.</summary>
    private Task RejoinAsync(Conversation channel) =>
        channel.IsIn ? Commands.RunOwnAsync(_app, channel, "cycle", "") : _app.JoinAsync(channel.Network, channel.Name);

    /// <summary>What the network's settings have for connecting, for the connection that is there now.</summary>
    private async Task ChangeRealNameAsync(ChatNetwork network)
    {
        // A channel that we are in knows what it is now, if it was changed since connecting.
        var before = network.Conversations.Select(c => c.FindPerson(network.Nick)?.Member.User.RealName).FirstOrDefault(n => !string.IsNullOrEmpty(n)) ?? network.Config.RealName;
        var window = new RealNameWindow(this, network, before);
        if (window.ShowDialog() != true)
        {
            return;
        }

        var isNew = window.RealName.Length > 0 && window.RealName != before.Trim();
        var isSent = (!isNew || await Commands.RunOwnAsync(_app, network.Server, "setname", window.RealName))
            && (window.Modes.Length == 0 || await Commands.RunOwnAsync(_app, network.Server, "umode", window.Modes));
        if (isSent && (isNew || window.Modes.Length == 0))
        {
            // The server tells about modes.
            _app.Announcer.Answer(isNew ? "Real name sent" : "Nothing changed");
        }
    }

    private void ChangeTopic()
    {
        var shown = _shown!;
        var original = shown.FormattedTopic;
        if (AskWindow.For(this, $"Topic of {shown.Name}", "_Topic", original) is { } topic
            && MayReplace("topic", original, topic, () => shown.FormattedTopic, Replace))
        {
            _ = shown.Network.SetTopicAsync(shown.Name, topic.Trim());
        }
    }

    private void AskReason(string what, string nick, Action<string> run)
    {
        if (AskWindow.For(this, $"{what} {nick}", "_Reason (optional)") is { } reason)
        {
            run(reason.Trim());
        }
    }

    private void ShowNetworks()
    {
        var window = new NetworksWindow(this, _app);
        if (window.ShowDialog() == true)
        {
            Go(window.Chosen?.Server, focusesBox: true);
            if (window is { OpensBouncer: true, Chosen: { } bouncer })
            {
                OpenWhenConnected(bouncer);
            }
        }
    }

    /// <summary>Opens the bouncer's window as soon as it is connected, unless it never is.</summary>
    private void OpenWhenConnected(ChatNetwork bouncer, bool isAskedFor = false)
    {
        void See(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(ChatNetwork.State) || bouncer.State is not (ConnectionState.Connected or ConnectionState.Disconnected))
            {
                return;
            }

            bouncer.PropertyChanged -= See;
            if (bouncer.IsConnected && (isAskedFor || _shown?.Network == bouncer))
            {
                OpenBouncer(bouncer);
            }
        }

        bouncer.PropertyChanged += See;
    }

    /// <summary>Opens the window of the bouncer that the open network is on, of the only one, or of the one that the user chooses.</summary>
    private void OpenBouncer(ChatNetwork? network = null)
    {
        var all = _app.Bouncers;
        if (network is null && _shown?.Network is { } here && (here.Config.Bouncer != BouncerKind.None || here.FoundBouncer != BouncerKind.None))
        {
            network = here.IsConnected ? here : all.FirstOrDefault(n => n.IsOnSameBouncer(here)) ?? here;
        }

        if (network is null)
        {
            var chosen = all.Count == 1 ? 0
                : PickWindow.For(this, "Bouncer", "_Bouncers", [.. all.Select(n => n.IsWholeBouncer ? n.Title : $"{ChatNetwork.NameOf(n.Config.Bouncer)}, with {n.Title}")]);
            if (chosen is not { } index)
            {
                return;
            }

            network = all[index];
        }

        if (!network.IsConnected)
        {
            if (ChoiceWindow.Agrees(this, $"{network.Title} is {network.StateText}. Do you want to connect?", "Bouncer", "_Connect", accepts: true))
            {
                OpenWhenConnected(network, isAskedFor: true);
                _ = network.ConnectAsync();
            }

            return;
        }

        if (network.Config.Bouncer == BouncerKind.None)
        {
            var name = ChatNetwork.NameOf(network.FoundBouncer);
            if (!ChoiceWindow.Agrees(this, $"{network.Title} is {name}, a bouncer, but isn't set up as one. Set it up as {name}? Your login stays the same.", "Bouncer", "_Set up", accepts: true))
            {
                return;
            }

            if (network.UseBouncer() is { } problem)
            {
                MessageBox.Show(this, problem + ".", "Bouncer", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        new BouncerWindow(this, _app, network, c => Go(c, focusesBox: true)).Show();
    }

    private void ChangeSettings(string? page = null, Window? owner = null)
    {
        var window = new SettingsWindow(owner ?? this, _app.Preferences, _actions, Main._outside!.Play, Announce, _app.DataFolder, _app.Extensions.Loaded, _app, _menus);
        window.Show(page);
        if (window.ShowDialog() == true)
        {
            var reset = window.SectionToReset is { } section ? SettingSections.Reset(_app, _app.Preferences, section) : [];
            _app.ApplyPreferences();
            AskWindowsForLinks(window.WantsLinks);
            if (window.SectionToReset is { } done)
            {
                // Back to the settings, which show what they are now.
                Announce($"{Wording.Count(reset.Length, "setting", "settings")} put back");
                ChangeSettings(window.Page, owner);
            }
        }
    }

    private void Toggle(string what, Action<Preferences> change)
    {
        change(_app.Preferences);
        _app.ApplyPreferences();
        var action = _actions.Find(a => a.Name == what);
        Announce($"{what} {(action?.IsOn?.Invoke() == true ? "on" : "off")}");
    }

    private void Scale(double scale)
    {
        _app.Preferences.TextScale = Math.Round(Math.Clamp(scale, 0.5, 4), 1);
        Theme.Use(_app.Preferences);
        _app.SaveSoon();
        Announce(_app.Preferences.TextScale.ToString("P0", System.Globalization.CultureInfo.CurrentCulture));
    }

    private void ShowRaw()
    {
        if (_raw is not null)
        {
            Dialog.BringUp(_raw);
            return;
        }

        _raw = new RawWindow(this, _app);
        _raw.Closed += (_, _) => _raw = null;
        _raw.Show();
    }

    private void ShowHelp()
    {
        if (HelpFile.Show() is { } why)
        {
            HelpWindow.Show(this, "AppleCat help", HelpFile.Guide(why, ChatApp.Version), OpenLink);
        }
    }

    private void ShowCommands() => HelpWindow.Show(this, "Commands", HelpPage.Commands(_app), OpenLink);

    private void ShowKeys() => HelpWindow.Show(
        this, "Keyboard shortcuts", HelpPage.Lists("Most of these can be changed on the Keyboard shortcuts page of Settings, which can also give one to anything else, or to a command.", KeysByMenu()), OpenLink);

    /// <summary>What every key does, by the menu that it is in.</summary>
    internal IEnumerable<(string Category, IEnumerable<(string Name, string About)> Entries)> KeysByMenu() =>
        KeyHelp.ByMenu(_actions, _menus, _keys, Shortcuts.CommandsFor(_app.Preferences, ClientKind.Gui).Select(k => (k.Key, k.Value)), _app.Preferences);

    /// <summary>The Buffer menu as it is for something that is open, for the tests.</summary>
    internal ItemCollection BufferMenuFor(Conversation where)
    {
        var open = _shown;
        _shown = where;
        var menu = new MenuItem();
        FillBufferMenu(menu.Items);
        _shown = open;
        return menu.Items;
    }

    /// <summary>What can only be done with keys and commands, for the tests.</summary>
    internal IEnumerable<string> InNoMenu => _actions.Where(a => !a.IsAdded && !_menus.Exists(m => m.Ids.Contains(a.Id))).Select(a => a.Id);
}

/// <summary>What every key does. The guides have the same list.</summary>
internal static class KeyHelp
{
    private static readonly string[] ZoomKeys = ["Ctrl+Numpad plus", "Ctrl+Numpad minus"];

    public static IEnumerable<(string Category, IEnumerable<(string Name, string About)> Entries)> ByMenu(
        IReadOnlyList<AppAction> actions, IReadOnlyList<(string Title, string[] Ids)> menus, KeyMap keys, IEnumerable<(string Keys, string Command)> commands, Preferences preferences)
    {
        string? KeysOf(AppAction action) => action.Gesture.Length > 0 ? action.Gesture : keys.KeysOf(action) is { } own ? KeyText.Shown(own) : null;
        IEnumerable<(string, string)> Entries(IEnumerable<AppAction> some) => some.Where(a => KeysOf(a) is not null).Select(a => (KeysOf(a)!, a.Name));
        yield return ("Message box",
        [
            (preferences.SendsOnEnter ? "Enter" : "Ctrl+Enter", "Sends the message"), (preferences.SendsOnEnter ? "Shift+Enter" : "Enter", "New line in the message"), ("Tab", "Finishes a nick, channel, command or :emoji: name"),
            ("Up and Down", "Messages you sent, from the first and last line"), ("Escape", "Cancels a reply"),
        ]);
        yield return ("Message list",
        [
            ("Enter", "Opens the link in a message, or its menu when it has none"), ("Up on the first message", "Loads older messages"),
            ("Shift+Up and Shift+Down", "Select several messages, which Ctrl+C copies"), ("Ctrl+A", "Selects all messages"), ("Letters", "Go on in the message box"), ("Escape", "Goes to the message box"),
        ]);
        List<(string, string)> numbers = [];
        if (KeyChord.Range(preferences.ConversationKeys) is { } toConversations)
        {
            numbers.Add((toConversations, "Buffers 1 to 10"));
        }

        if (KeyChord.Range(preferences.MoreConversationKeys) is { } toLater)
        {
            numbers.Add((toLater, "Buffers 11 to 20. For later ones, use Go to buffer or type /21 and so on"));
        }

        if (preferences.MessageKeys != preferences.ConversationKeys && KeyChord.Range(preferences.MessageKeys) is { } toMessages)
        {
            numbers.Add((toMessages, "The last ten messages, the newest first. " + MessageActions.About(preferences, isOther: false)));
        }

        if (preferences.OtherMessageKeys != preferences.ConversationKeys && preferences.OtherMessageKeys != preferences.MessageKeys && KeyChord.Range(preferences.OtherMessageKeys) is { } toMore)
        {
            numbers.Add((toMore, "The same messages. " + MessageActions.About(preferences, isOther: true)));
        }

        if (numbers.Count > 0)
        {
            yield return ("By number", numbers);
        }

        foreach (var (title, ids) in menus)
        {
            yield return (title.Replace("_", "", StringComparison.Ordinal) + " menu", Entries(ids.Select(id => actions.FirstOrDefault(a => a.Id == id)).OfType<AppAction>()));
        }

        yield return ("Number pad", ZoomKeys
            .Where(k => keys.PadZoom(k) is not null).Select(k => (k, keys.PadZoom(k)!.Name)));

        yield return ("Not in a menu", Entries(actions.Where(a => !a.IsAdded && !menus.Any(m => m.Ids.Contains(a.Id)))));
        yield return ("From scripts and plugins", Entries(actions.Where(a => a.IsAdded)));
        yield return ("Your own, for commands", commands.Select(c => (c.Keys, Commands.HasSecret(c.Command) ? "A command with a password in it" : c.Command)));
    }
}
