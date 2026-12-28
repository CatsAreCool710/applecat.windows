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
using AppleCat.Core;

namespace AppleCat;

/// <summary>
/// What is known about someone, while the mouse points at their nick. The keyboard has Look up for
/// it, so it never opens by moving through a list.
/// </summary>
internal static class NickCards
{
    /// <summary>Shows it for whoever <paramref name="who"/> gives when the mouse is there.</summary>
    public static void AddTo(FrameworkElement element, Func<(Conversation Where, string Nick)?> who, Func<Preferences> preferences)
    {
        var card = Make(element);
        element.ToolTip = card;
        element.ToolTipOpening += (_, e) => e.Handled = !Fill(card, who, preferences);
    }

    /// <summary>The same for a part of a text.</summary>
    public static void AddTo(FrameworkContentElement element, Func<(Conversation Where, string Nick)?> who, Func<Preferences> preferences)
    {
        var card = Make(element);
        element.ToolTip = card;
        element.ToolTipOpening += (_, e) => e.Handled = !Fill(card, who, preferences);
    }

    /// <summary>Not a text, which screen readers would read as help for each nick.</summary>
    private static ToolTip Make(DependencyObject element)
    {
        ToolTipService.SetShowsToolTipOnKeyboardFocus(element, false);
        var card = new ToolTip();
        card.SetResourceReference(Control.BackgroundProperty, Theme.Back);
        card.SetResourceReference(Control.ForegroundProperty, Theme.Text);
        card.SetResourceReference(Control.BorderBrushProperty, Theme.Line);
        return card;
    }

    /// <summary>Gives whether there is anything to show.</summary>
    private static bool Fill(ToolTip card, Func<(Conversation Where, string Nick)?> who, Func<Preferences> preferences)
    {
        if (!preferences().ShowsNickCards || who() is not ({ } where, { Length: > 0 } nick))
        {
            return false;
        }

        var lines = NickCard.Of(where, nick);
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        if (Avatar.Of(where.Network.App.Avatars.Of(where.Network, nick), 40) is { } picture)
        {
            picture.Margin = new Thickness(0, 0, 8, 0);
            head.Children.Add(picture);
        }

        var title = new EmojiBlock { Shown = lines[0], FontSize = 16, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        ConversationColors.TintOwn(title, where.Network, nick, preferences());
        head.Children.Add(title);
        var all = new StackPanel { Margin = new Thickness(4), MaxWidth = 420, Children = { head } };
        foreach (var line in lines.Skip(1))
        {
            all.Children.Add(new EmojiBlock { Shown = line, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        }

        card.Content = all;
        return true;
    }
}
