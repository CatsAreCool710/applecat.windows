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
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// A small AppleCat in the colors that some preferences have: conversations, messages, the message
/// box and a button. It is only to look at. <see cref="ColorThemeExample.Words"/> says the same in words.
/// </summary>
internal sealed class ThemeExample : Border
{
    private readonly MessageList _messages = new() { Focusable = false, IsTabStop = false, BorderThickness = new Thickness(0) };

    public ThemeExample()
    {
        (Height, MinWidth, BorderThickness, Margin, HorizontalAlignment) = (230, 480, new Thickness(1), new Thickness(0, 0, 0, 8), HorizontalAlignment.Stretch);
        (IsHitTestVisible, Focusable) = (false, false);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
        SetResourceReference(BackgroundProperty, Theme.Back);
        SetResourceReference(BorderBrushProperty, Theme.Line);

        var conversations = new StackPanel { Width = 116 };
        conversations.Children.Add(Conversation("Network", false));
        conversations.Children.Add(Conversation("#cats", false, isSelected: true));
        conversations.Children.Add(Conversation("#music  3", true));
        conversations.Children.Add(Conversation("marmalade  1 @", true));
        var side = new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = conversations };
        side.SetResourceReference(BorderBrushProperty, Theme.Line);
        DockPanel.SetDock(side, Dock.Left);

        var button = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(6, 0, 0, 0), Child = Text("Button", Theme.AccentText) };
        button.SetResourceReference(BackgroundProperty, Theme.Accent);
        DockPanel.SetDock(button, Dock.Right);
        var box = new Border { BorderThickness = new Thickness(1), Padding = new Thickness(6, 3, 6, 3), Child = Text("Message box", Theme.Dim) };
        box.SetResourceReference(BorderBrushProperty, Theme.Line);
        var bottom = new DockPanel { Margin = new Thickness(6), Children = { button, box } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        Child = new DockPanel { Children = { side, bottom, _messages } };
    }

    /// <summary>Shows what these preferences look like.</summary>
    public void Show(Preferences look)
    {
        // A large text or line height of the user's would leave room for one message.
        var here = new Settings { Preferences = look }.Copy().Preferences;
        (here.MessageSize, here.LineHeight, here.Spacing, here.FoldsMessagesAt, here.ShowsAvatars) = (100, 100, MessageSpacing.Tight, 0, false);
        Theme.PaintPreview(Resources, here);
        _messages.Preferences = here;
        _messages.ItemsSource = SampleLines.ForColors(here);
    }

    /// <summary>What it shows is told in words beside it.</summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private static Border Conversation(string name, bool isUnread, bool isSelected = false)
    {
        var text = Text(name, isSelected ? Theme.SelectedText : Theme.Text);
        text.FontWeight = isUnread ? FontWeights.Bold : FontWeights.Normal;
        var row = new Border { Padding = new Thickness(8, 3, 8, 3), Child = text };
        if (isSelected)
        {
            row.SetResourceReference(BackgroundProperty, Theme.Selected);
        }

        return row;
    }

    private static TextBlock Text(string text, string color)
    {
        var block = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis };
        block.SetResourceReference(TextBlock.ForegroundProperty, color);
        return block;
    }

    private sealed class Peer(ThemeExample owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override List<AutomationPeer> GetChildrenCore() => [];

        protected override bool IsControlElementCore() => false;

        protected override bool IsContentElementCore() => false;
    }
}
