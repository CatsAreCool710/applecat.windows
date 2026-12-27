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

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AppleCat.Irc.Net;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Everything that can be done, with its keys, and the menus made from it.</summary>
internal sealed partial class MainWindow : IClientActions
{
    private static readonly string[] UsualReactions = ["👍", "❤️", "😂", "🎉", "😮", "😢", "👎"];

    private readonly List<AppAction> _actions = [];
    private readonly List<(string Title, string[] Ids)> _menus =
    [
        ("Apple_Cat", ["networks", "connect", "disconnect", "log-in", "bouncer-networks", "", "settings", "do-not-disturb", "", "portable-copy", "raw", "", "exit"]),
        ("Co_nversation", ["join", "chat", "channels", "new-window", "", "go-to", "next", "previous", "last-window", "last-query", "activity", "", "topic", "change-topic",
            "history", "search", "read-as-text", "clear", "", "notices", "sounds-here", "notifications-here", "pinned", "encryption", "conversation-settings", "", "close"]),
        ("_Message", ["reply", "react", "copy", "link", "delete", "send-file", "send-to-person", "files", "", "message-up", "message-down", "message-first", "message-last"]),
        ("_View", ["next-area", "previous-area", "messages", "", "nick-list", "topic-bar", "status-bar", "", "speech", "speech-here", "repeat", "status", "", "larger", "smaller", "default-size"]),
        ("_Scripts", ["scripts"]),
        ("_Help", ["commands", "shortcuts", "about"]),
    ];

    private KeyMap _keys = new([], []);

    /// <summary>The selected message, or the newest one that someone wrote.</summary>
    private ChatLine? Message => _messages.Selected ?? _shown?.Lines.LastOrDefault(l => l is { IsChat: true, IsOwn: false });

    /// <summary>Everything in the menus is a command too, by the names that changed keys are saved under.</summary>
    IReadOnlyList<ClientAction> IClientActions.Actions => [.. _actions.Select(a => new ClientAction(a.Id, a.Name, _keys.KeysOf(a)?.ToString() ?? "", () =>
    {
        if (!a.CanRun())
        {
            return false;
        }

        a.Run();
        return true;
    }))];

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
        else if (KeyChord.Parse(keys) is not { } chord)
        {
            return $"{keys} isn't a shortcut. Type it as in Ctrl+Shift+A or F9";
        }
        else if (!chord.IsUsable)
        {
            return $"{chord} is needed for something else";
        }
        else
        {
            // Whatever had them has none now.
            if (_keys.Find(chord) is { } other && other.Id != action)
            {
                changed[other.Id] = "";
            }

            changed[action] = chord.ToString();
        }

        _app.ApplyPreferences();
        return null;
    }

    private void MakeActions()
    {
        void Add(string id, string title, string keys, Action run, Func<bool>? canRun = null, Func<bool>? isOn = null) =>
            _actions.Add(new AppAction(id, title, keys, run) { CanRun = canRun ?? (() => true), IsOn = isOn });
        bool HasShown() => _shown is not null;
        bool IsChannel() => _shown?.Kind == ConversationKind.Channel;
        bool HasMessage() => Message is not null;

        Add("networks", "_Networks…", "Ctrl+N", ShowNetworks);
        Add("connect", "_Connect", "", () => _ = _shown!.Network.ConnectAsync(), () => _shown?.Network.State == ConnectionState.Disconnected);
        Add("disconnect", "_Disconnect", "", () => _ = _shown!.Network.DisconnectAsync(),
            () => _shown is not null && _shown.Network.State != ConnectionState.Disconnected);
        Add("log-in", "_Log in again", "", () => _ = _shown!.Network.LogInAsync(), () => _shown?.Network is { IsConnected: true, HasLogin: true });
        Add("bouncer-networks", "_Bouncer networks…", "", AddFromBouncer, () => _shown?.Network.BouncerNetworks.Count > 0);
        Add("settings", "_Settings…", "Ctrl+,", ChangeSettings);
        Add("do-not-disturb", "D_o not disturb", "Ctrl+Shift+D", () =>
        {
            _app.Quiet.Toggle();
            Announce(_app.Quiet.Text);
        }, isOn: () => _app.Quiet.IsOn);
        Add("raw", "_Raw lines", "", ShowRaw);
        Add("portable-copy", "Create porta_ble copy…", "", () => _ = MakePortableAsync());
        Add("exit", "E_xit", "", () => _ = ExitAsync());

        Add("join", "_Join channel…", "Ctrl+J", Join, HasShown);
        Add("chat", "_Private chat…", "Ctrl+P", OpenChat, HasShown);
        Add("channels", "Channel _list", "Ctrl+Shift+L", () => new ChannelListWindow(this, _app, _shown!.Network).Show(), HasShown);
        Add("go-to", "Go to conversat_ion…", "Ctrl+G", GoTo, HasShown);
        Add("next", "_Next conversation", "Ctrl+Tab", () => Go(_app.Neighbor(1)), HasShown);
        Add("previous", "Pre_vious conversation", "Ctrl+Shift+Tab", () => Go(_app.Neighbor(-1)), HasShown);
        Add("new-window", "New _window…", "", MakeWindow, () => _app.Networks.Count > 0);
        Add("last-window", "L_ast window", "", () => Go(_app.Previous), () => _app.Previous is not null);
        Add("last-query", "Last private c_hat", "Ctrl+Q", () =>
        {
            if (_app.NextQuery() is { } query)
            {
                if (query == _shown)
                {
                    Announce(query.Spoken);
                }

                Go(query);
            }
            else
            {
                Announce("No private chats");
            }
        });
        Add("activity", "Next _unread", "Ctrl+Shift+A", () =>
        {
            if (_app.NextWithActivity() is { } next)
            {
                Go(next);
            }
            else
            {
                Announce("Nothing unread");
            }
        }, HasShown);
        Add("topic", "Say _topic", "Ctrl+T", () => Announce(_topic.Text.Length > 0 ? _topic.Text : "No topic"), IsChannel);
        Add("change-topic", "Chan_ge topic…", "", ChangeTopic, IsChannel);
        Add("encryption", "Encr_yption…", "", () =>
        {
            var shown = _shown!;
            if (EncryptionWindow.For(this, shown) is { } command)
            {
                _ = Commands.DoAsync(_app, shown, command);
            }
        }, () => _shown is { IsTalk: true });
        Add("history", "_Older messages", "Ctrl+Shift+O", () => _ = LoadOlderAsync(isAsked: true), HasShown);
        Add("search", "_Search history…", "Ctrl+F", () => ShowSearch(_shown!, ""), HasShown);
        Add("read-as-text", "Read as te_xt", "Ctrl+Shift+T", ReadAsText, HasShown);
        Add("clear", "Clea_r", "", () => _ = Commands.TypedAsync(_app, _shown!, "/clear"), HasShown);
        Add("close", "_Close", "Ctrl+W", () => _ = _shown!.Network.CloseAsync(_shown), () => _shown is { Kind: not ConversationKind.Server });

        Add("reply", "_Reply", "Ctrl+R", () => Reply(_shown!, Message!), () => Message is { IsChat: true, MessageId: not null });
        Add("react", "R_eact…", "Ctrl+E", () => AskReaction(Message!), () => CanReact(Message));
        Add("copy", "_Copy", "Ctrl+Shift+C", () => Copy(Message!), HasMessage);
        Add("link", "Open _link", "Ctrl+L", OpenLinkOfMessage, HasMessage);
        Add("delete", "_Delete…", "", () => Delete(Message!), () => CanDelete(Message));
        Add("message-up", "_Previous message", "Alt+Up", () => Read(-1), HasShown);
        Add("message-down", "_Next message", "Alt+Down", () => Read(1), HasShown);
        Add("message-first", "_First message", "Alt+Home", () => Read(-1_000_000), HasShown);
        Add("message-last", "L_ast message", "Alt+End", () => Read(1_000_000), HasShown);

        Add("next-area", "_Next area", "F6", () => MoveArea(1));
        Add("previous-area", "_Previous area", "Shift+F6", () => MoveArea(-1));
        Add("send-to-person", "Send file t_o nick…", "", () => FilesWindow.Send(this, _app, _shown!.Network, _shown.Name),
            () => _shown is { Kind: ConversationKind.Chat, Network.IsConnected: true });
        Add("files", "File _transfers…", "Ctrl+Shift+F", () => new FilesWindow(this, _app).ShowDialog());
        Add("send-file", "Send f_ile…", "Ctrl+Shift+U", SendFile, () => _shown?.Network.CanUpload == true);
        Add("pinned", "Pinne_d", "", () =>
        {
            _shown!.IsPinned = !_shown.IsPinned;
            Announce(_shown.IsPinned ? "Pinned" : "Not pinned");
        }, () => _shown?.IsTalk == true, () => _shown?.IsPinned == true);
        Add("messages", "_Messages", "Ctrl+M", _messages.FocusRow);
        Add("nick-list", "Nick l_ist", "Ctrl+Shift+P", () => Toggle("Nick list", p => p.ShowsPeople = !p.ShowsPeople),
            isOn: () => _app.Preferences.ShowsPeople);
        Add("topic-bar", "Topic _bar", "", () => Toggle("Topic bar", p => p.ShowsTopic = !p.ShowsTopic), isOn: () => _app.Preferences.ShowsTopic);
        Add("status-bar", "Stat_us bar", "", () => Toggle("Status bar", p => p.ShowsStatusBar = !p.ShowsStatusBar), isOn: () => _app.Preferences.ShowsStatusBar);
        Add("speech", "_Speech", "Ctrl+Shift+S", () => Toggle("Speech", p => p.Speaks = !p.Speaks), isOn: () => _app.Preferences.Speaks);
        Add("speech-here", "Speech in t_his conversation", "Shift+F5", () =>
        {
            _shown!.Speech = _shown.Speech switch
            {
                SpeechChoice.Default => SpeechChoice.On,
                SpeechChoice.On => SpeechChoice.Off,
                _ => SpeechChoice.Default,
            };
            Announce(_shown.SpeechText);
        }, HasShown, () => _shown is { Speech: not SpeechChoice.Off });
        Add("sounds-here", "_Mute sounds here", "", () =>
        {
            _shown!.SoundsMutedUntil = _shown.SoundsMutedUntil is null ? DoNotDisturb.Always : null;
            Announce($"Sounds {(_shown.SoundsMutedUntil is null ? "on" : "off")} in {_shown.Title}");
        }, HasShown, () => _shown?.SoundsMutedUntil is not null);
        Add("notifications-here", "Mute noti_fications here", "", () =>
        {
            _shown!.NotificationsMutedUntil = _shown.NotificationsMutedUntil is null ? DoNotDisturb.Always : null;
            Announce($"Notifications {(_shown.NotificationsMutedUntil is null ? "on" : "off")} in {_shown.Title}");
        }, HasShown, () => _shown?.NotificationsMutedUntil is not null);
        Add("conversation-settings", "S_ettings of this conversation…", "Alt+Enter", () => new ConversationWindow(this, _shown!).ShowDialog(), HasShown);
        Add("repeat", "Repeat what was sp_oken last", "F12", _app.Announcer.Repeat);
        Add("status", "Say s_tatus", "Ctrl+I", () => Announce(_shown is null ? "Not connected" : $"{_shown.Spoken}. {State(_shown.Network)}"));
        Add("larger", "_Larger text", "Ctrl++", () => Scale(_app.Preferences.TextScale + 0.1));
        Add("smaller", "Sm_aller text", "Ctrl+-", () => Scale(_app.Preferences.TextScale - 0.1));
        Add("default-size", "_Default text size", "", () => Scale(1));

        Add("scripts", "_Scripts and plugins…", "", () => new ScriptsWindow(this, _app).ShowDialog());

        Add("commands", "_Commands", "F1", ShowCommands);
        Add("shortcuts", "_Keyboard shortcuts", "Shift+F1", ShowKeys);
        Add("about", "_About AppleCat", "", () => MessageBox.Show(
            this, $"AppleCat {ChatApp.Version}\n\n{(Portable.IsPortable ? "This is a portable copy. " : "")}Settings and history are in {_folder}.", "About AppleCat", MessageBoxButton.OK, MessageBoxImage.Information));
    }

    private async Task MakePortableAsync()
    {
        var picker = new Microsoft.Win32.OpenFolderDialog { Title = "Folder for the portable copy" };
        if (picker.ShowDialog(this) != true)
        {
            return;
        }

        if (Portable.WhyNot(Portable.ProgramFolder, _folder, picker.FolderName) is { } problem)
        {
            MessageBox.Show(this, problem + ".", "Create portable copy", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var takesData = MessageBox.Show(
            this,
            "Copy your settings, history and saved passwords too?\n\nSaved passwords only work for your Windows user on this computer. Anywhere else, AppleCat asks you to type them again. A portable copy that is already there keeps its own.",
            "Create portable copy", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (takesData == MessageBoxResult.Cancel)
        {
            return;
        }

        Announce("Copying");
        try
        {
            _app.SaveNow();
            await Portable.MakeAsync(Portable.ProgramFolder, picker.FolderName, takesData == MessageBoxResult.Yes ? _folder : null, _app.History);
            Announce("Portable copy created in " + picker.FolderName + (Portable.HasRuntime ? "" : ". It needs .NET 11 on the computer it runs on"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write(e);
            MessageBox.Show(this, "The copy couldn't be finished: " + e.Message, "Create portable copy", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>Puts what scripts and plugins can do in the menus, with its keys.</summary>
    private void UseExtensions()
    {
        _actions.RemoveAll(a => a.IsAdded);
        foreach (var action in _app.Extensions.Actions.Where(a => !_actions.Exists(o => o.Id.Equals(a.Name, StringComparison.OrdinalIgnoreCase))).ToList())
        {
            _actions.Add(new AppAction(action.Name, action.About.Replace("_", "__", StringComparison.Ordinal), action.Keys, () => action.Run()) { IsAdded = true });
        }

        _keys = new KeyMap(_actions, _app.Preferences.Keys);
        BuildMenus();
    }

    // ---- Menus.

    private void BuildMenus()
    {
        _menu.Items.Clear();
        foreach (var (title, own) in _menus)
        {
            var added = title == "_Scripts" ? _actions.Where(a => a.IsAdded).Select(a => a.Id).ToList() : [];
            string[] ids = added.Count > 0 ? [.. own, "", .. added] : own;
            var menu = new MenuItem { Header = title };
            var refresh = new List<Action>();
            foreach (var id in ids)
            {
                if (id.Length == 0)
                {
                    menu.Items.Add(new Separator());
                    continue;
                }

                if (id == "notices")
                {
                    var notices = new MenuItem { Header = "Noti_fy about" };
                    notices.Items.Add(new MenuItem());
                    notices.SubmenuOpened += (_, _) => FillNotices(notices, _shown!);
                    refresh.Add(() => notices.IsEnabled = _shown is not null);
                    var speech = new MenuItem { Header = "Spea_k this conversation" };
                    speech.Items.Add(new MenuItem());
                    speech.SubmenuOpened += (_, _) => FillSpeech(speech, _shown!);
                    refresh.Add(() => speech.IsEnabled = _shown is not null);
                    menu.Items.Add(speech);
                    menu.Items.Add(notices);
                    continue;
                }

                var action = _actions.Find(a => a.Id == id)!;
                var item = new MenuItem { Header = action.Title, InputGestureText = _keys.KeysOf(action)?.ToString() ?? "", IsCheckable = action.IsOn is not null };
                item.Click += (_, _) => action.Run();
                refresh.Add(() =>
                {
                    item.IsEnabled = action.CanRun();
                    item.IsChecked = action.IsOn?.Invoke() ?? false;
                });
                menu.Items.Add(item);
            }

            menu.SubmenuOpened += (_, e) =>
            {
                if (e.OriginalSource == menu)
                {
                    refresh.ForEach(r => r());
                }
            };
            _menu.Items.Add(menu);
        }

        _messages.ContextMenu ??= MakeContextMenu(_messages, m => FillMessageMenu(m, _messages.Selected));
        _people.ContextMenu ??= MakeContextMenu(_people, m => FillPersonMenu(m.Items, _shown, (_people.SelectedItem as Person)?.Nick));
        _tree.ContextMenu ??= MakeContextMenu(_tree, m => FillConversationMenu(m, _tree.Selected));
    }

    private static ContextMenu MakeContextMenu(FrameworkElement on, Action<ContextMenu> fill)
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
        FillMessageMenu(menu, _messages.Selected);
        if (menu.Items.Count > 0)
        {
            Theme.Size(menu);
            menu.PlacementTarget = list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) as UIElement ?? list;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    /// <summary>Something in a menu. With <paramref name="isOn"/> it can be on or off, and screen readers say so.</summary>
    private static MenuItem Item(string title, Action run, bool? isOn = null)
    {
        var item = new MenuItem { Header = title, IsCheckable = isOn is not null, IsChecked = isOn == true };
        item.Click += (_, _) => run();
        return item;
    }

    /// <summary>Names can have an underscore, which menus take for an access key.</summary>
    private static string Plain(string text) => text.Replace("_", "__", StringComparison.Ordinal);

    private void FillMessageMenu(ContextMenu menu, ChatLine? line)
    {
        if (line is null || _shown is not { } shown)
        {
            return;
        }

        if (line is { IsChat: true, IsDeleted: false })
        {
            if (line.MessageId is not null)
            {
                menu.Items.Add(Item("_Reply", () => Reply(shown, line)));
            }

            if (CanReact(line))
            {
                var react = new MenuItem { Header = "R_eact" };
                foreach (var reaction in UsualReactions)
                {
                    react.Items.Add(Item(reaction, () => _ = shown.Network.ReactAsync(shown, line, reaction)));
                }

                react.Items.Add(Item("_Other…", () => AskReaction(line)));
                menu.Items.Add(react);
            }
        }

        foreach (var link in Links.Find(line.PlainText, ChatApp.HomeOf(shown, line).Network.Rules).Select(l => l.Target).Distinct().Take(20))
        {
            menu.Items.Add(Item("Open " + Plain(Wording.Shorten(link, 80)), () => OpenTarget(link, line)));
        }

        menu.Items.Add(Item("_Copy", () => Copy(line)));
        if (line.IsChat && !line.IsOwn && line.Sender.Length > 0)
        {
            // Whoever is behind a bridge isn't on this network, so there is nothing to do to them.
            var who = line.RelayedBy.Length > 0 ? line.RelayedBy : line.Sender;
            var sender = new MenuItem { Header = Plain(who) };
            FillPersonMenu(sender.Items, ChatApp.HomeOf(shown, line), who);
            menu.Items.Add(sender);
        }

        if (CanDelete(line))
        {
            menu.Items.Add(Item("_Delete…", () => Delete(line)));
        }
    }

    private void FillPersonMenu(ItemCollection items, Conversation? where, string? nick)
    {
        if (where is null || nick is null)
        {
            return;
        }

        var network = where.Network;
        items.Add(Item("_Private chat", () => Go(network.OpenChat(nick), focusesBox: true)));
        items.Add(Item("_Who is this", () => _ = network.WhoisAsync(nick)));
        items.Add(Item("_Mention", () =>
        {
            _box.Insert(nick);
            _box.Focus();
        }));
        items.Add(Item("_Copy nick", () => Clipboards.Copy(_app, nick, "Copied")));
        items.Add(Item("_Send file…", () => FilesWindow.Send(this, _app, network, nick)));
        var isFriend = network.Config.Friends.Contains(nick, network.Names);
        items.Add(Item("_Friend", () =>
        {
            network.SetFriend(nick, !isFriend);
            Announce(isFriend ? $"{nick} is no longer a friend" : $"{nick} is a friend");
        }, isFriend));
        var isIgnored = network.HasIgnored(nick);
        items.Add(Item("_Ignore", () =>
        {
            network.SetIgnored(nick, !isIgnored);
            Announce(isIgnored ? $"No longer ignoring {nick}" : $"Ignoring {nick}");
        }, isIgnored));
        var isAllowed = _app.Quiet.Lets(nick);
        items.Add(Item("_Let through Do not disturb", () =>
        {
            _app.Quiet.Let(nick, !isAllowed);
            Announce($"{nick} {(isAllowed ? "no longer gets" : "gets")} through Do not disturb");
        }, isAllowed));
        var isBridge = network.IsBridge(nick);
        items.Add(Item("B_ridge to another chat", () =>
        {
            network.SetBridge(nick, !isBridge);
            Announce(isBridge ? $"{nick} is no longer a bridge" : $"{nick} is a bridge");
        }, isBridge));

        void Run(string command) => _ = Commands.TypedAsync(_app, where, $"/{command}");
        var ask = new MenuItem { Header = "_Ask their program" };
        ask.Items.Add(Item("_Ping", () => Run($"ping {nick}")));
        ask.Items.Add(Item("_Version", () => Run($"version {nick}")));
        ask.Items.Add(Item("_Time", () => Run($"time {nick}")));
        items.Add(ask);
        if (where.Kind != ConversationKind.Channel || !IsOperator(where))
        {
            return;
        }

        var status = where.FindPerson(nick)?.Status ?? "";
        var power = new MenuItem { Header = "_Operator" };
        power.Items.Add(status.Contains('@', StringComparison.Ordinal)
            ? Item("Take _operator away", () => Run($"deop {nick}")) : Item("Make _operator", () => Run($"op {nick}")));
        power.Items.Add(status.Contains('+', StringComparison.Ordinal)
            ? Item("Take _voice away", () => Run($"devoice {nick}")) : Item("Give _voice", () => Run($"voice {nick}")));
        power.Items.Add(Item("_Kick…", () => AskReason("Kick", nick, reason => Run($"kick {nick} {reason}"))));
        power.Items.Add(Item("Kick and _ban…", () => AskReason("Kick and ban", nick, reason => Run($"kickban {nick} {reason}"))));
        items.Add(power);
    }

    private void FillConversationMenu(ContextMenu menu, Conversation? conversation)
    {
        if (conversation is null)
        {
            return;
        }

        var network = conversation.Network;
        menu.Items.Add(Item("_Open", () => Go(conversation, focusesBox: true)));
        if (conversation.Kind == ConversationKind.Server)
        {
            menu.Items.Add(network.State == ConnectionState.Disconnected
                ? Item("_Connect", () => _ = network.ConnectAsync()) : Item("_Disconnect", () => _ = network.DisconnectAsync()));
            menu.Items.Add(Item("_Edit…", () => NetworkEditor.Edit(this, _app, network)));
            menu.Items.Add(Item("Channel _list", () => new ChannelListWindow(this, _app, network).Show()));
        }
        else
        {
            if (conversation is { Kind: ConversationKind.Channel, IsIn: false } && network.IsConnected)
            {
                menu.Items.Add(Item("_Join", () => _ = _app.JoinAsync(network, conversation.Name)));
            }

            if (conversation.Kind == ConversationKind.Chat)
            {
                menu.Items.Add(Item("_Who is this", () => _ = network.WhoisAsync(conversation.Name)));
            }
        }

        var speech = new MenuItem { Header = "Spea_k" };
        FillSpeech(speech, conversation);
        menu.Items.Add(speech);
        var notices = new MenuItem { Header = "Noti_fy about" };
        FillNotices(notices, conversation);
        menu.Items.Add(notices);
        var areSoundsOff = conversation.SoundsMutedUntil is not null;
        menu.Items.Add(Item("Mute so_unds", () => conversation.SoundsMutedUntil = areSoundsOff ? null : DoNotDisturb.Always, areSoundsOff));
        var areNoticesOff = conversation.NotificationsMutedUntil is not null;
        menu.Items.Add(Item("Mute notifica_tions", () => conversation.NotificationsMutedUntil = areNoticesOff ? null : DoNotDisturb.Always, areNoticesOff));
        menu.Items.Add(Item("Le_vels…", () => ChangeLevels(conversation)));
        menu.Items.Add(Item("Se_ttings…", () => new ConversationWindow(this, conversation).ShowDialog()));
        if (conversation.Kind != ConversationKind.Server)
        {
            menu.Items.Add(Item(conversation is { Kind: ConversationKind.Channel, IsIn: true } ? "_Leave and close" : "_Close",
                () => _ = network.CloseAsync(conversation)));
        }
    }

    /// <summary>Asks for a window's name and levels, and opens it.</summary>
    private void MakeWindow()
    {
        if (LevelsWindow.ForNew(this) is not { } made)
        {
            return;
        }

        if (_app.AddWindow(made.Name, made.Levels) is { } window)
        {
            Go(window, focusesBox: true);
        }
        else
        {
            Announce($"There is a window called {made.Name} already");
        }
    }

    private void ChangeLevels(Conversation conversation)
    {
        if (LevelsWindow.For(this, $"Levels of {conversation.Title}", conversation.Levels) is { } levels)
        {
            conversation.Levels = levels;
            Announce(LevelText.Write(levels));
        }
    }

    private static void FillSpeech(MenuItem menu, Conversation conversation)
    {
        menu.Items.Clear();
        foreach (var (title, choice) in new[]
        {
            ("_While it is open", SpeechChoice.Default), ("_Always, also in the background", SpeechChoice.On), ("_Never, except mentions", SpeechChoice.Off),
        })
        {
            menu.Items.Add(Item(title, () => conversation.Speech = choice, conversation.Speech == choice));
        }
    }

    private static void FillNotices(MenuItem menu, Conversation conversation)
    {
        menu.Items.Clear();
        foreach (var (title, level) in new[]
        {
            ("As in the _settings", NoticeLevel.Default), ("_Everything", NoticeLevel.Everything),
            ("_Mentions only", NoticeLevel.Mentions), ("_Nothing", NoticeLevel.Nothing),
        })
        {
            menu.Items.Add(Item(title, () => conversation.Notices = level, conversation.Notices == level));
        }
    }

    private void SendFile()
    {
        var where = _shown!;
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = $"Send a file to {where.Title}", Multiselect = true };
        if (dialog.ShowDialog(this) == true)
        {
            foreach (var file in dialog.FileNames)
            {
                _ = _app.Uploads.SendFileAsync(where, file);
            }
        }
    }

    // ---- Messages.

    private static bool IsOperator(Conversation where) =>
        where.FindPerson(where.Network.Nick)?.Status.AsSpan().ContainsAny("~&@%") == true;

    private static bool CanReact(ChatLine? line, ChatNetwork? network) =>
        line is { IsChat: true, IsDeleted: false, MessageId: not null } && network?.CanReact == true;

    private bool CanReact(ChatLine? line) => line is not null && _shown is not null && CanReact(line, ChatApp.HomeOf(_shown, line).Network);

    private bool CanDelete(ChatLine? line) =>
        line is { IsChat: true, IsDeleted: false, MessageId: not null } && _shown is not null
        && ChatApp.HomeOf(_shown, line) is var home && home.Network.CanDelete && (line.IsOwn || IsOperator(home));

    private void Read(int by)
    {
        // With focus in the list, the screen reader reads the line that it goes to by itself.
        var line = _messages.Step(by);
        if (!_messages.IsKeyboardFocusWithin)
        {
            Announce(line?.Listed ?? "No messages");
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
            Announce("This can't be answered");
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
        if (_shown is { } shown && AskWindow.For(this, "React", "_Emoji", "")?.Trim() is { Length: > 0 } reaction)
        {
            _ = shown.Network.ReactAsync(shown, line, reaction);
        }
    }

    private void Copy(ChatLine line) => Clipboards.Copy(_app, line.IsChat ? $"{line.Sender}: {line.PlainText}" : line.PlainText, "Copied");

    private void Delete(ChatLine line)
    {
        if (_shown is { } shown && MessageBox.Show(
            this, $"Ask the server to delete this message for everyone?\n\n{Wording.Shorten(line.PlainText, 200)}", "Delete message",
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
        {
            _ = shown.Network.DeleteAsync(shown, line);
        }
    }

    private async Task LoadOlderAsync(bool isAsked)
    {
        if (_isLoadingOlder || _shown is not { } shown)
        {
            return;
        }

        _isLoadingOlder = true;
        try
        {
            var at = _messages.Selected;
            var stays = shown.StayingAt(at ?? shown.Lines.FirstOrDefault());
            var before = shown.Lines.Count;
            await Commands.LoadOlderAsync(_app, shown, says: isAsked);
            if (shown == _shown)
            {
                // Whoever moved on in the meantime stays where they are now.
                _messages.StayAt(_messages.Selected is { } now && now != at ? now : stays, shown.Lines.Count - before);
            }
        }
        finally
        {
            _isLoadingOlder = false;
        }
    }

    private void ReadAsText()
    {
        var shown = _shown!;
        ShowText(shown.Title,
            string.Join(Environment.NewLine, shown.Lines.Select(l =>
                _app.Wording.Line(l, TimePlace.Before))), startsAtEnd: true);
    }

    // ---- Links.

    private void OpenLinkOfMessage()
    {
        var message = Message!;
        var links = Links.Find(message.PlainText, ChatApp.HomeOf(_shown!, message).Network.Rules).Select(l => l.Target).Distinct().ToList();
        switch (links.Count)
        {
            case 0:
                Announce("No link in this message");
                break;
            case 1:
                OpenTarget(links[0], message);
                break;
            default:
                if (PickWindow.For(this, "Links", "_Links", links) is { } picked)
                {
                    OpenTarget(links[picked], message);
                }

                break;
        }
    }

    /// <summary>Opens a link. A channel is one of the network that the line with the link is from.</summary>
    private void OpenTarget(string target, ChatLine? line)
    {
        if (_shown is { } shown && (line is null ? shown : ChatApp.HomeOf(shown, line)).Network is var network && network.Rules.IsChannel(target))
        {
            _ = _app.JoinAsync(network, target);
        }
        else if (IrcLink.Parse(target) is not null)
        {
            OpenLink(target);
        }
        else
        {
            Outside.Browse(_app, target);
        }
    }

    /// <summary>Opens an irc: link, which can come from anywhere, so nothing is joined unasked.</summary>
    private void OpenLink(string text)
    {
        if (IrcLink.Parse(text) is not { } link)
        {
            return;
        }

        if (_app.Networks.FirstOrDefault(n => n.Config.Host.Equals(link.Host, StringComparison.OrdinalIgnoreCase)) is not { } network)
        {
            var config = new NetworkConfig
            {
                Host = link.Host,
                Port = link.Port,
                UseTls = link.UseTls,
            };
            if (link.Channel is not null)
            {
                config.Channels.Add(new ChannelConfig { Name = link.Channel, HasKey = link.Key is not null });
            }

            if (NetworkEditor.Add(this, _app, config, link.Channel is null ? null : link.Key) is { } added)
            {
                _ = added.ConnectAsync();
                Go(added.Server, focusesBox: true);
            }

            return;
        }

        if (link.Channel is { } wanted && network.Find(wanted) is { IsIn: true } known)
        {
            Go(known);
            return;
        }

        if (network.IsConnected && link.Channel is null)
        {
            Go(network.Server);
            return;
        }

        var question = (network.IsConnected, link.Channel) switch
        {
            (true, _) => $"Join {link.Channel} on {network.Title}?",
            (false, null) => $"Connect to {network.Title}?",
            _ => $"Connect to {network.Title} and join {link.Channel}?",
        };
        if (MessageBox.Show(this, question, "AppleCat", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes
            || !NetworksWindow.HasNick(this, _app, network))
        {
            return;
        }

        if (network.IsConnected)
        {
            _ = _app.JoinAsync(network, link.Channel!, link.Key);
            return;
        }

        _ = link.Channel is { } channel ? _app.ConnectToJoinAsync(network, channel, link.Key) : network.ConnectAsync();
        Go(network.Server, focusesBox: true);
    }

    // ---- Conversations and the rest.

    private void Join()
    {
        // Kept, because another conversation can come up while the question is open.
        var network = _shown!.Network;
        if (AskWindow.For(this, $"Join channel on {network.Title}", "_Channel", "#", "_Key, if it has one") is not ({ } name, { } key))
        {
            return;
        }

        if (ChatNetwork.CleanChannel(name) is { } channel)
        {
            _ = _app.JoinAsync(network, channel, key.Length > 0 ? key : null);
        }
        else
        {
            Announce("That can't be a channel's name");
        }
    }

    private void OpenChat()
    {
        var network = _shown!.Network;
        if (AskWindow.For(this, $"Private chat on {network.Title}", "_Nick")?.Trim() is { Length: > 0 } nick)
        {
            if (nick.Any(char.IsWhiteSpace) || network.Rules.IsChannel(nick))
            {
                Announce("That can't be a nick");
            }
            else
            {
                Go(network.OpenChat(nick), focusesBox: true);
            }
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

    private void ChangeTopic()
    {
        var shown = _shown!;
        if (AskWindow.For(this, $"Topic of {shown.Name}", "_Topic", shown.Topic) is { } topic && topic != shown.Topic)
        {
            _ = shown.Network.SetTopicAsync(shown.Name, topic.Trim());
        }
    }

    private void AskReason(string what, string nick, Action<string> run)
    {
        if (AskWindow.For(this, $"{what} {nick}", "_Reason, if you want to give one") is { } reason)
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
        }
    }

    private void AddFromBouncer()
    {
        var bouncer = _shown!.Network;
        var networks = bouncer.BouncerNetworks.Values.OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (PickWindow.For(this, "Bouncer networks", "_Networks",
            networks.ConvertAll(n => n.State.Length > 0 ? $"{n.Name}, {n.State}" : n.Name)) is not { } picked)
        {
            return;
        }

        var name = networks[picked].Name;
        if (_app.Networks.FirstOrDefault(n => n.Config.Bouncer == bouncer.Config.Bouncer && n.Config.Host == bouncer.Config.Host
            && n.Config.BouncerNetwork.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            Go(known.Server);
            return;
        }

        var added = _app.AddBouncerNetwork(bouncer, networks[picked]);
        Go(added.Server);
        _ = added.ConnectAsync();
    }

    private void ChangeSettings()
    {
        if (new SettingsWindow(this, _app.Preferences, _actions, _outside.Play).ShowDialog() == true)
        {
            _app.ApplyPreferences();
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
            _raw.Activate();
            return;
        }

        _raw = new RawWindow(this, _app);
        _raw.Closed += (_, _) => _raw = null;
        _raw.Show();
    }

    private void ShowCommands() => ShowText("Commands", string.Join(Environment.NewLine, Commands.All
        .OrderBy(c => c.Name, StringComparer.Ordinal)
        .Select(c => $"/{c.Name}{(c.Usage.Length > 0 ? " " + c.Usage : "")}: {c.About}{(c.Aliases.Length > 0 ? $". Also /{string.Join(", /", c.Aliases)}" : "")}")));

    private void ShowKeys()
    {
        string[] others =
        [
            "Enter: Send the message, or open what is selected",
            "Shift+Enter: New line in a message",
            "Tab: Finish a nick, channel or command in a message",
            "Up and Down: Messages you sent, from the first and last line of the message box",
            "Alt+1 to Alt+0: Windows 1 to 10",
            "Alt+Q to Alt+P: Windows 11 to 20",
            "Alt+A to Alt+;: Windows 21 to 30",
            "Ctrl+1 to Ctrl+0: Say one of the last ten messages, starting with the newest",
            "Escape: Cancel a reply, or go to the message box",
            "Up on the first message: Older messages",
        ];
        ShowText("Keyboard shortcuts", string.Join(Environment.NewLine, _actions
            .Where(a => _keys.KeysOf(a) is not null).Select(a => $"{_keys.KeysOf(a)}: {a.Name}").Concat(others)));
    }
}
