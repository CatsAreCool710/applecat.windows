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
using System.Windows.Input;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// Conversations beside each other in the main window. Which they are is in the core, and this shows
/// it. Everything in the window is about the pane that the user is in, whose parts have the short names
/// here. What happens in another one is done in its name with <see cref="In"/>.
/// </summary>
internal sealed partial class ChatWindow
{
    /// <summary>The menu for what is beside each other.</summary>
    private const string SplitMenu = "S_plits";

    private readonly SplitArea _area;
    private List<ChatPane> _panes;

    /// <summary>The one that the user is in.</summary>
    private ChatPane _active;
    private ChatPane? _in;

    /// <summary>What was unread in the one that the user goes to, taken before it counts as read.</summary>
    private string _unread = "";
    private bool _isClicking;

    private ChatPane _pane => _in ?? _active;

    private TextBox _topic => _pane.Topic;

    private MessageList _messages => _pane.Messages;

    private ScrollMarkBar _marks => _pane.Marks;

    private WriteBox _box => _pane.Box;

    private FieldButton _toUnread => _pane.ToUnread;

    private FieldButton _toLatest => _pane.ToLatest;

    private TextBlock _typing => _pane.Typing;

    private DockPanel _replyBar => _pane.ReplyBar;

    private TextBlock _replyText => _pane.ReplyText;

    private TextBlock _look => _pane.Look;

    private Border _lookBar => _pane.LookBar;

    private StackPanel _formatBar => _pane.FormatBar;

    private Conversation? _shown
    {
        get => _pane.Shown;
        set => _pane.Shown = value;
    }

    private ChatNetwork? _shownNetwork
    {
        get => _pane.ShownNetwork;
        set => _pane.ShownNetwork = value;
    }

    /// <summary>For the tests.</summary>
    internal (IReadOnlyList<ChatPane> Panes, ChatPane Active, SplitArea Area) Split => (_panes, _active, _area);

    /// <summary>Does something for a pane as if the user were in it, wherever they are.</summary>
    private void In(ChatPane pane, Action action)
    {
        var before = _in;
        _in = pane;
        try
        {
            action();
        }
        finally
        {
            _in = before;
        }
    }

    private void InEach(Action action) => _panes.ForEach(p => In(p, action));

    private ChatPane? PaneOf(Conversation? conversation) => conversation is null ? null : _panes.Find(p => p.Shown?.Buffer == conversation.Buffer);

    /// <summary>One more, ready for a conversation.</summary>
    private ChatPane AddPane(Split split)
    {
        var pane = new ChatPane(_app) { Split = split };
        In(pane, () =>
        {
            MakeWritingBars();
            BuildPane();
            _messages.ContextMenu = MakeContextMenu(_messages, m => FillMessageMenu(m.Items, _messages.Selected));
            UsePanePreferences();
        });
        return pane;
    }

    /// <summary>The user goes to a pane by going into it. A click in one comes before what it does there.</summary>
    private void WatchPane()
    {
        var pane = _pane;
        pane.GotKeyboardFocus += (_, e) =>
        {
            if (e.OldFocus is null && pane != _active && _panes.Contains(pane))
            {
                // Windows gives focus back to where it was when the window was left. The user has gone on since.
                FocusBox();
                return;
            }

            Enter(pane);
        };
        pane.PreviewMouseDown += (_, e) =>
        {
            if (pane.Closer.IsMouseOver || pane == _active)
            {
                return;
            }

            _isClicking = true;
            Enter(pane);
            _isClicking = false;

            // The click can be on something that takes no focus, and then the user would still type in the other one.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (FocusedPane is { } focused && focused != _active)
                {
                    FocusBox();
                }
            });
        };
        pane.PreviewDrop += (_, _) => Enter(pane);
        pane.Closer.Click += (_, _) =>
        {
            if (pane.Shown is { } shown)
            {
                _app.Splits.Close(shown);
            }
        };
    }

    private ChatPane? FocusedPane => FocusManager.GetFocusedElement(this) is System.Windows.Media.Visual on ? _panes.Find(p => p.IsAncestorOf(on)) : null;

    private static string UnreadOf(Conversation conversation) => Wording.New(conversation.Mentions, conversation.Unread);

    /// <summary>Goes to the message box of the open conversation. In a window that isn't in front, that is where the user will be.</summary>
    private void FocusBox()
    {
        if (IsActive)
        {
            _box.Focus();
        }
        else
        {
            FocusManager.SetFocusedElement(this, _box);
        }
    }

    private void Enter(ChatPane pane)
    {
        if (pane != _active && _in is null && pane.Shown is { } shown && _panes.Contains(pane))
        {
            _unread = UnreadOf(shown);
            _app.Current = shown;
            if (_active != pane)
            {
                // It was the open one already, while the user was in another window.
                ShowSplits();
            }
        }
    }

    /// <summary>Shows the splits as the core has them now. Those that stay are left alone, with everything in them.</summary>
    internal void ShowSplits()
    {
        if (_main is not null || _isExiting)
        {
            return;
        }

        var splits = _app.Splits;
        foreach (var window in _own.Where(w => splits.Of(w._shown) is not null && !_app.HasOwnWindow(w._shown!)).ToList())
        {
            // A conversation is in one place only. This one lets go before it is shown here.
            window.Close();
        }

        var (before, shown) = (_active, _active.Shown);
        var focused = FocusedPane;
        var old = _panes;
        if (_panes.TrueForAll(p => p.Split is null))
        {
            _active.Split = splits.Here;
        }

        _panes = [.. splits.All.Select(s => old.Find(p => p.Split == s) ?? AddPane(s))];
        _active = _panes[splits.At];

        // Whoever loses a conversation gives up what was being written before another one shows it.
        var changed = _panes.Where(p => p.Shown?.Buffer != p.Split!.Shown).ToList();
        var gone = old.Except(_panes).ToList();
        foreach (var pane in changed.Concat(gone))
        {
            pane.Box.KeepDraft();
        }

        NamePanes();
        if (focused is not null && gone.Contains(focused) && !changed.Contains(_active) && _active.IsVisible)
        {
            // Before it goes, or focus would be on the window for a moment.
            FocusBox();
        }

        _area.Show(_panes, _active);
        foreach (var pane in changed.Where(p => p != _active))
        {
            In(pane, () => ShowConversation(pane.Split!.Shown?.Talk, isQuiet: true));
        }

        // A screen reader reads the name of a pane that the user comes into, which says it all.
        var isMoving = focused is not null && focused != _active;
        var isEntered = _active != before && _active.IsKeyboardFocusWithin;
        var isNamed = splits.IsSplit && (isMoving || isEntered);
        var isQuiet = _app.Current?.Buffer != splits.Here.Shown || isNamed;
        if (changed.Contains(_active))
        {
            ShowConversation(splits.Here.Shown?.Talk, isQuiet);
        }
        else if (_active.Shown != splits.Here.Shown?.Talk)
        {
            // Another channel in the same buffer, which the core tells of.
            ShowConversation(splits.Here.Shown?.Talk, isQuiet: _active == before || isQuiet);
        }
        else if (_active != before)
        {
            ShowOpen(isQuiet || _active.Shown == shown);
        }

        NamePanes();
        if (isMoving && !_isClicking)
        {
            FocusBox();
        }

        if (isNamed && _unread.Length > 0 && IsActive)
        {
            Announce(_unread);
        }

        _unread = "";

        foreach (var pane in gone)
        {
            In(pane, () => ShowConversation(null, isQuiet: true));
        }
    }

    /// <summary>What to say of one that is opened. In a buffer with several, that is also which of them the user types to.</summary>
    internal static string SpokenOf(Conversation conversation) => conversation.IsPart ? $"{conversation.Buffer.Spoken}. To {conversation.TalkName}" : conversation.Spoken;

    /// <summary>Everything around the panes is about the open conversation.</summary>
    private void ShowOpen(bool isQuiet)
    {
        if (_tree is not null)
        {
            _tree.Shown = _shown?.Buffer;
            _tabs!.Shown = _shown?.Buffer;
        }

        _people.ItemsSource = _shown?.People;
        Count(_shown);
        ShowSides();
        ShowState();
        Measure();
        if (_shown is { } open && !isQuiet && IsLoaded && IsActive)
        {
            _app.Announcer.Arrived(_arriving ?? SpokenOf(open));
        }

        _arriving = null;
    }

    /// <summary>With others beside it, a pane and its parts are called by the conversation, and by the network too where two have the same.</summary>
    private void NamePanes()
    {
        foreach (var pane in _panes)
        {
            var its = pane.Split?.Shown ?? pane.Shown?.Buffer;
            var whole = its is null ? "" : its.IsTalk ? $"{its.Title}, {its.Network.Title}" : its.Title;
            pane.Call(_panes.Count < 2 || its is null ? "" : _panes.Exists(p => p != pane && p.Split?.Shown is { } other && other.Title == its.Title) ? whole : its.Title, whole, pane == _active);
        }
    }

    private void GoToSplit(int step)
    {
        if (_app.Splits.Neighbor(step) is { } next)
        {
            Go(next);
            Main._box.Focus();
        }
    }

    private void OpenSplit(Conversation conversation, bool isBelow)
    {
        var wasOpen = _app.IsAt(conversation);
        if (_app.Splits.Open(conversation, isBelow) is { } problem)
        {
            Announce(problem);
        }
        else if (wasOpen)
        {
            Announce(_app.Splits.DescribeAll());
        }
    }

    private static readonly (string Id, string Title, bool Height, int By)[] Sizes =
    [
        ("split_wider", "W_ider", false, 5), ("split_narrower", "Na_rrower", false, -5),
        ("split_higher", "Hi_gher", true, 5), ("split_lower", "L_ower", true, -5),
        ("split_equal", "S_ame size", false, 0),
    ];

    private bool CanSize(Conversation? conversation, bool height, int by)
    {
        var splits = _app.Splits;
        if (_main is not null || !splits.IsSplit || splits.Of(conversation) is not { } split)
        {
            return false;
        }

        // The last of three in a grid has the whole row to itself.
        return by == 0 || (_area.IsGrid ? height || splits.PercentOf(split) < 100 : height == _area.Now.IsBelow);
    }

    private void SizeSplit(Conversation conversation, bool height, int by)
    {
        var splits = _app.Splits;
        if (!CanSize(conversation, height, by) || splits.Of(conversation) is not { } split)
        {
            Announce("That split is no longer there");
            return;
        }

        if (by == 0)
        {
            splits.Resize([.. splits.All.Select(_ => 1d)]);
            if (splits.IsGrid)
            {
                splits.ResizeRows(50);
            }
            else
            {
                ShowSplits();
            }

            Announce("Splits are the same size");
        }
        else if (_area.IsGrid && height)
        {
            var first = split == splits.All[0] || split == splits.All[1];
            splits.ResizeRows(splits.FirstRow + (first ? by : -by));
            Announce($"The first row has {Math.Round(splits.FirstRow)}% of the height");
        }
        else
        {
            var size = splits.Resize(split, splits.PercentOf(split) + by);
            Announce($"{conversation.Buffer.Title}, {size}%");
        }
    }

    private void MakeSplitActions()
    {
        bool IsSplit() => _main is null && _app.Splits.IsSplit;
        void Add(string id, string title, string keys, Action run, Func<bool> canRun) => _actions.Add(new AppAction(id, title, keys, run) { CanRun = canRun, Group = SplitMenu });
        Add("split_beside", "Open _beside", "", () => OpenSplit(_shown!, isBelow: false), () => _shown is not null);
        Add("split_below", "Open belo_w", "", () => OpenSplit(_shown!, isBelow: true), () => _shown is not null);
        Add("next_split", "_Next split", "Ctrl+F6", () => GoToSplit(1), IsSplit);
        Add("previous_split", "_Previous split", "Ctrl+Shift+F6", () => GoToSplit(-1), IsSplit);
        Add("swap_splits", "_Swap splits", "", () =>
        {
            _app.Splits.Swap();
            Announce(_app.Splits.Describe(_shown!));
        }, IsSplit);
        _actions.Add(new AppAction("split_grid", "Put splits in _two rows", "", () =>
        {
            _app.Splits.Arrange(!_app.Splits.WantsGrid);
            Announce(!_app.Splits.WantsGrid ? "One row" : _app.Splits.IsGrid ? _app.Splits.DescribeAll() : "Three or four buffers will be in two rows");
        })
        { CanRun = () => _main is null, Group = SplitMenu, IsOn = () => _app.Splits.WantsGrid });
        foreach (var (id, title, height, by) in Sizes)
        {
            Add(id, title, "", () => SizeSplit(_shown!, height, by), () => CanSize(_shown, height, by));
        }

        Add("close_split", "_Close split", "", () => _app.Splits.Close(_shown!), IsSplit);
    }

    /// <summary>For the menu of a conversation in the list.</summary>
    private MenuItem SplitItems(Conversation conversation)
    {
        var menu = new MenuItem { Header = SplitMenu };
        menu.Items.Add(Item("Open _beside", () => OpenSplit(conversation, isBelow: false)));
        menu.Items.Add(Item("Open belo_w", () => OpenSplit(conversation, isBelow: true)));
        if (_app.Splits.IsSplit && _app.Splits.Of(conversation) is not null)
        {
            foreach (var (_, title, height, by) in Sizes)
            {
                if (CanSize(conversation, height, by))
                {
                    menu.Items.Add(Item(title, () => SizeSplit(conversation, height, by)));
                }
            }

            menu.Items.Add(Item("_Close split", () => _app.Splits.Close(conversation)));
        }

        return menu;
    }
}
