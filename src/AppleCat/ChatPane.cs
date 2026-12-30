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
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// A conversation in a window: its topic, messages and message box, with what comes and goes around
/// them. The main window has one for each split. The window fills it, and does what is done in it.
/// </summary>
internal sealed class ChatPane : Grid
{
    private readonly Border _header = new() { BorderThickness = new Thickness(4, 0, 0, 1), Padding = new Thickness(6, 2, 2, 2), Visibility = Visibility.Collapsed };
    private readonly GroupTitle _title = new() { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

    public ChatPane(ChatApp app)
    {
        Box = new WriteBox(app) { Margin = new Thickness(4) };
        Marks = new ScrollMarkBar(Messages);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Local);
        _header.SetResourceReference(Border.BorderBrushProperty, Theme.Line);
        Closer.ToolTip = "Close split";
        AutomationProperties.SetName(Closer, "Close split");
        DockPanel.SetDock(Closer, Dock.Right);
        _header.Child = new DockPanel { Children = { Closer, _title } };
        Add(_header);
    }

    /// <summary>What the core has of it. None in a window for one conversation.</summary>
    public Split? Split { get; set; }

    public Conversation? Shown { get; set; }

    public bool IsLoadingOlder { get; set; }

    public ChatNetwork? ShownNetwork { get; set; }

    public TextBox Topic { get; } = new FieldText();

    public MessageList Messages { get; } = new();

    /// <summary>The buttons on the message under the mouse.</summary>
    public MessageButtonBar? OnMessage { get; set; }

    /// <summary>Beside the scroll bar of the messages.</summary>
    public ScrollMarkBar Marks { get; }

    public FieldButton ToUnread { get; } = ChatWindow.JumpButton("Jump to first unread");

    public FieldButton ToLatest { get; } = ChatWindow.JumpButton("Jump to latest");

    public TextBlock Typing { get; } = new() { Margin = new Thickness(8, 2, 8, 0) };

    public DockPanel ReplyBar { get; } = new() { Margin = new Thickness(8, 2, 8, 0) };

    public TextBlock ReplyText { get; } = new() { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

    public TextBlock Look { get; } = new() { TextWrapping = TextWrapping.Wrap, MaxHeight = 80 };

    public Border LookBar { get; } = new() { Margin = new Thickness(8, 2, 8, 0), Padding = new Thickness(6, 2, 6, 2), BorderThickness = new Thickness(1), Visibility = Visibility.Collapsed };

    public StackPanel FormatBar { get; } = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 4, 0) };

    public WriteBox Box { get; }

    /// <summary>The own nick, for the mouse. The menus have what it does, so Tab passes it by.</summary>
    public FieldButton Nick { get; } = new() { Focusable = false, IsTabStop = false, Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(4, 4, 0, 4), MaxWidth = 180, VerticalAlignment = VerticalAlignment.Bottom };

    /// <summary>Takes it out of the window, for the mouse. Keys and commands do the same, so Tab passes it by.</summary>
    public FieldButton Closer { get; } = new() { Content = "\u2715", Focusable = false, IsTabStop = false, MinWidth = 28, Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 0, 0) };

    /// <summary>What it is called while there are others beside it, or empty. Its parts have that in their names.</summary>
    public string Called { get; private set; } = "";

    /// <summary>Puts a part below those there are.</summary>
    public void Add(UIElement part, bool fills = false)
    {
        SetRow(part, RowDefinitions.Count);
        RowDefinitions.Add(new RowDefinition { Height = fills ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        Children.Add(part);
    }

    /// <summary>
    /// Shows whose pane it is, or nothing while it is the only one. The one that the user is at has
    /// a bold title and a bar at its side.
    /// </summary>
    public void Call(string called, string title, bool isHere)
    {
        Called = called;
        _header.Visibility = called.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        (_title.Text, _title.ToolTip) = (title, title);
        _title.FontWeight = isHere ? FontWeights.Bold : FontWeights.Normal;
        _title.SetResourceReference(TextBlock.ForegroundProperty, isHere ? Theme.Text : Theme.Dim);
        _header.SetResourceReference(Border.BackgroundProperty, isHere ? Theme.Shade : Theme.Back);
        _header.BorderThickness = new Thickness(isHere ? 4 : 0, 0, 0, 1);
        _header.Padding = new Thickness(isHere ? 6 : 10, 2, 2, 2);
        _header.SetResourceReference(Border.BorderBrushProperty, isHere ? Theme.Text : Theme.Line);
        AutomationProperties.SetName(Topic, With("Topic"));
        NameBox();
    }

    public void NameBox() => AutomationProperties.SetName(Box, With(Shown?.ReplyingTo is { } line ? $"Reply to {line.Sender}" : Shown is { IsPart: true } part ? $"Message to {part.TalkName}" : "Message"));

    private string With(string name) => Called.Length > 0 ? $"{name}, {Called}" : name;
}
