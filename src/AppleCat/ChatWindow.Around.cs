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

using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AppleCat.Core;

namespace AppleCat;

/// <summary>What is around the messages: the lists at their sides, the menu bar, the topic and the row with the message box.</summary>
internal sealed partial class ChatWindow
{
    private const int LeastTreeWidth = 80;
    private const int LeastPeopleWidth = 60;

    private readonly Grid _around = new();

    /// <summary>What the lists and messages are in. It is as wide as there is room, also while they would like more.</summary>
    private readonly RoomFor _room = new();
    private readonly Grid _peopleArea = new();
    private readonly TextBlock _count = new() { Margin = new Thickness(8, 4, 4, 4), TextTrimming = TextTrimming.CharacterEllipsis };
    private SplitSizer? _treeSizer;
    private SplitSizer? _peopleSizer;
    private INotifyCollectionChanged? _counted;
    private bool _isCounting;

    /// <summary>One that has no room, and that the user goes to anyway. It is there as long as they are in it.</summary>
    private FrameworkElement? _asked;

    /// <summary>The widths that the lists were given, to know which of them the mouse has changed.</summary>
    private (double Tree, double People) _given;

    private bool WantsTree => _tree is not null && _app.Preferences.ShowsConversations;

    private bool WantsPeople => _app.Preferences.ShowsPeople && _shown?.Kind == ConversationKind.Channel;

    private void BuildAround()
    {
        _area.Show(_panes, _active);
        _count.SetResourceReference(TextBlock.ForegroundProperty, Theme.Dim);
        _peopleArea.RowDefinitions.Add(new() { Height = GridLength.Auto });
        _peopleArea.RowDefinitions.Add(new());
        _peopleArea.Children.Add(_count);
        Grid.SetRow(_people, 1);
        _peopleArea.Children.Add(_people);
        _peopleSizer = MakeSizer(isTree: false);
        _treeSizer = _tree is null ? null : MakeSizer(isTree: true);

        // Tab goes the way of the work: conversations, topic and messages, the message box, and then the
        // people, wherever they are on screen. What is between them, for their width, comes last.
        foreach (var (index, part) in new FrameworkElement?[] { _tree, _area, _peopleArea, _treeSizer, _peopleSizer }.OfType<FrameworkElement>().Index())
        {
            KeyboardNavigation.SetTabIndex(part, index + 1);
            _around.Children.Add(part);
        }

        KeyboardNavigation.SetTabNavigation(_area, KeyboardNavigationMode.Local);
        KeyboardNavigation.SetTabNavigation(_peopleArea, KeyboardNavigationMode.Local);
        _room.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
            {
                ShowSides();
            }
        };
        foreach (var list in new FrameworkElement?[] { _tree, _people }.OfType<FrameworkElement>())
        {
            list.IsKeyboardFocusWithinChanged += (_, _) =>
            {
                if (!list.IsKeyboardFocusWithin)
                {
                    // Once focus is where it goes, or it would be lost with the list.
                    Dispatcher.BeginInvoke(DispatcherPriority.Input, ShowSides);
                }
            };
        }

        if (_tabs is not null)
        {
            KeyboardNavigation.SetTabIndex(_tabs, 0);
            DockPanel.SetDock(_tabs, Dock.Top);
            _whole.Children.Add(_tabs);
        }

        _room.Child = _around;
        _whole.Children.Add(Dialog.Stack(null, _room, _bar));
        LaySides();
    }

    /// <summary>What is between a list and the messages. The mouse drags it, a double click or Enter fits the list to its names, and arrow keys move it.</summary>
    private SplitSizer MakeSizer(bool isTree)
    {
        var sizer = new SplitSizer();
        sizer.Turn(isBelow: false);
        sizer.DragCompleted += (_, _) => KeepWidths();
        sizer.Stepped += by => SizeList(isTree, (isTree ? _given.Tree : _given.People) + (20 * by * (SideOf(isTree) == Side.Left ? 1 : -1)));
        sizer.Entered += () => FitList(isTree);
        sizer.MouseDoubleClick += (_, e) =>
        {
            e.Handled = true;
            FitList(isTree);
        };
        sizer.LostKeyboardFocus += (_, _) => NameSizers();
        return sizer;
    }

    private Side SideOf(bool isTree) => isTree ? _app.Preferences.TreeSide : _app.Preferences.NickListSide;

    /// <summary>Puts the lists at their sides. On the same one, the nick list is next to the messages.</summary>
    private void LaySides()
    {
        List<(UIElement Part, ColumnDefinition Column)> parts = [(_area, new() { MinWidth = Sides.Middle })];
        void Put(UIElement list, ColumnDefinition column, UIElement sizer, Side side)
        {
            var isLeft = side == Side.Left;
            parts.Insert(isLeft ? 0 : parts.Count, (sizer, new() { Width = GridLength.Auto }));
            parts.Insert(isLeft ? 0 : parts.Count, (list, column));
        }

        Put(_peopleArea, _peopleColumn, _peopleSizer!, SideOf(isTree: false));
        if (_tree is not null)
        {
            Put(_tree, _treeColumn, _treeSizer!, SideOf(isTree: true));
        }

        if (_around.ColumnDefinitions.Count == parts.Count && parts.Index().All(p => Grid.GetColumn(p.Item.Part) == p.Index))
        {
            return;
        }

        _around.ColumnDefinitions.Clear();
        foreach (var (index, (part, column)) in parts.Index())
        {
            Grid.SetColumn(part, index);
            _around.ColumnDefinitions.Add(column);
        }
    }

    /// <summary>Shows the lists that the user wants, as wide as there is room for.</summary>
    private void ShowSides()
    {
        if (_peopleSizer is null)
        {
            return;
        }

        var p = _app.Preferences;
        _given = Sides.Fit(
            _room.ActualWidth, WantsTree ? p.TreeWidth : 0, WantsPeople ? p.NickListWidth : 0, p.HidesListsWhenNarrow,
            _asked == _tree || _tree?.IsKeyboardFocusWithin == true, _asked == _people || _people.IsKeyboardFocusWithin);
        void Give(FrameworkElement? list, UIElement? sizer, ColumnDefinition column, double width, int least)
        {
            if (list is null)
            {
                return;
            }

            Show(list, width > 0);
            sizer?.Visibility = list.Visibility;
            column.MinWidth = Math.Min(least, width);
            column.Width = new GridLength(width);
        }

        Give(_tree, _treeSizer, _treeColumn, _given.Tree, LeastTreeWidth);
        Give(_peopleArea, _peopleSizer, _peopleColumn, _given.People, LeastPeopleWidth);
        Show(_count, p.CountsPeople);
        NameSizers();
    }

    /// <summary>Goes to a list with a key, also when it has no room. It stays until the user leaves it.</summary>
    private void BringOut(FrameworkElement list, Action focus)
    {
        if (!list.IsVisible)
        {
            _asked = list;
            ShowSides();
            _around.UpdateLayout();
        }

        focus();
        _asked = null;
    }

    /// <summary>Remembers the widths that the mouse has changed.</summary>
    private void KeepWidths()
    {
        var p = _app.Preferences;
        if (_given.Tree > 0 && Math.Abs(_treeColumn.ActualWidth - _given.Tree) >= 1)
        {
            p.TreeWidth = (int)_treeColumn.ActualWidth;
        }

        if (_given.People > 0 && Math.Abs(_peopleColumn.ActualWidth - _given.People) >= 1)
        {
            p.NickListWidth = (int)_peopleColumn.ActualWidth;
        }

        _app.SaveSoon();
        ShowSides();
    }

    private void SizeList(bool isTree, double width)
    {
        var wanted = (int)Math.Clamp(width, isTree ? LeastTreeWidth : LeastPeopleWidth, 1000);
        if (isTree)
        {
            _app.Preferences.TreeWidth = wanted;
        }
        else
        {
            _app.Preferences.NickListWidth = wanted;
        }

        _app.SaveSoon();
        ShowSides();
        Announce((isTree ? _given.Tree : _given.People).ToString(CultureInfo.CurrentCulture));
    }

    /// <summary>As wide as its longest name, but never more than half of the window.</summary>
    private void FitList(bool isTree)
    {
        var most = _room.ActualWidth > 0 ? _room.ActualWidth / 2 : 1000;
        SizeList(isTree, Math.Min(Math.Ceiling(isTree ? _tree!.WidestName : WidestNick()), most));
    }

    private void FitLists()
    {
        if (WantsTree)
        {
            FitList(isTree: true);
        }

        if (WantsPeople)
        {
            FitList(isTree: false);
        }

        if (!WantsTree && !WantsPeople)
        {
            Announce("No list is shown");
        }
    }

    private double WidestNick()
    {
        var probe = new TextBlock { FontFamily = _people.FontFamily, FontSize = _people.FontSize };
        var widest = 0.0;
        foreach (var person in (_shown?.People ?? []).OrderByDescending(p => p.Nick.Length).Take(50))
        {
            probe.Text = person.Nick;
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            widest = Math.Max(widest, probe.DesiredSize.Width);
        }

        // A sign, a picture, the edges and the scroll bar.
        return widest + (_app.Preferences.ShowsAvatars ? 90 : 60);
    }

    /// <summary>The width is in the name for whoever comes there. While one has focus, only what changes is said.</summary>
    private void NameSizers()
    {
        void Name(UIElement? sizer, string list, double width)
        {
            if (sizer is { IsKeyboardFocused: false })
            {
                AutomationProperties.SetName(sizer, string.Create(CultureInfo.CurrentCulture, $"Width of the {list}, {width:0}"));
            }
        }

        Name(_treeSizer, "buffer list", _given.Tree);
        Name(_peopleSizer, "nick list", _given.People);
    }

    /// <summary>For the tests, whose window doesn't listen to the program.</summary>
    internal void UseLook() => UsePreferences();

    /// <summary>For the tests.</summary>
    internal (Grid All, ConversationTree? Tree, Grid People, TextBlock Count, SplitSizer? TreeSizer, SplitSizer PeopleSizer) Around => (_around, _tree, _peopleArea, _count, _treeSizer, _peopleSizer!);

    // ---- How many people there are.

    private void Count(Conversation? where)
    {
        _counted?.CollectionChanged -= OnPeopleChanged;
        _counted = where?.People;
        _counted?.CollectionChanged += OnPeopleChanged;
        _count.Text = where?.PeopleCount ?? "";
    }

    private void OnPeopleChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Many come and go at once in a netsplit.
        if (!_isCounting)
        {
            _isCounting = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                _isCounting = false;
                _count.Text = _shown?.PeopleCount ?? "";
            });
        }
    }

    // ---- The menu bar and the topic.

    /// <summary>Hidden, it only has no height, so that Alt, F10 and the letters of the menus still go to it and bring it out.</summary>
    private void ShowMenuBar()
    {
        var most = _app.Preferences.ShowsMenuBar || _menu.IsKeyboardFocusWithin ? double.PositiveInfinity : 0;
        if (_menu.MaxHeight != most)
        {
            _menu.MaxHeight = most;
            _menu.UpdateLayout();
        }
    }

    /// <summary>All of the topic can be read while the user is in it.</summary>
    private void FitTopic(ChatPane pane)
    {
        var lines = _app.Preferences.TopicLines;
        pane.Topic.MaxLines = pane.Topic.IsKeyboardFocusWithin ? Math.Max(lines, 15) : lines;
    }

    // ---- The row with the message box.

    /// <summary>The message box with the own nick before it, and an edge above it to make it higher.</summary>
    private Grid BoxRow(ChatPane pane)
    {
        var edge = new BoxEdge();
        double from = 0, height = 0;
        edge.DragStarted += (_, _) => (from, height) = (Mouse.GetPosition(pane).Y, pane.Box.ActualHeight);
        edge.DragDelta += (_, _) => pane.Box.UseLines(LinesOf(pane.Box, height + from - Mouse.GetPosition(pane).Y), _app.Preferences.BoxLines);
        edge.DragCompleted += (_, _) =>
        {
            var lines = pane.Box.MinLines;
            _app.Preferences.BoxLinesAtLeast = lines;
            _app.Preferences.BoxLines = Math.Max(_app.Preferences.BoxLines, lines);
            _app.ApplyPreferences();
            _app.SaveSoon();
        };
        pane.Nick.Click += (_, _) => ShowNickMenu(pane);
        var row = new Grid
        {
            RowDefinitions = { new() { Height = GridLength.Auto }, new() { Height = GridLength.Auto } },
            ColumnDefinitions = { new() { Width = GridLength.Auto }, new() },
            Children = { edge, pane.Nick, pane.Box },
        };
        Grid.SetColumnSpan(edge, 2);
        Grid.SetRow(pane.Nick, 1);
        Grid.SetRow(pane.Box, 1);
        Grid.SetColumn(pane.Box, 1);
        return row;
    }

    internal static int LinesOf(TextBox box, double height) =>
        Math.Clamp((int)Math.Round((height - box.Padding.Top - box.Padding.Bottom - 4) / (box.FontSize * box.FontFamily.LineSpacing)), 1, 30);

    private void ShowNick()
    {
        var network = _shown?.Network;
        var isShown = _app.Preferences.ShowsNickButton && network?.IsConnected == true;
        _pane.Nick.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;
        if (isShown)
        {
            var name = network!.IsAway ? $"{network.Nick} (away)" : network.Nick;
            _pane.Nick.Content = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis };
            _pane.Nick.ToolTip = $"You are {name} on {network.Title}";
            AutomationProperties.SetName(_pane.Nick, $"Your nick, {name}");
        }
    }

    /// <summary>What there is to do about oneself. All of it is in the menus too.</summary>
    private void ShowNickMenu(ChatPane pane)
    {
        var menu = new ContextMenu { PlacementTarget = pane.Nick, Placement = PlacementMode.Top };
        foreach (var id in (string[])["change_nick", "away", "own_profile"])
        {
            if (_actions.Find(a => a.Id == id) is { } action && action.CanRun())
            {
                menu.Items.Add(Item(action));
            }
        }

        Theme.Size(menu);
        menu.IsOpen = menu.Items.Count > 0;
    }

    /// <summary>The upper edge of the message box, for the mouse. The settings have the number of lines, so screen readers pass it by.</summary>
    private sealed class BoxEdge : Thumb
    {
        public BoxEdge()
        {
            (Height, Focusable, Cursor, OverridesDefaultStyle) = (5, false, Cursors.SizeNS, true);
            var area = new FrameworkElementFactory(typeof(Border));
            area.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
            Template = new ControlTemplate(typeof(BoxEdge)) { VisualTree = area };
        }

        protected override AutomationPeer? OnCreateAutomationPeer() => null;
    }

    /// <summary>A grid that wants more than it gets says it has what it wants. This one has what it gets.</summary>
    private sealed class RoomFor : Decorator
    {
        protected override Size MeasureOverride(Size constraint)
        {
            var wanted = base.MeasureOverride(constraint);
            return new(Math.Min(wanted.Width, constraint.Width), Math.Min(wanted.Height, constraint.Height));
        }
    }
}
