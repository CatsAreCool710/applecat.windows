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

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A conversation among the tabs. It is called what it is called in the list of conversations.</summary>
internal sealed class ConversationTab : INotifyPropertyChanged
{
    public ConversationTab(Conversation conversation)
    {
        Conversation = conversation;
        conversation.PropertyChanged += OnChanged;
        if (conversation.Kind != ConversationKind.Window)
        {
            conversation.Network.PropertyChanged += OnChanged;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Conversation Conversation { get; }

    /// <summary>It is the one that is in the window.</summary>
    public bool IsShown
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(IsShown)));
            }
        }
    }

    public void Release()
    {
        Conversation.PropertyChanged -= OnChanged;
        if (Conversation.Kind != ConversationKind.Window)
        {
            Conversation.Network.PropertyChanged -= OnChanged;
        }
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "" or nameof(Conversation.Spoken) or nameof(Conversation.IsMuted) or nameof(ChatNetwork.State) or nameof(ChatNetwork.Title))
        {
            PropertyChanged?.Invoke(this, new(""));
        }
    }

    public bool SaysOpen
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(SaysOpen)));
            }
        }
    }

    public override string ToString() => SaysOpen ? $"{Conversation.Spoken}, open" : Conversation.Spoken;
}

/// <summary>One tab: an icon, how much is unread, and the name.</summary>
internal sealed class ConversationTabRow : Row
{
    public ConversationTabRow()
    {
        // The bar goes below it, as the tabs are beside each other.
        BorderThickness = new Thickness(0, 0, 0, 3);
    }

    /// <summary>The open one keeps its bar while the user looks at others.</summary>
    protected override bool IsMarked => Item is ConversationTab { IsShown: true };

    protected override UIElement Draw(object item)
    {
        var c = ((ConversationTab)item).Conversation;
        var parts = new StackPanel { Orientation = Orientation.Horizontal };
        var mark = ConversationColors.MakeMark();
        ConversationColors.ShowMark(mark, c);
        parts.Children.Add(mark);
        var size = Math.Round(FontSize * 0.9);
        FrameworkElement? icon = c.Kind == ConversationKind.Server ? Avatar.Of(c.Network.App.Avatars.OfNetwork(c.Network), Math.Round(FontSize * 1.2)) : null;
        icon ??= c.Network.App.Preferences.ShowsIcons ? Icons.Make(Icons.Of(c.Kind), size, Theme.Dim) : null;
        if (icon is not null)
        {
            icon.Margin = new Thickness(0, 0, 4, 0);
            parts.Children.Add(icon);
        }

        var name = new EmojiBlock
        {
            Shown = c.Kind == ConversationKind.Server ? c.Network.Title : c.Name,
            FontWeight = c.Unread > 0 ? FontWeights.Bold : FontWeights.Normal,
            MaxWidth = 200,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = c.IsTalk ? $"{c.Title}, {c.Network.Title}" : c.Title,
        };
        if (!ConversationColors.Tint(name, c) && !Theme.IsContrast && (c.Kind == ConversationKind.Server ? !c.Network.IsConnected : c.Kind == ConversationKind.Channel && !c.IsIn))
        {
            name.SetResourceReference(TextBlock.ForegroundProperty, Theme.Dim);
        }

        parts.Children.Add(name);
        if (ConversationNode.StateOf(c) is { Length: > 0 } state)
        {
            // By itself, so that a long name doesn't push it out.
            var shown = new TextBlock { Text = state };
            if (!Theme.IsContrast)
            {
                shown.SetResourceReference(TextBlock.ForegroundProperty, Theme.Dim);
            }

            parts.Children.Add(shown);
        }

        if (c.Unread > 0)
        {
            var count = new TextBlock { Text = c.Mentions > 0 ? $"{c.Unread} @" : $"{c.Unread}", FontWeight = FontWeights.Bold, Margin = new Thickness(6, 0, 0, 0) };
            ConversationColors.Tint(count, c);
            parts.Children.Add(count);
        }

        return parts;
    }
}

/// <summary>
/// The conversations beside each other, for those who want them above or below the messages. Moving
/// through them only looks, as in the list of conversations. Enter, Space or a click opens one.
/// </summary>
internal sealed partial class ConversationTabs : RowList
{
    private readonly ChatApp _app;
    private readonly ObservableCollection<ConversationTab> _tabs = [];

    public ConversationTabs(ChatApp app)
        : base("Buffer tabs", () => new ConversationTabRow())
    {
        _app = app;
        IsTextSearchEnabled = false; // It would want the # of a channel typed too.
        var panel = new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        ItemsPanel = new ItemsPanelTemplate(panel);
        VirtualizingPanel.SetIsVirtualizing(this, false);
        ScrollViewer.SetCanContentScroll(this, false);

        // It is there while there are more tabs than fit, and says so.
        ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(this, ScrollBarVisibility.Disabled);
        BorderThickness = new Thickness(0);
        Padding = new Thickness(0);
        Refresh();
        ItemsSource = _tabs;
        SelectionChanged += (_, _) => NameOpen();
        IsKeyboardFocusWithinChanged += (_, _) => SelectShown();
        Loaded += (_, _) => SelectShown();
        IsVisibleChanged += (_, _) => SelectShown();
        SizeChanged += (_, _) => SelectShown();
    }

    /// <summary>A conversation was chosen, with Enter, Space or a click.</summary>
    public new event Action<Conversation>? Chosen;

    /// <summary>The middle button was clicked on a tab. The user can choose what that does.</summary>
    public event Action<Conversation>? MiddleClicked;

    /// <summary>The conversation that is in the window with the tabs.</summary>
    public Conversation? Shown
    {
        get;
        set
        {
            field = value;
            foreach (var tab in _tabs)
            {
                tab.IsShown = tab.Conversation == value;
            }

            SelectShown();
            NameOpen();
        }
    }

    private void NameOpen()
    {
        foreach (var tab in _tabs)
        {
            tab.SaysOpen = tab.IsShown && SelectedItem is not null && tab != SelectedItem;
        }
    }

    /// <summary>The one that the user is at, which needn't be open.</summary>
    public Conversation? SelectedConversation => (SelectedItem as ConversationTab)?.Conversation;

    /// <summary>Conversations came, went or have another place.</summary>
    public void Refresh()
    {
        var all = _app.Conversations.ToList();
        var wanted = all.ToHashSet();
        if (IsKeyboardFocusWithin && SelectedItem is ConversationTab here && !wanted.Contains(here.Conversation))
        {
            // Before it goes, or focus would be nowhere for a moment.
            var at = _tabs.IndexOf(here);
            FocusRow(_tabs.Skip(at + 1).Concat(_tabs.Take(at).Reverse()).FirstOrDefault(t => wanted.Contains(t.Conversation)));
        }

        for (var i = _tabs.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(_tabs[i].Conversation))
            {
                _tabs[i].Release();
                _tabs.RemoveAt(i);
            }
        }

        for (var i = 0; i < all.Count; i++)
        {
            var from = i;
            while (from < _tabs.Count && _tabs[from].Conversation != all[i])
            {
                from++;
            }

            if (from == _tabs.Count)
            {
                _tabs.Insert(i, new ConversationTab(all[i]) { IsShown = all[i] == Shown });
            }
            else if (from != i)
            {
                _tabs.Move(from, i);
            }
        }

        SelectShown();
    }

    /// <summary>Lets go of the conversations, when the window closes and they go on.</summary>
    public void Release()
    {
        foreach (var tab in _tabs)
        {
            tab.Release();
        }

        _tabs.Clear();
    }

    private void SelectShown()
    {
        // Whoever moves through the tabs keeps their place.
        if (!IsKeyboardFocusWithin && _tabs.FirstOrDefault(t => t.IsShown) is { } tab)
        {
            SelectedItem = tab;
            ScrollIntoView(tab);
        }
    }

    protected override void Choose(object item) => Chosen?.Invoke(((ConversationTab)item).Conversation);

    private readonly FirstLetters _letters = new();

    /// <summary>The first letters of a name go to its tab, as in the list of conversations.</summary>
    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnTextInput(e);
        if (e.Handled || string.IsNullOrWhiteSpace(e.Text) || e.Text.Any(char.IsControl))
        {
            return;
        }

        e.Handled = true;
        if (_letters.Find(e.Text, [.. _tabs.Select(t => t.Conversation.Title)], SelectedIndex, Environment.TickCount64) is >= 0 and var at)
        {
            FocusRow(_tabs[at]);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || Items.Count == 0)
        {
            base.OnKeyDown(e);
            return;
        }

        var at = Math.Max(0, SelectedIndex);
        int? to = e.Key switch
        {
            Key.Left or Key.Up => at - 1,
            Key.Right or Key.Down => at + 1,
            Key.Home => 0,
            Key.End => Items.Count - 1,
            _ => null,
        };
        if (to is { } next)
        {
            e.Handled = true;
            FocusRow(Items[Math.Clamp(next, 0, Items.Count - 1)]);
        }
        else if (e.Key == Key.Space && SelectedItem is { } item)
        {
            e.Handled = true;
            Choose(item);
        }
        else
        {
            base.OnKeyDown(e);
        }
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        if (!e.Handled && Keyboard.Modifiers == ModifierKeys.None && Scroller(this) is { } scroller)
        {
            e.Handled = true;
            scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (RowAt(e.OriginalSource) is { Item: { } item })
        {
            Choose(item);
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.ChangedButton == MouseButton.Middle && RowAt(e.OriginalSource) is { Item: ConversationTab tab })
        {
            e.Handled = true;
            MiddleClicked?.Invoke(tab.Conversation);
        }
    }

    protected override void OnPreviewMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseRightButtonDown(e);
        if (RowAt(e.OriginalSource) is { } row)
        {
            row.IsSelected = true;
        }
    }

    private static ScrollViewer? Scroller(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? Scroller(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
